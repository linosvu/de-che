using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;

namespace DeChe.Core.Systems;

// Dân làng đi tới cạnh footprint rồi xây. Nhiều dân tăng tốc, tối đa 5 người và 3 lần tốc độ gốc.
public static class ConstructionSystem
{
    public const int MaxBuilders = 5;
    public const int MaxBuildQueue = 20;
    private const float SameTarget = 0.25f;

    public static void Advance(
        IDictionary<int, UnitState> units, IDictionary<int, BuildingState> buildings, IDictionary<int, Stockpile> stockpiles,
        DataRegistry data, List<MovementDirective> directives,
        ISet<int> removedBuildings, ISet<int> changedBuildings, ISet<int> changedStockpiles, ISet<int> changedUnits,
        WalkabilityGrid? walkGrid = null, ConstructionApproachPlanner? approachPlanner = null, int tick = 0,
        IDictionary<int, ResourceNodeState>? resources = null, SpatialHashGrid? resourceGrid = null)
    {
        approachPlanner ??= new ConstructionApproachPlanner();
        approachPlanner.Prune(units);
        foreach (var building in buildings.Values.ToList())
        {
            if (building.Status != BuildingStatus.UnderConstruction || building.CurrentHp > 0)
                continue;
            Refund(stockpiles, changedStockpiles, building);
            buildings.Remove(building.BuildingId);
            walkGrid?.ClearEntity(building.BuildingId);
            removedBuildings.Add(building.BuildingId);
        }

        var inRange = new Dictionary<int, List<int>>();
        var outside = new List<int>();
        var repairInRange = new Dictionary<int, List<int>>();
        var repairOutside = new List<int>();
        var followUp = new List<int>();
        foreach (var unit in units.Values.OrderBy(u => u.UnitId))
        {
            if (unit.CurrentHp <= 0 || unit.Behavior == UnitBehavior.Dead) continue;
            if (unit.ConstructionBuildingId is not int buildingId)
                continue;
            if (!buildings.TryGetValue(buildingId, out var building) || building.Status == BuildingStatus.Destroyed)
            {
                Release(units, buildings, changedUnits, followUp, unit);
                continue;
            }
            if (unit.IsRepairing)
            {
                if (building.Status != BuildingStatus.Complete || building.CurrentHp >= building.MaxHp)
                {
                    Release(units, buildings, changedUnits, followUp, unit);
                    continue;
                }
            }
            else if (building.Status != BuildingStatus.UnderConstruction)
            {
                Release(units, buildings, changedUnits, followUp, unit);
                continue;
            }
            if (!data.TryGetBuilding(building.BuildingType, out var def))
                continue;
            float radius = def.InteractionRadius > 0f ? def.InteractionRadius : ResourceSystem.InteractionRadius;
            bool close = CanWork(unit,building,def,radius,walkGrid);
            if (unit.IsRepairing)
            {
                if (close)
                    AddWorker(repairInRange, buildingId, unit.UnitId);
                else
                    repairOutside.Add(unit.UnitId);
            }
            else if (close)
                AddWorker(inRange, buildingId, unit.UnitId);
            else
                outside.Add(unit.UnitId);
        }

        var finished = new HashSet<int>();
        foreach (int buildingId in inRange.Keys.Order())
        {
            var building = buildings[buildingId];
            if (!data.TryGetBuilding(building.BuildingType, out var def))
                continue;
            int builders = Math.Min(MaxBuilders, inRange[buildingId].Count);
            float rate = BaseRate(def, building.MaxHp) * (1f + 0.5f * (builders - 1));
            float credit = Math.Max(building.BuildCredit, building.CurrentHp - 1) + rate;
            if (credit >= building.MaxHp - 1)
            {
                var done = building with
                {
                    CurrentHp = building.MaxHp, Status = BuildingStatus.Complete, BuildCredit = building.MaxHp - 1,
                };
                buildings[buildingId] = done;
                changedBuildings.Add(buildingId);
                finished.Add(buildingId);
                if (done.BlocksMovement)
                    walkGrid?.SetEntityBlocked(done.BuildingId, done.Position,
                        def.FootprintX * 0.5f - (done.BuildingType == "stone_wall" ? .001f : 0), def.FootprintZ * 0.5f - (done.BuildingType == "stone_wall" ? .001f : 0));
                else
                    walkGrid?.ClearEntity(done.BuildingId);
                var nearby = new List<int>();
                if (resources is not null && resourceGrid is not null && done.BuildingType is "lumber_camp" or "mining_camp")
                    resourceGrid.QueryRadius(done.Position, ResourceSystem.OrderedWorkRadius, nearby);
                var source = nearby.Where(id => resources!.ContainsKey(id)).Select(id => resources![id])
                    .Where(n => n.Amount != 0 && (done.BuildingType == "lumber_camp" ? n.Type == ResourceType.Wood : n.Type is ResourceType.Gold or ResourceType.Stone)
                        && SimVec3.DistanceXZ(done.Position, n.Position) <= ResourceSystem.OrderedWorkRadius)
                    .OrderBy(n => SimVec3.DistanceXZ(done.Position, n.Position)).ThenBy(n => n.ResourceId).FirstOrDefault();
                foreach (var unit in units.Values.Where(u => u.ConstructionBuildingId == buildingId).ToList())
                {
                    Release(units, buildings, changedUnits, followUp, unit);
                    var released = units[unit.UnitId];
                    if (source is not null && released.ConstructionBuildingId is null && released.CurrentHp > 0)
                        units[unit.UnitId] = released with { PreviousWork = new WorkerJobMemory(source.Type, source.Position,
                            source.ResourceId, source.WorksiteId, Worked: true) };
                }
            }
            else
            {
                int hp = 1 + (int)MathF.Floor(credit);
                if (hp != building.CurrentHp || building.Status != BuildingStatus.UnderConstruction)
                    changedBuildings.Add(buildingId);
                buildings[buildingId] = building with { CurrentHp = hp, Status = BuildingStatus.UnderConstruction, BuildCredit = credit };
            }
        }

        foreach (int buildingId in repairInRange.Keys.Order())
        {
            var building = buildings[buildingId];
            if (!data.TryGetBuilding(building.BuildingType, out var def))
                continue;
            float rate = BaseRate(def, building.MaxHp) * 0.5f * repairInRange[buildingId].Count;
            float total = building.RepairCredit + rate;
            int gained = (int)MathF.Floor(total);
            int hp = Math.Min(building.MaxHp, building.CurrentHp + gained);
            if (hp >= building.MaxHp)
            {
                buildings[buildingId] = building with { CurrentHp = building.MaxHp, RepairCredit = 0f };
                changedBuildings.Add(buildingId);
                finished.Add(buildingId);
                foreach (var unit in units.Values.Where(u => u.ConstructionBuildingId == buildingId).ToList())
                    Release(units, buildings, changedUnits, followUp, unit);
            }
            else
            {
                if (hp != building.CurrentHp)
                    changedBuildings.Add(buildingId);
                buildings[buildingId] = building with { CurrentHp = hp, RepairCredit = total - gained };
            }
        }

        foreach (int unitId in outside.Concat(repairOutside))
        {
            var unit = units[unitId];
            if (unit.ConstructionBuildingId is not int buildingId || finished.Contains(buildingId))
                continue;
            var building = buildings[buildingId];
            if (!data.TryGetBuilding(building.BuildingType, out var def))
                continue;
            if(approachPlanner.TryFind(unit,building,def,walkGrid,tick,out var goal))
                Go(directives,unit,goal,walkGrid);
        }

        foreach (var pair in inRange.Concat(repairInRange))
        {
            if (finished.Contains(pair.Key))
                continue;
            foreach (int unitId in pair.Value)
                Pose(units, changedUnits, units[unitId]);
        }

        foreach (int unitId in followUp.Distinct().Order())
        {
            if (!units.TryGetValue(unitId, out var unit) || unit.ConstructionBuildingId is not int buildingId)
                continue;
            if (!buildings.TryGetValue(buildingId, out var building) || !data.TryGetBuilding(building.BuildingType, out var def))
                continue;
            float radius = def.InteractionRadius > 0f ? def.InteractionRadius : ResourceSystem.InteractionRadius;
            bool close = CanWork(unit,building,def,radius,walkGrid);
            if (close)
                Pose(units, changedUnits, unit);
            else if(approachPlanner.TryFind(unit,building,def,walkGrid,tick,out var goal))
                Go(directives,unit,goal,walkGrid);
        }
    }

    private static bool CanWork(UnitState unit,BuildingState building,BuildingDefinition def,float radius,WalkabilityGrid? grid)=>
        ResourceSystem.DistanceToFootprint(unit.Position,building.Position,def.FootprintX,def.FootprintZ)<=radius
        && (grid is null || ResourceSearch.CanInteract(grid,unit.Position,building.Position,def.FootprintX,def.FootprintZ));

    private static void AddWorker(Dictionary<int, List<int>> workers, int buildingId, int unitId)
    {
        if (!workers.TryGetValue(buildingId, out var list))
            workers[buildingId] = list = new List<int>();
        list.Add(unitId);
    }

    private static float BaseRate(BuildingDefinition def, int maxHp)
    {
        float ticks = def.BuildTime / WorldSimulation.TickSeconds;
        if (ticks <= 0f || maxHp <= 1)
            return maxHp;
        return (maxHp - 1) / ticks;
    }

    private static void Refund(IDictionary<int, Stockpile> stockpiles, ISet<int> changedStockpiles, BuildingState building)
    {
        if (building.PaidCost is not ResourceCost cost)
            return;
        stockpiles.TryGetValue(building.PlayerId, out var pile);
        pile ??= new Stockpile { PlayerId = building.PlayerId };
        stockpiles[building.PlayerId] = pile with
        {
            Food = ResourceSystem.AddToStockpile(pile.Food, cost.Food / 2),
            Wood = ResourceSystem.AddToStockpile(pile.Wood, cost.Wood / 2),
            Gold = ResourceSystem.AddToStockpile(pile.Gold, cost.Gold / 2),
            Stone = ResourceSystem.AddToStockpile(pile.Stone, cost.Stone / 2),
        };
        changedStockpiles.Add(building.PlayerId);
    }

    private static void Pose(IDictionary<int, UnitState> units, ISet<int> changed, UnitState unit)
    {
        if (unit.Behavior == UnitBehavior.Building && unit.Waypoints.Length == 0)
            return;
        units[unit.UnitId] = unit with
        {
            Behavior = UnitBehavior.Building,
            Waypoints = Array.Empty<SimVec3>(),
            WaypointIndex = 0,
            TargetPosition = unit.Position,
        };
        changed.Add(unit.UnitId);
    }

    private static void Release(
        IDictionary<int, UnitState> units, IDictionary<int, BuildingState> buildings, ISet<int> changed, List<int> followUp, UnitState unit)
    {
        if (unit.CurrentHp <= 0 || unit.Behavior == UnitBehavior.Dead)
        {
            units[unit.UnitId] = unit with { ConstructionBuildingId = null, BuildOrder = [], IsRepairing = false,
                PreviousWork = null, Behavior = UnitBehavior.Dead, Waypoints = [] };
            changed.Add(unit.UnitId);
            return;
        }
        if (TryNext(unit.BuildOrder, buildings, out int next, out var rest))
        {
            units[unit.UnitId] = unit with
            {
                ConstructionBuildingId = next,
                IsRepairing = false,
                BuildOrder = rest,
                Behavior = UnitBehavior.Idle,
                Waypoints = Array.Empty<SimVec3>(),
                WaypointIndex = 0,
                TargetPosition = unit.Position,
            };
            changed.Add(unit.UnitId);
            followUp.Add(unit.UnitId);
            return;
        }
        units[unit.UnitId] = unit with
        {
            ConstructionBuildingId = null,
            IsRepairing = false,
            BuildOrder = Array.Empty<int>(),
            Behavior = UnitBehavior.Idle,
            Waypoints = Array.Empty<SimVec3>(),
            WaypointIndex = 0,
            TargetPosition = unit.Position,
        };
        changed.Add(unit.UnitId);
    }

    private static bool TryNext(int[]? order, IDictionary<int, BuildingState> buildings, out int buildingId, out int[] rest)
    {
        order ??= Array.Empty<int>();
        for (int i = 0; i < order.Length; i++)
        {
            int id = order[i];
            if (!buildings.TryGetValue(id, out var building))
                continue;
            if (building.Status != BuildingStatus.UnderConstruction || building.CurrentHp <= 0 || building.CurrentHp >= building.MaxHp)
                continue;
            buildingId = id;
            rest = order[(i + 1)..];
            return true;
        }
        buildingId = 0;
        rest = Array.Empty<int>();
        return false;
    }

    private static void Go(List<MovementDirective> directives, UnitState unit, SimVec3 destination,
        WalkabilityGrid? walkGrid = null)
    {
        // Any building can have a short interaction radius. Resolve a blocked
        // stand point and retain the exact final approach for build/repair/queues.
        if (walkGrid is not null && !walkGrid.IsWalkable(destination))
            destination = walkGrid.FindNearestWalkable(destination, Math.Max(6f, unit.AgentRadius * 12f));
        if (unit.Behavior == UnitBehavior.Moving && SimVec3.DistanceXZ(unit.TargetPosition, destination) <= SameTarget)
            return;
        directives.Add(new MoveUnits(new[] { unit.UnitId }, destination, PreciseArrival: true));
    }
}

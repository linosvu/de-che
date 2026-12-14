using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Movement;

namespace DeChe.Core.Systems;

// Thu thập và kho. Dân làng tự đi tới cạnh footprint, lấy tài nguyên, mang về kho gần nhất rồi quay lại.
public static class ResourceSystem
{
    public const int MaxStockpile = 99_999;
    public const float InteractionRadius = 2f;
    // Retarget locally around the work site, never around the distant drop-off.
    public const float ForestRadius = ResourceSearch.RetargetRadius;
    private const float SameTarget = 0.25f;
    // Click intent is narrower than legacy/authored site membership. A chain of
    // adjacent trees must not let a new order at B silently select distant A.
    public const float OrderedWorkRadius = 12f;
    // Base villager: +1 wood every 20 fixed ticks (1s), filling 10 cargo in 10s.
    // Research still scales this rate through the same fractional accumulator.
    private const float WoodGatherScale = 0.05f;

    public static int AddToStockpile(int current, int amount)
    {
        long sum = (long)Math.Clamp(current, 0, MaxStockpile) + Math.Max(0, amount);
        return (int)Math.Min(sum, MaxStockpile);
    }

    // Không đủ bất kỳ loại nào thì từ chối cả lệnh và giữ nguyên kho.
    public static bool TrySpend(Stockpile stockpile, ResourceCost cost, out Stockpile updated, out string? reason)
    {
        updated = stockpile;
        reason = Missing(stockpile.Food, cost.Food, "lương thực")
            ?? Missing(stockpile.Wood, cost.Wood, "gỗ")
            ?? Missing(stockpile.Gold, cost.Gold, "vàng")
            ?? Missing(stockpile.Stone, cost.Stone, "đá");
        if (reason is not null)
            return false;
        updated = stockpile with
        {
            Food = stockpile.Food - cost.Food,
            Wood = stockpile.Wood - cost.Wood,
            Gold = stockpile.Gold - cost.Gold,
            Stone = stockpile.Stone - cost.Stone,
        };
        return true;
    }

    public static float DistanceToFootprint(SimVec3 point, SimVec3 center, float sizeX, float sizeZ)
    {
        float dx = MathF.Max(MathF.Abs(point.X - center.X) - sizeX * 0.5f, 0f);
        float dz = MathF.Max(MathF.Abs(point.Z - center.Z) - sizeZ * 0.5f, 0f);
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    // Một tick: xóa node đã cạn từ tick trước, rồi từng dân làng đang có lệnh thu thập.
    public static void Advance(
        IDictionary<int, UnitState> units,
        IDictionary<int, ResourceNodeState> resources,
        IDictionary<int, BuildingState> buildings,
        IDictionary<int, Stockpile> stockpiles,
        DataRegistry data,
        List<MovementDirective> directives,
        ISet<int> removedResources,
        ISet<int> changedResources,
        ISet<int> changedStockpiles,
        ISet<int> changedUnits,
        IReadOnlyDictionary<int, TechTreeState>? techTrees = null,
        IDictionary<int, int>? heldRelics = null,
        WalkabilityGrid? walkGrid = null,
        GatheringPlanner? planner = null,
        ISet<int>? changedBuildings = null)
    {
        if (planner is null)
        {
            planner = new GatheringPlanner();
            planner.BeginTick(0, units.Values);
        }
        planner.Worksites.Ensure(resources);
        // Cây/mỏ cạn → mở lại ô WalkGrid. Không clear thì dân path tới “rừng ma” rồi đứng idle.
        foreach (int id in resources.Keys.Where(id => resources[id].Amount == 0).ToList())
        {
            var gone = resources[id];
            walkGrid?.ClearEntity(gone.ResourceId);
            resources.Remove(id);
            removedResources.Add(id);
        }

        // SortedDictionary đã theo id; materialize vì vòng lặp có thể sửa dictionary.
        foreach (var unit in units.Values.Where(u => u.GatheringResourceId is not null || u.GatheringBuildingId is not null).ToList())
        {
            if (!data.TryGetUnit(unit.UnitType, out var def) || unit.Behavior == UnitBehavior.Dead)
            {
                Set(units, changedUnits, Release(unit));
                continue;
            }
            if (unit.GatheringBuildingId is not null)
            {
                if (!def.IsGatherer)
                {
                    Set(units, changedUnits, Release(unit));
                    continue;
                }
                GatherFromBuilding(units, buildings, stockpiles, data, techTrees, directives, changedStockpiles, changedUnits, def, unit, walkGrid, planner, changedBuildings);
                continue;
            }

            resources.TryGetValue(unit.GatheringResourceId!.Value, out var node);
            bool nodeAlive = node is not null && node.Amount != 0;
            if (nodeAlive && !CanGatherNode(def, unit.UnitType, node!.Type))
            {
                Set(units, changedUnits, Release(unit));
                continue;
            }
            int capacity = nodeAlive && node!.Type == ResourceType.Relic
                ? 1
                : Capacity(techTrees, data, unit, Math.Max(1, def.CarryCapacity));
            bool cargoFull = unit.CarriedAmount >= capacity;
            bool wrongType = nodeAlive && unit.CarriedAmount > 0 && unit.CarriedResourceType != node!.Type;
            var current = nodeAlive
                ? unit with { GatherAnchor = node!.Position, GatherType = node.Type,
                    GatherWorksiteId = unit.GatherWorksiteId == 0 ? node.WorksiteId : unit.GatherWorksiteId }
                : unit;

            // Legacy saves can have a removed target but no persisted worksite.
            // Recover only an adjacent source, never a broad camp-relative search.
            if (current.GatherWorksiteId == 0 && current.GatherType is ResourceType legacyType)
            {
                var adjacent = resources.Values.Where(n => n.Type == legacyType
                    && DistanceToFootprint(current.GatherAnchor, n.Position, n.FootprintX, n.FootprintZ) <= 3f)
                    .OrderBy(n => SimVec3.DistanceXZ(current.GatherAnchor, n.Position)).ThenBy(n => n.ResourceId).FirstOrDefault();
                if (adjacent is not null) current = current with { GatherWorksiteId = adjacent.WorksiteId };
            }

            if (current.GatherOrder is { Arriving: true } arrival)
            {
                bool plannedArrival = false;
                if (!nodeAlive || current.GatherNeedsSearch || current.StuckTicks >= 40 || current.Behavior == UnitBehavior.Idle)
                {
                    if (!ContinueResources(units, resources, directives, changedUnits, ref current, walkGrid, planner))
                        current = current with { GatherOrder = arrival with { Arriving = false } };
                    else if (current.GatherNeedsSearch)
                        continue;
                    else
                        plannedArrival = true;
                    resources.TryGetValue(current.GatheringResourceId!.Value, out node);
                    nodeAlive = node is not null && node.Amount != 0;
                }
                if (nodeAlive)
                {
                    bool reached = DistanceToFootprint(current.Position, node!.Position, node.FootprintX, node.FootprintZ) <= InteractionRadius
                        && (walkGrid is null || ResourceSearch.CanInteract(walkGrid, current.Position, node.Position, node.FootprintX, node.FootprintZ));
                    if (!reached)
                    {
                        Set(units, changedUnits, current);
                        if (!plannedArrival) GoToSource(units, changedUnits, directives, ref current, node, walkGrid, planner);
                        continue;
                    }
                    // Even a full load follows the new order to B first. Decide
                    // where to deposit from B, without discarding old cargo.
                    current = current with { GatherOrder = arrival with { Arriving = false }, GatherDropOffId = null };
                    Set(units, changedUnits, current);
                }
            }

            if (current.CarriedAmount > 0 && (cargoFull || wrongType))
            {
                if (!TryDeposit(units, buildings, stockpiles, data, directives, changedStockpiles, changedUnits, ref current, heldRelics, walkGrid, planner))
                    continue;
                nodeAlive = node is not null && node.Amount != 0;
            }

            if (nodeAlive && current.GatherType != ResourceType.Relic
                && (current.GatherNeedsSearch || current.StuckTicks >= 40
                    || current.Behavior == UnitBehavior.Idle))
            {
                if (planner.TakeApproach(current.UnitId, node!, walkGrid, out var accepted))
                {
                    Set(units, changedUnits, current);
                    if (DistanceToFootprint(current.Position, node!.Position, node.FootprintX, node.FootprintZ) > InteractionRadius)
                    { Go(directives, current, accepted, walkGrid); continue; }
                }
                else
                {
                    if (!ContinueResources(units, resources, directives, changedUnits, ref current, walkGrid, planner))
                    {
                        Set(units, changedUnits, Release(current));
                        continue;
                    }
                    if (current.Behavior != UnitBehavior.Gathering) continue;
                    node = resources[current.GatheringResourceId!.Value];
                }
            }

            if (!nodeAlive)
            {
                // Còn chỗ trong tay thì chặt cây kế tiếp, chưa quay về kho.
                if (current.CarriedAmount < capacity && ContinueResources(units, resources, directives, changedUnits, ref current, walkGrid, planner))
                    continue;
                if (current.CarriedAmount > 0 && !TryDeposit(units, buildings, stockpiles, data, directives, changedStockpiles, changedUnits, ref current, heldRelics, walkGrid, planner))
                    continue;
                if (!ContinueResources(units, resources, directives, changedUnits, ref current, walkGrid, planner))
                    Set(units, changedUnits, Release(current));
                continue;
            }

            var source = node!;
            if (DistanceToFootprint(current.Position, source.Position, source.FootprintX, source.FootprintZ) <= InteractionRadius
                && (walkGrid is null || ResourceSearch.CanInteract(walkGrid, current.Position, source.Position, source.FootprintX, source.FootprintZ)))
            {
                bool infinite = source.Amount < 0;
                int take = Pull(ref current, capacity, infinite ? int.MaxValue : source.Amount, def.GatherPerTick,
                    GatherOf(techTrees, data, current.PlayerId, source.Type)
                    * (source.Type == ResourceType.Wood ? WoodGatherScale : 1f));
                if (take > 0)
                {
                    var left = infinite ? source : source with { Amount = source.Amount - take };
                    if (!infinite)
                    {
                        resources[source.ResourceId] = left;
                        changedResources.Add(source.ResourceId);
                    }
                    current = current with
                    {
                        CarriedAmount = current.CarriedAmount + take,
                        CarriedResourceType = source.Type,
                        CarriedFromFarm = false,
                    };
                    source = left;
                }
                if (current.CarriedAmount >= capacity || (!infinite && source.Amount <= 0))
                {
                    bool depleted = !infinite && source.Amount <= 0;
                    bool full = current.CarriedAmount >= capacity;
                    if (depleted) walkGrid?.ClearEntity(source.ResourceId);
                    Set(units, changedUnits, current);
                    if (depleted && !full && ContinueResources(units, resources, directives, changedUnits, ref current, walkGrid, planner))
                        continue;
                    if (full || current.CarriedAmount > 0)
                    {
                        if (!TryDeposit(units, buildings, stockpiles, data, directives, changedStockpiles, changedUnits, ref current, heldRelics, walkGrid, planner))
                            continue;
                    }
                    if (depleted)
                    {
                        if (!ContinueResources(units, resources, directives, changedUnits, ref current, walkGrid, planner))
                            Set(units, changedUnits, Release(current));
                    }
                    else
                        GoToSource(units, changedUnits, directives, ref current, source, walkGrid, planner);
                }
                else
                    Set(units, changedUnits, GatherPose(current));
                continue;
            }

            Set(units, changedUnits, current);
            GoToSource(units, changedUnits, directives, ref current, source, walkGrid, planner);
        }
    }

    // Food is shared by all farmers. Keep the depleted plot and deposit the last partial load.
    private static void GatherFromBuilding(
        IDictionary<int, UnitState> units,
        IDictionary<int, BuildingState> buildings,
        IDictionary<int, Stockpile> stockpiles,
        DataRegistry data,
        IReadOnlyDictionary<int, TechTreeState>? techTrees,
        List<MovementDirective> directives,
        ISet<int> changedStockpiles,
        ISet<int> changedUnits,
        UnitDefinition gatherer,
        UnitState unit,
        WalkabilityGrid? walkGrid,
        GatheringPlanner planner,
        ISet<int>? changedBuildings)
    {
        var current = unit;
        if (!buildings.TryGetValue(current.GatheringBuildingId!.Value, out var building)
            || building.PlayerId != current.PlayerId
            || building.Status != BuildingStatus.Complete
            || !data.TryGetBuilding(building.BuildingType, out var def)
            || def.FoodPerTick <= 0 || building.FoodRemaining == 0)
        {
            if (current.CarriedAmount > 0 && !TryDeposit(units, buildings, stockpiles, data, directives, changedStockpiles, changedUnits, ref current, null, walkGrid, planner))
                return;
            if (building is not null && TryReseedFarm(units, buildings, stockpiles, data, changedStockpiles, changedUnits, changedBuildings, current, building))
                return;
            var released = Release(current);
            if (building?.FoodRemaining == 0) released = released with { PreviousWork = null, GatherMilli = 0 };
            Set(units, changedUnits, released);
            return;
        }
        int capacity = Capacity(techTrees, data, current, gatherer.CarryCapacity);
        if (current.CarriedAmount > 0 && (current.CarriedAmount >= capacity || current.CarriedResourceType != ResourceType.Food))
        {
            if (!TryDeposit(units, buildings, stockpiles, data, directives, changedStockpiles, changedUnits, ref current, null, walkGrid, planner))
                return;
        }

        float radius = def.InteractionRadius > 0f ? def.InteractionRadius : InteractionRadius;
        if (DistanceToFootprint(current.Position, building.Position, def.FootprintX, def.FootprintZ) > radius)
        {
            current = current with { GatherType = ResourceType.Food, GatherAnchor = building.Position };
            Set(units, changedUnits, current);
            Go(directives, current, ApproachPoint(current, building.Position, def.FootprintX, def.FootprintZ, radius, walkGrid), walkGrid);
            return;
        }

        int available = building.FoodRemaining ?? def.FoodCapacity;
        int take = Pull(ref current, capacity, available, def.FoodPerTick,
            FarmGatherOf(techTrees, data, current.PlayerId));

        if (take > 0)
        {
            building = building with { FoodRemaining = available - take };
            buildings[building.BuildingId] = building;
            if (building.IsDepletedFarm) walkGrid?.ClearEntity(building.BuildingId);
            changedBuildings?.Add(building.BuildingId);
            current = current with
            {
                CarriedAmount = current.CarriedAmount + take,
                CarriedResourceType = ResourceType.Food,
                CarriedFromFarm = true,
                GatherType = ResourceType.Food,
                GatherAnchor = building.Position,
            };
        }
        if (building.FoodRemaining == 0)
        {
            if (current.CarriedAmount > 0 && !TryDeposit(units, buildings, stockpiles, data, directives, changedStockpiles, changedUnits, ref current, null, walkGrid, planner))
                return;
            if (TryReseedFarm(units, buildings, stockpiles, data, changedStockpiles, changedUnits, changedBuildings, current, building))
                return;
            Set(units, changedUnits, Release(current) with { PreviousWork = null, GatherMilli = 0 });
            return;
        }
        if (current.CarriedAmount >= capacity)
        {
            Set(units, changedUnits, current);
            TryDeposit(units, buildings, stockpiles, data, directives, changedStockpiles, changedUnits, ref current, null, walkGrid, planner);
            return;
        }
        Set(units, changedUnits, GatherPose(current));
    }

    private static bool TryReseedFarm(IDictionary<int, UnitState> units, IDictionary<int, BuildingState> buildings,
        IDictionary<int, Stockpile> stockpiles, DataRegistry data, ISet<int> changedStockpiles,
        ISet<int> changedUnits, ISet<int>? changedBuildings, UnitState worker, BuildingState farm)
    {
        if (!farm.IsDepletedFarm || farm.PlayerId != worker.PlayerId || farm.CurrentHp <= 0
            || !data.TryGetBuilding("farm", out var def) || !stockpiles.TryGetValue(worker.PlayerId, out var pile)
            || !TrySpend(pile, def.Cost, out var paid, out _)) return false;
        stockpiles[worker.PlayerId] = paid;
        changedStockpiles.Add(worker.PlayerId);
        buildings[farm.BuildingId] = farm with { Status = BuildingStatus.UnderConstruction, CurrentHp = 1,
            BuildCredit = 0, RepairCredit = 0, PaidCost = def.Cost, FoodRemaining = def.FoodCapacity,
            FoodCapacity = def.FoodCapacity };
        changedBuildings?.Add(farm.BuildingId);
        units[worker.UnitId] = Release(worker) with { ConstructionBuildingId = farm.BuildingId,
            BuildOrder = [], FarmWorkOrder = [farm.BuildingId], PreviousWork = null, GatherMilli = 0 };
        changedUnits.Add(worker.UnitId);
        return true;
    }

    // Nộp được ngay thì xóa hàng mang và trả true. Chưa tới kho thì ra lệnh đi và trả false.
    private static bool TryDeposit(
        IDictionary<int, UnitState> units,
        IDictionary<int, BuildingState> buildings,
        IDictionary<int, Stockpile> stockpiles,
        DataRegistry data,
        List<MovementDirective> directives,
        ISet<int> changedStockpiles,
        ISet<int> changedUnits,
        ref UnitState unit,
        IDictionary<int, int>? heldRelics,
        WalkabilityGrid? walkGrid,
        GatheringPlanner planner)
    {
        if (planner.Tick > 0 && unit.GatherRetryTick > planner.Tick) return false;
        var drop = ReachableDropOff(buildings, data, unit, walkGrid, planner, out var approach, out var status);
        if (drop is null)
        {
            unit = Waiting(unit, planner, status);
            Set(units, changedUnits, unit);
            return false;
        }
        var (building, def) = drop.Value;
        unit = unit with { GatherDropOffId = building.BuildingId, GatherRetryTick = 0 };
        float radius = def.InteractionRadius > 0f ? def.InteractionRadius : InteractionRadius;
        if (DistanceToFootprint(unit.Position, building.Position, def.FootprintX, def.FootprintZ) > radius
            || (walkGrid is not null && !ResourceSearch.CanInteract(walkGrid, unit.Position, building.Position, def.FootprintX, def.FootprintZ)))
        {
            Set(units, changedUnits, unit);
            Go(directives, unit, approach, walkGrid);
            return false;
        }

        if (unit.CarriedResourceType == ResourceType.Relic)
        {
            if (heldRelics is not null)
            {
                heldRelics.TryGetValue(unit.PlayerId, out int have);
                heldRelics[unit.PlayerId] = have + Math.Max(0, unit.CarriedAmount);
            }
            unit = unit with { CarriedAmount = 0, CarriedResourceType = null, CarriedFromFarm = false, GatherDropOffId = null, GatherRetryTick = 0 };
            Set(units, changedUnits, unit);
            return true;
        }

        if (!stockpiles.TryGetValue(unit.PlayerId, out var pile))
            pile = new Stockpile { PlayerId = unit.PlayerId };
        stockpiles[unit.PlayerId] = Add(pile, unit.CarriedResourceType ?? ResourceType.Wood, unit.CarriedAmount);
        changedStockpiles.Add(unit.PlayerId);
        unit = unit with { CarriedAmount = 0, CarriedResourceType = null, CarriedFromFarm = false, GatherDropOffId = null, GatherRetryTick = 0 };
        Set(units, changedUnits, unit);
        return true;
    }

    // All finite resource types share reachable, worker-relative selection.
    private static bool ContinueResources(
        IDictionary<int, UnitState> units,
        IDictionary<int, ResourceNodeState> resources,
        List<MovementDirective> directives,
        ISet<int> changedUnits,
        ref UnitState unit,
        WalkabilityGrid? walkGrid,
        GatheringPlanner planner)
    {
        if (unit.GatherType is not ResourceType type || type == ResourceType.Relic)
            return false;
        if (planner.Tick > 0 && unit.GatherRetryTick > planner.Tick) return true;
        var order = unit.GatherOrder;
        var candidates = planner.Worksites.Live(resources, unit.GatherWorksiteId, type)
            .Where(n => order is null || DistanceToFootprint(order.Position, n.Position, n.FootprintX, n.FootprintZ) <= OrderedWorkRadius)
            .ToArray();
        if (candidates.Length == 0) return false;
        ResourceNodeState? target = null;
        SimVec3 approach = unit.Position;
        var status = ResourceSearchStatus.Empty;
        int? recoveryId = unit.GatheringResourceId;
        if (candidates.FirstOrDefault(n => n.ResourceId == recoveryId) is { } recovered
            && planner.TakeApproach(unit.UnitId, recovered, walkGrid, out approach)) target = recovered;
        // Try the explicitly clicked tree first, instead of substituting the
        // reachable tree nearest the worker. Buried trees may use B's local front.
        int? preferred = unit.GatheringResourceId;
        bool triedPreferred = false;
        if (target is null && order is { Arriving: true } && candidates.FirstOrDefault(n => n.ResourceId == preferred) is { } clicked)
        {
            triedPreferred = true;
            target = planner.Find([clicked], unit, type, walkGrid, out approach, out status);
        }
        if (target is null && status != ResourceSearchStatus.Deferred && (!triedPreferred || candidates.Length > 1))
            target = planner.Find(candidates, unit, type, walkGrid, out approach, out status,
                extraPenalty: order is { Arriving: true } ? p => SimVec3.DistanceXZ(p, order.Position) * 4f : null);
        if (target is null)
        {
            unit = Waiting(unit, planner, status) with { GatherNeedsSearch = true };
            Set(units, changedUnits, unit);
            return true; // A live but inaccessible site is not exhausted.
        }
        unit = unit with { GatheringResourceId = target.ResourceId, GatherAnchor = target.Position,
            GatherRetryTick = 0, GatherNeedsSearch = false };
        if (DistanceToFootprint(unit.Position, target.Position, target.FootprintX, target.FootprintZ) <= InteractionRadius
            && (walkGrid is null || ResourceSearch.CanInteract(walkGrid, unit.Position, target.Position, target.FootprintX, target.FootprintZ)))
        {
            unit = GatherPose(unit);
            Set(units, changedUnits, unit);
            return true;
        }
        Set(units, changedUnits, unit);
        Go(directives, unit, approach, walkGrid);
        return true;
    }

    private static void Go(List<MovementDirective> directives, UnitState unit, SimVec3 destination, WalkabilityGrid? walkGrid = null)
    {
        if (walkGrid is not null && !walkGrid.IsWalkable(destination))
            destination = walkGrid.FindNearestWalkable(destination, Math.Max(6f, unit.AgentRadius * 12f));
        if (unit.Behavior == UnitBehavior.Moving && SimVec3.DistanceXZ(unit.TargetPosition, destination) <= SameTarget)
            return;
        // Keep the final approach for every gather/deposit leg. Camps as well
        // as farms can have a work radius smaller than the grid's rounded end.
        directives.Add(new MoveUnits(new[] { unit.UnitId }, destination, PreciseArrival: true));
    }

    private static void GoToSource(IDictionary<int, UnitState> units, ISet<int> changed,
        List<MovementDirective> directives, ref UnitState unit, ResourceNodeState source,
        WalkabilityGrid? grid, GatheringPlanner planner)
    {
        if (planner.Tick > 0 && unit.GatherRetryTick > planner.Tick) return;
        int pad = grid is null ? 0 : Math.Max(0, (int)MathF.Ceiling(unit.AgentRadius / grid.CellSize));
        bool keep = unit.Behavior == UnitBehavior.Moving
            && DistanceToFootprint(unit.TargetPosition, source.Position, source.FootprintX, source.FootprintZ) <= InteractionRadius - 0.15f
            && (grid is null || (grid.TryCell(unit.TargetPosition.X, unit.TargetPosition.Z, out int x, out int z)
                && grid.IsCellClear(x, z, pad)
                && ResourceSearch.CanInteract(grid, unit.TargetPosition, source.Position, source.FootprintX, source.FootprintZ)));
        if (keep) return;
        if (grid is null)
        {
            Go(directives, unit, StandPoint(unit, source.Position, source.FootprintX, source.FootprintZ));
            return;
        }
        if (planner.Find([source], unit, source.Type, grid, out var point, out var status) is null)
        {
            unit = Waiting(unit, planner, status) with { GatherNeedsSearch = source.Type != ResourceType.Relic };
            Set(units, changed, unit);
            return;
        }
        Go(directives, unit, point, grid);
    }

    private static (BuildingState Building, BuildingDefinition Def)? ReachableDropOff(
        IDictionary<int, BuildingState> buildings, DataRegistry data, UnitState unit,
        WalkabilityGrid? grid, GatheringPlanner planner, out SimVec3 approach, out ResourceSearchStatus status)
    {
        approach = unit.Position;
        status = ResourceSearchStatus.Empty;
        var type = unit.CarriedResourceType ?? ResourceType.Wood;
        var candidates = planner.DropOffs(buildings, data, unit.PlayerId, type);
        if (candidates.Count == 0) return null;

        // Keep a valid destination for this leg. Periodic, staggered reconsideration
        // allows a new camp to help without oscillating between similar routes.
        bool hasPrevious = unit.GatherDropOffId is int previous && candidates.ContainsKey(previous);
        if (hasPrevious)
        {
            var saved = candidates[unit.GatherDropOffId!.Value];
            float range = saved.Def.InteractionRadius > 0 ? saved.Def.InteractionRadius : InteractionRadius;
            if (planner.Tick > 0 && unit.Behavior == UnitBehavior.Moving && unit.StuckTicks < 20
                && (planner.Tick + unit.UnitId) % 40 != 0
                && DistanceToFootprint(unit.TargetPosition, saved.Building.Position, saved.Def.FootprintX, saved.Def.FootprintZ) <= range
                && (grid is null || (grid.IsWalkable(unit.TargetPosition)
                    && ResourceSearch.CanInteract(grid, unit.TargetPosition, saved.Building.Position, saved.Def.FootprintX, saved.Def.FootprintZ))))
            {
                approach = unit.TargetPosition;
                status = ResourceSearchStatus.Found;
                return saved;
            }
        }

        var nodes = candidates.Select(c => new ResourceNodeState { ResourceId = c.Key, Type = type, Amount = 1,
            Position = c.Value.Building.Position, FootprintX = c.Value.Def.FootprintX, FootprintZ = c.Value.Def.FootprintZ }).ToArray();
        var previousNode = hasPrevious ? nodes.First(n => n.ResourceId == unit.GatherDropOffId) : null;
        float switchingCost = previousNode is null ? 0 : Math.Max(2f,
            DistanceToFootprint(unit.Position, previousNode.Position, previousNode.FootprintX, previousNode.FootprintZ) * 0.15f);
        float Penalty(SimVec3 p) => previousNode is not null
            && DistanceToFootprint(p, previousNode.Position, previousNode.FootprintX, previousNode.FootprintZ)
                > Math.Max(InteractionRadius, candidates[previousNode.ResourceId].Def.InteractionRadius) ? switchingCost : 0;
        var found = planner.Find(nodes, unit, type, grid, out approach, out status,
            n => candidates[n.ResourceId].Def.InteractionRadius > 0 ? candidates[n.ResourceId].Def.InteractionRadius : InteractionRadius,
            reserveWork: false, extraPenalty: Penalty);
        return found is null ? null : candidates[found.ResourceId];
    }

    private static UnitState Waiting(UnitState unit, GatheringPlanner planner, ResourceSearchStatus status) =>
        Idle(unit) with { GatherRetryTick = planner.Tick + (status == ResourceSearchStatus.Deferred
            ? 1 : 20 + unit.UnitId % 7) };

    // Keep the accepted endpoint for this interaction leg. Recomputing the closest
    // edge from the worker's changing position (or comparing it to a snapped grid
    // endpoint) otherwise replaces the route every tick, including deposit trips.
    public static SimVec3 ApproachPoint(UnitState unit, SimVec3 center, float sizeX, float sizeZ,
        float interactionRadius, WalkabilityGrid? grid)
    {
        // Do not aim exactly at the interaction boundary: arrival tolerance and
        // floating-point rounding can leave a worker microscopically outside,
        // repeatedly completing and reissuing a route without starting work.
        float standRadius = interactionRadius - Math.Min(0.15f, interactionRadius * 0.25f);
        if (unit.Behavior == UnitBehavior.Moving
            && DistanceToFootprint(unit.TargetPosition, center, sizeX, sizeZ) <= standRadius
            && (grid is null || (grid.IsWalkable(unit.TargetPosition)
                && ResourceSearch.CanInteract(grid, unit.TargetPosition, center, sizeX, sizeZ))))
            return unit.TargetPosition;
        var target = StandPoint(unit, center, sizeX, sizeZ);
        if (grid is not null)
        {
            int pad = Math.Max(0, (int)MathF.Ceiling(unit.AgentRadius / grid.CellSize));
            // A blocked near edge must not snap to an unrelated cell inside the
            // forest. Search the footprint perimeter for a reachable work point.
            if ((!grid.TryCell(target.X, target.Z, out int tx, out int tz) || !grid.IsCellClear(tx, tz, pad)
                    || !ResourceSearch.CanInteract(grid, target, center, sizeX, sizeZ))
                && interactionRadius == InteractionRadius)
            {
                var single = new ResourceNodeState { ResourceId = -1, Position = center, FootprintX = sizeX, FootprintZ = sizeZ, Amount = 1 };
                if (ResourceSearch.Find([single], unit, single.Type, center, 0, null, grid, out var accessible) is not null)
                    return accessible;
            }
            if (GridPathfinder.FindNearestClear(grid, target, pad, 6f, out int x, out int z))
            {
                var clear = grid.CellCenter(x, z);
                if (DistanceToFootprint(clear, center, sizeX, sizeZ) <= standRadius)
                    return clear;
            }
        }
        return target;
    }

    // Điểm đứng sát cạnh footprint, lệch ra ngoài một tầm thân unit.
    public static SimVec3 StandPoint(UnitState unit, SimVec3 center, float sizeX, float sizeZ)
    {
        float hx = sizeX * 0.5f, hz = sizeZ * 0.5f;
        float x = Math.Clamp(unit.Position.X, center.X - hx, center.X + hx);
        float z = Math.Clamp(unit.Position.Z, center.Z - hz, center.Z + hz);
        float dx = unit.Position.X - center.X, dz = unit.Position.Z - center.Z;
        float len = MathF.Sqrt(dx * dx + dz * dz);
        if (len < 1e-3f)
        {
            dx = 1f;
            dz = 0f;
            len = 1f;
        }
        float off = Math.Max(0.2f, unit.AgentRadius);
        return new SimVec3(x + dx / len * off, center.Y, z + dz / len * off);
    }

    private static Stockpile Add(Stockpile pile, ResourceType type, int amount) => type switch
    {
        ResourceType.Food => pile with { Food = AddToStockpile(pile.Food, amount) },
        ResourceType.Wood => pile with { Wood = AddToStockpile(pile.Wood, amount) },
        ResourceType.Gold => pile with { Gold = AddToStockpile(pile.Gold, amount) },
        ResourceType.Stone => pile with { Stone = AddToStockpile(pile.Stone, amount) },
        _ => pile,
    };

    private static void Set(IDictionary<int, UnitState> units, ISet<int> changed, UnitState next)
    {
        next = WorkerJobRecovery.Remember(next);
        if (units.TryGetValue(next.UnitId, out var current) && current == next)
            return;
        units[next.UnitId] = next;
        changed.Add(next.UnitId);
    }

    private static UnitState Release(UnitState unit) =>
        Idle(WorkerJobRecovery.Remember(unit) with { GatheringResourceId = null, GatheringBuildingId = null, GatherType = null,
            GatherWorksiteId = 0, GatherDropOffId = null, GatherRetryTick = 0, GatherNeedsSearch = false, GatherOrder = null });

    private static UnitState Idle(UnitState unit) => StopMoving(unit) with
        { Behavior = unit.Behavior == UnitBehavior.Dead ? UnitBehavior.Dead : UnitBehavior.Idle };

    private static UnitState GatherPose(UnitState unit) => StopMoving(unit) with { Behavior = UnitBehavior.Gathering };

    private static UnitState StopMoving(UnitState unit) => unit with
    {
        Waypoints = Array.Empty<SimVec3>(),
        WaypointIndex = 0,
        StuckTicks = 0,
        ProgressMark = float.MaxValue,
    };

    private static int Capacity(IReadOnlyDictionary<int, TechTreeState>? trees, DataRegistry data, UnitState unit, int baseCapacity)
    {
        float scale = trees is not null && trees.TryGetValue(unit.PlayerId, out var tree)
            ? TechTreeSystem.CarryScale(data, tree, unit.UnitType)
            : 1f;
        return Math.Max(1, (int)MathF.Floor(baseCapacity * scale + 0.5f));
    }

    private static float GatherOf(IReadOnlyDictionary<int, TechTreeState>? trees, DataRegistry data, int playerId, ResourceType type) =>
        trees is not null && trees.TryGetValue(playerId, out var tree) ? TechTreeSystem.GatherScale(data, tree, type) : 1f;

    private static float FarmGatherOf(IReadOnlyDictionary<int, TechTreeState>? trees, DataRegistry data, int playerId) =>
        trees is not null && trees.TryGetValue(playerId, out var tree) ? TechTreeSystem.FarmGatherScale(data, tree) : 1f;


    // Cộng phần nghìn rồi lấy phần nguyên. Hệ số 1 vẫn lấy đúng gather_per_tick mỗi tick.
    private static int Pull(ref UnitState current, int capacity, int available, int perTick, float gatherScale)
    {
        int gain = Math.Max(0, (int)MathF.Round(perTick * gatherScale * 1000f));
        int milli = current.GatherMilli + gain;
        int room = Math.Max(0, capacity - current.CarriedAmount);
        int take = Math.Min(milli / 1000, Math.Min(room, Math.Max(0, available)));
        current = current with { GatherMilli = milli - take * 1000 };
        return take;
    }

    private static string? Missing(int have, int need, string name) =>
        need > have ? $"Không đủ {name}" : null;

    // Dân làng thu mọi loại; tu sĩ chỉ nhặt relic (is_gatherer = false).
    public static bool CanGatherNode(UnitDefinition def, string unitType, ResourceType type) =>
        def.IsGatherer || (unitType == "monk" && type == ResourceType.Relic);
}

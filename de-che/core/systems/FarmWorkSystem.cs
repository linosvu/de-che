using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Movement;

namespace DeChe.Core.Systems;

// A construction batch finishes before its builders spread over the new fields.
// Each worker retains the batch so a lone farmer can harvest every field in turn.
public static class FarmWorkSystem
{
    public static void Advance(IDictionary<int, UnitState> units, IDictionary<int, BuildingState> buildings,
        DataRegistry data, List<MovementDirective> directives, ISet<int> changedUnits, WalkabilityGrid? grid = null)
    {
        // Active builders/farmers keep their assignments. Only dispatch at a job boundary.
        var workers = units.Values.Where(u => u.FarmWorkOrder is { Length: > 0 }
            && (u.CurrentHp <= 0 || u.Behavior == UnitBehavior.Dead
                || (u.ConstructionBuildingId is null && u.BuildOrder.Length == 0
                    && u.GatheringBuildingId is null && u.GatheringResourceId is null
                    && u.Behavior == UnitBehavior.Idle && u.AttackTargetId is null && !u.AttackOrdered
                    && u.Combat is not { Order: not UnitOrder.None }))).OrderBy(u => u.UnitId).ToArray();
        if (workers.Length == 0) return;
        var assigned = units.Values.Where(u => u.GatheringBuildingId is not null && u.CurrentHp > 0 && u.Behavior != UnitBehavior.Dead)
            .GroupBy(u => u.GatheringBuildingId!.Value).ToDictionary(g => g.Key, g => g.Count());
        foreach (var original in workers)
        {
            var unit = units[original.UnitId];
            var farms = unit.FarmWorkOrder!.Distinct().Where(id => buildings.TryGetValue(id, out var b)
                && b.PlayerId == unit.PlayerId && b.CurrentHp > 0 && b.Status != BuildingStatus.Destroyed
                && b.BuildingType == "farm" && b.FoodRemaining != 0).ToArray();
            if (unit.CurrentHp <= 0 || unit.Behavior == UnitBehavior.Dead || farms.Length == 0)
            {
                units[unit.UnitId] = unit with { FarmWorkOrder = null };
                changedUnits.Add(unit.UnitId);
                continue;
            }
            if (!farms.SequenceEqual(unit.FarmWorkOrder))
            {
                unit = unit with { FarmWorkOrder = farms };
                units[unit.UnitId] = unit;
                changedUnits.Add(unit.UnitId);
            }
            if (farms.Any(id => buildings[id].Status != BuildingStatus.Complete)) continue;
            int target = farms.OrderBy(id => assigned.GetValueOrDefault(id))
                .ThenBy(id => SimVec3.DistanceXZ(unit.Position, buildings[id].Position)).ThenBy(id => id).First();
            var farm = buildings[target];
            if (!data.TryGetBuilding(farm.BuildingType, out var def)) continue;
            float radius = def.InteractionRadius > 0 ? def.InteractionRadius : ResourceSystem.InteractionRadius;
            bool close = ResourceSystem.DistanceToFootprint(unit.Position, farm.Position, def.FootprintX, def.FootprintZ) <= radius;
            var worker = unit with
            {
                GatheringBuildingId = target, GatherType = ResourceType.Food, GatherAnchor = farm.Position,
                GatherWorksiteId = 0, GatherDropOffId = null, GatherRetryTick = 0, GatherNeedsSearch = false, GatherOrder = null,
                GatherMilli = 0, PreviousWork = new WorkerJobMemory(ResourceType.Food, farm.Position, FarmId: target),
                Behavior = close ? UnitBehavior.Gathering : UnitBehavior.Idle,
                Waypoints = [], WaypointIndex = 0, TargetPosition = unit.Position, StuckTicks = 0, ProgressMark = float.MaxValue,
            };
            units[unit.UnitId] = worker;
            changedUnits.Add(unit.UnitId);
            assigned[target] = assigned.GetValueOrDefault(target) + 1;
            if (!close)
                directives.Add(new MoveUnits([unit.UnitId], ResourceSystem.ApproachPoint(worker, farm.Position,
                    def.FootprintX, def.FootprintZ, radius, grid), PreciseArrival: true));
        }
    }
}

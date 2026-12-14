using DeChe.Core.Models;
using DeChe.Core.Simulation;

namespace DeChe.Core.Systems;

// Recovery runs only after explicit commands have had their chance to cancel or
// replace the job. Temporary path failures keep their active assignment instead.
public static class WorkerJobRecovery
{
    public const float ResumeRadius = 48f;

    public static UnitState Remember(UnitState unit)
    {
        if (unit.GatherType is not ResourceType type || type == ResourceType.Relic) return unit;
        if (unit.GatheringResourceId is null && unit.GatheringBuildingId is null) return unit;
        var order = unit.GatherOrder;
        bool worked = unit.PreviousWork?.Worked == true || unit.Behavior == UnitBehavior.Gathering
            || (unit.GatheringResourceId is not null && order is not { Arriving: true });
        var anchor = order is { Arriving: true } ? order.Position : unit.GatherAnchor;
        if (unit.PreviousWork is { } old && old.Type == type && old.Anchor == anchor
            && old.ResourceId == unit.GatheringResourceId && old.WorksiteId == unit.GatherWorksiteId
            && old.FarmId == unit.GatheringBuildingId && old.Worked == worked && old.RetryTick == 0) return unit;
        var memory = new WorkerJobMemory(type, anchor, unit.GatheringResourceId, unit.GatherWorksiteId,
            unit.GatheringBuildingId, worked);
        return unit with { PreviousWork = memory };
    }

    public static void Advance(WorldSimulation world, ISet<int> changed)
    {
        var planner = world.Gathering;
        if (planner.HasUrgentOrders) return;
        var nearby = new List<int>();
        foreach (int id in planner.Recovery.Due(world.CurrentTick))
        {
            if (!world.Units.TryGetValue(id, out var original) || !WorkerRecoveryQueue.Eligible(original)) continue;
            if (original.PreviousWork is not { } memory) continue;
            if (original.CurrentHp <= 0 || original.Behavior == UnitBehavior.Dead)
            {
                world.Units[original.UnitId] = original with { PreviousWork = null };
                changed.Add(original.UnitId);
                continue;
            }
            if (original.Behavior != UnitBehavior.Idle || original.GatheringResourceId is not null
                || original.GatheringBuildingId is not null || original.ConstructionBuildingId is not null
                || original.BuildOrder.Length > 0 || original.FarmWorkOrder is { Length: > 0 } || original.AttackTargetId is not null
                || original.AttackOrdered || original.PatrolPoints.Length > 0
                || original.Combat is { Order: not UnitOrder.None } || memory.RetryTick > world.CurrentTick) continue;
            if (!world.Data.TryGetUnit(original.UnitType, out var definition) || !definition.IsGatherer)
            {
                world.Units[original.UnitId] = original with { PreviousWork = null };
                changed.Add(original.UnitId);
                continue;
            }
            void Wait(ResourceSearchStatus status)
            {
                int delay = status == ResourceSearchStatus.Deferred ? 2 + original.UnitId % 5 : 40 + original.UnitId % 11;
                world.Units[original.UnitId] = original with { PreviousWork = memory with { RetryTick = world.CurrentTick + delay } };
                changed.Add(original.UnitId);
            }
            if (memory.FarmId is int farm && world.Buildings.TryGetValue(farm, out var building)
                && building.PlayerId == original.PlayerId && building.Status == BuildingStatus.Complete && building.CurrentHp > 0
                && building.FoodRemaining != 0
                && world.Data.TryGetBuilding(building.BuildingType, out var farmDef) && farmDef.FoodPerTick > 0)
            {
                world.Units[original.UnitId] = original with { GatheringBuildingId = farm, GatherType = ResourceType.Food,
                    GatherAnchor = building.Position, GatherRetryTick = 0, GatherDropOffId = null,
                    PreviousWork = memory with { RetryTick = 0 } };
                changed.Add(original.UnitId);
                continue;
            }
            // Do not scan every resource for every idle villager. Queries use
            // the world's existing spatial index and the shared planning budget.
            if (planner.Searches >= GatheringPlanner.MaxSearchesPerTick || planner.Visits >= GatheringPlanner.MaxVisitsPerTick)
            {
                Wait(ResourceSearchStatus.Deferred);
                continue;
            }
            world.ResourceGrid.QueryRadius(memory.Anchor, memory.Worked ? ResumeRadius : ResourceSystem.OrderedWorkRadius, nearby);
            var candidates = nearby.Where(world.Resources.ContainsKey).Select(id => world.Resources[id])
                .Where(n => n.Type == memory.Type && n.Amount != 0
                    && SimVec3.DistanceXZ(memory.Anchor, n.Position) <= (memory.Worked ? ResumeRadius : ResourceSystem.OrderedWorkRadius))
                .OrderBy(n => n.ResourceId).ToArray();
            if (candidates.Length == 0 && original.CarriedAmount > 0)
            {
                // A builder can finish after its old forest has disappeared.
                // Let the normal deposit flow return the remaining cargo first.
                world.Units[original.UnitId] = original with { GatheringResourceId = memory.ResourceId ?? -1,
                    GatherType = memory.Type, GatherAnchor = memory.Anchor, GatherWorksiteId = memory.WorksiteId,
                    GatherOrder = null, GatherNeedsSearch = false, GatherDropOffId = null, GatherRetryTick = 0 };
                changed.Add(original.UnitId);
                continue;
            }
            if (!memory.Worked) candidates = candidates.Where(n => n.WorksiteId == memory.WorksiteId).ToArray();
            var unit = original with { GatherAnchor = memory.Anchor };
            var status = ResourceSearchStatus.Empty;
            var preferred = candidates.FirstOrDefault(n => n.ResourceId == memory.ResourceId);
            // Search all eligible goals together. An unreachable old tree must
            // not exhaust every tick's budget before a reachable fallback runs.
            float Preference(SimVec3 p) => (preferred is not null
                && ResourceSystem.DistanceToFootprint(p, preferred.Position, preferred.FootprintX, preferred.FootprintZ)
                    <= ResourceSystem.InteractionRadius ? 0 : 4f)
                + (memory.Worked ? 0 : SimVec3.DistanceXZ(p, memory.Anchor) * 4f);
            SimVec3 approach = unit.Position;
            var target = candidates.Length == 0 ? null : planner.Find(candidates, unit, memory.Type,
                world.WalkGrid, out approach, out status, extraPenalty: Preference);
            if (target is null) { Wait(status); continue; }
            planner.RememberApproach(unit.UnitId, target, approach, world.WalkGrid);
            unit = unit with { GatheringResourceId = target.ResourceId, GatheringBuildingId = null,
                GatherType = target.Type, GatherAnchor = target.Position, GatherWorksiteId = target.WorksiteId,
                GatherOrder = new GatherOrderState(target.Position, !memory.Worked),
                GatherDropOffId = null, GatherRetryTick = 0, GatherNeedsSearch = false,
                PreviousWork = new WorkerJobMemory(target.Type, target.Position, target.ResourceId, target.WorksiteId, Worked: memory.Worked) };
            world.Units[unit.UnitId] = unit;
            changed.Add(unit.UnitId);
            // ResourceSystem owns the gather/deposit decision and the accepted
            // final approach. Do not issue a conflicting movement directive here.
        }
    }
}

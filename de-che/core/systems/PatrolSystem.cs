using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;

namespace DeChe.Core.Systems;

// Unit đã tới một điểm tuần tra thì đi điểm kế tiếp, rồi lặp. Đang đánh thì đứng yên.
public static class PatrolSystem
{
    public const float ArriveRadius = 1f;

    public static void Resume(WorldSimulation world, List<MovementDirective> directives)
    {
        foreach (var unit in world.Units.Values.ToList())
        {
            if (unit.PatrolPoints.Length < 2 || unit.Behavior != UnitBehavior.Idle || unit.AttackPauseTicks > 0)
                continue;
            if (unit.GatheringResourceId is not null || unit.GatheringBuildingId is not null || unit.ConstructionBuildingId is not null)
                continue;
            int index = unit.PatrolIndex;
            if (index < 0 || index >= unit.PatrolPoints.Length)
                index = 0;
            if (SimVec3.DistanceXZ(unit.Position, unit.PatrolPoints[index]) <= ArriveRadius)
                index = (index + 1) % unit.PatrolPoints.Length;
            world.Units[unit.UnitId] = unit with { PatrolIndex = index, Behavior = UnitBehavior.Patrolling };
            directives.Add(new MoveUnits(new[] { unit.UnitId }, unit.PatrolPoints[index]));
        }
    }
}

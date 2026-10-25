using CsCheck;
using DeChe.Core.Commands;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class SimulationDiffTests
{
    private static (WorldSimulation World, TickSystem Ticks) NewGame(int unitCount)
    {
        var world = new WorldSimulation(new StraightLinePathService());
        for (int i = 0; i < unitCount; i++)
            world.SpawnUnit(new UnitState { PlayerId = 1, Speed = 4f, Position = new SimVec3(i * 2f, 0f, 0f) });
        return (world, new TickSystem(world));
    }

    private static SimulationDiff Step(TickSystem ticks)
    {
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));
        return diff;
    }

    [Fact]
    public void SpawnedUnitsArriveAsFullStateFirst()
    {
        var (_, ticks) = NewGame(3);
        var diff = Step(ticks);
        Assert.Equal(new[] { 1, 2, 3 }, diff.UpdatedUnits.Select(u => u.UnitId));
        Assert.Empty(diff.MovedUnits);
    }

    [Fact]
    public void WalkingUnitIsSentAsMotionOnly()
    {
        var (world, ticks) = NewGame(1);
        Step(ticks);
        ticks.Enqueue(new MoveCommand(1, new[] { 1 }, new SimVec3(50f, 0f, 0f)));

        var commandTick = Step(ticks);
        Assert.Single(commandTick.UpdatedUnits);   // behavior đổi sang Moving
        Assert.Empty(commandTick.MovedUnits);

        var walkingTick = Step(ticks);
        Assert.Empty(walkingTick.UpdatedUnits);
        var motion = Assert.Single(walkingTick.MovedUnits);
        Assert.Equal(world.Units[1].Position, motion.Position);
    }

    [Fact]
    public void ArrivalIsSentAsFullState()
    {
        var (world, ticks) = NewGame(1);
        // 4 wu/s × 0,05 s = 0,2 wu mỗi tick: tick đầu đi dở, tick sau tới nơi
        ticks.Enqueue(new MoveCommand(1, new[] { 1 }, new SimVec3(0.3f, 0f, 0f)));
        Assert.Equal(UnitBehavior.Moving, Step(ticks).UpdatedUnits.Single().Behavior);
        var diff = Step(ticks);
        Assert.Equal(UnitBehavior.Idle, world.Units[1].Behavior);
        Assert.Contains(diff.UpdatedUnits, u => u.UnitId == 1);
        Assert.DoesNotContain(diff.MovedUnits, m => m.UnitId == 1);
    }

    // Diff không bao giờ gửi một unit ở cả hai nguồn, và mọi unit đổi vị trí đều có mặt ở một trong hai.
    [Fact]
    public void UpdatedAndMovedNeverOverlap()
    {
        Gen.Select(Gen.Int[1, 10].Array[1, 5], Gen.Float[-30f, 30f], Gen.Float[-30f, 30f]).Array[1, 10].Sample(moves =>
        {
            var (world, ticks) = NewGame(10);
            Step(ticks);
            foreach (var (ids, x, z) in moves)
            {
                ticks.Enqueue(new MoveCommand(1, ids, new SimVec3(x, 0f, z)));
                for (int t = 0; t < 5; t++)
                {
                    var before = world.Units.ToDictionary(kv => kv.Key, kv => kv.Value.Position);
                    var diff = Step(ticks);
                    var updated = diff.UpdatedUnits.Select(u => u.UnitId).ToHashSet();
                    var moved = diff.MovedUnits.Select(m => m.UnitId).ToHashSet();
                    Assert.Empty(updated.Intersect(moved));
                    foreach (var (id, unit) in world.Units)
                    {
                        if (unit.Position != before[id])
                            Assert.True(updated.Contains(id) || moved.Contains(id));
                    }
                }
            }
        }, iter: 100);
    }
}

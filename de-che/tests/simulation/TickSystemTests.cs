using CsCheck;
using DeChe.Core.Commands;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class TickSystemTests
{
    private static readonly float[] ValidSpeeds = { 0f, 0.5f, 1f, 1.5f, 2f };

    private static (WorldSimulation World, TickSystem Ticks) NewGame(int unitCount)
    {
        var world = new WorldSimulation(new StraightLinePathService());
        for (int i = 0; i < unitCount; i++)
            world.SpawnUnit(new UnitState { PlayerId = 1 + i % 2, UnitType = "villager", Speed = 4f, MaxHp = 25, CurrentHp = 25, Position = new SimVec3(i * 2f, 0f, 0f) });
        return (world, new TickSystem(world));
    }

    private static readonly Gen<(int Tick, int PlayerId, int[] UnitIds, SimVec3 Dest)> GenMove =
        Gen.Select(Gen.Int[0, 59], Gen.Int[1, 2], Gen.Int[1, 10].Array[1, 5], Gen.Float[-100f, 100f], Gen.Float[-100f, 100f],
            (tick, player, ids, x, z) => (tick, player, ids, new SimVec3(x, 0f, z)));

    // Feature: game-core, Property 1: chạy cùng trạng thái đầu và chuỗi lệnh trên hai instance cho cùng trạng thái cuối
    [Fact]
    public void Property1_Determinism()
    {
        GenMove.Array[0, 30].Sample(moves =>
        {
            ulong Run()
            {
                var (world, ticks) = NewGame(10);
                for (int t = 0; t < 60; t++)
                {
                    foreach (var m in moves.Where(m => m.Tick == t))
                        ticks.Enqueue(new MoveCommand(m.PlayerId, m.UnitIds, m.Dest));
                    Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
                }
                return world.ComputeStateHash();
            }

            Assert.Equal(Run(), Run());
        }, iter: 100);
    }

    // Feature: game-core, Property 2: SetGameSpeed từ chối giá trị ngoài {0, 0.5, 1, 1.5, 2}
    [Fact]
    public void Property2_GameSpeedRejectsInvalidValues()
    {
        Gen.Select(Gen.Float, Gen.Int[0, ValidSpeeds.Length - 1]).Sample((value, startIndex) =>
        {
            var (_, ticks) = NewGame(0);
            ticks.SetGameSpeed(ValidSpeeds[startIndex]);
            var before = ticks.GameSpeedMultiplier;
            var interval = ticks.TickIntervalSeconds;

            bool accepted = ticks.SetGameSpeed(value);

            if (Array.IndexOf(ValidSpeeds, value) >= 0)
            {
                Assert.True(accepted);
                Assert.Equal(value, ticks.GameSpeedMultiplier);
            }
            else
            {
                Assert.False(accepted);
                Assert.Equal(before, ticks.GameSpeedMultiplier);
                Assert.Equal(interval, ticks.TickIntervalSeconds);
            }
        }, iter: 100);
    }

    [Fact]
    public void PausedSimulationDoesNotTick()
    {
        var (_, ticks) = NewGame(1);
        ticks.SetGameSpeed(0f);
        Assert.False(ticks.TryAdvance(10.0, out _));
        Assert.Equal(0, ticks.CurrentTick);
    }

    [Fact]
    public void DoubleSpeedTicksTwiceAsOften()
    {
        var (_, ticks) = NewGame(0);
        ticks.SetGameSpeed(2f);
        int count = 0;
        if (ticks.TryAdvance(0.1, out _)) count++;
        while (ticks.TryAdvance(0, out _)) count++;
        Assert.Equal(4, count);
    }

    [Fact]
    public void UnitReachesDestinationAndBecomesIdle()
    {
        var (world, ticks) = NewGame(1);
        ticks.Enqueue(new MoveCommand(1, new[] { 1 }, new SimVec3(10f, 0f, 0f)));

        // 10 wu ở 4 wu/s = 2.5s = 50 tick
        for (int t = 0; t < 50; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);

        var unit = world.Units[1];
        Assert.Equal(UnitBehavior.Idle, unit.Behavior);
        Assert.Equal(10f, unit.Position.X, 3);
    }

    [Fact]
    public void PlayerCannotCommandEnemyUnits()
    {
        var (world, ticks) = NewGame(2);
        ticks.Enqueue(new MoveCommand(1, new[] { 2 }, new SimVec3(50f, 0f, 50f)));
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(UnitBehavior.Idle, world.Units[2].Behavior);
    }
}

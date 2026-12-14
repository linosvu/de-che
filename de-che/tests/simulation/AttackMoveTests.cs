using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class AttackMoveTests
{
    private static readonly string DataDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));

    [Fact]
    public void AttackMoveSetsBehaviorAndKeepsDestination()
    {
        var world = NewWorld();
        int a = world.SpawnUnit(world.Data.CreateUnitState("militiaman", 1, new SimVec3(0, 0, 0)));
        var ticks = new TickSystem(world);
        var dest = new SimVec3(20f, 0f, 0f);
        ticks.Enqueue(new AttackMoveCommand(1, new[] { a }, dest));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(UnitBehavior.AttackMoving, world.Units[a].Behavior);
        Assert.True(SimVec3.DistanceXZ(world.Units[a].TargetPosition, dest) < 0.1f
            || world.Units[a].Waypoints.Length > 0);
    }

    [Fact]
    public void SetFormationWritesCurrentFormationAndRankWidth()
    {
        var world = NewWorld();
        int a = world.SpawnUnit(world.Data.CreateUnitState("militiaman", 1, new SimVec3(0, 0, 0)));
        int b = world.SpawnUnit(world.Data.CreateUnitState("militiaman", 1, new SimVec3(2, 0, 0)));
        var ticks = new TickSystem(world);
        ticks.Enqueue(new SetFormationCommand(1, new[] { a, b }, FormationType.Custom, RankWidth: 4));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(FormationType.Custom, world.Units[a].CurrentFormation);
        Assert.Equal(4, world.Units[a].RankWidth);
        Assert.Equal(world.Units[a].FormationGroupId, world.Units[b].FormationGroupId);
    }

    [Fact]
    public void FormationOffsetsWidenNarrow()
    {
        Assert.Equal(5, FormationOffsets.Widen(4, 10));
        Assert.Equal(3, FormationOffsets.Narrow(4, 10));
        Assert.Equal(4, FormationOffsets.Compute(FormationType.Line, 4, 2f).Length);
        Assert.Equal(9, FormationOffsets.Compute(FormationType.Box, 9, 2f, 3).Length);
    }

    [Fact]
    public void SpatialHashRebuildsEachTick()
    {
        var world = NewWorld();
        world.SpawnUnit(world.Data.CreateUnitState("militiaman", 1, new SimVec3(0, 0, 0)));
        world.SpawnUnit(world.Data.CreateUnitState("militiaman", 2, new SimVec3(5, 0, 0)));
        var ticks = new TickSystem(world);
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(2, world.UnitGrid.Count);
        var ids = new List<int>();
        world.UnitGrid.QueryRadius(new SimVec3(0, 0, 0), 10f, ids);
        Assert.Equal(2, ids.Count);
    }

    private static WorldSimulation NewWorld()
    {
        var registry = new DataRegistry();
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "units"), "*.json"))
            registry.LoadUnit(file, File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "buildings"), "*.json"))
            registry.LoadBuilding(file, File.ReadAllText(file));
        Assert.Empty(registry.Errors);
        return new WorldSimulation(new StraightLinePathService()) { Data = registry };
    }
}

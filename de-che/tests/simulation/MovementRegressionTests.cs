using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Simulation;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class MovementRegressionTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _output;
    public MovementRegressionTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;
    private static UnitState Unit(int id, SimVec3 position) => new()
    {
        UnitId = id, PlayerId = 2, Position = position, TargetPosition = position,
        Speed = 4f, AgentRadius = 0.4f, CurrentHp = 100, MaxHp = 100,
        Behavior = UnitBehavior.Idle,
    };

    private static MovementTickResult Step(DefaultMovementAlgorithm movement,
        Dictionary<int, UnitState> units, params MovementDirective[] directives)
    {
        var result = movement.Advance(new(units.Values.ToArray(), directives));
        foreach (var update in result.Updates)
            units[update.State.UnitId] = update.State;
        return result;
    }

    [Fact]
    public void AttackMoveContinuesWithoutRepeatedCommands()
    {
        var movement = new DefaultMovementAlgorithm(new StraightLinePathService());
        var units = new Dictionary<int, UnitState> { [1] = Unit(1, SimVec3.Zero) };
        var goal = new SimVec3(12, 0, 0);
        Step(movement, units, new MoveUnits(new[] { 1 }, goal, AttackMove: true));
        for (int i = 0; i < 100; i++) Step(movement, units);
        Assert.True(SimVec3.DistanceXZ(units[1].Position, goal) < 0.8f, units[1].Position.ToString());
        Assert.Equal(UnitBehavior.Idle, units[1].Behavior);
    }

    [Fact]
    public void IdleBodyDisplacementIsPublishedButHoldPositionDoesNotMove()
    {
        foreach (var behavior in new[] { UnitBehavior.Idle, UnitBehavior.HoldPosition })
        {
            var movement = new DefaultMovementAlgorithm(new StraightLinePathService());
            var units = new Dictionary<int, UnitState>
            {
                [1] = Unit(1, SimVec3.Zero),
                [2] = Unit(2, new SimVec3(0, 0, 0.6f)) with { Behavior = behavior },
            };
            Step(movement, units, new MoveUnits(new[] { 1 }, new SimVec3(0, 0, 10)));
            units[1] = units[1] with { StuckTicks = 15 };
            var before = units[2].Position;
            var result = Step(movement, units);
            if (behavior == UnitBehavior.Idle)
            {
                Assert.NotEqual(before, units[2].Position);
                Assert.Contains(result.Updates, u => u.State.UnitId == 2);
            }
            else Assert.Equal(before, units[2].Position);
        }
    }

    [Fact]
    public void BlockedDestinationKeepsComputedDetourAroundWall()
    {
        var grid = WalkabilityGrid.OpenFlat(16);
        grid.SetBlocked(0, 0, 1, 4);
        grid.SetBlocked(7, 0, 0.5f, 0.5f);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var movement = new DefaultMovementAlgorithm(paths);
        var units = new Dictionary<int, UnitState> { [1] = Unit(1, new SimVec3(-7, 0, 0)) };
        Step(movement, units, new MoveUnits(new[] { 1 }, new SimVec3(7, 0, 0)));
        Assert.Contains(units[1].Waypoints, p => MathF.Abs(p.Z) > 4);
        for (int i = 0; i < 240; i++)
        {
            Step(movement, units);
            Assert.True(grid.IsWalkable(units[1].Position));
        }
        Assert.True(units[1].Position.X > 4, units[1].Position.ToString());
    }

    [Fact]
    public void TacticalLegCanFinishWhilePreservingStrategicGoal()
    {
        var movement = new DefaultMovementAlgorithm(new StraightLinePathService());
        var strategic = new SimVec3(50, 0, 0);
        var units = new Dictionary<int, UnitState>
        { [1] = Unit(1, SimVec3.Zero) with { TargetPosition = strategic, Behavior = UnitBehavior.AttackMoving } };
        Step(movement, units, new MoveUnits(new[] { 1 }, new SimVec3(3, 0, 0), KeepGoal: true));
        for (int i = 0; i < 30; i++) Step(movement, units);
        Assert.Equal(UnitBehavior.Idle, units[1].Behavior);
        Assert.Equal(strategic, units[1].TargetPosition);
        Assert.True(units[1].Position.X > 2.5f);
    }

    [Fact]
    public void RestoredMovingUnitRebuildsItsTransientRoute()
    {
        var first = new DefaultMovementAlgorithm(new StraightLinePathService());
        var units = new Dictionary<int, UnitState> { [1] = Unit(1, SimVec3.Zero) };
        Step(first, units, new MoveUnits(new[] { 1 }, new SimVec3(10, 0, 0)));
        var restored = new DefaultMovementAlgorithm(new StraightLinePathService());
        for (int i = 0; i < 80; i++) Step(restored, units);
        Assert.True(units[1].Position.X > 9, units[1].Position.ToString());
    }

    [Fact]
    public void NearbyDestinationsDoNotReuseAnotherUnitsExactGoal()
    {
        var movement = new DefaultMovementAlgorithm(new StraightLinePathService());
        var units = new Dictionary<int, UnitState> { [1] = Unit(1, SimVec3.Zero) };
        Step(movement, units, new MoveUnits(new[] { 1 }, new SimVec3(10.1f, 0, 0)));
        units[1] = Unit(1, SimVec3.Zero);
        Step(movement, units, new MoveUnits(new[] { 1 }, new SimVec3(11.7f, 0, 0)));
        Assert.Equal(new SimVec3(11.7f, 0, 0), units[1].TargetPosition);
    }
    [Theory]
    [InlineData(10, false)]
    [InlineData(30, false)]
    [InlineData(30, true)]
    public void GroupCrossesGridChokepoint(int count, bool deferred)
    {
        var grid = WalkabilityGrid.OpenFlat(24);
        grid.SetBlocked(0, -10, 1, 7);
        grid.SetBlocked(0, 10, 1, 7);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var movement = new DefaultMovementAlgorithm(paths)
            { MaxPlansPerTick = deferred ? 2 : int.MaxValue, EagerJoinPaths = !deferred };
        var units = Enumerable.Range(1, count).ToDictionary(id => id,
            id => Unit(id, new SimVec3(-14 + (id % 5) * 1.2f, 0, (id / 5 - 3) * 1.2f)));
        Step(movement, units, new MoveUnits(units.Keys.ToArray(), new SimVec3(12, 0, 0)));
        for (int t = 0; t < 600; t++)
        {
            Step(movement, units);
            Assert.All(units.Values, u => Assert.True(grid.IsWalkable(u.Position)));
        }
        Assert.All(units.Values, u => Assert.True(u.Position.X > 7, $"Unit {u.UnitId}: {u.Position}, {u.Behavior}"));
    }

    [Fact]
    public void CacheDistinguishesAgentRadiusAndExactEndpoints()
    {
        var cache = new PathCache();
        var goal = new SimVec3(10, 0, 0);
        cache.Put(SimVec3.Zero, goal, new[] { goal }, 0.4f);
        Assert.True(cache.TryGet(SimVec3.Zero, goal, out _, 0.4f));
        Assert.False(cache.TryGet(new SimVec3(0.1f, 0, 0), goal, out _, 0.4f));
        Assert.False(cache.TryGet(SimVec3.Zero, goal, out _, 0.8f));
    }

    [Fact]
    public void NewObstacleInvalidatesCachedRoute()
    {
        var grid = WalkabilityGrid.OpenFlat(16);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var movement = new DefaultMovementAlgorithm(paths);
        var start = new SimVec3(-7, 0, 0);
        var goal = new SimVec3(7, 0, 0);
        var units = new Dictionary<int, UnitState> { [1] = Unit(1, start) };
        Step(movement, units, new MoveUnits(new[] { 1 }, goal));
        grid.SetBlocked(0, 0, 1, 4);
        units[1] = Unit(1, start);
        Step(movement, units, new MoveUnits(new[] { 1 }, goal));
        Assert.Contains(units[1].Waypoints, p => MathF.Abs(p.Z) > 4);
    }

    [Fact]
    public void OpenMapQueriesDoNotAllocateFullMapScratchBuffers()
    {
        var grid = WalkabilityGrid.OpenFlat(256);
        var from = new SimVec3(-200, 0, 0);
        var to = new SimVec3(200, 0, 0);
        GridPathfinder.Search(grid, from, to, 0.4f);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10; i++) Assert.NotNull(GridPathfinder.Search(grid, from, to, 0.4f));
        long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
        timer.Stop();
        _output.WriteLine($"512x512 world, 1024x1024 cells: ten direct queries {timer.Elapsed.TotalMilliseconds:F3} ms, {allocated} allocated bytes");
        Assert.True(allocated < 1_000_000, $"Ten open-map queries allocated {allocated} bytes");
    }

    private static DataRegistry Registry()
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        foreach (var file in Directory.GetFiles(Path.Combine(root, "units"), "*.json")) data.LoadUnit(file, File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(root, "buildings"), "*.json")) data.LoadBuilding(file, File.ReadAllText(file));
        Assert.Empty(data.Errors);
        return data;
    }

    [Fact]
    public void EnemyAiSoldierFollowsDetourToItsTarget()
    {
        var grid = WalkabilityGrid.OpenFlat(24);
        grid.SetBlocked(0, 0, 1, 5);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var world = new WorldSimulation(paths) { Data = Registry(), WalkGrid = grid };
        int soldier = world.SpawnUnit(world.Data.CreateUnitState("militiaman", 2, new SimVec3(-10, 0, 0)));
        int target = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(10, 0, 0)));
        world.Units[target] = world.Units[target] with { Damage = 0, MaxHp = 10000, CurrentHp = 10000 };
        world.AddOpponent(2, AiDifficulty.Normal);
        var ticks = new TickSystem(world);
        for (int t = 0; t < 600; t++)
        {
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
            Assert.True(grid.IsWalkable(world.Units[soldier].Position));
        }
        Assert.True(world.Units[soldier].Position.X > 7, world.Units[soldier].Position.ToString());
        Assert.True(world.Units[target].CurrentHp < 10000);
    }

    [Fact]
    public void SiegeDetourDoesNotReplanEveryTimeTheApproachAngleChanges()
    {
        var grid = WalkabilityGrid.OpenFlat(24);
        grid.SetBlocked(0, 0, 1, 6);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var world = new WorldSimulation(paths) { Data = Registry(), WalkGrid = grid };
        int soldier = world.SpawnUnit(world.Data.CreateUnitState("militiaman", 2, new SimVec3(-10, 0, 0)));
        int target = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "house", Position = new SimVec3(10, 0, 0),
            CurrentHp = 10000, MaxHp = 10000, Status = BuildingStatus.Complete,
        });
        var ticks = new TickSystem(world);
        ticks.Enqueue(new AttackCommand(2, new[] { soldier }, target));
        for (int t = 0; t < 600; t++) Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.True(world.Buildings[target].CurrentHp < 10000, world.Units[soldier].Position.ToString());
        _output.WriteLine($"600 siege ticks: {world.PathRequests} path requests");
        Assert.True(world.PathRequests < 30, $"Siege issued {world.PathRequests} path requests");
    }

    [Fact]
    public void BuildingFootprintIsIdempotentAndClearsWithoutErasingResources()
    {
        var grid = WalkabilityGrid.OpenFlat(16);
        var world = new WorldSimulation(new GridBackedPathService(new StraightLinePathService(), grid))
            { Data = Registry(), WalkGrid = grid };
        int resource = world.SpawnResource(new ResourceNodeState
        { Position = SimVec3.Zero, Type = ResourceType.Wood, Amount = 10, FootprintX = 1, FootprintZ = 1 });
        int building = world.SpawnBuilding(new BuildingState
        { BuildingType = "house", Position = SimVec3.Zero, CurrentHp = 100, Status = BuildingStatus.Complete });
        Assert.False(grid.IsWalkable(new SimVec3(1.5f, 0, 0)));
        grid.SetEntityBlocked(building, SimVec3.Zero, 2, 2);
        grid.ClearEntity(building);
        Assert.True(grid.IsWalkable(new SimVec3(1.5f, 0, 0)));
        Assert.False(grid.IsWalkable(SimVec3.Zero));
        grid.ClearEntity(resource);
        Assert.True(grid.IsWalkable(SimVec3.Zero));
    }

    [Fact]
    public void DestroyedBuildingAndCancelledSiteReleaseTheirFootprints()
    {
        foreach (bool cancelled in new[] { false, true })
        {
            var grid = WalkabilityGrid.OpenFlat(16);
            var world = new WorldSimulation(new GridBackedPathService(new StraightLinePathService(), grid))
                { Data = Registry(), WalkGrid = grid };
            int building = world.SpawnBuilding(new BuildingState
            {
                PlayerId = 1, BuildingType = "house", Position = SimVec3.Zero,
                CurrentHp = cancelled ? 0 : 1, MaxHp = 100,
                Status = cancelled ? BuildingStatus.UnderConstruction : BuildingStatus.Complete,
            });
            if (!cancelled)
            {
                int soldier = world.SpawnUnit(world.Data.CreateUnitState("militiaman", 2, new SimVec3(-2.75f, 0, 0)));
                world.Units[soldier] = world.Units[soldier] with { AttackTargetId = building, AttackOrdered = true, Damage = 100 };
                Assert.False(grid.IsWalkable(SimVec3.Zero));
            }
            var ticks = new TickSystem(world);
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
            Assert.False(world.Buildings.ContainsKey(building));
            Assert.True(grid.IsWalkable(SimVec3.Zero));
        }
    }

    [Fact]
    public void RestoreReplacesFootprintsAndDiscardsOldMovementMemory()
    {
        var grid = WalkabilityGrid.OpenFlat(24);
        var world = new WorldSimulation(new GridBackedPathService(new StraightLinePathService(), grid))
            { Data = Registry(), WalkGrid = grid };
        int soldier = world.SpawnUnit(world.Data.CreateUnitState("militiaman", 2, new SimVec3(-10, 0, -10)));
        var ticks = new TickSystem(world);
        ticks.Enqueue(new MoveCommand(2, new[] { soldier }, new SimVec3(10, 0, -10)));
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        world.SpawnBuilding(new BuildingState
        { BuildingType = "house", Position = SimVec3.Zero, CurrentHp = 100, Status = BuildingStatus.Complete });
        var snapshot = world.Capture(1);
        world.SpawnBuilding(new BuildingState
        { BuildingType = "house", Position = new SimVec3(10, 0, 10), CurrentHp = 100, Status = BuildingStatus.Complete });
        ticks.Enqueue(new MoveCommand(2, new[] { soldier }, new SimVec3(-10, 0, 10)));
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        world.Restore(snapshot);
        Assert.False(grid.IsWalkable(SimVec3.Zero));
        Assert.True(grid.IsWalkable(new SimVec3(10, 0, 10)));
        for (int t = 0; t < 350; t++) ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.True(world.Units[soldier].Position.X > 9, world.Units[soldier].Position.ToString());
        Assert.True(world.Units[soldier].Position.Z < -9);
    }

    [Fact]
    public void CompactFormationKeepsAllSlotsNearClickBesideWall()
    {
        var grid = WalkabilityGrid.OpenFlat(40);
        grid.SetBlocked(0, 13, 1, 11);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var movement = new DefaultMovementAlgorithm(paths);
        var units = Enumerable.Range(1, 20).ToDictionary(id => id,
            id => Unit(id, new SimVec3(12 + (id % 5) * 2, 0, 4 + (id / 5) * 2)));
        var goal = new SimVec3(3, 0, 12);
        Step(movement, units, new MoveUnits(units.Keys.ToArray(), goal));
        Assert.All(units.Values, u => Assert.True(SimVec3.DistanceXZ(u.TargetPosition, goal) <= 4.01f,
            $"Unit {u.UnitId} assigned {u.TargetPosition}"));
        for (int t = 0; t < 500; t++) Step(movement, units);
        Assert.All(units.Values, u => Assert.True(SimVec3.DistanceXZ(u.Position, goal) <= 4.8f));
    }

}

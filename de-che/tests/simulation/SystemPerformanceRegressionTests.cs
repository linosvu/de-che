using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Movement;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class SystemPerformanceRegressionTests
{
    [Fact]
    public void LazyStaticIndexesReflectSpawnDepletionAndNextTickChanges()
    {
        var world = new WorldSimulation(new StraightLinePathService());
        int node = world.SpawnResource(new ResourceNodeState { Position = SimVec3.Zero, Amount = 10 });
        int building = world.SpawnBuilding(new BuildingState { Position = SimVec3.Zero, CurrentHp = 10, Status = BuildingStatus.Complete });
        Assert.Equal(1, world.ResourceGrid.Count);
        Assert.Equal(1, world.BuildingGrid.Count);
        world.Resources[node] = world.Resources[node] with { Amount = 0 };
        world.Buildings[building] = world.Buildings[building] with { Status = BuildingStatus.UnderConstruction };
        world.RebuildSpatialIndexes();
        Assert.Equal(0, world.ResourceGrid.Count);
        Assert.Equal(0, world.BuildingGrid.Count);
    }

    [Fact]
    public void CapturedFogDoesNotChangeWhenTheNextTickReusesItsBuffer()
    {
        var world = new WorldSimulation(new StraightLinePathService());
        int id = world.SpawnUnit(new UnitState { PlayerId = 1, Position = SimVec3.Zero, CurrentHp = 1, LineOfSight = 4 });
        FogOfWarSystem.Compute(world);
        var snapshot = world.Capture(1);
        byte[] captured = snapshot.FogStates.Single().PixelData.ToArray();
        world.Units[id] = world.Units[id] with { Position = new SimVec3(100, 0, 100) };
        FogOfWarSystem.Compute(world);
        Assert.Equal(captured, snapshot.FogStates.Single().PixelData);
        Assert.False(captured.SequenceEqual(world.FogStates.Single().PixelData));
    }

    [Fact]
    public void CaptureAndRestoreOwnTheirMutableCollections()
    {
        var world = new WorldSimulation(new StraightLinePathService());
        int id = world.SpawnUnit(new UnitState { CurrentHp = 1,
            Waypoints = new[] { new SimVec3(1, 0, 2) },
            BuildOrder = new[] { 7 }, DamageBonusVsUnitType = new() { ["archer"] = 3 } });
        int building = world.SpawnBuilding(new BuildingState { CurrentHp = 1,
            AssignedVillagerIds = new() { id } });
        // Spawn intentionally clears route state; install a live route before capture.
        world.Units[id] = world.Units[id] with { Waypoints = new[] { new SimVec3(1, 0, 2) } };
        var snapshot = world.Capture(1);
        world.Units[id].Waypoints[0] = SimVec3.Zero;
        world.Units[id].BuildOrder[0] = 9;
        world.Units[id].DamageBonusVsUnitType["archer"] = 8;
        world.Buildings[building].AssignedVillagerIds.Clear();
        Assert.Equal(new SimVec3(1, 0, 2), snapshot.Units.Single().Waypoints[0]);
        Assert.Equal(7, snapshot.Units.Single().BuildOrder[0]);
        Assert.Equal(3, snapshot.Units.Single().DamageBonusVsUnitType["archer"]);
        Assert.Single(snapshot.Buildings.Single().AssignedVillagerIds);
        world.Restore(snapshot);
        world.Units[id].BuildOrder[0] = 10;
        world.Buildings[building].AssignedVillagerIds.Clear();
        Assert.Equal(7, snapshot.Units.Single().BuildOrder[0]);
        Assert.Single(snapshot.Buildings.Single().AssignedVillagerIds);
    }

    [Fact]
    public void EightPlayerFogMatchesIndependentDiskVisibility()
    {
        var world = new WorldSimulation(new StraightLinePathService()) { WalkGrid = WalkabilityGrid.OpenFlat(16) };
        for (int player = 1; player <= 8; player++)
            world.SpawnUnit(new UnitState { PlayerId = player, CurrentHp = 1,
                Position = new SimVec3(-12 + player * 3, 0, -8 + player), LineOfSight = 5 });
        FogOfWarSystem.Compute(world);
        Assert.Equal(8, world.FogStates.Count);
        foreach (var fog in world.FogStates)
        {
            var unit = world.Units.Values.Single(u => u.PlayerId == fog.PlayerId);
            for (int z = 0; z < fog.MapHeightPixels; z++)
                for (int x = 0; x < fog.MapWidthPixels; x++)
                {
                    var center = new SimVec3(-16 + (x + 0.5f) * 4, 0, -16 + (z + 0.5f) * 4);
                    bool visible = SimVec3.DistanceXZ(unit.Position, center) <= 5;
                    Assert.Equal(visible, fog.PixelData[z * fog.MapWidthPixels + x] != 0);
                }
        }
    }
    private sealed class CountingPaths : IPathService
    {
        public int Calls;
        public SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float radius) { Calls++; return new[] { to }; }
        public SimVec3 FindNearestReachable(SimVec3 to, float radius = 4) => to;
        public bool IsWalkable(SimVec3 p) => true;
        public float SampleHeight(float x, float z) => 0;
    }

    [Fact]
    public void PlanningBudgetDefersWorkAndStopOrNewOrderCancelsOldPlans()
    {
        var paths = new CountingPaths();
        var movement = new DefaultMovementAlgorithm(paths) { MaxPlansPerTick = 1, MaxPlanningGroupSize = 1 };
        var units = Enumerable.Range(1, 3).ToDictionary(id => id, id => new UnitState
            { UnitId = id, Position = new SimVec3(0, 0, id * 2), Speed = 4, AgentRadius = 0.4f });
        void Step(params MovementDirective[] commands)
        {
            var result = movement.Advance(new MovementTickInput(units.Values.ToArray(), commands));
            foreach (var update in result.Updates) units[update.State.UnitId] = update.State;
        }
        Step(new MoveUnits(new[] { 1, 2, 3 }, new SimVec3(20, 0, 0)));
        Assert.Equal(1, paths.Calls);
        Assert.Equal(0, units[2].Position.X);
        var latest = new SimVec3(-20, 0, 6);
        Step(new StopUnits(new[] { 2 }, UnitBehavior.HoldPosition), new MoveUnits(new[] { 3 }, latest));
        Assert.Equal(2, paths.Calls);
        Assert.Equal(UnitBehavior.HoldPosition, units[2].Behavior);
        Assert.Equal(latest, units[3].TargetPosition);
        for (int i = 0; i < 5; i++) Step();
        Assert.Equal(2, paths.Calls);
        Assert.Equal(0, units[2].Position.X);
        Assert.True(units[3].Position.X < 0);
    }

    [Fact]
    public void LargeGridAttackUsesSharedMarchInsteadOfPerSoldierPathQueries()
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        foreach (var file in Directory.GetFiles(Path.Combine(root, "units"), "*.json")) data.LoadUnit(file, File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(root, "buildings"), "*.json")) data.LoadBuilding(file, File.ReadAllText(file));
        var grid = WalkabilityGrid.OpenFlat(40);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid, 1.15f);
        var world = new WorldSimulation(paths) { Data = data, WalkGrid = grid };
        world.ReplaceMovement(new DefaultMovementAlgorithm(paths) { MaxPlansPerTick = 1 });
        var army = Enumerable.Range(0, 100).Select(i => world.SpawnUnit(data.CreateUnitState("militiaman", 1,
            new SimVec3(-20 + i % 10, 0, -5 + i / 10)))).ToArray();
        int target = world.SpawnBuilding(new BuildingState { PlayerId = 2, BuildingType = "house",
            Position = new SimVec3(20, 0, 0), CurrentHp = 1000, MaxHp = 1000, Status = BuildingStatus.Complete });
        var ticks = new TickSystem(world);
        ticks.Enqueue(new AttackCommand(1, army, target));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.True(world.PathRequests < 12, $"100 soldiers issued {world.PathRequests} path operations");
        Assert.All(army, id => Assert.True(world.Units[id].AttackMarching));
    }

    [Fact]
    public void CachedClearanceMatchesRawOccupancyAfterOverlappingChanges()
    {
        var grid = WalkabilityGrid.OpenFlat(12);
        var random = new Random(42);
        var rectangles = Enumerable.Range(0, 40).Select(_ =>
            (X: (float)random.NextDouble() * 20 - 10, Z: (float)random.NextDouble() * 20 - 10,
             Half: 0.25f + (float)random.NextDouble())).ToArray();
        void Verify()
        {
            for (int sample = 0; sample < 80; sample++)
            {
                int x = random.Next(-1, grid.Width + 1), z = random.Next(-1, grid.Depth + 1);
                for (int pad = 0; pad <= 3; pad++)
                {
                    bool expected = true;
                    for (int nz = z - pad; nz <= z + pad; nz++)
                        for (int nx = x - pad; nx <= x + pad; nx++)
                            expected &= grid.IsCellWalkable(nx, nz);
                    Assert.Equal(expected, grid.IsCellClear(x, z, pad));
                }
            }
        }
        foreach (var r in rectangles) { grid.SetBlocked(r.X, r.Z, r.Half, r.Half); Verify(); }
        foreach (var r in rectangles.Reverse()) { grid.ClearBlocked(r.X, r.Z, r.Half, r.Half); Verify(); }
        Assert.True(grid.IsCellClear(grid.Width / 2, grid.Depth / 2, 2));
        grid.SetHeight(0, 0, 3);
        Assert.Equal(3, grid.SampleHeight(SimVec3.Zero));
        Assert.Equal(0, grid.SampleHeight(new SimVec3(5, 0, 5)));
    }

    [Fact]
    public void UrgentPlayerPlanRunsBeforeOlderBackgroundPlans()
    {
        var paths = new CountingPaths();
        var movement = new DefaultMovementAlgorithm(paths) { MaxPlansPerTick = 1, MaxPlanningGroupSize = 1 };
        var units = Enumerable.Range(1, 4).ToDictionary(id => id, id => new UnitState
            { UnitId = id, Position = new SimVec3(0, 0, id * 2), Speed = 4, AgentRadius = 0.4f });
        void Step(params MovementDirective[] commands)
        {
            var result = movement.Advance(new MovementTickInput(units.Values.ToArray(), commands));
            foreach (var update in result.Updates) units[update.State.UnitId] = update.State;
        }
        Step(new MoveUnits(new[] { 1, 2, 3 }, new SimVec3(20, 0, 0)));
        Step(new MoveUnits(new[] { 4 }, new SimVec3(-20, 0, 8), Priority: 1));
        Assert.Equal(2, paths.Calls);
        Assert.True(units[4].Position.X < 0);
        Assert.Equal(0, units[2].Position.X);
    }

    [Fact]
    public void RepeatedRetargetingDoesNotStarveUnitsWaitingForTheirFirstRoute()
    {
        var paths = new CountingPaths();
        var movement = new DefaultMovementAlgorithm(paths) { MaxPlansPerTick = 1, MaxPlanningGroupSize = 1 };
        var units = Enumerable.Range(1, 3).ToDictionary(id => id, id => new UnitState
            { UnitId = id, Position = new SimVec3(0, 0, id * 2), Speed = 4, AgentRadius = 0.4f });
        for (int tick = 0; tick < 6; tick++)
        {
            var result = movement.Advance(new MovementTickInput(units.Values.ToArray(),
                new MovementDirective[] { new MoveUnits(new[] { 1, 2, 3 }, new SimVec3(20 + tick, 0, 0)) }));
            foreach (var update in result.Updates) units[update.State.UnitId] = update.State;
        }
        Assert.All(units.Values, unit => Assert.True(unit.Position.X > 0, $"unit {unit.UnitId} never received a route"));
        Assert.Equal(6, paths.Calls);
        Assert.All(units.Values, unit => Assert.Equal(25, unit.TargetPosition.X));
    }

    [Fact]
    public void SpatialRadiusIncludesPointsRoundedOntoItsBoundary()
    {
        var grid = new SpatialHashGrid(2f);
        var position = new SimVec3(1f, 0, 0.0003f);
        Assert.Equal(1f, SimVec3.DistanceXZ(SimVec3.Zero, position));
        grid.Insert(7, position);
        var hits = new List<int>();
        grid.QueryRadius(SimVec3.Zero, 1f, hits);
        Assert.Equal(new[] { 7 }, hits);
    }

    [Fact]
    public void ParallelGridFollowingMatchesSerialResultsExactly()
    {
        var grid = WalkabilityGrid.OpenFlat(100);
        grid.SetBlocked(0, 0, 1, 15);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var serial = new DefaultMovementAlgorithm(paths) { EagerJoinPaths = false };
        var parallel = new DefaultMovementAlgorithm(paths) { EagerJoinPaths = false, ParallelProposals = true };
        var left = Enumerable.Range(1, 768).ToDictionary(id => id, id => new UnitState {
            UnitId = id, Position = new SimVec3(-65 + id % 24 * 1.4f, 0, -25 + id / 24 * 1.4f),
            CurrentHp = 10, Speed = 4, AgentRadius = 0.4f });
        var right = left.ToDictionary(pair => pair.Key, pair => pair.Value);
        for (int tick = 0; tick < 64; tick++)
        {
            MovementDirective[] commands = tick == 0 || tick == 32
                ? new MovementDirective[] { new MoveUnits(left.Keys.ToArray(), new SimVec3(50, 0, tick == 0 ? 0 : 25)) }
                : Array.Empty<MovementDirective>();
            var a = serial.Advance(new(left.Values.ToArray(), commands));
            var b = parallel.Advance(new(right.Values.ToArray(), commands));
            Assert.Equal(a.Updates.Select(u => u.State.UnitId), b.Updates.Select(u => u.State.UnitId));
            foreach (var update in a.Updates) left[update.State.UnitId] = update.State;
            foreach (var update in b.Updates) right[update.State.UnitId] = update.State;
            foreach (int id in left.Keys)
            {
                Assert.Equal(left[id].Position, right[id].Position);
                Assert.Equal(left[id].FacingY, right[id].FacingY);
                Assert.Equal(left[id].Behavior, right[id].Behavior);
                Assert.Equal(left[id].StuckTicks, right[id].StuckTicks);
                Assert.Equal(left[id].Waypoints, right[id].Waypoints);
            }
        }
    }

}

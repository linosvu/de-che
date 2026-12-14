using System.Diagnostics;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class GatheringOptimizationTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public void CachedGeometryReusesWorkButReevaluatesTargetAndPenalty()
    {
        var grid = WalkabilityGrid.OpenFlat(32);
        var planner = new GatheringPlanner();
        var worker = new UnitState { UnitId = 1, AgentRadius = 0.4f };
        var node = new ResourceNodeState { ResourceId = 2, Position = new(8,0,0), Amount = 100 };
        planner.BeginTick(1, []);
        Assert.NotNull(planner.Find([node], worker, node.Type, grid, out _, out _));
        Assert.True(planner.Workspace.GoalBuildCells > 0);
        planner.BeginTick(2, []);
        var updated = node with { Amount = 42 };
        Assert.Equal(updated, planner.Find([updated], worker, node.Type, grid, out _, out _));
        Assert.Equal(0, planner.Workspace.GoalBuildCells);
        Assert.Equal(1, planner.Workspace.CacheHits);
        grid.SetBlocked(8, 0, 5, 5);
        planner.BeginTick(3, []);
        Assert.Null(planner.Find([updated], worker, node.Type, grid, out _, out _));
        Assert.True(planner.Workspace.GoalBuildCells > 0);
        grid.ClearBlocked(8, 0, 5, 5);
        planner.BeginTick(4, []);
        Assert.NotNull(planner.Find([updated], worker, node.Type, grid, out _, out _));
        grid.SetHeight(5, 0, 2);
        planner.BeginTick(5, []);
        Assert.NotNull(planner.Find([updated], worker, node.Type, grid, out _, out _));
        Assert.True(planner.Workspace.GoalBuildCells > 0);
    }

    [Fact]
    public void ColdGeometryBudgetDefersAndContinuesInsteadOfRestarting()
    {
        var grid = WalkabilityGrid.OpenFlat(100);
        var planner = new GatheringPlanner();
        var worker = new UnitState { UnitId = 1, AgentRadius = 0.4f, Position = new(-80,0,0) };
        var node = new ResourceNodeState { ResourceId = 2, Position = new(0,0,0), FootprintX = 120, FootprintZ = 120, Amount = 100 };
        bool found = false; int deferred = 0;
        for (int tick = 1; tick <= 8 && !found; tick++)
        {
            planner.BeginTick(tick, []);
            found = planner.Find([node], worker, node.Type, grid, out _, out var status) is not null;
            if (status == ResourceSearchStatus.Deferred) deferred++;
            Assert.InRange(planner.Workspace.GoalBuildCells, 0, ResourceSearchWorkspace.MaxGoalBuildCellsPerTick);
        }
        Assert.True(found); Assert.True(deferred > 0);
    }

    [Fact]
    public void RecoveryQueueRetainsOlderDueRequestsAndHonorsCancellation()
    {
        var queue = new WorkerRecoveryQueue();
        UnitState Worker(int id) => new() { UnitId = id, CurrentHp = 25, Behavior = UnitBehavior.Idle,
            PreviousWork = new(ResourceType.Wood, SimVec3.Zero, Worked: true) };
        for (int id = 1; id <= 40; id++) queue.Observe(Worker(id), 1);
        Assert.Equal(Enumerable.Range(1, 12), queue.Due(1).ToArray());
        queue.Observe(Worker(13) with { PreviousWork = null }, 2);
        Assert.Equal(Enumerable.Range(14, 12), queue.Due(2).ToArray());
        Assert.InRange(queue.Dispatched, 0, 12);
    }

    [Fact]
    public void WarmGeometryDoesNotCacheCrowdOrPreferenceScores()
    {
        var grid = WalkabilityGrid.OpenFlat(32);
        var planner = new GatheringPlanner();
        var unit = new UnitState { UnitId = 1, AgentRadius = 0.4f };
        var a = new ResourceNodeState { ResourceId = 2, Position = new(10,0,5), Amount = 1 };
        var b = a with { ResourceId = 3, Position = new(10,0,-5) };
        planner.BeginTick(1, []);
        Assert.Equal(b, planner.Find([a,b], unit, a.Type, grid, out _, out _, extraPenalty: p => p.Z > 0 ? 100 : 0));
        planner.BeginTick(2, []);
        Assert.Equal(a, planner.Find([a,b], unit, a.Type, grid, out _, out _, extraPenalty: p => p.Z < 0 ? 100 : 0));
        Assert.Equal(0, planner.Workspace.GoalBuildCells);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(300)]
    [InlineData(1000)]
    public void BurstRecoveryBoundsPlanningAndReusesAcceptedApproaches(int count)
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        data.LoadUnit("villager", File.ReadAllText(Path.Combine(root,"units/villager.json")));
        var grid = WalkabilityGrid.OpenFlat(150);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var world = new WorldSimulation(paths) { Data = data, WalkGrid = grid };
        for (int i = 0; i < count; i++)
        {
            var pos = new SimVec3(-120 + i % 40 * 6, 0, -120 + i / 40 * 6);
            int source = world.SpawnResource(new ResourceNodeState { Position = pos + new SimVec3(3,0,0), Type = ResourceType.Wood, Amount = 1000, WorksiteId = i + 1 });
            int id = world.SpawnUnit(data.CreateUnitState("villager", 1, pos));
            world.Units[id] = world.Units[id] with { PreviousWork = new(ResourceType.Wood, pos + new SimVec3(3,0,0), source, i+1, Worked: true) };
        }
        var durations = new List<double>(); int reused = 0, maxQueries = 0, maxCells = 0;
        int ticks = count / 12 + 30;
        for (int tick = 0; tick < ticks; tick++)
        {
            var watch = Stopwatch.StartNew(); world.ProcessTick([], 1); watch.Stop();
            durations.Add(watch.Elapsed.TotalMilliseconds);
            reused += world.Gathering.ReusedApproaches;
            maxQueries = Math.Max(maxQueries, world.Gathering.Searches);
            maxCells = Math.Max(maxCells, world.Gathering.Workspace.GoalBuildCells);
            Assert.InRange(world.Gathering.Searches, 0, 12);
            Assert.InRange(world.Gathering.Visits, 0, 80000);
            Assert.InRange(world.Gathering.Workspace.GoalBuildCells, 0, 40000);
        }
        Assert.All(world.Units.Values, u => Assert.NotNull(u.GatheringResourceId));
        Assert.True(reused >= count);
        durations.Sort();
        output.WriteLine($"workers={count} ticks={ticks} reused={reused} max_searches={maxQueries} max_goal_build_cells={maxCells} tick_p95_ms={durations[(int)(durations.Count*.95)]:F3} tick_p99_ms={durations[(int)(durations.Count*.99)]:F3} tick_max_ms={durations[^1]:F3}");
    }
}

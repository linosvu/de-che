using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Map;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class ResourceWorksiteTests
{
    public static IEnumerable<object[]> ResourceCases()
    {
        foreach (var type in new[] { ResourceType.Wood, ResourceType.Food, ResourceType.Gold, ResourceType.Stone })
            foreach (bool grid in new[] { false, true }) yield return [type, grid];
    }

    private static DataRegistry Data()
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        data.LoadUnit("villager", File.ReadAllText(Path.Combine(root, "units/villager.json")));
        foreach (string file in Directory.GetFiles(Path.Combine(root, "buildings"), "*.json"))
            data.LoadBuilding(file, File.ReadAllText(file));
        return data;
    }

    private static WorldSimulation World(bool grid = true)
    {
        var terrain = grid ? WalkabilityGrid.OpenFlat(40) : null;
        IPathService paths = terrain is null ? new StraightLinePathService()
            : new GridBackedPathService(new StraightLinePathService(), terrain);
        return new WorldSimulation(paths) { Data = Data(), WalkGrid = terrain };
    }

    private static int Source(WorldSimulation w, ResourceType type, float x, int site, int amount = 100, float z = 0) =>
        w.SpawnResource(new ResourceNodeState { Type = type, Position = new(x, 0, z), WorksiteId = site, Amount = amount });

    private static int Worker(WorldSimulation w, float x = 0, float z = 0) =>
        w.SpawnUnit(w.Data.CreateUnitState("villager", 1, new(x, 0, z)));

    private static int Camp(WorldSimulation w, float x = 0) => w.SpawnBuilding(new BuildingState
    {
        BuildingType = "town_center", PlayerId = 1, Position = new(x, 0, 0), Status = BuildingStatus.Complete,
        CurrentHp = 2400, MaxHp = 2400,
    });

    [Theory, MemberData(nameof(ResourceCases))]
    public void TwoGroupsSharingOneCampKeepTheirWorksitesAfterTheirTargetsDisappear(ResourceType type, bool grid)
    {
        var w = World(grid);
        int camp = Camp(w);
        int a = Source(w, type, -20, 1, 0), nextA = Source(w, type, -22, 1);
        int b = Source(w, type, 10, 2, 0), nextB = Source(w, type, 12, 2);
        float edge = w.Data.Buildings["town_center"].FootprintZ * 0.5f + 1;
        int wa = Worker(w, 0, edge), wb = Worker(w, 1, edge);
        foreach (var (id, node, site) in new[] { (wa, a, 1), (wb, b, 2) })
            w.Units[id] = w.Units[id] with { GatheringResourceId = node, GatherWorksiteId = site,
                GatherType = type, GatherAnchor = w.Resources[node].Position, CarriedAmount = 10, CarriedResourceType = type };
        w.ProcessTick([], 1);
        Assert.Equal(nextA, w.Units[wa].GatheringResourceId);
        Assert.Equal(nextB, w.Units[wb].GatheringResourceId);
        Assert.Equal(1, w.Units[wa].GatherWorksiteId);
        Assert.Equal(2, w.Units[wb].GatherWorksiteId);
        Assert.Equal(0, w.Units[wa].CarriedAmount);
        Assert.Equal(0, w.Units[wb].CarriedAmount);
        Assert.True(w.Resources[nextA].Amount > 0 && w.Resources[nextB].Amount > 0);
    }

    [Theory, MemberData(nameof(ResourceCases))]
    public void LivingTargetIsRetainedAcrossDepositEvenWhenOtherSiteIsCloser(ResourceType type, bool grid)
    {
        var w = World(grid);
        Camp(w);
        int original = Source(w, type, -20, 1), other = Source(w, type, 10, 2);
        float edge = w.Data.Buildings["town_center"].FootprintZ * 0.5f + 1;
        int worker = Worker(w, 0, edge);
        w.Units[worker] = w.Units[worker] with { GatheringResourceId = original, GatherWorksiteId = 1,
            GatherType = type, GatherAnchor = new(-20, 0, 0), CarriedAmount = 10, CarriedResourceType = type,
            Behavior = UnitBehavior.Moving, TargetPosition = new(0, 0, edge), GatherDropOffId = 1 };
        w.ProcessTick([], 1);
        Assert.Equal(original, w.Units[worker].GatheringResourceId);
        Assert.Equal(1, w.Units[worker].GatherWorksiteId);
        Assert.Equal(0, w.Units[worker].CarriedAmount);
        Assert.Equal(100, w.Resources[other].Amount);
    }

    [Theory, MemberData(nameof(ResourceCases))]
    public void ExplicitClickAssignsClickedSiteEvenWhenAnotherSiteIsCloser(ResourceType type, bool grid)
    {
        var w = World(grid);
        int other = Source(w, type, 6, 2);
        int front = Source(w, type, 16, 1), clicked = Source(w, type, 20, 1);
        int worker = Worker(w);
        w.ProcessTick([new GatherCommand(1, [worker], clicked)], 1);
        Assert.Equal(clicked, w.Units[worker].GatheringResourceId);
        Assert.NotEqual(front, w.Units[worker].GatheringResourceId);
        Assert.NotEqual(other, w.Units[worker].GatheringResourceId);
        Assert.Equal(1, w.Units[worker].GatherWorksiteId);
    }

    [Theory, MemberData(nameof(ResourceCases))]
    public void ExhaustedSiteDepositsRemainderThenIdlesWithoutTakingOtherSite(ResourceType type, bool grid)
    {
        var w = World(grid);
        Camp(w);
        int gone = Source(w, type, -16, 1, 0), other = Source(w, type, 10, 2);
        float edge = w.Data.Buildings["town_center"].FootprintZ * 0.5f + 1;
        int worker = Worker(w, 0, edge);
        w.Units[worker] = w.Units[worker] with { GatheringResourceId = gone, GatherWorksiteId = 1,
            GatherType = type, GatherAnchor = new(-16, 0, 0), CarriedAmount = 5, CarriedResourceType = type };
        w.ProcessTick([], 1);
        Assert.Null(w.Units[worker].GatheringResourceId);
        Assert.Equal(UnitBehavior.Idle, w.Units[worker].Behavior);
        Assert.Equal(0, w.Units[worker].GatherWorksiteId);
        Assert.Equal(0, w.Units[worker].CarriedAmount);
        var pile = w.Stockpiles[1];
        Assert.Equal(5, type switch { ResourceType.Wood => pile.Wood, ResourceType.Food => pile.Food,
            ResourceType.Gold => pile.Gold, _ => pile.Stone });
        Assert.Equal(100, w.Resources[other].Amount);
    }

    [Fact]
    public void TemporaryBlockedSiteWaitsAndResumesAfterWallRemovalWithoutChangingSite()
    {
        var w = World();
        w.WalkGrid!.SetBlocked(0, 0, 1, 40);
        int a = Source(w, ResourceType.Wood, 8, 1), b = Source(w, ResourceType.Wood, -12, 2);
        int worker = Worker(w, -8);
        for (int i = 0; i < 30; i++) w.ProcessTick(i == 0 ? [new GatherCommand(1, [worker], a)] : [], 1);
        Assert.Equal(a, w.Units[worker].GatheringResourceId);
        Assert.True(w.Units[worker].GatherNeedsSearch);
        Assert.Equal(UnitBehavior.Idle, w.Units[worker].Behavior);
        w.WalkGrid.ClearBlocked(0, 0, 1, 40);
        for (int i = 0; i < 30; i++) w.ProcessTick([], 1);
        Assert.False(w.Units[worker].GatherNeedsSearch);
        Assert.Equal(a, w.Units[worker].GatheringResourceId);
        Assert.Equal(1, w.Units[worker].GatherWorksiteId);
        Assert.Equal(100, w.Resources[b].Amount);
        Assert.Equal(UnitBehavior.Moving, w.Units[worker].Behavior);
    }

    [Fact]
    public void LegacyMembershipSurvivesRemovalOfConnectingTreeAndSaveLoad()
    {
        var w = World(false);
        int left = Source(w, ResourceType.Wood, 2, 0), bridge = Source(w, ResourceType.Wood, 4, 0);
        int right = Source(w, ResourceType.Wood, 6, 0);
        int worker = Worker(w);
        w.ProcessTick([new GatherCommand(1, [worker], right)], 1);
        int site = w.Units[worker].GatherWorksiteId;
        Assert.True(site < 0);
        Assert.Equal(site, w.Resources[right].WorksiteId);
        w.Resources[left] = w.Resources[left] with { Amount = 0 };
        w.Resources[bridge] = w.Resources[bridge] with { Amount = 0 };
        w.ProcessTick([], 1);
        var snapshot = SaveSystem.FromJson(SaveSystem.ToJson(w.Capture(1)));
        var copy = World(false);
        copy.Restore(snapshot);
        // SaveSystem intentionally rounds floats to four decimals. Compare two
        // resumes of that same on-disk state, not unrounded in-memory positions.
        w.Restore(snapshot);
        Assert.Equal(w.ComputeStateHash(), copy.ComputeStateHash());
        for (int i = 0; i < 30; i++)
        {
            w.ProcessTick([], 1);
            copy.ProcessTick([], 1);
            Assert.Equal(w.ComputeStateHash(), copy.ComputeStateHash());
        }
        Assert.Equal(site, copy.Units[worker].GatherWorksiteId);
        Assert.Equal(right, copy.Units[worker].GatheringResourceId);
    }

    [Fact]
    public void AnUnreachableNearbyCampLosesToAReachableCamp()
    {
        var w = World();
        int near = Camp(w, 8), far = Camp(w, -18);
        w.WalkGrid!.SetBlocked(0, 0, 1, 40);
        int source = Source(w, ResourceType.Wood, -30, 1), worker = Worker(w, -4);
        w.Units[worker] = w.Units[worker] with { GatheringResourceId = source, GatherWorksiteId = 1,
            GatherType = ResourceType.Wood, CarriedAmount = 10, CarriedResourceType = ResourceType.Wood };
        w.ProcessTick([], 1);
        Assert.Equal(far, w.Units[worker].GatherDropOffId);
        Assert.NotEqual(near, w.Units[worker].GatherDropOffId);
        Assert.True(w.Units[worker].TargetPosition.X < 0);
    }

    [Fact]
    public void DestroyingSelectedCampReplansWithoutChangingResourceSite()
    {
        var w = World();
        int near = Camp(w, 0), far = Camp(w, -20);
        int source = Source(w, ResourceType.Wood, 20, 1), worker = Worker(w, 12);
        w.Units[worker] = w.Units[worker] with { GatheringResourceId = source, GatherWorksiteId = 1,
            GatherType = ResourceType.Wood, CarriedAmount = 10, CarriedResourceType = ResourceType.Wood };
        w.ProcessTick([], 1);
        Assert.Equal(near, w.Units[worker].GatherDropOffId);
        w.Buildings[near] = w.Buildings[near] with { Status = BuildingStatus.Destroyed };
        w.WalkGrid!.ClearEntity(near);
        w.ProcessTick([], 1);
        Assert.Equal(far, w.Units[worker].GatherDropOffId);
        Assert.Equal(1, w.Units[worker].GatherWorksiteId);
    }

    [Fact]
    public void SearchBudgetDefersCommandsWithoutLosingAssignmentsAndDrainsNextTicks()
    {
        var w = World();
        int source = Source(w, ResourceType.Gold, 20, 1);
        int[] workers = Enumerable.Range(0, 40).Select(i => Worker(w, -10, -12 + i * 0.6f)).ToArray();
        for (int tick = 0; tick < 8; tick++)
        {
            w.ProcessTick(tick == 0 ? [new GatherCommand(1, workers, source)] : [], 1);
            Assert.InRange(w.Gathering.Searches, 0, GatheringPlanner.MaxSearchesPerTick);
            Assert.InRange(w.Gathering.Visits, 0, GatheringPlanner.MaxVisitsPerTick);
            Assert.All(workers, id => Assert.Equal(1, w.Units[id].GatherWorksiteId));
            if (tick == 0) Assert.Contains(workers, id => w.Units[id].GatherNeedsSearch);
        }
        Assert.All(workers, id => Assert.False(w.Units[id].GatherNeedsSearch));
    }

    [Fact]
    public void SoftReservationsSpreadWorkPointsWithinOneSite()
    {
        var planner = new GatheringPlanner();
        planner.BeginTick(1, []);
        var grid = WalkabilityGrid.OpenFlat(24);
        var node = new ResourceNodeState { ResourceId = 1, WorksiteId = 1, Type = ResourceType.Wood,
            Position = new(10, 0, 0), Amount = 100 };
        var a = new UnitState { UnitId = 1, AgentRadius = 0.4f };
        var b = a with { UnitId = 2 };
        Assert.NotNull(planner.Find([node], a, node.Type, grid, out var pa, out _));
        Assert.NotNull(planner.Find([node], b, node.Type, grid, out var pb, out _));
        Assert.True(SimVec3.DistanceXZ(pa, pb) > 0.8f);
    }

    [Fact]
    public void BoundedSearchDistinguishesDeferredFromEmptyAndUnreachable()
    {
        var node = new ResourceNodeState { ResourceId = 1, Type = ResourceType.Gold, Amount = 1, Position = new(10, 0, 0) };
        var grid = WalkabilityGrid.OpenFlat(20);
        Assert.Null(ResourceSearch.Find([node], new(), node.Type, node.Position, 0, null, grid,
            out _, out var limited, out int visits, maxVisits: 0));
        Assert.Equal(ResourceSearchStatus.Deferred, limited);
        Assert.Equal(0, visits);
        ResourceSearch.Find([], new(), node.Type, node.Position, 0, null, grid, out _, out var empty, out _);
        Assert.Equal(ResourceSearchStatus.Empty, empty);
        grid.SetBlocked(10, 0, 5, 5);
        ResourceSearch.Find([node], new(), node.Type, node.Position, 0, null, grid, out _, out var blocked, out _);
        Assert.Equal(ResourceSearchStatus.Unreachable, blocked);
    }

    [Fact]
    public void NewGatherAndStopOrdersReplaceOrClearOldWorksiteAndRetry()
    {
        var w = World();
        int a = Source(w, ResourceType.Wood, -18, 1), b = Source(w, ResourceType.Wood, 18, 2);
        int worker = Worker(w);
        w.ProcessTick([new GatherCommand(1, [worker], a)], 1);
        w.Units[worker] = w.Units[worker] with { GatherRetryTick = 9999, GatherNeedsSearch = true, GatherDropOffId = 77 };
        w.ProcessTick([new GatherCommand(1, [worker], b)], 1);
        Assert.Equal(2, w.Units[worker].GatherWorksiteId);
        Assert.Equal(b, w.Units[worker].GatheringResourceId);
        Assert.Equal(0, w.Units[worker].GatherRetryTick);
        Assert.Null(w.Units[worker].GatherDropOffId);
        w.ProcessTick([new StopCommand(1, [worker])], 1);
        Assert.Equal(0, w.Units[worker].GatherWorksiteId);
        Assert.Null(w.Units[worker].GatheringResourceId);
        Assert.False(w.Units[worker].GatherNeedsSearch);
    }

    [Fact]
    public void ReleasingADeadGathererDoesNotChangeItsDeathState()
    {
        var w = World(false);
        int source = Source(w, ResourceType.Wood, 2, 1), worker = Worker(w);
        w.Units[worker] = w.Units[worker] with { Behavior = UnitBehavior.Dead, CurrentHp = 0,
            GatheringResourceId = source, GatherWorksiteId = 1, GatherNeedsSearch = true };
        ResourceSystem.Advance(w.Units, w.Resources, w.Buildings, w.Stockpiles, w.Data, new(),
            new HashSet<int>(), new HashSet<int>(), new HashSet<int>(), new HashSet<int>());
        Assert.Equal(UnitBehavior.Dead, w.Units[worker].Behavior);
        Assert.Null(w.Units[worker].GatheringResourceId);
        Assert.Equal(0, w.Units[worker].GatherWorksiteId);
    }

    [Fact]
    public void GeneratedPatchesAndFoodCategoriesRemainSeparateThroughMapRoundtrip()
    {
        var data = Data();
        Assert.True(MapGenerator.TryGenerate(42, 256, data, out var map, out var errors), string.Join(";", errors));
        Assert.All(map.Resources, r => Assert.True(r.WorksiteId > 0));
        Assert.True(MapLoader.TryLoad(MapLoader.ToJson(map), data, out var loaded, out errors), string.Join(";", errors));
        Assert.Equal(map.Resources, loaded.Resources);
        foreach (var group in map.Resources.GroupBy(n => n.WorksiteId))
        {
            Assert.Single(group.Select(n => n.Type).Distinct());
            if (group.First().Type == "food") Assert.Single(group.Select(n => n.Amount).Distinct());
        }
        var town = map.Buildings.First().Position;
        var wood = map.Resources.Where(r => r.Type == "wood" && SimVec3.DistanceXZ(r.Position, town) < 60);
        Assert.Equal(3, wood.Select(r => r.WorksiteId).Distinct().Count());
    }
}

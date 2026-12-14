using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class ResourceSearchTests
{
    private static UnitState Worker(float x = 0, float z = 0) => new()
    {
        Position = new SimVec3(x, 0, z), AgentRadius = 0.4f,
        UnitId = 1, PlayerId = 1, UnitType = "villager",
    };
    private static ResourceNodeState Node(int id, ResourceType type, float x, float z, float size = 1) => new()
    {
        ResourceId = id, Type = type, Position = new SimVec3(x, 0, z), Amount = 100,
        FootprintX = size, FootprintZ = size,
    };

    [Theory]
    [InlineData(ResourceType.Wood)]
    [InlineData(ResourceType.Food)]
    [InlineData(ResourceType.Gold)]
    [InlineData(ResourceType.Stone)]
    public void RetargetSearchCrossesOldFourPointFiveRadiusAndKeepsType(ResourceType type)
    {
        var grid = WalkabilityGrid.OpenFlat(64);
        var wanted = Node(20, type, 28, 0);
        var wrongType = Node(10, type == ResourceType.Wood ? ResourceType.Gold : ResourceType.Wood, 1, 0);
        var outside = Node(30, type, 56, 0);
        var found = ResourceSearch.Find([wrongType, outside, wanted], Worker(), type, SimVec3.Zero,
            ResourceSearch.RetargetRadius, null, grid, out var approach);
        Assert.Equal(wanted, found);
        Assert.True(grid.IsWalkable(approach));
        Assert.InRange(ResourceSystem.DistanceToFootprint(approach, wanted.Position, 1, 1), 0, ResourceSystem.InteractionRadius);
    }

    [Theory]
    [InlineData(ResourceType.Wood)]
    [InlineData(ResourceType.Food)]
    [InlineData(ResourceType.Gold)]
    [InlineData(ResourceType.Stone)]
    public void RetargetRanksTravelFromTheWorkerInsteadOfDistanceFromTheLastNode(ResourceType type)
    {
        var nearOldNode = Node(1, type, 2, 0);
        var nearWorker = Node(2, type, 19, 0);
        Assert.Equal(nearWorker, ResourceSearch.Find([nearOldNode, nearWorker], Worker(20), type,
            SimVec3.Zero, ResourceSearch.RetargetRadius, null, WalkabilityGrid.OpenFlat(64), out _));
    }

    [Theory]
    [InlineData(ResourceType.Wood)]
    [InlineData(ResourceType.Food)]
    [InlineData(ResourceType.Gold)]
    [InlineData(ResourceType.Stone)]
    public void SearchSkipsAnUnreachableNearNodeBehindASealedWall(ResourceType type)
    {
        var grid = WalkabilityGrid.OpenFlat(40);
        grid.SetBlocked(0, 0, 1, 40);
        var blocked = Node(1, type, 4, 0);
        var accessible = Node(2, type, -12, 0);
        var found = ResourceSearch.Find([blocked, accessible], Worker(-4), type, SimVec3.Zero,
            ResourceSearch.RetargetRadius, null, grid, out var approach);
        Assert.Equal(accessible, found);
        Assert.True(approach.X < -1);
        Assert.NotNull(GridPathfinder.Search(grid, Worker(-4).Position, approach, 0.4f));
    }

    [Fact]
    public void ReachableTravelWinsOverGeometricalDistanceAroundAWall()
    {
        var grid = WalkabilityGrid.OpenFlat(40);
        grid.SetBlocked(0, 0, 1, 16);
        var geometricallyNear = Node(1, ResourceType.Wood, 4, 0);
        var shortRoute = Node(2, ResourceType.Wood, -15, 0);
        Assert.Equal(shortRoute, ResourceSearch.Find([geometricallyNear, shortRoute], Worker(-4), ResourceType.Wood,
            SimVec3.Zero, 48, null, grid, out _));
    }

    [Fact]
    public void DenseForestSelectionChoosesTheAccessibleFrontInsteadOfItsBuriedCenter()
    {
        var grid = WalkabilityGrid.OpenFlat(40);
        var nodes = new List<ResourceNodeState>();
        int id = 1;
        for (int z = -10; z <= 10; z += 2)
            for (int x = 0; x <= 20; x += 2)
            {
                var node = Node(id++, ResourceType.Wood, x, z);
                nodes.Add(node);
                grid.SetEntityBlocked(node.ResourceId, node.Position, 0.5f, 0.5f);
            }
        var found = ResourceSearch.Find(nodes, Worker(-10), ResourceType.Wood, new SimVec3(12, 0, 0),
            ResourceSearch.SelectionRadius, null, grid, out var approach);
        Assert.NotNull(found);
        Assert.Equal(0f, found!.Position.X);
        Assert.True(approach.X < 0);
        Assert.NotNull(GridPathfinder.Search(grid, Worker(-10).Position, approach, 0.4f));
    }

    [Fact]
    public void LargeMineUsesItsFootprintAndSearchAcceptsInfiniteSources()
    {
        var mine = Node(1, ResourceType.Gold, 10, 0, 8) with { Amount = -1 };
        var grid = WalkabilityGrid.OpenFlat(32);
        grid.SetEntityBlocked(1, mine.Position, 4, 4);
        Assert.Equal(mine, ResourceSearch.Find([mine], Worker(), ResourceType.Gold, mine.Position, 0, null, grid, out var approach));
        Assert.InRange(ResourceSystem.DistanceToFootprint(approach, mine.Position, 8, 8), 0, 1.85f);
        Assert.True(grid.IsWalkable(approach));
    }

    [Fact]
    public void NoReachableWorkPointDoesNotFallBackToAnUnrelatedWalkableCell()
    {
        var grid = WalkabilityGrid.OpenFlat(32);
        grid.SetBlocked(10, 0, 5, 5);
        Assert.Null(ResourceSearch.Find([Node(1, ResourceType.Stone, 10, 0)], Worker(), ResourceType.Stone,
            SimVec3.Zero, 48, null, grid, out _));
    }

    [Fact]
    public void AWorkerCannotGatherThroughAnInterveningWallInsideItsInteractionRadius()
    {
        var grid = WalkabilityGrid.OpenFlat(16, 0.25f);
        grid.SetBlocked(0, 0, 0.125f, 8);
        Assert.False(ResourceSearch.CanInteract(grid, new SimVec3(-0.5f, 0, 0), new SimVec3(1.25f, 0, 0), 1, 1));
    }

    [Fact]
    public void EqualSearchesAreDeterministicRegardlessOfDictionaryInsertionOrder()
    {
        var a = Node(2, ResourceType.Food, 10, 3);
        var b = Node(1, ResourceType.Food, 10, -3);
        var grid = WalkabilityGrid.OpenFlat(32);
        var first = ResourceSearch.Find([a, b], Worker(), ResourceType.Food, SimVec3.Zero, 48, null, grid, out var point);
        var second = ResourceSearch.Find([b, a], Worker(), ResourceType.Food, SimVec3.Zero, 48, null, grid, out var other);
        Assert.Equal(first, second);
        Assert.Equal(point, other);
    }

    [Theory]
    [InlineData(ResourceType.Wood)]
    [InlineData(ResourceType.Food)]
    [InlineData(ResourceType.Gold)]
    [InlineData(ResourceType.Stone)]
    public void ExplicitGatherCommandPrefersTheClickedReachableSourceOverTheNearSide(ResourceType type)
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        data.LoadUnit("villager", File.ReadAllText(Path.Combine(root, "units/villager.json")));
        var grid = WalkabilityGrid.OpenFlat(64);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var world = new WorldSimulation(paths) { Data = data, WalkGrid = grid };
        int near = world.SpawnResource(Node(0, type, 6, 0) with { WorksiteId = 1 });
        int far = world.SpawnResource(Node(0, type, 20, 0) with { WorksiteId = 1 });
        int worker = world.SpawnUnit(data.CreateUnitState("villager", 1, SimVec3.Zero));
        world.ProcessTick([new GatherCommand(1, [worker], far)], 1);
        Assert.Equal(far, world.Units[worker].GatheringResourceId);
        Assert.NotEqual(near, world.Units[worker].GatheringResourceId);
    }

    [Theory]
    [InlineData(ResourceType.Wood)]
    [InlineData(ResourceType.Food)]
    [InlineData(ResourceType.Gold)]
    [InlineData(ResourceType.Stone)]
    public void LegacyWorksiteAssignmentContinuesBeyondTheOldRadiusWithoutLosingCargo(ResourceType type)
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        data.LoadUnit("villager", File.ReadAllText(Path.Combine(root, "units/villager.json")));
        var grid = WalkabilityGrid.OpenFlat(64);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var world = new WorldSimulation(paths) { Data = data, WalkGrid = grid };
        int first = world.SpawnResource(Node(0, type, 2, 0) with { Amount = 1, WorksiteId = 1 });
        int next = world.SpawnResource(Node(0, type, 30, 0) with { WorksiteId = 1 });
        int worker = world.SpawnUnit(data.CreateUnitState("villager", 1, SimVec3.Zero));
        // Legacy assignments have no explicit click area. Their whole-site
        // continuation remains supported, including distant surviving sources.
        world.Units[worker] = world.Units[worker] with { GatheringResourceId = first,
            GatherType = type, GatherAnchor = new(2, 0, 0), GatherWorksiteId = 1 };
        for (int tick = 0; tick < 60; tick++)
            world.ProcessTick([], 1);
        Assert.False(world.Resources.ContainsKey(first));
        Assert.Equal(next, world.Units[worker].GatheringResourceId);
        Assert.Equal(1, world.Units[worker].CarriedAmount);
        Assert.Equal(type, world.Units[worker].CarriedResourceType);
        Assert.Equal(100, world.Resources[next].Amount);
    }
}

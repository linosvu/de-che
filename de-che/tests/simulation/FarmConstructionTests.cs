using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class FarmConstructionTests
{
    [Theory]
    [InlineData("farm")]
    [InlineData("house")]
    [InlineData("town_center")]
    public void HarvestedPlotCanBeReplacedAndOnlyTheNewBuildingBlocksTheGrid(string replacement)
    {
        var world = World();
        int farm = Plot(world, food: 1);
        int worker = Worker(world, 3.6f, 0);
        Assert.True(world.WalkGrid!.IsWalkable(SimVec3.Zero));
        Assert.False(PlacementSystem.IsValid(world, SimVec3.Zero, "house", 1));
        world.ProcessTick([new GatherCommand(1, [worker], 0, farm)], 1);
        Assert.Equal(0, world.Buildings[farm].FoodRemaining);
        Assert.True(world.WalkGrid.IsWalkable(SimVec3.Zero));
        // Move the worker outside even the largest replacement footprint.
        world.Units[worker] = world.Units[worker] with { Position = new(15, 0, 0), TargetPosition = new(15, 0, 0) };
        Assert.True(PlacementSystem.IsValid(world, SimVec3.Zero, replacement, 1));
        var diff = world.ProcessTick([new BuildCommand(1, [worker], replacement, SimVec3.Zero)], 1);
        Assert.DoesNotContain(diff.Alerts, a => a.Type == AlertEventType.Error);
        Assert.False(world.Buildings.ContainsKey(farm));
        Assert.Contains(farm, diff.RemovedBuildingIds);
        var next = Assert.Single(world.Buildings.Values);
        Assert.Equal(replacement, next.BuildingType);
        Assert.Equal(replacement == "farm", world.WalkGrid.IsWalkable(SimVec3.Zero));
        Assert.False(PlacementSystem.IsValid(world, SimVec3.Zero, "house", 1));
        if (replacement == "farm") Assert.Equal(250, next.FoodRemaining);
        // Removing the new foundation must not leave an old invisible blocker.
        world.Buildings[next.BuildingId] = next with { CurrentHp = 0 };
        world.ProcessTick([], 1);
        Assert.True(world.WalkGrid.IsWalkable(SimVec3.Zero));
    }

    [Fact]
    public void RestoredEmptyPlotIsBuildableButLiveFieldsAndTerrainStillBlockPlacement()
    {
        var world = World();
        int empty = Plot(world, food: 0);
        world.Restore(SaveSystem.FromJson(SaveSystem.ToJson(world.Capture(1))));
        Assert.True(PlacementSystem.IsValid(world, SimVec3.Zero, "house", 1));
        Assert.True(world.WalkGrid!.IsWalkable(SimVec3.Zero));
        world.WalkGrid.SetBlocked(0, 0, .1f, .1f);
        Assert.False(PlacementSystem.IsValid(world, SimVec3.Zero, "house", 1));
        world.WalkGrid.ClearBlocked(0, 0, .1f, .1f);
        world.Buildings.Remove(empty);
        Plot(world, food: 1);
        Assert.False(PlacementSystem.IsValid(world, SimVec3.Zero, "house", 1));
    }

    [Fact]
    public void UnaffordableReplacementKeepsTheOldDirtPlot()
    {
        var world = World();
        int empty = Plot(world, food: 0);
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        var diff = world.ProcessTick([new BuildCommand(1, [], "farm", SimVec3.Zero)], 1);
        Assert.Contains(diff.Alerts, a => a.Type == AlertEventType.Error);
        Assert.True(world.Buildings.ContainsKey(empty));
        Assert.Empty(diff.RemovedBuildingIds);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 3)]
    [InlineData(3, 3)]
    [InlineData(5, 2)]
    public void BuildsTheWholeBatchThenWorksEveryNewField(int workerCount, int farmCount)
    {
        var world = World(dropOff: true);
        int[] workers = Enumerable.Range(0, workerCount).Select(i => Worker(world, -7, i * 1.2f)).ToArray();
        var orders = Enumerable.Range(0, farmCount).Select(i => (IGameCommand)new BuildCommand(
            1, workers, "farm", new(i * 8, 0, 0), Append: true)).ToArray();
        var first = world.ProcessTick(orders, 1);
        Assert.DoesNotContain(first.Alerts, a => a.Type == AlertEventType.Error);
        int[] farms = world.Buildings.Values.Where(b => b.BuildingType == "farm").Select(b => b.BuildingId).ToArray();
        Assert.Equal(farmCount, farms.Length);
        bool spreadOut = false;
        bool finished = false;
        for (int tick = 0; tick < 5000; tick++)
        {
            world.ProcessTick([], 1);
            bool building = farms.Any(id => world.Buildings[id].Status != BuildingStatus.Complete);
            if (building)
            {
                Assert.All(farms, id => Assert.Equal(250, world.Buildings[id].FoodRemaining));
                Assert.All(workers, id => Assert.Null(world.Units[id].GatheringBuildingId));
            }
            else
            {
                int targets = workers.Select(id => world.Units[id].GatheringBuildingId).Where(id => id.HasValue).Distinct().Count();
                spreadOut |= targets == Math.Min(workerCount, farmCount);
            }
            if (farms.All(id => world.Buildings[id].FoodRemaining == 0)
                && workers.All(id => world.Units[id].CarriedAmount == 0))
            {
                finished = true;
                break;
            }
        }
        Assert.True(spreadOut, "Builders should spread over available fields after building the batch.");
        Assert.True(finished, "All fields should be harvested without further commands.");
        Assert.Equal(250 * farmCount, world.Stockpiles[1].Food);
        Assert.All(workers, id => Assert.Null(world.Units[id].FarmWorkOrder));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SaveLoadKeepsTheBuildAndHarvestOrder(bool afterConstruction)
    {
        var world = World(dropOff: true);
        int worker = Worker(world, -7, 0);
        world.ProcessTick([new BuildCommand(1, [worker], "farm", SimVec3.Zero, Append: true),
            new BuildCommand(1, [worker], "farm", new(8, 0, 0), Append: true)], 1);
        if (afterConstruction)
            for (int i = 0; i < 1400 && world.Buildings.Values.Any(b => b.Status != BuildingStatus.Complete); i++)
                world.ProcessTick([], 1);
        else
            for (int i = 0; i < 50; i++) world.ProcessTick([], 1);
        var resumed = World();
        resumed.Restore(SaveSystem.FromJson(SaveSystem.ToJson(world.Capture(1))));
        Assert.Equal(world.Units[worker].FarmWorkOrder, resumed.Units[worker].FarmWorkOrder);
        for (int i = 0; i < 3000; i++) resumed.ProcessTick([], 1);
        Assert.All(resumed.Buildings.Values.Where(b => b.BuildingType == "farm"), b => Assert.Equal(0, b.FoodRemaining));
        Assert.Equal(500, resumed.Stockpiles[1].Food);
        Assert.Null(resumed.Units[worker].FarmWorkOrder);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitMoveOrStopCancelsTheAutomaticFarmOrder(bool move)
    {
        var world = World();
        int worker = Worker(world, -7, 0);
        world.ProcessTick([new BuildCommand(1, [worker], "farm", SimVec3.Zero)], 1);
        Assert.NotNull(world.Units[worker].FarmWorkOrder);
        world.ProcessTick([move ? new MoveCommand(1, [worker], new(-12, 0, -12)) : new StopCommand(1, [worker])], 1);
        for (int i = 0; i < 800; i++) world.ProcessTick([], 1);
        Assert.Null(world.Units[worker].FarmWorkOrder);
        Assert.Null(world.Units[worker].GatheringBuildingId);
        Assert.Equal(0, world.Stockpiles[1].Food);
    }

    [Fact]
    public void AddingAFieldWhileFarmingBuildsItThenFinishesBothFields()
    {
        var world = World(dropOff: true);
        int worker = Worker(world, -7, 0);
        world.ProcessTick([new BuildCommand(1, [worker], "farm", SimVec3.Zero)], 1);
        for (int i = 0; i < 600 && world.Stockpiles[1].Food == 0; i++) world.ProcessTick([], 1);
        Assert.True(world.Stockpiles[1].Food > 0);
        world.ProcessTick([new BuildCommand(1, [worker], "farm", new(8, 0, 0), Append: true)], 1);
        Assert.Equal(2, world.Units[worker].FarmWorkOrder!.Length);
        for (int i = 0; i < 6000; i++) world.ProcessTick([], 1);
        Assert.Equal(500, world.Stockpiles[1].Food);
        Assert.All(world.Buildings.Values.Where(b => b.BuildingType == "farm"), b => Assert.Equal(0, b.FoodRemaining));
    }

    [Fact]
    public void AnUnfinishedFarmResumedByABuilderIsHarvestedOnCompletion()
    {
        var world = World(dropOff: true);
        world.ProcessTick([new BuildCommand(1, [], "farm", SimVec3.Zero)], 1);
        int farm = Assert.Single(world.Buildings.Values, b => b.BuildingType == "farm").BuildingId;
        int worker = Worker(world, -7, 0);
        world.ProcessTick([new RepairCommand(1, [worker], farm)], 1);
        for (int i = 0; i < 3000; i++) world.ProcessTick([], 1);
        Assert.Equal(BuildingStatus.Complete, world.Buildings[farm].Status);
        Assert.Equal(250, world.Stockpiles[1].Food);
    }

    [Fact]
    public void DestroyedFoundationDoesNotStrandTheHarvestOrder()
    {
        var world = World(dropOff: true);
        int worker = Worker(world, -7, 0);
        world.ProcessTick([new BuildCommand(1, [worker], "farm", SimVec3.Zero, Append: true),
            new BuildCommand(1, [worker], "farm", new(8, 0, 0), Append: true)], 1);
        int cancelled = world.Buildings.Keys.Last();
        world.Buildings[cancelled] = world.Buildings[cancelled] with { CurrentHp = 0 };
        for (int i = 0; i < 3000; i++) world.ProcessTick([], 1);
        Assert.False(world.Buildings.ContainsKey(cancelled));
        Assert.Equal(250, world.Stockpiles[1].Food);
        Assert.Null(world.Units[worker].FarmWorkOrder);
    }

    [Fact]
    public void GroupHarvestUsesClickedFieldThenOneWorkerPerNearbyFreeField()
    {
        var world = World(dropOff: true);
        int first = Plot(world, 25);
        int second = world.SpawnBuilding(world.Buildings[first] with { Position = new(8, 0, 0) });
        int third = world.SpawnBuilding(world.Buildings[first] with { Position = new(-8, 0, 0) });
        int[] workers = Enumerable.Range(0, 4).Select(i => Worker(world, i, 5)).ToArray();
        world.ProcessTick([new GatherCommand(1, workers, 0, first, Distribute: true)], 1);
        var assigned = workers.Select(id => world.Units[id].GatheringBuildingId).Where(id => id.HasValue).ToArray();
        Assert.Equal(3, assigned.Length);
        Assert.Equal(3, assigned.Distinct().Count());
        Assert.Equal(first, world.Units[workers[0]].GatheringBuildingId);
        Assert.Null(world.Units[workers[3]].GatheringBuildingId);
        for (int i = 0; i < 4000 && world.Stockpiles[1].Food < 75; i++) world.ProcessTick([], 1);
        Assert.Equal(75, world.Stockpiles[1].Food);
        Assert.All(new[] { first, second, third }, id => Assert.Equal(0, world.Buildings[id].FoodRemaining));
    }

    [Fact]
    public void GroupHarvestPreservesOccupiedFarmsAndRejectsUnavailableNeighbors()
    {
        var world = World();
        int first = Plot(world, 250);
        int occupied = world.SpawnBuilding(world.Buildings[first] with { Position = new(8, 0, 0) });
        world.SpawnBuilding(world.Buildings[first] with { PlayerId = 2, Position = new(-8, 0, 0) });
        world.SpawnBuilding(world.Buildings[first] with { FoodRemaining = 0, Position = new(0, 0, 8) });
        world.SpawnBuilding(world.Buildings[first] with { Status = BuildingStatus.UnderConstruction, Position = new(0, 0, -8) });
        world.SpawnBuilding(world.Buildings[first] with { CurrentHp = 200, Position = new(8, 0, 8) });
        world.SpawnBuilding(world.Buildings[first] with { Position = new(40, 0, 0) });
        int farmer = Worker(world, 10, 0);
        world.ProcessTick([new GatherCommand(1, [farmer], 0, occupied)], 1);
        int firstWorker = Worker(world, 0, 5);
        int surplus = Worker(world, 1, 5);
        world.ProcessTick([new GatherCommand(1, [firstWorker, surplus, farmer], 0, first, Distribute: true)], 1);
        Assert.Equal(first, world.Units[firstWorker].GatheringBuildingId);
        Assert.Null(world.Units[surplus].GatheringBuildingId);
        Assert.Equal(occupied, world.Units[farmer].GatheringBuildingId);
        // The clicked field now has an owner; a new command cannot displace it.
        world.ProcessTick([new GatherCommand(1, [surplus], 0, first, Distribute: true)], 1);
        Assert.Null(world.Units[surplus].GatheringBuildingId);
    }

    [Fact]
    public void SingleWorkerPrioritizesClickedFieldAndStopCancelsAssignment()
    {
        var world = World();
        int first = Plot(world, 250);
        int clicked = world.SpawnBuilding(world.Buildings[first] with { Position = new(8, 0, 0) });
        int worker = Worker(world, 0, 5);
        world.ProcessTick([new GatherCommand(1, [worker], 0, clicked, Distribute: true)], 1);
        Assert.Equal(clicked, world.Units[worker].GatheringBuildingId);
        world.ProcessTick([new StopCommand(1, [worker])], 1);
        Assert.Null(world.Units[worker].GatheringBuildingId);
        Assert.Null(world.Units[worker].FarmWorkOrder);
    }

    private static int Plot(WorldSimulation world, int food) => world.SpawnBuilding(new BuildingState
    {
        PlayerId = 1, BuildingType = "farm", Status = BuildingStatus.Complete,
        CurrentHp = 480, MaxHp = 480, FoodRemaining = food,
    });
    private static int Worker(WorldSimulation world, float x, float z) =>
        world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new(x, 0, z)));
    private static WorldSimulation World(bool dropOff = false)
    {
        var data = new DataRegistry();
        string dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        data.LoadUnit("villager", File.ReadAllText(Path.Combine(dir, "units/villager.json")));
        foreach (string kind in new[] { "farm", "house", "town_center", "mill" })
            data.LoadBuilding(kind, File.ReadAllText(Path.Combine(dir, $"buildings/{kind}.json")));
        Assert.Empty(data.Errors);
        var grid = WalkabilityGrid.OpenFlat(64);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var world = new WorldSimulation(paths) { Data = data, Paths = paths, WalkGrid = grid };
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 1000, Stone = 1000 };
        if (dropOff)
            world.SpawnBuilding(new BuildingState { PlayerId = 1, BuildingType = "mill", Position = new(8, 0, -7),
                Status = BuildingStatus.Complete, CurrentHp = 600, MaxHp = 600 });
        return world;
    }
}

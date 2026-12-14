using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class GatherRelocationTests
{
    private static WorldSimulation Create(bool grid = true)
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        data.LoadUnit("villager", File.ReadAllText(Path.Combine(root, "units/villager.json")));
        foreach (string file in Directory.GetFiles(Path.Combine(root, "buildings"), "*.json"))
            data.LoadBuilding(file, File.ReadAllText(file));
        var terrain = grid ? WalkabilityGrid.OpenFlat(64) : null;
        IPathService paths = terrain is null ? new StraightLinePathService()
            : new GridBackedPathService(new StraightLinePathService(), terrain);
        var world = new WorldSimulation(paths) { Data = data, WalkGrid = terrain };
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        return world;
    }

    private static int Node(WorldSimulation w, ResourceType type, float x, int site = 1, int amount = 100) =>
        w.SpawnResource(new ResourceNodeState { Type = type, Position = new(x, 0, 0), WorksiteId = site, Amount = amount });
    private static int Worker(WorldSimulation w, int cargo = 0, ResourceType type = ResourceType.Wood) =>
        w.SpawnUnit(w.Data.CreateUnitState("villager", 1, SimVec3.Zero) with
            { CarriedAmount = cargo, CarriedResourceType = cargo > 0 ? type : null });
    private static int Camp(WorldSimulation w, float x, ResourceType type = ResourceType.Wood) =>
        w.SpawnBuilding(new BuildingState { PlayerId = 1,
            BuildingType = type == ResourceType.Wood ? "lumber_camp" : type == ResourceType.Food ? "mill" : "mining_camp",
            Position = new(x, 0, 6), Status = BuildingStatus.Complete, MaxHp = 600, CurrentHp = 600 });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClickingBDistantInTheSameSiteDoesNotSelectANextToTheWorker(bool grid)
    {
        var w = Create(grid);
        int a = Node(w, ResourceType.Wood, 2), b = Node(w, ResourceType.Wood, 28);
        int worker = Worker(w);
        w.ProcessTick([new GatherCommand(1, [worker], b)], 1);
        Assert.Equal(b, w.Units[worker].GatheringResourceId);
        Assert.True(w.Units[worker].TargetPosition.X > 20);
        Assert.Equal(100, w.Resources[a].Amount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(10)]
    public void RelocatingWithAnyLoadTravelsToBThenDepositsAtBCamp(int cargo)
    {
        var w = Create();
        int a = Node(w, ResourceType.Wood, 2), b = Node(w, ResourceType.Wood, 28);
        int campA = Camp(w, 0), campB = Camp(w, 27.2f);
        int worker = Worker(w, cargo);
        bool arrivedB = false, depositedB = false;
        for (int tick = 0; tick < 1300 && !depositedB; tick++)
        {
            var before = w.Units[worker];
            int paid = w.Stockpiles[1].Wood;
            w.ProcessTick(tick == 0 ? [new GatherCommand(1, [worker], b)] : [], 1);
            if (before.Position.X > 23) arrivedB = true;
            Assert.Equal(100, w.Resources[a].Amount);
            Assert.Equal(b, w.Units[worker].GatheringResourceId);
            if (!arrivedB) Assert.Equal(0, w.Stockpiles[1].Wood);
            if (w.Units[worker].GatherDropOffId is int drop) Assert.Equal(campB, drop);
            if (w.Stockpiles[1].Wood > paid)
            {
                depositedB = true;
                Assert.InRange(ResourceSystem.DistanceToFootprint(before.Position, w.Buildings[campB].Position, 4, 4), 0, 1.0001f);
                Assert.True(SimVec3.DistanceXZ(before.Position, w.Buildings[campA].Position) > 20);
            }
        }
        Assert.True(arrivedB && depositedB);
    }

    [Fact]
    public void DepletedClickedTreeWhileWorkerTravelsKeepsTheDestinationArea()
    {
        var w = Create();
        int a = Node(w, ResourceType.Wood, 2), b = Node(w, ResourceType.Wood, 28);
        int nextB = Node(w, ResourceType.Wood, 30);
        int worker = Worker(w);
        w.ProcessTick([new GatherCommand(1, [worker], b)], 1);
        w.Resources[b] = w.Resources[b] with { Amount = 0 };
        w.ProcessTick([], 1);
        Assert.Equal(nextB, w.Units[worker].GatheringResourceId);
        Assert.Equal(100, w.Resources[a].Amount);
    }

    [Fact]
    public void AnInaccessibleBDoesNotFallBackToABecauseTheyShareASite()
    {
        var w = Create();
        w.WalkGrid!.SetBlocked(15, 0, 1, 64);
        int a = Node(w, ResourceType.Wood, 2), b = Node(w, ResourceType.Wood, 30);
        int worker = Worker(w);
        for (int tick = 0; tick < 30; tick++)
            w.ProcessTick(tick == 0 ? [new GatherCommand(1, [worker], b)] : [], 1);
        Assert.Equal(b, w.Units[worker].GatheringResourceId);
        Assert.Equal(100, w.Resources[a].Amount);
        Assert.Equal(0, w.Units[worker].CarriedAmount);
    }

    [Fact]
    public void InferredConnectedForestStillHonorsTheClickedFarEnd()
    {
        var w = Create();
        int a = Node(w, ResourceType.Wood, 2, 0);
        for (int x = 4; x < 28; x += 2) Node(w, ResourceType.Wood, x, 0);
        int b = Node(w, ResourceType.Wood, 28, 0), worker = Worker(w);
        w.ProcessTick([new GatherCommand(1, [worker], b)], 1);
        Assert.Equal(w.Resources[a].WorksiteId, w.Resources[b].WorksiteId);
        Assert.Equal(b, w.Units[worker].GatheringResourceId);
        Assert.True(w.Units[worker].TargetPosition.X > 23);
        Assert.Equal(100, w.Resources[a].Amount);
    }

    [Fact]
    public void BuriedClickedTreeUsesTheNearbyBFrontInsteadOfReturningToA()
    {
        var w = Create();
        int a = Node(w, ResourceType.Wood, 2);
        int b = 0;
        for (int x = 24; x <= 32; x += 2)
            for (int z = -4; z <= 4; z += 2)
            {
                int id = w.SpawnResource(new ResourceNodeState { Type = ResourceType.Wood, WorksiteId = 1,
                    Position = new(x, 0, z), Amount = 100 });
                if (x == 28 && z == 0) b = id;
            }
        int worker = Worker(w);
        w.ProcessTick([new GatherCommand(1, [worker], b)], 1);
        Assert.NotEqual(a, w.Units[worker].GatheringResourceId);
        var selected = w.Resources[w.Units[worker].GatheringResourceId!.Value];
        Assert.True(selected.Position.X >= 24);
        Assert.True(w.Units[worker].TargetPosition.X > 20);
        Assert.Equal(100, w.Resources[a].Amount);
    }

    [Fact]
    public void DepositDoesNotEraseTheAreaWhenAnotherWorkerDepletesTheAssignedTree()
    {
        var w = Create();
        int a = Node(w, ResourceType.Wood, 2), b = Node(w, ResourceType.Wood, 28);
        int nextB = Node(w, ResourceType.Wood, 30), worker = Worker(w);
        int campB = Camp(w, 27.2f);
        w.ProcessTick([new GatherCommand(1, [worker], b)], 1);
        // Model a worker whose first trip has reached B, now full at its camp.
        var at = new SimVec3(27.2f, 0, 3.1f);
        w.Units[worker] = w.Units[worker] with { Position = at, TargetPosition = at, Behavior = UnitBehavior.Idle,
            GatherOrder = w.Units[worker].GatherOrder! with { Arriving = false },
            CarriedAmount = 10, CarriedResourceType = ResourceType.Wood, GatherDropOffId = campB };
        w.Resources[b] = w.Resources[b] with { Amount = 0 };
        w.ProcessTick([], 1);
        Assert.Equal(nextB, w.Units[worker].GatheringResourceId);
        Assert.Equal(new SimVec3(28, 0, 0), w.Units[worker].GatherOrder!.Position);
        Assert.Equal(100, w.Resources[a].Amount);
        Assert.Equal(10, w.Stockpiles[1].Wood);
    }

    [Fact]
    public void ExhaustedBDoesNotAutomaticallyWalkBackToAInTheSameSite()
    {
        var w = Create();
        int a = Node(w, ResourceType.Wood, 2), b = Node(w, ResourceType.Wood, 28);
        int worker = Worker(w);
        w.ProcessTick([new GatherCommand(1, [worker], b)], 1);
        w.Resources[b] = w.Resources[b] with { Amount = 0 };
        w.ProcessTick([], 1);
        Assert.Null(w.Units[worker].GatheringResourceId);
        Assert.Null(w.Units[worker].GatherOrder);
        Assert.Equal(UnitBehavior.Idle, w.Units[worker].Behavior);
        Assert.Equal(100, w.Resources[a].Amount);
    }

    [Fact]
    public void SaveLoadWhileRelocatingKeepsDestinationAndFullCargo()
    {
        var w = Create();
        int a = Node(w, ResourceType.Wood, 2), b = Node(w, ResourceType.Wood, 28);
        int worker = Worker(w, 10);
        Camp(w, 0);
        int campB = Camp(w, 27.2f);
        w.ProcessTick([new GatherCommand(1, [worker], b)], 1);
        var snapshot = SaveSystem.FromJson(SaveSystem.ToJson(w.Capture(1)));
        var copy = Create();
        copy.Restore(snapshot);
        w.Restore(snapshot);
        Assert.True(copy.Units[worker].GatherOrder!.Arriving);
        Assert.Equal(new SimVec3(28,0,0), copy.Units[worker].GatherOrder!.Position);
        for (int tick = 0; tick < 600; tick++)
        {
            w.ProcessTick([], 1);
            copy.ProcessTick([], 1);
            Assert.Equal(w.ComputeStateHash(), copy.ComputeStateHash());
            Assert.Equal(100, copy.Resources[a].Amount);
            if (copy.Units[worker].GatherDropOffId is int drop) Assert.Equal(campB, drop);
        }
        Assert.True(copy.Stockpiles[1].Wood >= 10);
    }

    [Fact]
    public void NewOrderReplacesOldDestinationAndStopClearsIt()
    {
        var w = Create();
        int a = Node(w, ResourceType.Wood, 2), b = Node(w, ResourceType.Wood, 28), worker = Worker(w);
        w.ProcessTick([new GatherCommand(1, [worker], b)], 1);
        w.ProcessTick([new GatherCommand(1, [worker], a)], 1);
        Assert.Equal(w.Resources[a].Position, w.Units[worker].GatherOrder!.Position);
        Assert.Equal(a, w.Units[worker].GatheringResourceId);
        w.ProcessTick([new StopCommand(1, [worker])], 1);
        Assert.Null(w.Units[worker].GatherOrder);
        Assert.Null(w.Units[worker].GatheringResourceId);
    }

    [Fact]
    public void ReassigningAWorkerAlreadyReturningToACampCancelsThatDepositLeg()
    {
        var w = Create();
        int a = Node(w, ResourceType.Wood, 2), b = Node(w, ResourceType.Wood, 28), worker = Worker(w, 10);
        int campA = Camp(w, 0);
        Camp(w, 27.2f);
        var oldTarget = new SimVec3(0,0,3.1f);
        w.Units[worker] = w.Units[worker] with { GatheringResourceId = a, GatherType = ResourceType.Wood,
            GatherWorksiteId = 1, GatherAnchor = new(2,0,0), GatherDropOffId = campA,
            Behavior = UnitBehavior.Moving, TargetPosition = oldTarget, GatherRetryTick = 99999,
            GatherOrder = new GatherOrderState(new(2,0,0), false) };
        w.ProcessTick([new GatherCommand(1,[worker],b)],1);
        Assert.Equal(b,w.Units[worker].GatheringResourceId);
        Assert.Equal(new SimVec3(28,0,0),w.Units[worker].GatherOrder!.Position);
        Assert.True(w.Units[worker].GatherOrder!.Arriving);
        Assert.Null(w.Units[worker].GatherDropOffId);
        Assert.Equal(0,w.Units[worker].GatherRetryTick);
        Assert.Equal(10,w.Units[worker].CarriedAmount);
        Assert.True(w.Units[worker].TargetPosition.X>20);
    }

    [Fact]
    public void DeferredWorkersRetainTheBOrderUntilTheirSearchBudgetIsAvailable()
    {
        var w = Create();
        int a = Node(w,ResourceType.Wood,2),b = Node(w,ResourceType.Wood,28);
        int[] workers = Enumerable.Range(0,30).Select(i =>
            w.SpawnUnit(w.Data.CreateUnitState("villager",1,new(0,0,-8+i*.6f)))).ToArray();
        for(int tick=0;tick<6;tick++)
        {
            w.ProcessTick(tick==0 ? [new GatherCommand(1,workers,b)] : [],1);
            Assert.InRange(w.Gathering.Searches,0,GatheringPlanner.MaxSearchesPerTick);
            foreach(int id in workers)
            {
                Assert.Equal(b,w.Units[id].GatheringResourceId);
                Assert.Equal(new SimVec3(28,0,0),w.Units[id].GatherOrder!.Position);
            }
        }
        Assert.All(workers,id => Assert.False(w.Units[id].GatherNeedsSearch));
        Assert.Equal(100,w.Resources[a].Amount);
    }

    [Theory]
    [InlineData(ResourceType.Food)]
    [InlineData(ResourceType.Gold)]
    [InlineData(ResourceType.Stone)]
    public void ExplicitRelocationAndLocalDropOffApplyToOtherGatheredResources(ResourceType type)
    {
        var w = Create();
        int a = Node(w, type, 2), b = Node(w, type, 28), worker = Worker(w, 10, type);
        Camp(w, 0, type);
        int campB = Camp(w, 27.2f, type);
        for (int tick = 0; tick < 450; tick++)
        {
            w.ProcessTick(tick == 0 ? [new GatherCommand(1, [worker], b)] : [], 1);
            Assert.Equal(100, w.Resources[a].Amount);
            if (w.Units[worker].GatherDropOffId is int drop) Assert.Equal(campB, drop);
        }
        var pile = w.Stockpiles[1];
        Assert.True(type switch { ResourceType.Food => pile.Food >= 10, ResourceType.Gold => pile.Gold >= 10, _ => pile.Stone >= 10 });
    }
}

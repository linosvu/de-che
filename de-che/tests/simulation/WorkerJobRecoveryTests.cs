using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class WorkerJobRecoveryTests
{
    public static IEnumerable<object[]> Types()
    {
        foreach (var type in new[] { ResourceType.Wood, ResourceType.Food, ResourceType.Gold, ResourceType.Stone })
            foreach (bool grid in new[] { false, true }) yield return [type, grid];
    }
    private static WorldSimulation World(bool grid = true)
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        foreach (string file in Directory.GetFiles(Path.Combine(root, "units"), "*.json")) data.LoadUnit(file, File.ReadAllText(file));
        foreach (string file in Directory.GetFiles(Path.Combine(root, "buildings"), "*.json")) data.LoadBuilding(file, File.ReadAllText(file));
        var terrain = grid ? WalkabilityGrid.OpenFlat(96) : null;
        IPathService paths = terrain is null ? new StraightLinePathService() : new GridBackedPathService(new StraightLinePathService(), terrain);
        var w = new WorldSimulation(paths) { Data = data, WalkGrid = terrain };
        w.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 5000, Food = 5000, Gold = 5000, Stone = 5000 };
        return w;
    }
    private static int Source(WorldSimulation w, ResourceType type, float x, int site = 1, int amount = 1000, float z = 0) =>
        w.SpawnResource(new ResourceNodeState { Type = type, Position = new(x, 0, z), WorksiteId = site, Amount = amount });
    private static int Worker(WorldSimulation w, float x = 0, float z = 0) =>
        w.SpawnUnit(w.Data.CreateUnitState("villager", 1, new(x, 0, z)));
    private static int Camp(WorldSimulation w, float x, ResourceType type = ResourceType.Wood, BuildingStatus status = BuildingStatus.Complete) =>
        w.SpawnBuilding(new BuildingState { BuildingType = type == ResourceType.Wood ? "lumber_camp" : type == ResourceType.Food ? "mill" : "mining_camp",
            Position = new(x, 0, 6.3f), PlayerId = 1, Status = status, MaxHp = 600,
            CurrentHp = status == BuildingStatus.Complete ? 600 : 1 });
    private static void Begin(WorldSimulation w, int worker, int source)
    {
        w.ProcessTick([new GatherCommand(1, [worker], source)], 1);
        for (int tick = 0; tick < 25 && w.Units[worker].PreviousWork?.Worked != true; tick++) w.ProcessTick([], 1);
        Assert.True(w.Units[worker].PreviousWork?.Worked);
    }
    private static void LoseActiveJob(WorldSimulation w, int id)
    {
        var u = w.Units[id];
        w.Units[id] = u with { GatheringResourceId = null, GatheringBuildingId = null, GatherType = null,
            GatherOrder = null, GatherDropOffId = null, GatherWorksiteId = 0,
            Behavior = UnitBehavior.Idle, Waypoints = [], TargetPosition = u.Position };
    }

    [Theory, MemberData(nameof(Types))]
    public void FinishedLocalAreaResumesTheSameResourceOnAnotherNearbySite(ResourceType type, bool grid)
    {
        var w = World(grid);
        int first = Source(w, type, 2), otherSite = Source(w, type, 24, 2);
        int worker = Worker(w);
        Begin(w, worker, first);
        w.Resources[first] = w.Resources[first] with { Amount = 0 };
        w.Units[worker] = w.Units[worker] with { CarriedAmount = 0, CarriedResourceType = null };
        for (int i = 0; i < 8; i++) w.ProcessTick([], 1);
        Assert.Equal(otherSite, w.Units[worker].GatheringResourceId);
        Assert.Equal(2, w.Units[worker].GatherWorksiteId);
        Assert.NotNull(w.Units[worker].PreviousWork);
    }

    [Theory, MemberData(nameof(Types))]
    public void LostActiveFieldsRecoverFromSavedIntentWithoutSwitchingType(ResourceType type, bool grid)
    {
        var w = World(grid);
        int source = Source(w, type, 2);
        int wrong = Source(w, type == ResourceType.Wood ? ResourceType.Gold : ResourceType.Wood, -2, 2);
        int worker = Worker(w);
        Begin(w, worker, source);
        LoseActiveJob(w, worker);
        w.ProcessTick([], 1);
        Assert.Equal(source, w.Units[worker].GatheringResourceId);
        Assert.Equal(type, w.Units[worker].GatherType);
        Assert.Equal(1000, w.Resources[wrong].Amount);
    }

    [Theory, MemberData(nameof(Types))]
    public void NewlyCompletedNearCampIsAdoptedWithoutLosingSourceOrCargo(ResourceType type, bool grid)
    {
        var w = World(grid);
        int old = Camp(w, -30, type), source = Source(w, type, 26), worker = Worker(w, 24, -2);
        w.Units[worker] = w.Units[worker] with { GatheringResourceId = source, GatherType = type,
            GatherAnchor = w.Resources[source].Position, GatherWorksiteId = 1,
            GatherOrder = new GatherOrderState(w.Resources[source].Position, false), CarriedAmount = 10, CarriedResourceType = type };
        w.ProcessTick([], 1);
        Assert.Equal(old, w.Units[worker].GatherDropOffId);
        int near = Camp(w, 17.3f, type, BuildingStatus.UnderConstruction);
        for (int i = 0; i < 8; i++)
        {
            w.ProcessTick([], 1);
            Assert.Equal(old, w.Units[worker].GatherDropOffId);
            Assert.Equal(source, w.Units[worker].GatheringResourceId);
        }
        w.Buildings[near] = w.Buildings[near] with { Status = BuildingStatus.Complete, CurrentHp = 600 };
        bool used = false, paid = false;
        int amountBefore = w.Resources[source].Amount;
        int totalBefore = Stock(w, type);
        for (int i = 0; i < 900 && !paid; i++)
        {
            w.ProcessTick([], 1);
            used |= w.Units[worker].GatherDropOffId == near;
            paid |= Stock(w, type) > totalBefore;
            Assert.Equal(source, w.Units[worker].GatheringResourceId);
            Assert.Equal(1, w.Units[worker].GatherWorksiteId);
        }
        Assert.True(used && paid);
        Assert.Equal(10, Stock(w, type) - totalBefore + w.Units[worker].CarriedAmount + w.Resources[source].Amount - amountBefore);
    }
    private static int Stock(WorldSimulation w, ResourceType type) => type switch
    {
        ResourceType.Wood => w.Stockpiles[1].Wood, ResourceType.Food => w.Stockpiles[1].Food,
        ResourceType.Gold => w.Stockpiles[1].Gold, _ => w.Stockpiles[1].Stone,
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GathererReturnsAfterBuildingOrRepairingItsNewCamp(bool repair)
    {
        var w = World();
        int source = Source(w, ResourceType.Wood, 2), worker = Worker(w);
        Begin(w, worker, source);
        if (repair)
        {
            int camp = Camp(w, 0);
            w.Buildings[camp] = w.Buildings[camp] with { CurrentHp = 599 };
            w.ProcessTick([new RepairCommand(1, [worker], camp)], 1);
        }
        else w.ProcessTick([new BuildCommand(1, [worker], "lumber_camp", new(0, 0, 8))], 1);
        Assert.NotNull(w.Units[worker].ConstructionBuildingId);
        Assert.NotNull(w.Units[worker].PreviousWork);
        bool finished = false, returned = false;
        for (int i = 0; i < 600 && !returned; i++)
        {
            if (!repair && w.Units[worker].ConstructionBuildingId is int camp)
                w.Buildings[camp] = w.Buildings[camp] with { CurrentHp = 599, BuildCredit = 598.99f };
            w.ProcessTick([], 1);
            finished |= w.Units[worker].ConstructionBuildingId is null;
            returned |= finished && w.Units[worker].GatheringResourceId == source;
        }
        Assert.True(finished && returned, $"finished={finished}, target={w.Units[worker].GatheringResourceId}, building={w.Units[worker].ConstructionBuildingId}");
    }

    [Fact]
    public void RecoveryWaitsForTheEntireConstructionQueue()
    {
        var w = World();
        int source = Source(w, ResourceType.Wood, 2), worker = Worker(w);
        Begin(w, worker, source);
        w.ProcessTick([new BuildCommand(1, [worker], "lumber_camp", new(0, 0, 8)),
            new BuildCommand(1, [worker], "house", new(12, 0, 8), Append: true)], 1);
        Assert.Single(w.Units[worker].BuildOrder);
        bool returned = false;
        for (int i = 0; i < 800 && !returned; i++)
        {
            if (w.Units[worker].ConstructionBuildingId is int camp)
            {
                var building = w.Buildings[camp];
                w.Buildings[camp] = building with { CurrentHp = building.MaxHp - 1, BuildCredit = building.MaxHp - 1.01f };
            }
            w.ProcessTick([], 1);
            if (w.Units[worker].ConstructionBuildingId is not null) Assert.Null(w.Units[worker].GatheringResourceId);
            else returned = w.Units[worker].GatheringResourceId == source;
        }
        Assert.True(returned, $"target={w.Units[worker].GatheringResourceId}, building={w.Units[worker].ConstructionBuildingId}");
        Assert.Equal(2, w.Buildings.Count);
        Assert.All(w.Buildings.Values, b => Assert.Equal(BuildingStatus.Complete, b.Status));
    }

    [Theory]
    [InlineData("stop")]
    [InlineData("move")]
    [InlineData("hold")]
    [InlineData("patrol")]
    [InlineData("attack_move")]
    public void ExplicitReplacementCommandsPreventUnwantedRecovery(string action)
    {
        var w = World();
        int source = Source(w, ResourceType.Wood, 2), worker = Worker(w);
        Begin(w, worker, source);
        IGameCommand command = action switch
        {
            "stop" => new StopCommand(1, [worker]), "move" => new MoveCommand(1, [worker], new(-5, 0, 0)),
            "hold" => new HoldPositionCommand(1, [worker]), "patrol" => new PatrolCommand(1, [worker], [new(-5, 0, 0), new(-5, 0, 8)]),
            _ => new AttackMoveCommand(1, [worker], new(-5, 0, 0)),
        };
        w.ProcessTick([command], 1);
        for (int i = 0; i < 150; i++) w.ProcessTick([], 1);
        Assert.Null(w.Units[worker].PreviousWork);
        Assert.Null(w.Units[worker].GatheringResourceId);
    }

    [Fact]
    public void EmptyAreaRetainsMemoryButDoesNotScanOrChangeTheIdleWorkerEveryTick()
    {
        var w = World();
        int source = Source(w, ResourceType.Wood, 2), worker = Worker(w);
        Begin(w, worker, source);
        w.Resources[source] = w.Resources[source] with { Amount = 0 };
        LoseActiveJob(w, worker);
        w.ProcessTick([], 1);
        var memory = w.Units[worker].PreviousWork;
        Assert.True(memory!.RetryTick > w.CurrentTick);
        for (int i = 0; i < 10; i++) w.ProcessTick([], 1);
        Assert.Equal(memory, w.Units[worker].PreviousWork);
        Assert.Null(w.Units[worker].GatheringResourceId);
        int distant = Source(w, ResourceType.Wood, 70, 2);
        for (int i = 0; i < 60; i++) w.ProcessTick([], 1);
        Assert.Null(w.Units[worker].GatheringResourceId);
        Assert.Equal(1000, w.Resources[distant].Amount);
        int nearby = Source(w, ResourceType.Wood, 24, 3);
        for (int i = 0; i < 60; i++) w.ProcessTick([], 1);
        Assert.Equal(nearby, w.Units[worker].GatheringResourceId);
    }

    [Fact]
    public void SaveLoadPreservesSuspendedWorkAndItsDeterministicResume()
    {
        var w = World();
        int source = Source(w, ResourceType.Wood, 2), worker = Worker(w);
        Begin(w, worker, source);
        LoseActiveJob(w, worker);
        var saved = SaveSystem.FromJson(SaveSystem.ToJson(w.Capture(1)));
        var copy = World();
        copy.Restore(saved); w.Restore(saved);
        Assert.Equal(w.Units[worker].PreviousWork, copy.Units[worker].PreviousWork);
        for (int i = 0; i < 100; i++)
        {
            w.ProcessTick([], 1); copy.ProcessTick([], 1);
            Assert.Equal(w.ComputeStateHash(), copy.ComputeStateHash());
        }
        Assert.Equal(source, copy.Units[worker].GatheringResourceId);
    }

    [Fact]
    public void DeadWorkersCannotResumeOrBeReanimatedByWorkMemory()
    {
        var w = World();
        int source = Source(w, ResourceType.Wood, 2), worker = Worker(w);
        Begin(w, worker, source);
        LoseActiveJob(w, worker);
        w.Units[worker] = w.Units[worker] with { Behavior = UnitBehavior.Dead, CurrentHp = 0 };
        w.ProcessTick([], 1);
        if (w.Units.TryGetValue(worker, out var dead))
        {
            Assert.Null(dead.PreviousWork);
            Assert.Equal(UnitBehavior.Dead, dead.Behavior);
        }
    }

    [Fact]
    public void InterruptedBuilderKeepsPartialCargoEvenWhenTheOldForestIsGone()
    {
        var w = World();
        Camp(w, 0);
        int source = Source(w, ResourceType.Wood, 2), worker = Worker(w);
        Begin(w, worker, source);
        w.Units[worker] = w.Units[worker] with { CarriedAmount = 7, CarriedResourceType = ResourceType.Wood };
        LoseActiveJob(w, worker);
        w.Resources[source] = w.Resources[source] with { Amount = 0 };
        int before = w.Stockpiles[1].Wood;
        for (int i = 0; i < 300 && w.Stockpiles[1].Wood == before; i++) w.ProcessTick([], 1);
        Assert.Equal(7, w.Stockpiles[1].Wood - before);
        Assert.Equal(0, w.Units[worker].CarriedAmount);
        Assert.NotNull(w.Units[worker].PreviousWork);
    }

    [Fact]
    public void AWaitingWorkerKeepsItsAssignmentUntilTheNewCampCompletes()
    {
        var w = World();
        int source = Source(w, ResourceType.Wood, 2), worker = Worker(w);
        Begin(w, worker, source);
        w.Units[worker] = w.Units[worker] with { CarriedAmount = 10, CarriedResourceType = ResourceType.Wood };
        for (int i = 0; i < 25; i++) w.ProcessTick([], 1);
        Assert.Equal(source, w.Units[worker].GatheringResourceId);
        Assert.Equal(10, w.Units[worker].CarriedAmount);
        int camp = Camp(w, 0, status: BuildingStatus.UnderConstruction);
        for (int i = 0; i < 20; i++) w.ProcessTick([], 1);
        Assert.Equal(5000, w.Stockpiles[1].Wood);
        w.Buildings[camp] = w.Buildings[camp] with { Status = BuildingStatus.Complete, CurrentHp = 600 };
        for (int i = 0; i < 300 && w.Stockpiles[1].Wood == 5000; i++) w.ProcessTick([], 1);
        Assert.True(w.Stockpiles[1].Wood >= 5010);
        Assert.Equal(source, w.Units[worker].GatheringResourceId);
    }

    [Fact]
    public void DestroyedOrBlockedSuspendedWorkCanRecoverToAnotherReachableSite()
    {
        var w = World();
        int source = Source(w, ResourceType.Wood, 2), other = Source(w, ResourceType.Wood, -16, 2), worker = Worker(w);
        Begin(w, worker, source);
        LoseActiveJob(w, worker);
        w.WalkGrid!.SetBlocked(0.75f, 0, 0.25f, 96);
        // The former source remains alive across the wall, but recovery can use
        // another reachable site on the worker's side after an interruption.
        w.Units[worker] = w.Units[worker] with { Position = new(-4, 0, 0), TargetPosition = new(-4, 0, 0) };
        for (int i = 0; i < 30; i++) w.ProcessTick([], 1);
        Assert.Equal(other, w.Units[worker].GatheringResourceId);
        Assert.Equal(1000, w.Resources[source].Amount);
    }

    [Fact]
    public void FortyIdleRecoveriesShareTheBudgetAndAllGetWork()
    {
        var w = World();
        int source = Source(w, ResourceType.Wood, 20);
        var workers = Enumerable.Range(0, 40).Select(i => Worker(w, -8, -12 + i * 0.6f)).ToArray();
        foreach (int id in workers)
            w.Units[id] = w.Units[id] with { PreviousWork = new WorkerJobMemory(ResourceType.Wood, new(20, 0, 0), source, 1, Worked: true) };
        for (int i = 0; i < 80; i++)
        {
            w.ProcessTick([], 1);
            Assert.InRange(w.Gathering.Searches, 0, GatheringPlanner.MaxSearchesPerTick);
            Assert.InRange(w.Gathering.Visits, 0, GatheringPlanner.MaxVisitsPerTick);
        }
        Assert.All(workers, id => Assert.Equal(source, w.Units[id].GatheringResourceId));
        Assert.All(workers, id => Assert.NotNull(w.Units[id].PreviousWork));
    }

    [Fact]
    public void InvalidBuildOrderDoesNotEraseGatheringOrItsMemory()
    {
        var w = World();
        int source = Source(w, ResourceType.Wood, 2), worker = Worker(w);
        Begin(w, worker, source);
        w.ProcessTick([new BuildCommand(1, [worker], "lumber_camp", new(2, 0, 0))], 1);
        Assert.Equal(source, w.Units[worker].GatheringResourceId);
        Assert.NotNull(w.Units[worker].PreviousWork);
        Assert.Empty(w.Buildings);
    }

    [Fact]
    public void SuspendedFarmReturnsToTheSameFarmWithoutStealingAnotherFarm()
    {
        var w = World();
        int farm = w.SpawnBuilding(new BuildingState { BuildingType = "farm", PlayerId = 1, Position = new(0, 0, 6),
            CurrentHp = 480, MaxHp = 480, Status = BuildingStatus.Complete });
        int worker = Worker(w, 0, 1);
        w.ProcessTick([new GatherCommand(1, [worker], 0, farm)], 1);
        for (int i = 0; i < 120 && w.Units[worker].PreviousWork?.Worked != true; i++) w.ProcessTick([], 1);
        LoseActiveJob(w, worker);
        w.ProcessTick([], 1);
        Assert.Equal(farm, w.Units[worker].GatheringBuildingId);
        Assert.Null(w.Units[worker].GatheringResourceId);
    }

    [Fact]
    public void NewResourceCommandReplacesRememberedTypeAndExplicitAttackCancelsIt()
    {
        var w = World();
        int source = Source(w, ResourceType.Wood, 2), gold = Source(w, ResourceType.Gold, -2, 2), worker = Worker(w);
        Begin(w, worker, source);
        w.ProcessTick([new GatherCommand(1, [worker], gold)], 1);
        Assert.Equal(ResourceType.Gold, w.Units[worker].PreviousWork!.Type);
        int enemy = w.SpawnUnit(w.Data.CreateUnitState("militiaman", 2, new(-12, 0, 0)));
        w.ProcessTick([new AttackCommand(1, [worker], enemy)], 1);
        Assert.Null(w.Units[worker].PreviousWork);
        Assert.Null(w.Units[worker].GatheringResourceId);
    }
}

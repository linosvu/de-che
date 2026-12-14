using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;
public class WorkerMovementRegressionTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private sealed class TrackedMovement(IMovementAlgorithm inner) : IMovementAlgorithm
    {
        public int Orders;
        public UnitState PrepareSpawn(UnitState template) => inner.PrepareSpawn(template);
        public MovementTickResult Advance(MovementTickInput input)
        {
            Orders += input.Directives.OfType<MoveUnits>().Count();
            return inner.Advance(input);
        }
    }
    private static (WorldSimulation World, TrackedMovement Movement) Create()
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        foreach (string file in Directory.GetFiles(Path.Combine(root, "units"), "*.json")) data.LoadUnit(file, File.ReadAllText(file));
        foreach (string file in Directory.GetFiles(Path.Combine(root, "buildings"), "*.json")) data.LoadBuilding(file, File.ReadAllText(file));
        var grid = WalkabilityGrid.OpenFlat(64);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var movement = new TrackedMovement(new DefaultMovementAlgorithm(paths) { MaxPlansPerTick = 2, EagerJoinPaths = false });
        var world = new WorldSimulation(movement) { Data = data, WalkGrid = grid, Paths = paths };
        world.SpawnBuilding(new BuildingState { PlayerId = 1, BuildingType = "town_center", CurrentHp = 2400,
            MaxHp = 2400, Status = BuildingStatus.Complete, Position = new SimVec3(-25, 0, 0) });
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 1000, Food = 1000 };
        return (world, movement);
    }
    [Theory]
    [InlineData(ResourceType.Wood, 1)]
    [InlineData(ResourceType.Food, 1)]
    [InlineData(ResourceType.Wood, 12)]
    [InlineData(ResourceType.Food, 12)]
    public void GatherDepositAndReturnDoNotReissueTheApproachEveryFewTicks(ResourceType type, int count)
    {
        var (world, movement) = Create();
        int source = world.SpawnResource(new ResourceNodeState { Position = new SimVec3(25, 0, 12), Type = type, Amount = 1000 });
        var workers = Enumerable.Range(0, count).Select(i => world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(-12 + i % 4 * 1.5f, 0, -12 + i / 4 * 1.5f)))).ToArray();
        int initial = type == ResourceType.Wood ? world.Stockpiles[1].Wood : world.Stockpiles[1].Food;
        for (int tick = 0; tick < 2400; tick++)
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new GatherCommand(1, workers, source) } : Array.Empty<IGameCommand>(), 1);
        int final = type == ResourceType.Wood ? world.Stockpiles[1].Wood : world.Stockpiles[1].Food;
        Assert.True(final >= initial + 20, $"only deposited {final - initial}; orders={movement.Orders}");
        output.WriteLine($"{type}, workers={count}, deposits={final - initial}, movement_orders={movement.Orders}");
        Assert.True(movement.Orders <= count * 16, $"reissued {movement.Orders} movement orders for one worker");
    }
    [Fact]
    public void BuilderKeepsItsApproachUntilItCanBuild()
    {
        var (world, movement) = Create();
        int worker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(-12, 0, -12)));
        for (int tick = 0; tick < 1600; tick++)
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new BuildCommand(1, new[] { worker }, "house", new SimVec3(20, 0, 15)) } : Array.Empty<IGameCommand>(), 1);
        Assert.Contains(world.Buildings.Values, b => b.BuildingType == "house" && b.Status == BuildingStatus.Complete);
        output.WriteLine($"builder movement_orders={movement.Orders}");
        Assert.True(movement.Orders <= 3, $"builder received {movement.Orders} movement orders");
    }
    [Fact]
    public void FarmerKeepsStableLegsWhenDepositingAndReturning()
    {
        var (world, movement) = Create();
        int farm = world.SpawnBuilding(new BuildingState { PlayerId = 1, BuildingType = "farm", CurrentHp = 480,
            MaxHp = 480, Status = BuildingStatus.Complete, Position = new SimVec3(25, 0, 12) });
        int worker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(-12, 0, -12)));
        for (int tick = 0; tick < 2400; tick++)
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new GatherCommand(1, new[] { worker }, 0, farm) } : Array.Empty<IGameCommand>(), 1);
        Assert.True(world.Stockpiles[1].Food >= 1020);
        Assert.True(movement.Orders <= 16, $"farm movement orders={movement.Orders}");
        output.WriteLine($"farm deposits={world.Stockpiles[1].Food - 1000}, orders={movement.Orders}");
    }
    [Fact]
    public void ApproachIsReplacedWhenItsEndpointBecomesBlocked()
    {
        var grid = WalkabilityGrid.OpenFlat(16);
        var worker = new UnitState { Position = new SimVec3(10, 0, 4), TargetPosition = new SimVec3(3, 0, 0),
            Behavior = UnitBehavior.Moving, AgentRadius = 0.4f };
        Assert.Equal(worker.TargetPosition, ResourceSystem.ApproachPoint(worker, SimVec3.Zero, 4, 4, 2, grid));
        grid.SetBlocked(3, 0, 0.3f, 0.3f);
        var next = ResourceSystem.ApproachPoint(worker, SimVec3.Zero, 4, 4, 2, grid);
        Assert.NotEqual(worker.TargetPosition, next);
        Assert.True(grid.IsWalkable(next));
    }

    [Theory]
    [InlineData(1, 1f, 0f)]
    [InlineData(5, 1f, 0f)]
    [InlineData(1, 0f, 1f)]
    [InlineData(5, 1f, 1f)]
    public void FarmersApproachingPositiveGridEdgesReachWorkRange(int count, float dx, float dz)
    {
        var (world, movement) = Create();
        // Keep food available for this long movement check; depletion has its own tests.
        int farm = world.SpawnBuilding(new BuildingState { PlayerId = 1, BuildingType = "farm", CurrentHp = 480,
            MaxHp = 480, Status = BuildingStatus.Complete, Position = SimVec3.Zero, FoodCapacity = 10_000 });
        int[] farmers = Enumerable.Range(0, count).Select(i => world.SpawnUnit(world.Data.CreateUnitState(
            "villager", 1, new SimVec3(dx * 10 + dz * (i - 2), 0, dz * 10 - dx * (i - 2))))).ToArray();
        int initialFood = world.Stockpiles[1].Food;
        var worked = new HashSet<int>();
        int deposits = 0;
        for (int tick = 0; tick < 800; tick++)
        {
            var cargo = farmers.ToDictionary(id => id, id => world.Units[id].CarriedAmount);
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new GatherCommand(1, farmers, 0, farm) } : Array.Empty<IGameCommand>(), 1);
            foreach (int id in farmers)
            {
                if (world.Units[id].CarriedAmount > cargo[id]) worked.Add(id);
                if (world.Units[id].CarriedAmount < cargo[id]) deposits++;
            }
        }
        output.WriteLine($"farm food={world.Stockpiles[1].Food - initialFood}, orders={movement.Orders}");
        Assert.True(world.Stockpiles[1].Food >= initialFood + count * 20);
        Assert.All(farmers, id =>
        {
            Assert.Equal(farm, world.Units[id].GatheringBuildingId);
            Assert.Contains(id, worked);
            Assert.Contains(world.Units[id].Behavior, new[] { UnitBehavior.Gathering, UnitBehavior.Moving });
            Assert.True(world.WalkGrid!.IsWalkable(world.Units[id].Position));
        });
        Assert.InRange(movement.Orders, 1, count * 6 + deposits * 2);
    }

    [Fact]
    public void FarmerCanBuildThenWorkAFarmFromThePositiveGridEdge()
    {
        var (world, movement) = Create();
        int worker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(10, 0, 0)));
        for (int tick = 0; tick < 1000; tick++)
        {
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new BuildCommand(1, new[] { worker }, "farm", SimVec3.Zero) } : Array.Empty<IGameCommand>(), 1);
            if (world.Buildings.Values.Any(b => b.BuildingType == "farm" && b.Status == BuildingStatus.Complete)) break;
        }
        var farm = Assert.Single(world.Buildings.Values, b => b.BuildingType == "farm");
        Assert.Equal(BuildingStatus.Complete, farm.Status);
        int initial = world.Stockpiles[1].Food;
        for (int tick = 0; tick < 600 && world.Stockpiles[1].Food == initial; tick++)
            world.ProcessTick(Array.Empty<IGameCommand>(), 1);
        Assert.True(world.Stockpiles[1].Food > initial);
        Assert.Equal(farm.BuildingId, world.Units[worker].GatheringBuildingId);
        Assert.InRange(movement.Orders, 1, 6);
    }

}

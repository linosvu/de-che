using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class BuildingInteractionRegressionTests
{
    public static IEnumerable<object[]> BuildingApproaches()
    {
        foreach (string type in LoadData().Buildings.Keys.Order())
            for (int direction = 0; direction < 8; direction++)
                foreach (float offset in new[] { 0f, 0.25f })
                    yield return new object[] { type, direction, offset };
    }

    private sealed class TrackedMovement(IMovementAlgorithm inner) : IMovementAlgorithm
    {
        public int Orders { get; private set; }
        public UnitState PrepareSpawn(UnitState template) => inner.PrepareSpawn(template);
        public MovementTickResult Advance(MovementTickInput input)
        {
            Orders += input.Directives.OfType<MoveUnits>().Count();
            return inner.Advance(input);
        }
    }

    private static DataRegistry LoadData()
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        data.LoadUnit("villager", File.ReadAllText(Path.Combine(root, "units/villager.json")));
        foreach (string file in Directory.GetFiles(Path.Combine(root, "buildings"), "*.json"))
            data.LoadBuilding(file, File.ReadAllText(file));
        Assert.Empty(data.Errors);
        return data;
    }

    private static (WorldSimulation World, TrackedMovement Movement) Create()
    {
        var grid = WalkabilityGrid.OpenFlat(32);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var movement = new TrackedMovement(new DefaultMovementAlgorithm(paths) { MaxPlansPerTick = 2, EagerJoinPaths = false });
        var world = new WorldSimulation(movement) { Data = LoadData(), Paths = paths, WalkGrid = grid };
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 10000, Food = 10000, Gold = 10000, Stone = 10000 };
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Imperial };
        return (world, movement);
    }

    [Theory]
    [MemberData(nameof(BuildingApproaches))]
    public void EveryBuildingCanBeApproachedForConstructionAndRepair(string type, int direction, float offset)
    {
        var (world, movement) = Create();
        float angle = direction * MathF.PI / 4;
        var center = new SimVec3(offset, 0, offset);
        int count = direction % 2 == 0 ? 1 : 5;
        SimVec3 Start(int index) => new(center.X + MathF.Cos(angle) * 14 - MathF.Sin(angle) * index,
            0, center.Z + MathF.Sin(angle) * 14 + MathF.Cos(angle) * index);
        int[] workers = Enumerable.Range(0, count).Select(i => world.SpawnUnit(world.Data.CreateUnitState("villager", 1, Start(i)))).ToArray();
        world.ProcessTick(new IGameCommand[] { new BuildCommand(1, workers, type, center) }, 1);
        int site = Assert.Single(world.Buildings.Keys);
        var building = world.Buildings[site];
        // Exercise the full approach and completion transition without waiting
        // minutes for the largest buildings in every direction/offset case.
        world.Buildings[site] = building with { CurrentHp = building.MaxHp - 1, BuildCredit = building.MaxHp - 2 };
        for (int phase = 0; phase < 2; phase++)
        {
            if (phase == 1)
            {
                world.TrySetBuildingHp(site, building.MaxHp - 1);
                foreach (int i in Enumerable.Range(0, count))
                    world.Units[workers[i]] = world.Units[workers[i]] with { Position = Start(i), TargetPosition = Start(i) };
                world.ProcessTick(new IGameCommand[] { new RepairCommand(1, workers, site) }, 1);
            }
            for (int tick = 0; tick < 600 && world.Buildings[site].CurrentHp < building.MaxHp; tick++)
            {
                world.ProcessTick(Array.Empty<IGameCommand>(), 1);
                Assert.All(workers, id => Assert.True(world.WalkGrid!.IsWalkable(world.Units[id].Position)));
            }
            Assert.True(world.Buildings[site].Status == BuildingStatus.Complete,
                $"{type} phase={phase}, worker={world.Units[workers[0]].Position}, target={world.Units[workers[0]].TargetPosition}, state={world.Units[workers[0]].Behavior}, orders={movement.Orders}");
            Assert.Equal(building.MaxHp, world.Buildings[site].CurrentHp);
            Assert.All(workers, id => Assert.Null(world.Units[id].ConstructionBuildingId));
        }
        Assert.InRange(movement.Orders, 2, count * 12);
    }

    [Fact]
    public void QueuedShortRangeBuildingsKeepTheirFollowUpApproach()
    {
        var (world, movement) = Create();
        int worker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(12, 0, 0)));
        world.ProcessTick(new IGameCommand[] {
            new BuildCommand(1, new[] { worker }, "mining_camp", SimVec3.Zero),
            new BuildCommand(1, new[] { worker }, "lumber_camp", new SimVec3(0, 0, 10), Append: true),
        }, 1);
        for (int tick = 0; tick < 2000; tick++)
        {
            world.ProcessTick(Array.Empty<IGameCommand>(), 1);
            Assert.True(world.WalkGrid!.IsWalkable(world.Units[worker].Position));
        }
        Assert.Equal(2, world.Buildings.Count);
        Assert.All(world.Buildings.Values, building => Assert.Equal(BuildingStatus.Complete, building.Status));
        Assert.Empty(world.Units[worker].BuildOrder);
        Assert.Null(world.Units[worker].ConstructionBuildingId);
        Assert.InRange(movement.Orders, 2, 6);
    }

    [Theory]
    [InlineData("mining_camp")]
    [InlineData("lumber_camp")]
    [InlineData("palisade_wall")]
    [InlineData("stone_wall")]
    public void ShortRangeBuildingsCanBeBuiltFromThePositiveGridEdge(string type)
    {
        var (world, movement) = Create();
        int worker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(12, 0, 0)));
        world.ProcessTick(new IGameCommand[] { new BuildCommand(1, new[] { worker }, type, SimVec3.Zero) }, 1);
        int site = Assert.Single(world.Buildings.Keys);
        for (int tick = 0; tick < 1300; tick++)
            world.ProcessTick(Array.Empty<IGameCommand>(), 1);
        Assert.Equal(BuildingStatus.Complete, world.Buildings[site].Status);
        Assert.InRange(movement.Orders, 1, 4);
    }

    [Theory]
    [InlineData("lumber_camp", ResourceType.Wood)]
    [InlineData("mining_camp", ResourceType.Gold)]
    [InlineData("mining_camp", ResourceType.Stone)]
    public void BuildersGatherNearbyResourcesAfterFinishingCamp(string type, ResourceType resource)
    {
        var (world, _) = Create();
        int source = world.SpawnResource(new ResourceNodeState { Type = resource, Position = new SimVec3(8, 0, 0), Amount = 1000 });
        int worker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(-5, 0, 0)));
        world.ProcessTick(new IGameCommand[] { new BuildCommand(1, new[] { worker }, type, SimVec3.Zero) }, 1);
        int site = Assert.Single(world.Buildings.Keys);
        for (int tick = 0; tick < 1000 && world.Units[worker].GatheringResourceId != source; tick++)
            world.ProcessTick(Array.Empty<IGameCommand>(), 1);
        Assert.Equal(BuildingStatus.Complete, world.Buildings[site].Status);
        Assert.Equal(source, world.Units[worker].GatheringResourceId);
    }

    [Theory]
    [InlineData("mining_camp", ResourceType.Gold)]
    [InlineData("mining_camp", ResourceType.Stone)]
    [InlineData("lumber_camp", ResourceType.Wood)]
    public void WorkersDepositAtShortRangeCampsAndReturnToTheSource(string type, ResourceType resource)
    {
        var (world, movement) = Create();
        var def = world.Data.Buildings[type];
        world.SpawnBuilding(new BuildingState { BuildingType = type, PlayerId = 1, Status = BuildingStatus.Complete,
            Position = SimVec3.Zero, CurrentHp = def.MaxHp, MaxHp = def.MaxHp });
        int source = world.SpawnResource(new ResourceNodeState { Type = resource, Position = new SimVec3(12, 0, 0), Amount = 1000 });
        int worker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(10, 0, 0)));
        for (int tick = 0; tick < 1000; tick++)
        {
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new GatherCommand(1, new[] { worker }, source) } : Array.Empty<IGameCommand>(), 1);
            Assert.True(world.WalkGrid!.IsWalkable(world.Units[worker].Position));
        }
        int final = resource switch { ResourceType.Gold => world.Stockpiles[1].Gold,
            ResourceType.Stone => world.Stockpiles[1].Stone, _ => world.Stockpiles[1].Wood };
        Assert.True(final >= 10020, $"Only deposited {final - 10000}, movement orders={movement.Orders}");
        Assert.Equal(source, world.Units[worker].GatheringResourceId);
        Assert.InRange(movement.Orders, 2, 30);
    }
}

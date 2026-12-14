using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class WoodDropOffRegressionTests
{
    // Positions and unfinished camp HP from the local autosave associated with
    // the reported wood-return trip. Load the real building definitions.
    private static readonly SimVec3 Town = new(-60, 0, -60);
    private static readonly SimVec3 Camp = new(-72.8483f, 0, -96.4744f);
    private static readonly SimVec3 Tree = new(-84, 0, -88);

    private static (WorldSimulation World, int Worker, int CampId) Create(
        BuildingStatus status = BuildingStatus.Complete, int owner = 1, string type = "lumber_camp")
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        var data = new DataRegistry();
        data.LoadUnit("villager", File.ReadAllText(Path.Combine(root, "units/villager.json")));
        foreach (string building in new[] { "town_center", "lumber_camp", "mining_camp" })
            data.LoadBuilding(building, File.ReadAllText(Path.Combine(root, $"buildings/{building}.json")));
        Assert.Empty(data.Errors);
        var world = new WorldSimulation(new StraightLinePathService()) { Data = data };
        world.SpawnBuilding(new BuildingState { PlayerId = 1, BuildingType = "town_center", Position = Town,
            Status = BuildingStatus.Complete, CurrentHp = 2352, MaxHp = 2400 });
        int camp = world.SpawnBuilding(new BuildingState { PlayerId = owner, BuildingType = type, Position = Camp,
            Status = status, CurrentHp = status == BuildingStatus.UnderConstruction ? 497 : 600,
            MaxHp = 600, BuildCredit = status == BuildingStatus.UnderConstruction ? 496.3135f : 599 });
        int tree = world.SpawnResource(new ResourceNodeState { Type = ResourceType.Wood, Position = Tree,
            Amount = 1000, FootprintX = 1, FootprintZ = 1 });
        int worker = world.SpawnUnit(data.CreateUnitState("villager", 1, new SimVec3(-82.5f, 0, -86.5f)));
        world.Units[worker] = world.Units[worker] with { GatheringResourceId = tree,
            GatherType = ResourceType.Wood, GatherAnchor = Tree, CarriedAmount = 13, CarriedResourceType = ResourceType.Wood };
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        return (world, worker, camp);
    }

    private static SimVec3 DepositTarget(WorldSimulation world, int worker)
    {
        var orders = new List<MovementDirective>();
        ResourceSystem.Advance(world.Units, world.Resources, world.Buildings, world.Stockpiles, world.Data,
            orders, new HashSet<int>(), new HashSet<int>(), new HashSet<int>(), new HashSet<int>());
        return Assert.Single(orders.OfType<MoveUnits>(), order => order.UnitIds.Contains(worker)).Destination;
    }

    private static bool InRange(WorldSimulation world, SimVec3 position, int buildingId)
    {
        var building = world.Buildings[buildingId];
        var def = world.Data.Buildings[building.BuildingType];
        return ResourceSystem.DistanceToFootprint(position, building.Position, def.FootprintX, def.FootprintZ) <= def.InteractionRadius;
    }

    [Theory]
    [InlineData(BuildingStatus.Complete, 1, "lumber_camp", true)]
    [InlineData(BuildingStatus.UnderConstruction, 1, "lumber_camp", false)]
    [InlineData(BuildingStatus.Destroyed, 1, "lumber_camp", false)]
    [InlineData(BuildingStatus.Complete, 2, "lumber_camp", false)]
    [InlineData(BuildingStatus.Complete, 1, "mining_camp", false)]
    public void WoodReturnsToTheNearestEligibleBuilding(BuildingStatus status, int owner, string type, bool accepts)
    {
        var (world, worker, camp) = Create(status, owner, type);
        SimVec3 target = DepositTarget(world, worker);
        Assert.True(InRange(world, target, accepts ? camp : 1));
        Assert.False(InRange(world, target, accepts ? 1 : camp));
    }

    [Fact]
    public void CompletingNearbyCampRedirectsAFullWorkerAlreadyHeadingToTown()
    {
        var (world, worker, camp) = Create(BuildingStatus.UnderConstruction);
        SimVec3 oldTarget = DepositTarget(world, worker);
        Assert.True(InRange(world, oldTarget, 1));
        world.Units[worker] = world.Units[worker] with { Behavior = UnitBehavior.Moving, TargetPosition = oldTarget };
        world.Buildings[camp] = world.Buildings[camp] with { Status = BuildingStatus.Complete, CurrentHp = 600 };

        SimVec3 target = DepositTarget(world, worker);
        Assert.True(InRange(world, target, camp));
        Assert.NotEqual(oldTarget, target);
    }

    [Fact]
    public void AWorkerAlreadyNearTownCanStillDepositThereAfterCampCompletes()
    {
        var (world, worker, camp) = Create();
        world.Units[worker] = world.Units[worker] with { Position = new SimVec3(-65.5f, 0, -60) };
        DepositTarget(world, worker); // Deposits immediately, then returns to its tree.
        Assert.Equal(13, world.Stockpiles[1].Wood);
        Assert.Equal(0, world.Units[worker].CarriedAmount);
        Assert.False(InRange(world, world.Units[worker].Position, camp));
    }

    [Fact]
    public void RepeatedTripsUseTheCompletedCampAndResumeChopping()
    {
        var (world, worker, camp) = Create();
        int deposits = 0;
        for (int tick = 0; tick < 2400 && deposits < 3; tick++)
        {
            int before = world.Stockpiles[1].Wood;
            SimVec3 depositPosition = world.Units[worker].Position;
            world.ProcessTick(Array.Empty<IGameCommand>(), 1);
            if (world.Stockpiles[1].Wood > before)
            {
                deposits++;
                // Gathering runs before movement; the worker may already have
                // taken its first step back to the tree by the end of this tick.
                Assert.True(InRange(world, depositPosition, camp));
                Assert.False(InRange(world, depositPosition, 1));
            }
        }
        Assert.Equal(3, deposits);
        Assert.Equal(33, world.Stockpiles[1].Wood); // Initial 13, then two base-capacity loads of 10.
        Assert.NotNull(world.Units[worker].GatheringResourceId);
        Assert.True(Assert.Single(world.Resources.Values).Amount < 1000);
    }
}

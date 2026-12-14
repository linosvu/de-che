using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class FarmDepletionTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(4, false)]
    [InlineData(4, true)]
    public void SharedFoodRunsOutExactlyAndLastPartialCargoIsDeposited(int farmers, bool upgraded)
    {
        var world = World();
        int farm = Farm(world, 23);
        if (upgraded)
            world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal,
                CompletedResearch = new() { "crop_rotation", "heavy_plow" } };
        var workers = Enumerable.Range(0, farmers).Select(i => world.SpawnUnit(world.Data.CreateUnitState(
            "villager", 1, new SimVec3(3.4f, 0, i * .3f)))).ToArray();
        bool sentFoodUpdate = false;
        for (int tick = 0; tick < 600; tick++)
        {
            var diff = world.ProcessTick(tick == 0 ? new IGameCommand[] { new GatherCommand(1, workers, 0, farm) } : [], 1);
            sentFoodUpdate |= diff.UpdatedBuildings.Any(b => b.BuildingId == farm && b.FoodRemaining < 23);
            Assert.InRange(world.Buildings[farm].FoodRemaining!.Value, 0, 23);
        }
        Assert.True(sentFoodUpdate);
        Assert.Equal(0, world.Buildings[farm].FoodRemaining);
        Assert.Equal(23, world.Stockpiles[1].Food);
        Assert.Equal(BuildingStatus.Complete, world.Buildings[farm].Status);
        Assert.Equal(480, world.Buildings[farm].CurrentHp);
        Assert.All(workers, id =>
        {
            Assert.Null(world.Units[id].GatheringBuildingId);
            Assert.Null(world.Units[id].PreviousWork);
            Assert.Equal(0, world.Units[id].CarriedAmount);
        });
        var refused = world.ProcessTick([new GatherCommand(1, workers, 0, farm)], 1);
        Assert.Contains(refused.Alerts, a => a.Type == AlertEventType.Error);
        Assert.Equal(23, world.Stockpiles[1].Food);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void SaveLoadKeepsRemainingFoodAndCapacity(int remaining)
    {
        var world = World();
        int farm = Farm(world, 23);
        world.Buildings[farm] = world.Buildings[farm] with { FoodRemaining = remaining };
        var saved = SaveSystem.FromJson(SaveSystem.ToJson(world.Capture(1)));
        world.Restore(saved);
        Assert.Equal(remaining, world.Buildings[farm].FoodRemaining);
        Assert.Equal(23, world.Buildings[farm].FoodCapacity);
        world.ProcessTick([], 1);
        Assert.Equal(remaining, world.Buildings[farm].FoodRemaining);
    }

    [Fact]
    public void FarmerContinuesTheSavedHarvestWithoutRefillingThePlot()
    {
        var world = World();
        int farm = Farm(world, 23);
        int worker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new(3.4f, 0, 0)));
        world.ProcessTick([new GatherCommand(1, [worker], 0, farm)], 1);
        for (int i = 0; i < 4; i++) world.ProcessTick([], 1);
        Assert.InRange(world.Buildings[farm].FoodRemaining!.Value, 1, 22);
        var copy = World();
        copy.Restore(SaveSystem.FromJson(SaveSystem.ToJson(world.Capture(1))));
        for (int i = 0; i < 600; i++)
        {
            world.ProcessTick([], 1);
            copy.ProcessTick([], 1);
        }
        Assert.Equal(0, copy.Buildings[farm].FoodRemaining);
        Assert.Equal(23, copy.Stockpiles[1].Food);
        Assert.Equal(world.Stockpiles[1].Food, copy.Stockpiles[1].Food);
        Assert.Null(copy.Units[worker].GatheringBuildingId);
    }

    [Fact]
    public void LegacySaveGetsFiniteFoodOnceWhileNonFarmsStayUnchanged()
    {
        var world = World();
        int farm = Farm(world, 23);
        world.Buildings[farm] = world.Buildings[farm] with { FoodRemaining = null, FoodCapacity = 0 };
        string legacy = SaveSystem.ToJson(world.Capture(1));
        Assert.DoesNotContain("FoodRemaining", legacy);
        Assert.DoesNotContain("FoodCapacity", legacy);
        world.Restore(SaveSystem.FromJson(legacy));
        Assert.Equal(250, world.Buildings[farm].FoodRemaining);
        Assert.Equal(250, world.Buildings[farm].FoodCapacity);
        Assert.Null(world.Buildings.Values.Single(b => b.BuildingType == "town_center").FoodRemaining);
    }

    [Fact]
    public void NewFoundationHasItsOwnFoodAndCannotBeHarvestedBeforeCompletion()
    {
        var world = World();
        world.Stockpiles[1] = world.Stockpiles[1] with { Wood = 35 };
        world.ProcessTick([new BuildCommand(1, [], "farm", SimVec3.Zero)], 1);
        var farm = world.Buildings.Values.Single(b => b.BuildingType == "farm");
        Assert.Equal(BuildingStatus.UnderConstruction, farm.Status);
        Assert.Equal(250, farm.FoodRemaining);
        int worker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new(3.4f, 0, 0)));
        var diff = world.ProcessTick([new GatherCommand(1, [worker], 0, farm.BuildingId)], 1);
        Assert.Contains(diff.Alerts, a => a.Type == AlertEventType.Error);
        Assert.Equal(250, world.Buildings[farm.BuildingId].FoodRemaining);
    }

    private static int Farm(WorldSimulation world, int amount) => world.SpawnBuilding(new BuildingState
    {
        PlayerId = 1, BuildingType = "farm", Status = BuildingStatus.Complete,
        Position = SimVec3.Zero, CurrentHp = 480, MaxHp = 480, FoodCapacity = amount,
    });

    private static WorldSimulation World()
    {
        var data = new DataRegistry();
        string dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        data.LoadUnit("villager", File.ReadAllText(Path.Combine(dir, "units/villager.json")));
        foreach (string kind in new[] { "farm", "town_center" })
        {
            string json = File.ReadAllText(Path.Combine(dir, $"buildings/{kind}.json"));
            data.LoadBuilding(kind, json);
        }
        data.LoadTechTree("tech", File.ReadAllText(Path.Combine(dir, "tech_tree.json")));
        Assert.Empty(data.Errors);
        var world = new WorldSimulation(new StraightLinePathService()) { Data = data };
        // The farmer must carry even the final partial load to this receiver.
        world.SpawnBuilding(new BuildingState { PlayerId = 1, BuildingType = "town_center",
            Position = new(12, 0, 0), Status = BuildingStatus.Complete, CurrentHp = 2400, MaxHp = 2400 });
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        return world;
    }
}

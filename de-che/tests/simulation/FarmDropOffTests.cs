using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class FarmDropOffTests
{
    [Theory]
    [InlineData("town_center")]
    [InlineData("mill")]
    public void FoodOnlyEntersStockpileAtTheReceiverAndFarmerReturnsForEachLoad(string receiver)
    {
        var (world, farm, worker) = World();
        int drop = Receiver(world, receiver);
        int deposits = 0;
        bool carriedAway = false;
        for (int tick = 0; tick < 1200; tick++)
        {
            var before = world.Units[worker];
            int stored = world.Stockpiles[1].Food;
            world.ProcessTick(tick == 0 ? [new GatherCommand(1, [worker], 0, farm)] : [], 1);
            var unit = world.Units[worker];
            if (unit.CarriedAmount == 10 && world.Stockpiles[1].Food == 0)
            {
                carriedAway |= unit.Position.X > 4.5f;
                Assert.Equal(drop, unit.GatherDropOffId);
                Assert.Equal(13, world.Buildings[farm].FoodRemaining);
            }
            if (world.Stockpiles[1].Food > stored)
            {
                var def = world.Data.Buildings[receiver];
                Assert.True(ResourceSystem.DistanceToFootprint(before.Position, world.Buildings[drop].Position,
                    def.FootprintX, def.FootprintZ) <= def.InteractionRadius);
                Assert.Equal(before.CarriedAmount, world.Stockpiles[1].Food - stored);
                Assert.Equal(deposits < 2 ? 10 : 3, before.CarriedAmount);
                deposits++;
            }
            if (world.Stockpiles[1].Food == 23) break;
        }
        Assert.True(carriedAway, "The farmer must leave the field with a full load before food is credited.");
        Assert.Equal(3, deposits);
        Assert.Equal(23, world.Stockpiles[1].Food);
        Assert.Equal(0, world.Buildings[farm].FoodRemaining);
        Assert.Equal(0, world.Units[worker].CarriedAmount);
        Assert.Null(world.Units[worker].GatheringBuildingId);
    }

    [Fact]
    public void FullFarmerWaitsForAnOwnedCompletedReceiverThenResumes()
    {
        var (world, farm, worker) = World();
        Receiver(world, "town_center", player: 2);
        int unfinished = Receiver(world, "mill", complete: false, x: -12);
        world.ProcessTick([new GatherCommand(1, [worker], 0, farm)], 1);
        for (int tick = 0; tick < 80; tick++) world.ProcessTick([], 1);
        Assert.Equal(0, world.Stockpiles[1].Food);
        Assert.Equal(10, world.Units[worker].CarriedAmount);
        Assert.Equal(13, world.Buildings[farm].FoodRemaining);
        Assert.Equal(farm, world.Units[worker].GatheringBuildingId);
        world.Buildings[unfinished] = world.Buildings[unfinished] with { Status = BuildingStatus.Complete, CurrentHp = 600 };
        for (int tick = 0; tick < 1600 && world.Stockpiles[1].Food < 23; tick++) world.ProcessTick([], 1);
        Assert.Equal(23, world.Stockpiles[1].Food);
        Assert.Equal(0, world.Units[worker].CarriedAmount);
    }

    [Fact]
    public void SaveLoadDuringDeliveryKeepsCargoUntilItReachesTheReceiver()
    {
        var (world, farm, worker) = World();
        Receiver(world, "mill");
        world.ProcessTick([new GatherCommand(1, [worker], 0, farm)], 1);
        for (int tick = 0; tick < 40 && world.Units[worker].CarriedAmount < 10; tick++) world.ProcessTick([], 1);
        Assert.Equal(10, world.Units[worker].CarriedAmount);
        Assert.Equal(0, world.Stockpiles[1].Food);
        world.Restore(SaveSystem.FromJson(SaveSystem.ToJson(world.Capture(1))));
        Assert.Equal(10, world.Units[worker].CarriedAmount);
        Assert.Equal(0, world.Stockpiles[1].Food);
        for (int tick = 0; tick < 1200 && world.Stockpiles[1].Food < 23; tick++) world.ProcessTick([], 1);
        Assert.Equal(23, world.Stockpiles[1].Food);
        Assert.Equal(0, world.Buildings[farm].FoodRemaining);
    }

    [Fact]
    public void FarmCargoProvenanceSurvivesManualOrdersAndSaveThenClearsOnDeposit()
    {
        var (world,farm,worker)=World();Receiver(world,"mill");
        world.ProcessTick([new GatherCommand(1,[worker],0,farm)],1);
        for(int i=0;i<40 && world.Units[worker].CarriedAmount<10;i++)world.ProcessTick([],1);
        Assert.True(world.Units[worker].CarriedFromFarm);
        world.ProcessTick([new MoveCommand(1,[worker],new(6,0,6))],1);
        Assert.True(world.Units[worker].CarriedFromFarm);
        world.Restore(SaveSystem.FromJson(SaveSystem.ToJson(world.Capture(1))));
        Assert.True(world.Units[worker].CarriedFromFarm);
        world.ProcessTick([new GatherCommand(1,[worker],0,farm)],1);
        for(int i=0;i<1600 && world.Stockpiles[1].Food==0;i++)world.ProcessTick([],1);
        Assert.True(world.Stockpiles[1].Food>0);
        Assert.False(world.Units[worker].CarriedFromFarm);
    }

    private static (WorldSimulation World, int Farm, int Worker) World()
    {
        var data = new DataRegistry();
        string dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        data.LoadUnit("villager", File.ReadAllText(Path.Combine(dir, "units/villager.json")));
        foreach (string kind in new[] { "farm", "mill", "town_center" })
            data.LoadBuilding(kind, File.ReadAllText(Path.Combine(dir, $"buildings/{kind}.json")));
        Assert.Empty(data.Errors);
        Assert.Empty(data.Buildings["farm"].DropOff);
        var grid = WalkabilityGrid.OpenFlat(64);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var world = new WorldSimulation(paths) { Data = data, WalkGrid = grid, Paths = paths };
        int farm = world.SpawnBuilding(new BuildingState { PlayerId = 1, BuildingType = "farm", Status = BuildingStatus.Complete,
            CurrentHp = 480, MaxHp = 480, FoodCapacity = 23 });
        int worker = world.SpawnUnit(data.CreateUnitState("villager", 1, new(3.6f, 0, 0)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        return (world, farm, worker);
    }

    private static int Receiver(WorldSimulation world, string kind, int player = 1, bool complete = true, float x = 14)
    {
        var def = world.Data.Buildings[kind];
        return world.SpawnBuilding(new BuildingState { PlayerId = player, BuildingType = kind, Position = new(x, 0, 0),
            Status = complete ? BuildingStatus.Complete : BuildingStatus.UnderConstruction,
            CurrentHp = complete ? def.MaxHp : 1, MaxHp = def.MaxHp });
    }
}

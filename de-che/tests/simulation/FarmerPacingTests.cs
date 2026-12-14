using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class FarmerPacingTests
{
    private static WorldSimulation World()
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data/units"));
        foreach (string path in Directory.GetFiles(root, "*.json")) data.LoadUnit(path, File.ReadAllText(path));
        return new WorldSimulation(new StraightLinePathService()) { Data = data };
    }

    [Fact]
    public void WoodAccumulatesOneAtATimeOverTenSecondsWithoutInventingStockpile()
    {
        var world = World();
        int tree = world.SpawnResource(new ResourceNodeState { Type = ResourceType.Wood,
            Position = new SimVec3(2,0,0), Amount = 40, FootprintX = 1, FootprintZ = 1 });
        int id = world.SpawnUnit(world.Data.CreateUnitState("villager",1,SimVec3.Zero));
        for (int tick = 1; tick <= 200; tick++)
        {
            world.ProcessTick(tick == 1 ? new IGameCommand[] { new GatherCommand(1,new[] { id },tree) } : Array.Empty<IGameCommand>(),1);
            Assert.Equal(tick / 20,world.Units[id].CarriedAmount);
            Assert.Equal(40 - tick / 20,world.Resources[tree].Amount);
            Assert.Equal(0,world.Stockpiles.TryGetValue(1,out var pile) ? pile.Wood : 0);
            if (tick < 200) Assert.Equal(UnitBehavior.Gathering,world.Units[id].Behavior);
        }
        Assert.Equal(UnitBehavior.Idle,world.Units[id].Behavior); // full cargo, no drop-off
    }

    private static float Travel(string type, int cargo, ResourceType? resource, out float speed)
    {
        var world = World();
        int id = world.SpawnUnit(world.Data.CreateUnitState(type,1,SimVec3.Zero) with
            { CarriedAmount = cargo, CarriedResourceType = resource });
        speed = world.Units[id].Speed;
        for (int tick = 0; tick < 20; tick++)
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new MoveCommand(1,new[] { id },new SimVec3(100,0,0)) } : Array.Empty<IGameCommand>(),1);
        Assert.Equal(speed,world.Units[id].Speed);
        return world.Units[id].Position.X;
    }

    [Theory]
    [InlineData(ResourceType.Wood)]
    [InlineData(ResourceType.Food)]
    [InlineData(ResourceType.Gold)]
    [InlineData(ResourceType.Stone)]
    [InlineData(ResourceType.Relic)]
    public void EmptyVillagerRunsTwiceAsFastAsCarryingAnyResource(ResourceType resource)
    {
        float run = Travel("villager",0,null,out float speed);
        float walk = Travel("villager",1,resource,out _);
        Assert.Equal(speed,walk,3);
        Assert.Equal(speed*2,run,3);
        Assert.Equal(walk*2,run,3);
    }

    [Fact]
    public void SoldiersDoNotGetTheEmptyFarmerBonus()
    {
        float distance = Travel("militiaman",0,null,out float speed);
        Assert.Equal(speed,distance,3);
    }

    [Fact]
    public void CargoChangesDuringAnExistingRouteChangeSpeedWithoutReissuingMove()
    {
        var world = World();
        int id = world.SpawnUnit(world.Data.CreateUnitState("villager",1,SimVec3.Zero));
        world.ProcessTick(new IGameCommand[] { new MoveCommand(1,new[] { id },new SimVec3(100,0,0)) },1);
        float run = world.Units[id].Position.X;
        world.Units[id] = world.Units[id] with { CarriedAmount = 1,CarriedResourceType = ResourceType.Wood };
        world.ProcessTick(Array.Empty<IGameCommand>(),1);
        float walk = world.Units[id].Position.X - run;
        world.Units[id] = world.Units[id] with { CarriedAmount = 0,CarriedResourceType = null };
        float before = world.Units[id].Position.X;
        world.ProcessTick(Array.Empty<IGameCommand>(),1);
        Assert.Equal(walk*2,run,4);
        Assert.Equal(run,world.Units[id].Position.X-before,4);
    }
}

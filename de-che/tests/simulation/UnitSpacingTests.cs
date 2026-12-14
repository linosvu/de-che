using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class UnitSpacingTests
{
    private static WorldSimulation Create()
    {
        var data=new DataRegistry();
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../data"));
        foreach(string file in Directory.GetFiles(Path.Combine(root,"units"),"*.json")) data.LoadUnit(file,File.ReadAllText(file));
        foreach(string file in Directory.GetFiles(Path.Combine(root,"buildings"),"*.json")) data.LoadBuilding(file,File.ReadAllText(file));
        var grid=WalkabilityGrid.OpenFlat(32);
        var paths=new GridBackedPathService(new StraightLinePathService(),grid);
        return new WorldSimulation(new DefaultMovementAlgorithm(paths)) { Data=data,Paths=paths,WalkGrid=grid };
    }

    private static int[] Crowd(WorldSimulation world,string type,SimVec3 start) => Enumerable.Range(0,3)
        .Select(i=>world.SpawnUnit(world.Data.CreateUnitState(type,1,start with { X=start.X+i*.12f }))).ToArray();
    private static float Minimum(WorldSimulation world,int[] ids)
    {
        float minimum=float.MaxValue;
        for(int i=0;i<ids.Length;i++) for(int j=i+1;j<ids.Length;j++)
            minimum=Math.Min(minimum,SimVec3.DistanceXZ(world.Units[ids[i]].Position,world.Units[ids[j]].Position));
        return minimum;
    }
    private static void Advance(WorldSimulation world,int count)
    {
        for(int i=0;i<count;i++) world.ProcessTick(Array.Empty<IGameCommand>(),1);
    }

    [Theory]
    [InlineData("villager")]
    [InlineData("militiaman")]
    [InlineData("archer")]
    public void StationaryCrowdSpreadsAndThenStaysStill(string type)
    {
        var world=Create();
        var ids=Crowd(world,type,SimVec3.Zero);
        Advance(world,80);
        Assert.True(Minimum(world,ids)>=1.48f,$"standing gap {Minimum(world,ids)}");
        for(int i=0;i<20;i++) Assert.Empty(world.ProcessTick(Array.Empty<IGameCommand>(),1).MovedUnits);
    }

    [Theory]
    [InlineData(4.8f,4.8f)]
    [InlineData(-5f,.2f)]
    public void WorkersSpreadWhileBuildingWithoutLeavingWorkRange(float x,float z)
    {
        var world=Create();
        int site=world.SpawnBuilding(new BuildingState { BuildingType="town_center",PlayerId=1,
            Position=SimVec3.Zero,CurrentHp=1,MaxHp=2400,Status=BuildingStatus.UnderConstruction });
        var ids=Crowd(world,"villager",new SimVec3(x,0,z));
        foreach(int id in ids) world.Units[id]=world.Units[id] with { ConstructionBuildingId=site,Behavior=UnitBehavior.Building };
        Advance(world,80);
        Assert.True(Minimum(world,ids)>=1.42f,$"builder gap {Minimum(world,ids)}");
        Assert.True(world.Buildings[site].CurrentHp>1);
        foreach(int id in ids)
        {
            Assert.Equal(UnitBehavior.Building,world.Units[id].Behavior);
            Assert.InRange(ResourceSystem.DistanceToFootprint(world.Units[id].Position,SimVec3.Zero,8,8),0,2);
        }
    }

    [Fact]
    public void GatherersSpreadWithoutLosingTheirResourceOrWorkRange()
    {
        var world=Create();
        int tree=world.SpawnResource(new ResourceNodeState { Type=ResourceType.Wood,Position=SimVec3.Zero,Amount=500,FootprintX=1,FootprintZ=1 });
        var ids=Crowd(world,"villager",new SimVec3(1.4f,0,.2f));
        foreach(int id in ids) world.Units[id]=world.Units[id] with { GatheringResourceId=tree,GatherType=ResourceType.Wood,Behavior=UnitBehavior.Gathering };
        Advance(world,60);
        Assert.True(Minimum(world,ids)>=1.42f,$"gatherer gap {Minimum(world,ids)}");
        foreach(int id in ids)
        {
            Assert.Equal(tree,world.Units[id].GatheringResourceId);
            Assert.True(world.Units[id].CarriedAmount>0);
            Assert.InRange(ResourceSystem.DistanceToFootprint(world.Units[id].Position,SimVec3.Zero,1,1),0,2);
        }
    }

    [Fact]
    public void HoldPositionRemainsAnchoredWhileNearbyIdleUnitsMoveAway()
    {
        var world=Create();
        var ids=Crowd(world,"militiaman",SimVec3.Zero);
        var origin=world.Units[ids[0]].Position;
        world.ProcessTick(new IGameCommand[] { new HoldPositionCommand(1,new[] { ids[0] }) },1);
        Advance(world,80);
        Assert.Equal(origin,world.Units[ids[0]].Position);
        Assert.True(Minimum(world,ids)>=1.48f);
    }

    [Fact]
    public void AutonomousControllerRetainsItsPositionReservations()
    {
        var world=Create();
        var ids=Crowd(world,"villager",SimVec3.Zero);
        world.AddOpponent(1,AiDifficulty.Easy);
        var positions=ids.Select(id=>world.Units[id].Position).ToArray();
        // No home/resources means the controller has no movement order here.
        Advance(world,10);
        for(int i=0;i<ids.Length;i++) Assert.Equal(positions[i],world.Units[ids[i]].Position);
    }
}

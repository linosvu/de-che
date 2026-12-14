using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;
namespace DeChe.Core.Tests;
public class WallLineTests
{
    private static WorldSimulation World()
    {
        var data=new DataRegistry();string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../data"));
        foreach(string p in Directory.GetFiles(root+"/units","*.json"))data.LoadUnit(p,File.ReadAllText(p));
        foreach(string p in Directory.GetFiles(root+"/buildings","*.json"))data.LoadBuilding(p,File.ReadAllText(p));
        var grid=WalkabilityGrid.OpenFlat(48);var paths=new GridBackedPathService(new StraightLinePathService(),grid);
        var w=new WorldSimulation(paths){Data=data,WalkGrid=grid};
        w.TechTrees[1]=new(){PlayerId=1,CurrentAge=Age.Feudal};w.Stockpiles[1]=new(){PlayerId=1,Stone=1000};return w;
    }
    [Theory]
    [InlineData(10,0)] [InlineData(0,10)] [InlineData(10,10)] [InlineData(-10,6)]
    public void DragPlacesTouchingSegmentsAndChargesPerFoundation(int x,int z)
    {
        var w=World();int builder=w.SpawnUnit(w.Data.CreateUnitState("villager",1,new(0,0,-6)));
        var points=WallLine.Points(SimVec3.Zero,new(x,0,z));
        w.ProcessTick([new BuildWallLineCommand(1,[builder],SimVec3.Zero,new(x,0,z))],1);
        Assert.Equal(points.Count,w.Buildings.Count);Assert.Equal(1000-points.Count*5,w.Stockpiles[1].Stone);
        Assert.Equal(points.Count-1,w.Units[builder].BuildOrder.Length);
        Assert.All(w.Buildings.Values,b=>Assert.False(w.WalkGrid!.IsWalkable(b.Position)));
    }
    [Fact]
    public void LineStopsAtObstacleWithoutSpendingPastIt()
    {
        var w=World();w.SpawnResource(new(){Type=ResourceType.Stone,Position=new(4,0,0),Amount=10});
        int builder=w.SpawnUnit(w.Data.CreateUnitState("villager",1,new(0,0,-6)));
        w.ProcessTick([new BuildWallLineCommand(1,[builder],SimVec3.Zero,new(10,0,0))],1);
        Assert.Equal(2,w.Buildings.Count);Assert.Equal(990,w.Stockpiles[1].Stone);
    }
    [Fact]
    public void VillagerCompletesConnectedWallAndSaveKeepsIt()
    {
        var w=World();int builder=w.SpawnUnit(w.Data.CreateUnitState("villager",1,new(0,0,-5)));
        w.ProcessTick([new BuildWallLineCommand(1,[builder],SimVec3.Zero,new(6,0,0))],1);
        for(int i=0;i<1800;i++)w.ProcessTick([],1);
        Assert.Equal(4,w.Buildings.Count);Assert.All(w.Buildings.Values,b=>Assert.Equal(BuildingStatus.Complete,b.Status));
        var copy=World();copy.Restore(SaveSystem.FromJson(SaveSystem.ToJson(w.Capture(1))));
        Assert.All(copy.Buildings.Values,b=>Assert.False(copy.WalkGrid!.IsWalkable(b.Position)));
    }
    [Fact]
    public void SiegeBreaksWallAndOpensTheBlockedCell()
    {
        var w=World();int wall=w.SpawnBuilding(new(){PlayerId=1,BuildingType="stone_wall",Position=SimVec3.Zero,Status=BuildingStatus.Complete,MaxHp=900,CurrentHp=30,Armor=8});
        int ram=w.SpawnUnit(w.Data.CreateUnitState("battering_ram",2,new(0,0,-1.8f)));
        for(int i=0;i<20&&w.Buildings.ContainsKey(wall);i++)w.ProcessTick(i==0?[new AttackCommand(2,[ram],wall)]:[],1);
        Assert.False(w.Buildings.ContainsKey(wall));Assert.True(w.WalkGrid!.IsWalkable(SimVec3.Zero));
    }
    [Fact]
    public void DragLengthHasBoundAndAgeGateStillApplies()
    {
        Assert.Equal(20,WallLine.Points(SimVec3.Zero,new(1000,0,500)).Count);
        var w=World();w.TechTrees.Clear();int worker=w.SpawnUnit(w.Data.CreateUnitState("villager",1,new(0,0,-5)));
        w.ProcessTick([new BuildWallLineCommand(1,[worker],SimVec3.Zero,new(10,0,0))],1);
        Assert.Empty(w.Buildings);Assert.Equal(1000,w.Stockpiles[1].Stone);
    }
}

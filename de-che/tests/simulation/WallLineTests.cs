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
    public void InterruptedBuilderResumesWholeLineAfterSaveWithoutChargingAgain()
    {
        var w=World();int worker=w.SpawnUnit(w.Data.CreateUnitState("villager",1,new(0,0,-2)));
        w.ProcessTick([new BuildWallLineCommand(1,[worker],SimVec3.Zero,new(6,0,0))],1);
        for(int i=0;i<600 && !w.Buildings.Values.Any(b=>b.Status==BuildingStatus.Complete);i++)w.ProcessTick([],1);
        Assert.Contains(w.Buildings.Values,b=>b.Status==BuildingStatus.Complete);
        Assert.Contains(w.Buildings.Values,b=>b.Status==BuildingStatus.UnderConstruction);
        w.ProcessTick([new MoveCommand(1,[worker],new(0,0,-5))],1);
        Assert.Empty(w.Units[worker].BuildOrder);
        var restored=World();restored.Restore(SaveSystem.FromJson(SaveSystem.ToJson(w.Capture(1))));
        Assert.Single(restored.Buildings.Values.Select(b=>b.WallLineId).Distinct());
        int clicked=restored.Buildings.Values.First(b=>b.Status==BuildingStatus.UnderConstruction).BuildingId;
        int pending=restored.Buildings.Values.Count(b=>b.Status==BuildingStatus.UnderConstruction);
        restored.ProcessTick([new RepairCommand(1,[worker],clicked)],1);
        Assert.Equal(pending-1,restored.Units[worker].BuildOrder.Length);
        for(int i=0;i<1800;i++)restored.ProcessTick([],1);
        Assert.All(restored.Buildings.Values,b=>Assert.Equal(BuildingStatus.Complete,b.Status));
        Assert.Equal(980,restored.Stockpiles[1].Stone);
    }
    [Fact]
    public void ResumeKeepsSeparateTouchingLinesAndFiltersFinishedSections()
    {
        var w=World();int worker=w.SpawnUnit(w.Data.CreateUnitState("villager",1,new(0,0,-6)));
        w.ProcessTick([new BuildWallLineCommand(1,[worker],SimVec3.Zero,new(4,0,0))],1);
        int first=w.Buildings.Keys.First();int group=w.Buildings[first].WallLineId;
        w.ProcessTick([new BuildWallLineCommand(1,[worker],new(6,0,0),new(8,0,0))],1);
        int other=w.Buildings.Values.First(b=>b.WallLineId!=group).BuildingId;
        var completed=w.Buildings.Values.First(b=>b.WallLineId==group && b.BuildingId!=first);
        w.Buildings[completed.BuildingId]=completed with{Status=BuildingStatus.Complete,CurrentHp=completed.MaxHp};
        w.ProcessTick([new RepairCommand(1,[worker],first)],1);
        Assert.Single(w.Units[worker].BuildOrder);
        Assert.DoesNotContain(other,w.Units[worker].BuildOrder);
        Assert.DoesNotContain(completed.BuildingId,w.Units[worker].BuildOrder);
    }
    [Fact]
    public void LegacyResumeFindsOnlyConnectedOwnedUnfinishedWalls()
    {
        var w=World();
        int Add(float x,int owner=1,string type="stone_wall")=>w.SpawnBuilding(new(){PlayerId=owner,BuildingType=type,
            Position=new(x,0,0),Status=BuildingStatus.UnderConstruction,CurrentHp=1,MaxHp=900});
        int clicked=Add(0),near=Add(2);Add(10);Add(-2,2);int house=Add(-2,1,"house");
        Assert.Equal(new[]{near},WallConstructionPlan.Remaining(w.Buildings,w.Buildings[clicked]));
        Assert.Empty(WallConstructionPlan.Remaining(w.Buildings,w.Buildings[house]));
    }
    [Fact]
    public void PreviewReportsObstacleWithoutMutatingWorld()
    {
        var w=World();w.SpawnResource(new(){Type=ResourceType.Stone,Position=new(4,0,0),Amount=10});
        var plan=WallPlacementPlan.Preview(w,1,SimVec3.Zero,new(8,0,0));
        Assert.Equal(new[]{"valid","valid","blocked","skipped","skipped"},plan.Select(c=>c.Status));
        Assert.Empty(w.Buildings);Assert.Equal(1000,w.Stockpiles[1].Stone);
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

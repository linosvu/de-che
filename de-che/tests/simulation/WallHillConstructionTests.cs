using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;
namespace DeChe.Core.Tests;
public class WallHillConstructionTests
{
    private static WorldSimulation World(float slope)
    {
        var data=new DataRegistry();string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../data"));
        foreach(string p in Directory.GetFiles(root+"/units","*.json"))data.LoadUnit(p,File.ReadAllText(p));
        foreach(string p in Directory.GetFiles(root+"/buildings","*.json"))data.LoadBuilding(p,File.ReadAllText(p));
        var grid=WalkabilityGrid.OpenFlat(32);
        for(float z=-32;z<32;z+=.5f)for(float x=-32;x<32;x+=.5f)grid.SetHeight(x,z,3+slope*x);
        var paths=new GridBackedPathService(new StraightLinePathService(),grid);
        var w=new WorldSimulation(paths){Data=data,WalkGrid=grid,Paths=paths};
        w.TechTrees[1]=new(){PlayerId=1,CurrentAge=Age.Feudal};w.Stockpiles[1]=new(){PlayerId=1,Stone=1000};return w;
    }
    [Theory]
    [InlineData(.25f,10,0)] [InlineData(-.25f,10,0)] [InlineData(.25f,10,10)] [InlineData(-.25f,10,10)]
    public void BuilderFinishesAnUphillOrDownhillWall(float slope,int x,int z)
    {
        var w=World(slope);int worker=w.SpawnUnit(w.Data.CreateUnitState("villager",1,new(-4,0,-4)));
        w.ProcessTick([new BuildWallLineCommand(1,[worker],SimVec3.Zero,new(x,0,z))],1);
        int count=w.Buildings.Count;Assert.Equal(6,count);
        for(int i=0;i<2600;i++)w.ProcessTick([],1);
        Assert.All(w.Buildings.Values,b=>Assert.Equal(BuildingStatus.Complete,b.Status));
        Assert.All(w.Buildings.Values,b=>Assert.Equal(w.WalkGrid!.SampleHeight(b.Position),b.Position.Y));
    }
    [Fact]
    public void UnreachableSideWaitsWithoutSpamAndReplansAfterOpening()
    {
        var w=World(.25f);var at=new SimVec3(4,0,0);
        int site=w.SpawnBuilding(new(){PlayerId=1,BuildingType="stone_wall",Position=at with{Y=w.WalkGrid!.SampleHeight(at)},Status=BuildingStatus.UnderConstruction,CurrentHp=1,MaxHp=900});
        int worker=w.SpawnUnit(w.Data.CreateUnitState("villager",1,new(-4,0,0)));
        w.WalkGrid!.SetEntityBlocked(99999,SimVec3.Zero,.5f,32);
        int alerts=0;
        for(int i=0;i<80;i++)
            alerts+=w.ProcessTick(i==0?[new RepairCommand(1,[worker],site)]:[],1).Alerts.Count(a=>a.Type==AlertEventType.PathBlocked);
        Assert.Equal(1,w.Buildings[site].CurrentHp);Assert.True(w.Units[worker].Position.X<0);Assert.Equal(0,alerts);
        w.WalkGrid.ClearEntity(99999);
        for(int i=0;i<1800;i++)w.ProcessTick([],1);
        Assert.Equal(BuildingStatus.Complete,w.Buildings[site].Status);
    }
    [Fact]
    public void ResumeAFoundationBeyondCornerUsesReachableSide()
    {
        var w=World(.25f);
        // A queued line/turn and nearby rocks can block the closest stand cell.
        foreach(var p in new[]{new SimVec3(0,0,0),new SimVec3(2,0,0),new SimVec3(4,0,0),new SimVec3(4,0,2)})
            w.SpawnBuilding(new(){PlayerId=1,BuildingType="stone_wall",Position=p with{Y=w.WalkGrid!.SampleHeight(p)},Status=BuildingStatus.Complete,CurrentHp=900,MaxHp=900});
        var at=new SimVec3(6,0,2);
        int site=w.SpawnBuilding(new(){PlayerId=1,BuildingType="stone_wall",Position=at with{Y=w.WalkGrid!.SampleHeight(at)},Status=BuildingStatus.UnderConstruction,CurrentHp=1,MaxHp=900});
        w.SpawnResource(new(){Type=ResourceType.Stone,Position=new(6,0,0),Amount=10,FootprintX=2,FootprintZ=2});
        int worker=w.SpawnUnit(w.Data.CreateUnitState("villager",1,new(2,0,-3)));
        w.ProcessTick([new RepairCommand(1,[worker],site)],1);
        for(int i=0;i<1700;i++)w.ProcessTick([],1);
        Assert.Equal(BuildingStatus.Complete,w.Buildings[site].Status);
    }
}

using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class ProductionPopulationCapV1Tests
{
    private static WorldSimulation World()
    {
        var data=new DataRegistry();
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../data"));
        foreach(var file in Directory.GetFiles(Path.Combine(root,"units"),"*.json"))data.LoadUnit(file,File.ReadAllText(file));
        foreach(var file in Directory.GetFiles(Path.Combine(root,"buildings"),"*.json"))data.LoadBuilding(file,File.ReadAllText(file));
        var world=new WorldSimulation(new StraightLinePathService()) { Data=data };
        world.Stockpiles[1]=new() { PlayerId=1,Food=10000,Wood=10000,Gold=10000 };
        return world;
    }
    private static int Building(WorldSimulation w,string kind,int player=1,float x=0) => w.SpawnBuilding(new()
    { PlayerId=player,BuildingType=kind,Position=new(x,0,0),CurrentHp=100,MaxHp=100,Status=BuildingStatus.Complete,ExitOffset=new(0,0,5) });
    private static int Unit(WorldSimulation w,int player=1,float x=100) => w.SpawnUnit(w.Data.CreateUnitState("villager",player,new(x,0,100)));
    private static void Ready(WorldSimulation w,int building,string kind="villager",float remaining=0) =>
        w.Buildings[building]=w.Buildings[building] with { ConstructionQueue=[new(kind,remaining,new())] };
    private static void Advance(WorldSimulation w) => ProductionQueueSystem.Advance(w,[],new HashSet<int>());

    [Fact]
    public void TwoProducersCompeteForTheSameLastSlotWithoutExceedingCap()
    {
        var w=World();
        int a=Building(w,"town_center",x:0),b=Building(w,"town_center",x:20);
        for(int i=0;i<19;i++)Unit(w,x:100+i);
        Ready(w,a);Ready(w,b);
        Advance(w);
        Assert.Equal(20,PopulationSystem.ComputeCurrentPop(w.Units.Values,1));
        Assert.Empty(w.Buildings[a].ConstructionQueue);
        Assert.Single(w.Buildings[b].ConstructionQueue);
        Assert.True(w.Buildings[b].ProductionPopulationBlocked);
        for(int i=0;i<30;i++)Advance(w);
        Assert.Equal(20,w.Units.Count);
        Assert.False(w.Buildings[b].ProductionHalted);
    }

    [Fact]
    public void QueuesPauseAtCapAndResumeWhenUnitDies()
    {
        var w=World();int yard=Building(w,"town_center");
        for(int i=0;i<10;i++)Unit(w,x:100+i);
        Ready(w,yard,remaining:1);
        Advance(w);
        Assert.True(w.Buildings[yard].ProductionPopulationBlocked);
        Assert.Equal(1,w.Buildings[yard].ConstructionQueue[0].TimeRemaining);
        var victim=w.Units.Values.First();
        w.Units[victim.UnitId]=victim with { CurrentHp=0,Behavior=UnitBehavior.Dead };
        Advance(w);
        Assert.False(w.Buildings[yard].ProductionPopulationBlocked);
        Assert.Equal(.95f,w.Buildings[yard].ConstructionQueue[0].TimeRemaining,3);
    }

    [Fact]
    public void HousingDestroyedDuringTrainingFreezesProgressAndNewHousingResumes()
    {
        var w=World();int yard=Building(w,"town_center"),house=Building(w,"house",x:20);
        for(int i=0;i<10;i++)Unit(w,x:100+i);
        Ready(w,yard,remaining:1);
        Advance(w);
        float progress=w.Buildings[yard].ConstructionQueue[0].TimeRemaining;
        w.Buildings[house]=w.Buildings[house] with { Status=BuildingStatus.Destroyed };
        w.Stockpiles[1]=w.Stockpiles[1] with { CurrentPopulation=0,PopulationCap=200 };
        Advance(w);
        Assert.Equal(progress,w.Buildings[yard].ConstructionQueue[0].TimeRemaining);
        Assert.True(w.Buildings[yard].ProductionPopulationBlocked);
        w.Buildings[house]=w.Buildings[house] with { Status=BuildingStatus.Complete };
        Advance(w);
        Assert.False(w.Buildings[yard].ProductionPopulationBlocked);
        Assert.True(w.Buildings[yard].ConstructionQueue[0].TimeRemaining<progress);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(205)]
    public void ExistingQueuesCannotGrowPopulationAtOrAboveHardLimit(int count)
    {
        var w=World();int yard=Building(w,"town_center");
        for(int i=0;i<45;i++)Building(w,"house",x:20+i*5);
        for(int i=0;i<count;i++)Unit(w,x:100+i);
        Ready(w,yard);
        Advance(w);
        Assert.Equal(count,w.Units.Count);
        Assert.Single(w.Buildings[yard].ConstructionQueue);
    }

    [Fact]
    public void EnemyPopulationDoesNotConsumeLocalSlots()
    {
        var w=World();int a=Building(w,"town_center"),b=Building(w,"town_center",2,20);
        for(int i=0;i<10;i++)Unit(w,1,100+i);
        Ready(w,a);Ready(w,b);
        Advance(w);
        Assert.Single(w.Buildings[a].ConstructionQueue);
        Assert.Empty(w.Buildings[b].ConstructionQueue);
        Assert.Equal(1,PopulationSystem.ComputeCurrentPop(w.Units.Values,2));
    }

    [Fact]
    public void BlockedExitCannotBypassPopulationCheckAndResumesAfterSaveLoad()
    {
        var w=World();int yard=Building(w,"town_center");
        for(int i=0;i<10;i++)Unit(w,x:100+i);
        Ready(w,yard);
        w.Buildings[yard]=w.Buildings[yard] with { ProductionHalted=true,ExitBlockedTicks=10 };
        Advance(w);
        var snapshot=SaveSystem.FromJson(SaveSystem.ToJson(w.Capture(1)));
        w.Restore(snapshot);
        Advance(w);
        Assert.Equal(10,w.Units.Count);
        Assert.True(w.Buildings[yard].ProductionPopulationBlocked);
        w.Units.Remove(w.Units.Keys.First());
        Advance(w);
        Assert.Equal(10,w.Units.Count);
        Assert.Empty(w.Buildings[yard].ConstructionQueue);
        Assert.False(w.Buildings[yard].ProductionPopulationBlocked);
    }

    [Fact]
    public void CancellingPausedQueueKeepsRefundRulesAndClearsWaitingFlag()
    {
        var w=World();int yard=Building(w,"town_center");
        for(int i=0;i<10;i++)Unit(w,x:100+i);
        Ready(w,yard);
        Advance(w);
        Assert.True(ProductionQueueSystem.TryCancel(w,new CancelProductionCommand(1,yard,0),new HashSet<int>(),new HashSet<int>(),out _));
        Assert.Empty(w.Buildings[yard].ConstructionQueue);
        Assert.False(w.Buildings[yard].ProductionPopulationBlocked);
    }

    [Fact]
    public void BothCivilianAndMilitaryQueuesRespectSharedPopulation()
    {
        var w=World();int home=Building(w,"town_center"),barracks=Building(w,"barracks",x:20);
        for(int i=0;i<9;i++)Unit(w,x:100+i);
        Ready(w,home);Ready(w,barracks,"militiaman");
        Advance(w);
        Assert.Equal(10,w.Units.Count);
        Assert.True(w.Buildings[barracks].ProductionPopulationBlocked);
    }

    [Fact]
    public void LastOwnerEntityDisappearingResetsPopulationHud()
    {
        var w=World();w.Stockpiles[1]=w.Stockpiles[1] with { CurrentPopulation=10,PopulationCap=20 };
        PopulationSystem.Sync(w.Units,w.Buildings,w.Stockpiles,w.Data,new HashSet<int>());
        Assert.Equal(0,w.Stockpiles[1].CurrentPopulation);
        Assert.Equal(0,w.Stockpiles[1].PopulationCap);
    }
}

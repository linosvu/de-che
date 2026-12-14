using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;
using Xunit.Abstractions;
namespace DeChe.Core.Tests;
public class DynamicWallCombatTests(ITestOutputHelper output)
{
    private sealed class Tracked(IMovementAlgorithm inner):IMovementAlgorithm
    {
        public int Orders,AttackOverrides;
        public UnitState PrepareSpawn(UnitState t)=>inner.PrepareSpawn(t);
        public MovementTickResult Advance(MovementTickInput input)
        {
            foreach(var m in input.Directives.OfType<MoveUnits>())
            {Orders+=m.UnitIds.Length;if(m.Priority!=2)AttackOverrides+=input.Units.Count(u=>m.UnitIds.Contains(u.UnitId)&&u.Behavior==UnitBehavior.Attacking);}
            return inner.Advance(input);
        }
    }
    [Theory]
    [InlineData(false,false)] [InlineData(true,false)] [InlineData(false,true)] [InlineData(true,true)]
    public void NewWallDoesNotContinuouslyRestartAttackers(bool ordered,bool sealedWall)
    {
        var data=new DataRegistry();string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../data"));
        foreach(string p in Directory.GetFiles(root+"/units","*.json"))data.LoadUnit(p,File.ReadAllText(p));
        foreach(string p in Directory.GetFiles(root+"/buildings","*.json"))data.LoadBuilding(p,File.ReadAllText(p));
        var grid=WalkabilityGrid.OpenFlat(32);var paths=new GridBackedPathService(new StraightLinePathService(),grid);
        var track=new Tracked(new DefaultMovementAlgorithm(paths){MaxPlansPerTick=2,EagerJoinPaths=false});
        var w=new WorldSimulation(track){Data=data,Paths=paths,WalkGrid=grid};
        int house=w.SpawnBuilding(new(){BuildingType="house",PlayerId=1,Position=new(12,0,0),MaxHp=100000,CurrentHp=100000,Status=BuildingStatus.Complete});
        int[] army=Enumerable.Range(0,12).Select(i=>w.SpawnUnit(data.CreateUnitState(i%3==0?"archer":"militiaman",2,new(-12-i/4*1.5f,0,-3+i%4*2)) with{MaxHp=10000,CurrentHp=10000})).ToArray();
        int flips=0;var last=new Dictionary<int,UnitBehavior>();var transitions=new Dictionary<string,int>();
        for(int tick=0;tick<500;tick++)
        {
            if(tick==30)
                for(int z=sealedWall?-32:-6;z<=(sealedWall?30:6);z+=2)w.SpawnBuilding(new(){BuildingType="stone_wall",PlayerId=1,Position=new(0,0,z),MaxHp=900,CurrentHp=900,Armor=8,Status=BuildingStatus.Complete});
            if(tick==80)w.SpawnUnit(data.CreateUnitState("villager",1,new(-3,0,0)) with{MaxHp=100000,CurrentHp=100000,Combat=new(){Stance=CombatStance.NoAttack}});
            w.ProcessTick(tick==0?[ordered?new AttackCommand(2,army,house):new AttackMoveCommand(2,army,new(12,0,0))]:[],1);
            foreach(int id in army)
            {
                var u=w.Units[id];
                if(tick>100&&last.TryGetValue(id,out var old)&&old!=u.Behavior){flips++;string key=$"{old}->{u.Behavior}";transitions[key]=transitions.GetValueOrDefault(key)+1;}
                last[id]=u.Behavior;
            }
        }
        output.WriteLine($"ordered={ordered} sealed={sealedWall} orders={track.Orders} pose_overrides={track.AttackOverrides} flips={flips} paths={w.PathRequests}");
        output.WriteLine(string.Join(", ",transitions.Select(t=>$"{t.Key}={t.Value}")));
        Assert.Equal(0,track.AttackOverrides); // Intentional ranged retreat (priority 2) is counted separately.
        Assert.InRange(flips,0,120);
        Assert.InRange(track.Orders,0,300);
    }
}

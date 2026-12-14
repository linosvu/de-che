using System.Collections.Generic;
using System.Linq;
using DeChe.Core.Commands;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Systems;
using DeChe.Nodes;
using Godot;

public partial class DynamicWallCombatV3Fixture:RefCounted
{
    private sealed class Tracked(IMovementAlgorithm inner):IMovementAlgorithm
    {
        public int Orders,Overrides;
        public UnitState PrepareSpawn(UnitState t)=>inner.PrepareSpawn(t);
        public MovementTickResult Advance(MovementTickInput input)
        {
            foreach(var m in input.Directives.OfType<MoveUnits>())
            {
                Orders+=m.UnitIds.Length;
                if(m.Priority!=2)Overrides+=input.Units.Count(u=>m.UnitIds.Contains(u.UnitId)&&u.Behavior==UnitBehavior.Attacking);
            }
            return inner.Advance(input);
        }
    }
    private Tracked _movement=null!;
    private int[] _army=[];
    private readonly Dictionary<int,UnitBehavior> _previous=new();
    private int _flips;
    private int _house;
    private bool _ordered;
    public void configure(SimulationManager manager,bool ordered)
    {
        _ordered=ordered;
        var w=manager.World!;var grid=WalkabilityGrid.OpenFlat(32);
        var paths=new GridBackedPathService(new StraightLinePathService(),grid);
        _movement=new(new DefaultMovementAlgorithm(paths){MaxPlansPerTick=2,EagerJoinPaths=false});
        w.WalkGrid=grid;w.Paths=paths;w.ReplaceMovement(_movement);
        _house=w.SpawnBuilding(new(){BuildingType="house",PlayerId=1,Position=new(12,0,0),MaxHp=100000,CurrentHp=100000,Status=BuildingStatus.Complete});
        _army=Enumerable.Range(0,12).Select(i=>w.SpawnUnit(w.Data.CreateUnitState(i%3==0?"archer":"militiaman",2,new(-12-i/4*1.5f,0,-3+i%4*2)) with{MaxHp=10000,CurrentHp=10000})).ToArray();
        manager.submit_command(ordered?"attack":"attack_move",new Godot.Collections.Dictionary{
            ["player_id"]=2,["unit_ids"]=_army,["target_id"]=_house,["destination"]=new Vector3(12,0,0)});
    }
    public Godot.Collections.Dictionary poll(SimulationManager manager)
    {
        var w=manager.World!;
        if(w.CurrentTick==30)
            for(int z=-6;z<=6;z+=2)w.SpawnBuilding(new(){BuildingType="stone_wall",PlayerId=1,Position=new(0,0,z),MaxHp=900,CurrentHp=900,Armor=8,Status=BuildingStatus.Complete});
        if(w.CurrentTick==80)w.SpawnUnit(w.Data.CreateUnitState("villager",1,new(-3,0,0)) with{
            MaxHp=100000,CurrentHp=100000,Combat=new(){Stance=CombatStance.NoAttack}});
        foreach(int id in _army)
        {
            var u=w.Units[id];
            if(w.CurrentTick>100&&_previous.TryGetValue(id,out var old)&&old!=u.Behavior)_flips++;
            _previous[id]=u.Behavior;
        }
        return new(){["orders"]=_movement.Orders,["overrides"]=_movement.Overrides,["flips"]=_flips,
            ["count"]=_army.Length,["ordered"]=_ordered,
            ["passed"]=_movement.Overrides==0&&_movement.Orders<=300&&_flips<=120};
    }
}

using System.Collections.Generic;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Systems;
using DeChe.Nodes;
using Godot;

// Same-site A and B deliberately reproduce the old worker-relative selection.
public partial class GatherRelocationFixture : RefCounted
{
    private readonly List<(int Worker,int A,int B,int CampB,int Cargo)> _cases = new();
    private readonly Dictionary<int,int> _previousCargo = new();
    private readonly Dictionary<int,SimVec3> _previousPosition = new();
    private readonly HashSet<int> _arrived = new();
    private readonly HashSet<int> _deposited = new();
    private bool _failed;

    public Godot.Collections.Array configure(SimulationManager manager)
    {
        var world = manager.World!;
        var grid = WalkabilityGrid.OpenFlat(80);
        var paths = new GridBackedPathService(new StraightLinePathService(),grid);
        world.WalkGrid = grid;
        world.Paths = paths;
        world.ReplaceMovement(new DefaultMovementAlgorithm(paths){MaxPlansPerTick=4});
        world.Stockpiles[1] = new Stockpile{PlayerId=1};
        var cases = new Godot.Collections.Array();
        for(int lane=0;lane<3;lane++)
        {
            float z=-24+lane*24;
            int site=lane+1;
            int a=world.SpawnResource(new ResourceNodeState{Type=ResourceType.Wood,Position=new(2,0,z),Amount=100,WorksiteId=site});
            int b=world.SpawnResource(new ResourceNodeState{Type=ResourceType.Wood,Position=new(30,0,z),Amount=1000,WorksiteId=site});
            foreach(float x in new[]{0f,29.2f}) world.SpawnBuilding(new BuildingState{
                BuildingType="lumber_camp",PlayerId=1,Status=BuildingStatus.Complete,MaxHp=600,CurrentHp=600,Position=new(x,0,z+6)});
            int campB=0;
            foreach(var building in world.Buildings.Values)
                if(building.Position.X>20 && building.Position.Z==z+6)campB=building.BuildingId;
            int cargo=lane==0?0:lane==1?7:10;
            int worker=world.SpawnUnit(world.Data.CreateUnitState("villager",1,new(0,0,z)) with{
                CarriedAmount=cargo,CarriedResourceType=cargo>0?ResourceType.Wood:null});
            _cases.Add((worker,a,b,campB,cargo));
            _previousCargo[worker]=cargo;
            _previousPosition[worker]=new(0,0,z);
            cases.Add(new Godot.Collections.Dictionary{["worker"]=worker,["target"]=b,["z"]=z});
        }
        return cases;
    }

    public Godot.Collections.Dictionary poll(SimulationManager manager)
    {
        var world=manager.World!;
        foreach(var c in _cases)
        {
            var unit=world.Units[c.Worker];
            if(unit.Position.X>26)_arrived.Add(c.Worker);
            if(world.CurrentTick>5 && (unit.GatheringResourceId!=c.B || unit.GatherOrder?.Position.X!=30))_failed=true;
            if(world.Resources[c.A].Amount!=100)_failed=true;
            if(unit.GatherDropOffId is int drop && drop!=c.CampB)_failed=true;
            if(_previousCargo[c.Worker]>unit.CarriedAmount)
            {
                var pos=_previousPosition[c.Worker];
                if(!_arrived.Contains(c.Worker) || ResourceSystem.DistanceToFootprint(pos,world.Buildings[c.CampB].Position,4,4)>1.0001f)_failed=true;
                _deposited.Add(c.Worker);
            }
            _previousCargo[c.Worker]=unit.CarriedAmount;
            _previousPosition[c.Worker]=unit.Position;
        }
        return new(){["failed"]=_failed,["complete"]=!_failed && _deposited.Count==3,
            ["arrived"]=_arrived.Count,["deposited"]=_deposited.Count,["wood"]=world.Stockpiles[1].Wood,
            ["searches"]=world.Gathering.Searches,["visits"]=world.Gathering.Visits};
    }
}

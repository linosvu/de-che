using DeChe.Core.Models;
using DeChe.Core.Systems;
using DeChe.Nodes;
using Godot;
public partial class WallTerrainV3Fixture:RefCounted
{
    public int setup(SimulationManager manager)
    {
        var w=manager.World!;w.Terrain=null;var grid=WalkabilityGrid.OpenFlat(32);
        for(float z=-32;z<32;z+=.5f)for(float x=-32;x<32;x+=.5f)grid.SetHeight(x,z,3+.25f*x);
        var paths=new GridBackedPathService(new StraightLinePathService(),grid);w.Paths=paths;w.WalkGrid=grid;
        w.ReplaceMovement(new DeChe.Core.Movement.DefaultMovementAlgorithm(paths));
        w.TechTrees[1]=new(){PlayerId=1,CurrentAge=Age.Feudal};
        int Add(float x,float z,bool done)=>w.SpawnBuilding(new(){PlayerId=1,BuildingType="stone_wall",Position=new(x,grid.SampleHeight(new(x,0,z)),z),
            Status=done?BuildingStatus.Complete:BuildingStatus.UnderConstruction,CurrentHp=done?900:1,MaxHp=900});
        Add(0,0,true);Add(2,0,true);Add(4,0,true);Add(4,2,true);int site=Add(6,2,false);
        w.SpawnResource(new(){Type=ResourceType.Stone,Position=new(6,grid.SampleHeight(new(6,0,0)),0),Amount=10,FootprintX=2,FootprintZ=2});
        int worker=w.SpawnUnit(w.Data.CreateUnitState("villager",1,new(2,0,-3)));
        manager.submit_command("repair",new Godot.Collections.Dictionary{["player_id"]=1,["unit_ids"]=new int[]{worker},["building_id"]=site});
        // Separate sloped samples exceed the old 0.8 join limit.
        Add(-8,8,true);Add(-6,8,true);
        int a=Add(-4,8,true);int b=Add(-2,8,true);
        w.Buildings[b]=w.Buildings[b] with{Position=w.Buildings[a].Position+new SimVec3(2,1,0)};
        return site;
    }
}

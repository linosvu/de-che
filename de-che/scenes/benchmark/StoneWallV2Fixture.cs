using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;
public partial class StoneWallV2Fixture:RefCounted
{
    public void configure(SimulationManager manager)=>manager.World!.TechTrees[1]=new(){PlayerId=1,CurrentAge=Age.Feudal};
    public void attack(SimulationManager manager,int target)
    {
        var w=manager.World!;var b=w.Buildings[target];w.Buildings[target]=b with{CurrentHp=25};
        int ram=w.SpawnUnit(w.Data.CreateUnitState("battering_ram",2,b.Position+new SimVec3(0,0,-1.8f)));
        manager.submit_command("attack",new Godot.Collections.Dictionary{["player_id"]=2,["unit_ids"]=new int[]{ram},["target_id"]=target});
    }
}

using System;
using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;
public partial class CarryWoodV1Fixture:RefCounted
{
    public void cargo(SimulationManager manager,int id,string type,int amount)
    {
        var w=manager.World!;var unit=w.Units[id];
        w.Units[id]=unit with{CarriedAmount=amount,CarriedResourceType=Enum.Parse<ResourceType>(type,true),
            Behavior=UnitBehavior.Idle,GatheringResourceId=null,GatheringBuildingId=null,GatherType=null,
            GatherWorksiteId=0,GatherNeedsSearch=false,PreviousWork=null};
        manager.submit_command("stance",new Godot.Collections.Dictionary{["player_id"]=unit.PlayerId,["unit_ids"]=new int[]{id},["stance"]="defensive"});
    }
}

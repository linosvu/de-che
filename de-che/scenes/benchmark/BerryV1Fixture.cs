using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;
public partial class BerryV1Fixture:RefCounted
{
    public void farm_pose(SimulationManager manager,int id)
    {
        var w=manager.World!;
        int farm=w.SpawnBuilding(new(){PlayerId=1,BuildingType="farm",Position=new(25,0,0),Status=BuildingStatus.Complete,CurrentHp=480,MaxHp=480,FoodRemaining=100,FoodCapacity=100});
        w.Units[id]=w.Units[id] with{Position=new(25,0,0),Behavior=UnitBehavior.Gathering,GatheringResourceId=null,GatheringBuildingId=farm,ConstructionBuildingId=null,BuildOrder=[],GatherType=ResourceType.Food,CarriedAmount=1,CarriedResourceType=ResourceType.Food};
        manager.submit_command("stance",new Godot.Collections.Dictionary{["player_id"]=1,["unit_ids"]=new int[]{id},["stance"]="defensive"});
    }
}

using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;
public partial class FarmingV1Fixture:RefCounted
{
    public int farm(SimulationManager manager,int food=12)
    {
        return manager.World!.SpawnBuilding(new(){PlayerId=1,BuildingType="farm",Position=SimVec3.Zero,Status=BuildingStatus.Complete,
            CurrentHp=480,MaxHp=480,FoodRemaining=food,FoodCapacity=food});
    }
    public void grain(SimulationManager manager,int worker)
    {
        var w=manager.World!;
        w.Units[worker]=w.Units[worker] with{CarriedAmount=3,CarriedResourceType=ResourceType.Food,CarriedFromFarm=true,
            GatheringBuildingId=null,GatheringResourceId=null,GatherType=null,PreviousWork=null,FarmWorkOrder=null,Behavior=UnitBehavior.Idle};
        manager.submit_command("stance",new Godot.Collections.Dictionary{["player_id"]=1,["unit_ids"]=new int[]{worker},["stance"]="defensive"});
    }
}

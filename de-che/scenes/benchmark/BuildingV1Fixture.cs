using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;
public partial class BuildingV1Fixture:RefCounted
{
    public int[] sites(SimulationManager manager)
    {
        var w=manager.World!;
        int Add(float x)=>w.SpawnBuilding(new(){PlayerId=1,BuildingType="house",Position=new(x,0,0),Status=BuildingStatus.UnderConstruction,CurrentHp=1,MaxHp=550});
        return [Add(0),Add(7)];
    }
    public void queue(SimulationManager manager,int worker,int next)
    {
        var w=manager.World!;w.Units[worker]=w.Units[worker] with{BuildOrder=[next]};
    }
}

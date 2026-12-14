using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;
using System.Linq;

public partial class ProductionPopulationCapV1Fixture : RefCounted
{
    public void fill(SimulationManager manager)
    {
        var world=manager.World!;
        for(int i=0;i<19;i++)world.SpawnUnit(world.Data.CreateUnitState("villager",1,new(80+i,0,80)));
    }
    public void finish(SimulationManager manager)
    {
        foreach(var building in manager.World!.Buildings.Values.ToArray())
            if(building.ConstructionQueue.Count>0)
            {
                var queue=building.ConstructionQueue.ToList();
                queue[0]=queue[0] with { TimeRemaining=0 };
                manager.World.Buildings[building.BuildingId]=building with { ConstructionQueue=queue };
            }
    }
    public void free_slot(SimulationManager manager)
    {
        var world=manager.World!;
        var victim=world.Units.Values.First(u=>u.Position.X>=80);
        world.Units[victim.UnitId]=victim with { CurrentHp=0,Behavior=UnitBehavior.Dead };
    }
}

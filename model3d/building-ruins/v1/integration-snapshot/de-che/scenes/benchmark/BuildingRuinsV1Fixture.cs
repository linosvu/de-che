using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;

public partial class BuildingRuinsV1Fixture : RefCounted
{
    public int destroy(SimulationManager manager, int target)
    {
        var world = manager.World!;
        var building = world.Buildings[target];
        int attacker = world.SpawnUnit(world.Data.CreateUnitState("militiaman", 2, building.Position + new SimVec3(-2.75f, 0, 0)));
        world.Units[attacker] = world.Units[attacker] with { Damage = 100000, AttackTargetId = target, AttackOrdered = true };
        return attacker;
    }
}

using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Systems;
using DeChe.Nodes;
using Godot;

// Controlled straight routes for the runtime gait/cargo regression scene.
public partial class FarmerPacingFixture : RefCounted
{
    public void configure(SimulationManager manager)
    {
        var world = manager.World!;
        var paths = new StraightLinePathService();
        world.WalkGrid = null;
        world.Paths = paths;
        world.ReplaceMovement(new DefaultMovementAlgorithm(paths));
    }

    public void set_cargo(SimulationManager manager, int id, int amount)
    {
        var world = manager.World!;
        world.Units[id] = world.Units[id] with
        {
            CarriedAmount = amount,
            CarriedResourceType = amount > 0 ? ResourceType.Wood : null,
        };
    }
}

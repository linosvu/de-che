using DeChe.Core.Movement;
using DeChe.Core.Systems;
using DeChe.Nodes;
using Godot;

// Controlled grid fixture for the renderer/HUD worker regression scene.
public partial class WorkerGameplayFixture : RefCounted
{
    public void configure(SimulationManager manager)
    {
        var world = manager.World!;
        var grid = WalkabilityGrid.OpenFlat(64);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid, 1.15f);
        world.WalkGrid = grid;
        world.Paths = paths;
        world.ReplaceMovement(new DefaultMovementAlgorithm(paths)
            { MaxPlansPerTick = 2, EagerJoinPaths = false, ParallelProposals = true });
    }
}

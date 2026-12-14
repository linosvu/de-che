using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;

// Only the art/gameplay check starts in Feudal; normal age gates stay intact.
public partial class BlacksmithAssetFixture : RefCounted
{
    public void configure(SimulationManager manager)
    {
        manager.World!.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
    }
}

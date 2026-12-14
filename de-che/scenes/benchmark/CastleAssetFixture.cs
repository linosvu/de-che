using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;

// Scene-only setup: production age requirements in the game remain unchanged.
public partial class CastleAssetFixture : RefCounted
{
    public void configure(SimulationManager manager)
    {
        manager.World!.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Castle };
    }
}

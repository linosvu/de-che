using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;

// Test-only age for castle trebuchet production. No change to normal age gates.
public partial class ImperialAssetFixture : RefCounted
{
    public void configure(SimulationManager manager)
    {
        manager.World!.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Imperial };
    }
}

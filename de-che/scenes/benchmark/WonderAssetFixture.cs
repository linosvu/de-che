using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;

// Only advances an already placed test construction close to completion.
// Production costs, age gates, builders and completion logic remain real.
public partial class WonderAssetFixture : RefCounted
{
    public void near_completion(SimulationManager manager, int id)
    {
        var world = manager.World!;
        var building = world.Buildings[id];
        world.Buildings[id] = building with
        {
            CurrentHp = building.MaxHp - 2,
            BuildCredit = building.MaxHp - 3,
        };
    }
}

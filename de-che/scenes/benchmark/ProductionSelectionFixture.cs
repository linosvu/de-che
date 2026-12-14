using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;
using System.Linq;

public partial class ProductionSelectionFixture : RefCounted
{
    public void configure(SimulationManager manager)
    {
        manager.World!.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Imperial };
    }

    // Skip the wait in this regression scene, then use real production/spawning.
    public void finish_fronts(SimulationManager manager)
    {
        var world = manager.World!;
        foreach (int id in world.Buildings.Keys.ToArray())
        {
            var building = world.Buildings[id];
            if (building.ConstructionQueue.Count == 0) continue;
            var queue = building.ConstructionQueue.ToList();
            queue[0] = queue[0] with { TimeRemaining = 0 };
            world.Buildings[id] = building with { ConstructionQueue = queue };
        }
    }

    public int unfinished(SimulationManager manager) => manager.World!.SpawnBuilding(new BuildingState
    {
        PlayerId = 1, BuildingType = "town_center", Status = BuildingStatus.UnderConstruction,
        Position = new(60, 0, 0), CurrentHp = 1, MaxHp = 2400,
    });
}

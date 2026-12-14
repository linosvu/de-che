using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;

public partial class RelicAssetFixture : RefCounted
{
    public int held(SimulationManager manager) => manager.World!.HeldRelics.TryGetValue(1, out int count) ? count : 0;

    // Exercise the real combat death/drop path without another long pickup trip.
    public int drop_on_death(SimulationManager manager)
    {
        var world = manager.World!;
        int carrier = world.SpawnUnit(world.Data.CreateUnitState("monk", 1, new(-12, 0, 0)) with
        {
            CurrentHp = 1, CarriedAmount = 1, CarriedResourceType = ResourceType.Relic,
        });
        int foe = world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new(-11.5f, 0, 0)));
        manager.submit_command("attack", new Godot.Collections.Dictionary
        {
            ["player_id"] = 2, ["unit_ids"] = new int[] { foe }, ["target_id"] = carrier,
        });
        return carrier;
    }
}

using DeChe.Core.Models;
using DeChe.Nodes;
using Godot;

// Reproduce the report in the running engine using normal unit/building stats.
public partial class SiegeInterruptionFixture : RefCounted
{
    public Godot.Collections.Dictionary configure(SimulationManager manager)
    {
        new WorkerGameplayFixture().configure(manager);
        var world = manager.World!;
        var town = world.Data.Buildings["town_center"];
        int townId = world.SpawnBuilding(new BuildingState { PlayerId = 1, BuildingType = "town_center", Position = SimVec3.Zero,
            Status = BuildingStatus.Complete, MaxHp = town.MaxHp, CurrentHp = town.MaxHp, Armor = town.Armor });
        var army = new int[5];
        for (int i = 0; i < army.Length; i++)
            army[i] = world.SpawnUnit(world.Data.CreateUnitState(i % 2 == 0 ? "militiaman" : "archer", 2, new SimVec3(i - 2.5f, 0, 12)));
        var villagers = new int[3];
        for (int i = 0; i < villagers.Length; i++)
            villagers[i] = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(i - 1, 0, 8)) with
                { Combat = new() { Stance = CombatStance.NoAttack } });
        return new() { ["town"] = townId, ["army"] = army, ["villagers"] = villagers };
    }
}

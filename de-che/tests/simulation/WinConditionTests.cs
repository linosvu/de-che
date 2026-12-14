using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class WinConditionTests
{
    [Fact]
    public void OnePlayerNeverWinsByExisting()
    {
        var (world, ticks) = Match();
        world.SpawnUnit(world.Data.CreateUnitState("villager", 1, SimVec3.Zero));
        for (int t = 0; t < 3; t++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff) && diff.GameResult is null);
        Assert.False(world.IsFinished);
    }

    [Fact]
    public void TownCenterKeepsAPlayerAliveAfterTheLastVillagerDies()
    {
        var (world, ticks, attacker, foe) = Fight();
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 2, BuildingType = "town_center", Position = new SimVec3(8f, 0f, 0f),
            Status = BuildingStatus.Complete, MaxHp = 40, CurrentHp = 40,
        });
        world.Units[foe] = world.Units[foe] with { CurrentHp = 1 };
        ticks.Enqueue(new AttackCommand(1, new[] { attacker }, foe));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));
        Assert.Null(diff!.GameResult);
        Assert.False(world.IsFinished);
        Assert.False(world.Units.ContainsKey(foe));
    }

    [Fact]
    public void DestroyingTheLastTownCenterEndsTheMatchAndStopsTheNextTick()
    {
        var (world, ticks, attacker, _) = Fight();
        int tc = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 2, BuildingType = "town_center", Position = new SimVec3(3f, 0f, 0f),
            Status = BuildingStatus.Complete, MaxHp = 30, CurrentHp = 1, Armor = 0,
        });
        world.Units.Remove(world.Units.Values.Single(u => u.PlayerId == 2).UnitId);
        world.Units[attacker] = world.Units[attacker] with { CooldownRemaining = 0f };
        var before = world.Units[attacker].Position;
        ticks.Enqueue(new AttackCommand(1, new[] { attacker }, tc));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));
        Assert.False(world.Buildings.ContainsKey(tc));
        Assert.Equal(1, diff!.GameResult!.WinnerPlayerId);
        Assert.Equal(WinMode.Annihilation, diff.GameResult.Mode);
        int tick = world.CurrentTick;
        ticks.Enqueue(new MoveCommand(1, new[] { attacker }, new SimVec3(20f, 0f, 0f)));
        Assert.False(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(tick, world.CurrentTick);
        Assert.Equal(before, world.Units[attacker].Position);
    }

    private static (WorldSimulation World, TickSystem Ticks, int Attacker, int Foe) Fight()
    {
        var (world, ticks) = Match();
        int attacker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, SimVec3.Zero));
        int foe = world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(0.8f, 0f, 0f)));
        return (world, ticks, attacker, foe);
    }

    private static (WorldSimulation World, TickSystem Ticks) Match()
    {
        var registry = new DataRegistry();
        registry.LoadUnit("villager", """
        {
          "unit_type": "villager", "display_name": "Dân", "age": "bronze", "armor_class": "infantry",
          "max_hp": 25, "damage": 3, "armor": 0, "attack_range": 1.0, "speed": 3.5, "cooldown": 2.0,
          "damage_bonus": {}, "cost": {}, "train_time": 25, "population": 1, "carry_capacity": 10,
          "gather_per_tick": 1, "can_attack": true, "is_gatherer": true, "collision_radius": 0.4,
          "collision_height": 1.75, "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        registry.LoadBuilding("town_center", """
        {
          "building_type": "town_center", "display_name": "Nhà", "age": "bronze", "max_hp": 2400,
          "armor": 0, "cost": {}, "build_time": 150, "size_class": "large",
          "footprint": { "x": 4.0, "z": 4.0 }, "collision_size": { "x": 4, "y": 4, "z": 4 },
          "interaction_radius": 2.0, "population_cap": 10, "drop_off": ["food"], "trains": [],
          "researches": [], "icon": "i", "glb_path": "g", "scene_path": "s", "exit_offset": { "x": 0, "y": 0, "z": 3 }
        }
        """);
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        return (world, new TickSystem(world));
    }
}

using System.Text.Json.Nodes;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class SerializationTests
{
    [Fact]
    public void SerializeDeserializeSerializeIsByteIdentical()
    {
        string first = SaveSystem.ToJson(Sample());
        string second = SaveSystem.ToJson(SaveSystem.FromJson(first));
        Assert.Equal(first, second);
    }

    [Fact]
    public void DefaultFieldsStayInTheFile()
    {
        string json = SaveSystem.ToJson(Sample());
        Assert.Contains("\"CarriedAmount\":0", json);
        Assert.Contains("\"X\":0.0000", json);
        Assert.Contains("\"Y\":0.0000", json);
        Assert.Contains("\"Z\":0.0000", json);
        Assert.Contains("\"Checksum\":\"\"", json);
    }

    [Fact]
    public void ChangingOneValueChangesTheChecksumAndABrokenFileIsRejected()
    {
        var saved = Sample();
        string original = SaveSystem.ComputeChecksum(saved);
        var hurt = saved with
        {
            Units = saved.Units.Select(unit => unit with { CurrentHp = unit.CurrentHp + 1 }).ToList(),
        };
        Assert.NotEqual(original, SaveSystem.ComputeChecksum(hurt));

        var node = JsonNode.Parse(SaveSystem.ToJson(saved))!;
        var body = node["snapshot"]!.AsObject();
        body["TickNumber"] = 9;
        var ex = Assert.Throws<SaveLoadException>(() => SaveSystem.FromJson(node.ToJsonString()));
        Assert.Contains("checksum", ex.Message);

        body.Remove("Units");
        var missing = Assert.Throws<SaveLoadException>(() => SaveSystem.FromJson(node.ToJsonString()));
        Assert.Contains("Units", missing.Message);
    }

    [Fact]
    public void LoadedGathererAndQueueContinueFromTheSavedTick()
    {
        var registry = Registry();
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        // Training must have real housing capacity, including after loading.
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "town_center", Position = new SimVec3(40f,0f,0f),
            Status = BuildingStatus.Complete, MaxHp = 100, CurrentHp = 100,
        });
        int tree = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Wood, Position = new SimVec3(4f, 0f, 0f), Amount = 80, FootprintX = 1f, FootprintZ = 1f,
        });
        int villager = world.SpawnUnit(registry.CreateUnitState("villager", 1, new SimVec3(4f, 0f, 0f)));
        world.Units[villager] = world.Units[villager] with
        {
            GatheringResourceId = tree,
            GatherType = ResourceType.Wood,
            CarriedResourceType = ResourceType.Wood,
            CarriedAmount = 3,
            Behavior = UnitBehavior.Gathering,
        };
        int camp = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "barracks", Position = new SimVec3(8f, 0f, 0f),
            Status = BuildingStatus.Complete, MaxHp = 100, CurrentHp = 100,
            ConstructionQueue = new List<ProductionQueueItem> { new("militiaman", 2f, new ResourceCost(60)) },
        });
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 40 };
        var ticks = new TickSystem(world);
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));

        int carried = world.Units[villager].CarriedAmount;
        int wood = world.Resources[tree].Amount;
        float remain = world.Buildings[camp].ConstructionQueue[0].TimeRemaining;
        string path = Path.Combine(Path.GetTempPath(), "deche-save-" + Guid.NewGuid().ToString("N") + ".json");
        SaveSystem.Save(world.Capture(1f), path);
        world.Units[villager] = world.Units[villager] with { CarriedAmount = 0, GatheringResourceId = null };
        world.Buildings[camp] = world.Buildings[camp] with { ConstructionQueue = new List<ProductionQueueItem>() };
        world.Restore(SaveSystem.Load(path));

        Assert.Equal(carried, world.Units[villager].CarriedAmount);
        Assert.Equal(tree, world.Units[villager].GatheringResourceId);
        Assert.Equal(remain, world.Buildings[camp].ConstructionQueue[0].TimeRemaining, 3);
        // Resume the saved fractional wood progress until the next +1, rather
        // than assuming every tick pays a whole unit of wood.
        for (int tick = 0; tick < 19; tick++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.True(world.Units[villager].CarriedAmount > carried);
        Assert.True(world.Resources[tree].Amount < wood);
        Assert.True(world.Buildings[camp].ConstructionQueue[0].TimeRemaining < remain);
        File.Delete(path);
    }

    [Fact]
    public void LoadedOpponentKeepsTheAttackClock()
    {
        var registry = Registry();
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        var ai = new AIController(AiDifficulty.Normal);
        ai.RestoreWave(world.CurrentTick);
        world.AddOpponent(2, ai);
        for (int i = 0; i < 5; i++)
            world.SpawnUnit(registry.CreateUnitState("militiaman", 2, new SimVec3(i, 0f, 0f)));
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "town_center", Position = new SimVec3(30f, 0f, 0f),
            Status = BuildingStatus.Complete, MaxHp = 100, CurrentHp = 100,
        });
        for (int i = 0; i < 6; i++)
            world.SpawnUnit(registry.CreateUnitState("villager", 2, new SimVec3(0f, 0f, 4f + i)));
        // Make the target observable; the attack timer must not depend on
        // omniscient knowledge of an unexplored town center.
        world.SpawnUnit(registry.CreateUnitState("villager", 2, new SimVec3(25, 0, 0)));

        var copy = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        copy.Restore(SaveSystem.FromJson(SaveSystem.ToJson(world.Capture(1.5f))));
        var kept = copy.Capture(1f).Opponents.Single();
        Assert.Equal(ai.LastAttackTick, kept.LastAttackTick);
        Assert.Equal(AiDifficulty.Normal, kept.Difficulty);

        var resumed = new TickSystem(copy);
        for (int i = 0; i < 10; i++)
            Assert.True(resumed.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.DoesNotContain(copy.Units.Values, unit => unit.AttackOrdered);

        var eager = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        eager.AddOpponent(2, new AIController(AiDifficulty.Normal));
        foreach (var unit in world.Units.Values)
            eager.SpawnUnit(unit with { UnitId = 0 });
        foreach (var building in world.Buildings.Values)
            eager.SpawnBuilding(building with { BuildingId = 0 });
        var rushing = new TickSystem(eager);
        for (int i = 0; i < 10; i++)
            rushing.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Contains(eager.Units.Values, unit => unit.AttackOrdered);
    }

    private static WorldSnapshot Sample() => new()
    {
        TickNumber = 4,
        GameSpeedMultiplier = 1f,
        NextEntityId = 3,
        Units = new List<UnitState> { new() { UnitId = 1, UnitType = "villager", Position = SimVec3.Zero } },
        Buildings = new List<BuildingState> { new() { BuildingId = 2, BuildingType = "house", Position = SimVec3.Zero } },
        Resources = new List<ResourceNodeState> { new() { ResourceId = 8, Position = SimVec3.Zero } },
        Stockpiles = new List<Stockpile> { new() { PlayerId = 1 } },
        TechTrees = new List<TechTreeState> { new() { PlayerId = 1 } },
        FogStates = new List<FogOfWarState> { new() { PlayerId = 1 } },
        Opponents = new List<AiSnapshot> { new(2, AiDifficulty.Easy, 12) },
    };

    private static DataRegistry Registry()
    {
        var registry = new DataRegistry();
        registry.LoadUnit("villager", """
        {
          "unit_type": "villager", "display_name": "Dân", "age": "bronze", "armor_class": "infantry",
          "max_hp": 25, "damage": 3, "armor": 0, "attack_range": 1, "speed": 3.5, "cooldown": 2,
          "damage_bonus": {}, "cost": {}, "train_time": 25, "population": 1, "carry_capacity": 10,
          "gather_per_tick": 1, "can_attack": true, "is_gatherer": true, "collision_radius": 0.4,
          "collision_height": 1.75, "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        registry.LoadUnit("militiaman", """
        {
          "unit_type": "militiaman", "display_name": "Quân", "age": "bronze", "armor_class": "infantry",
          "max_hp": 40, "damage": 4, "armor": 0, "attack_range": 1, "speed": 4, "cooldown": 2,
          "damage_bonus": {}, "cost": { "food": 60 }, "train_time": 21, "population": 1, "carry_capacity": 0,
          "can_attack": true, "is_gatherer": false, "collision_radius": 0.45, "collision_height": 1.8,
          "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        registry.LoadBuilding("barracks", """
        {
          "building_type": "barracks", "display_name": "Trại", "age": "bronze", "max_hp": 100,
          "armor": 0, "cost": { "wood": 175 }, "build_time": 50, "size_class": "medium",
          "footprint": { "x": 6, "z": 6 }, "collision_size": { "x": 6, "y": 3, "z": 6 },
          "population_cap": 0, "drop_off": [], "trains": ["militiaman"], "researches": [],
          "icon": "i", "glb_path": "g", "scene_path": "s", "exit_offset": { "x": 0, "y": 0, "z": 4 }
        }
        """);
        registry.LoadBuilding("town_center", """
        {
          "building_type": "town_center", "display_name": "Nhà", "age": "bronze", "max_hp": 100,
          "armor": 0, "cost": {}, "build_time": 150, "size_class": "large",
          "footprint": { "x": 8, "z": 8 }, "collision_size": { "x": 8, "y": 4, "z": 8 },
          "population_cap": 10, "drop_off": ["wood"], "trains": ["villager"], "researches": [],
          "icon": "i", "glb_path": "g", "scene_path": "s", "exit_offset": { "x": 0, "y": 0, "z": 4 }
        }
        """);
        Assert.Empty(registry.Errors);
        return registry;
    }
}

using CsCheck;
using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class StockpileTests
{
    [Fact]
    public void AddToStockpileNeverExceedsCap()
    {
        Gen.Int[0, ResourceSystem.MaxStockpile].Select(Gen.Int[0, 200_000]).Sample((current, amount) =>
        {
            int result = ResourceSystem.AddToStockpile(current, amount);
            Assert.InRange(result, current, ResourceSystem.MaxStockpile);
            Assert.Equal(Math.Min(current + amount, ResourceSystem.MaxStockpile), result);
        }, iter: 200);
    }

    [Fact]
    public void TrySpendRejectsWhenAnyResourceIsShort()
    {
        Gen.Int[0, 100].Select(Gen.Int[0, 100], Gen.Int[0, 100], Gen.Int[0, 100])
            .Select(Gen.Int[0, 150], Gen.Int[0, 150], Gen.Int[0, 150], Gen.Int[0, 150])
            .Sample(packed =>
            {
                var ((food, wood, gold, stone), costFood, costWood, costGold, costStone) = packed;
                var pile = new Stockpile { PlayerId = 1, Food = food, Wood = wood, Gold = gold, Stone = stone };
                var cost = new ResourceCost(costFood, costWood, costGold, costStone);
                bool ok = ResourceSystem.TrySpend(pile, cost, out var updated, out var reason);
                bool affordable = food >= costFood && wood >= costWood && gold >= costGold && stone >= costStone;
                Assert.Equal(affordable, ok);
                if (ok)
                {
                    Assert.Null(reason);
                    Assert.Equal(food - costFood, updated.Food);
                    Assert.Equal(wood - costWood, updated.Wood);
                }
                else
                {
                    Assert.Equal(pile, updated);
                    Assert.False(string.IsNullOrEmpty(reason));
                }
            }, iter: 200);
    }

    [Fact]
    public void VillagerCompletesTenGatherDepositCycles()
    {
        var (world, ticks) = NewEconomy();
        int tree = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Wood, Position = new SimVec3(16f, 0f, 0f), Amount = 250, FootprintX = 1f, FootprintZ = 1f,
        });
        int id = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(0f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        ticks.Enqueue(new GatherCommand(1, new[] { id }, tree));

        for (int t = 0; t < 8000 && world.Stockpiles[1].Wood < 100; t++)
        {
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
            int carried = world.Units[id].CarriedAmount;
            int left = world.Resources.TryGetValue(tree, out var node) ? node.Amount : 0;
            Assert.Equal(250, world.Stockpiles[1].Wood + carried + left);
        }

        Assert.Equal(100, world.Stockpiles[1].Wood);
        Assert.Equal(150, world.Resources[tree].Amount);
    }

    [Fact]
    public void DepletedNodeIsRemovedAndPartialCarryIsDeposited()
    {
        var (world, ticks) = NewEconomy();
        int tree = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Wood, Position = new SimVec3(6f, 0f, 0f), Amount = 4, FootprintX = 1f, FootprintZ = 1f,
        });
        int id = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(4f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        ticks.Enqueue(new GatherCommand(1, new[] { id }, tree));

        bool sawEmpty = false;
        bool started = false;
        for (int t = 0; t < 2000; t++)
        {
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff);
            if (diff.RemovedResourceIds.Contains(tree))
                sawEmpty = true;
            if (world.Units[id].Behavior != UnitBehavior.Idle)
                started = true;
            if (started && world.Units[id].Behavior == UnitBehavior.Idle)
                break;
        }

        Assert.True(sawEmpty);
        Assert.False(world.Resources.ContainsKey(tree));
        Assert.Equal(4, world.Stockpiles[1].Wood);
        Assert.Equal(0, world.Units[id].CarriedAmount);
        Assert.Null(world.Units[id].GatheringResourceId);
        Assert.Equal(UnitBehavior.Idle, world.Units[id].Behavior);
    }

    [Fact]
    public void VillagerChopsNearbyTreesUntilTheGroveIsGone()
    {
        var (world, ticks) = NewEconomy();
        int first = Tree(world, 2f, 0f, 5);
        int second = Tree(world, 4.4f, 0f, 5);
        int third = Tree(world, 6.8f, 0f, 5);
        int far = Tree(world, 80f, 0f, 40);
        int gold = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Gold, Position = new SimVec3(4.4f, 0f, 2.4f), Amount = 40, FootprintX = 1f, FootprintZ = 1f,
        });
        int id = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(0f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        ticks.Enqueue(new GatherCommand(1, new[] { id }, first));

        bool started = false;
        for (int t = 0; t < 4000; t++)
        {
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
            if (world.Units[id].Behavior != UnitBehavior.Idle)
                started = true;
            if (started && world.Units[id].Behavior == UnitBehavior.Idle && world.Units[id].GatheringResourceId is null)
                break;
        }

        Assert.True(started);
        Assert.Equal(15, world.Stockpiles[1].Wood);
        Assert.Equal(0, world.Units[id].CarriedAmount);
        Assert.Null(world.Units[id].GatheringResourceId);
        Assert.False(world.Resources.ContainsKey(first));
        Assert.False(world.Resources.ContainsKey(second));
        Assert.False(world.Resources.ContainsKey(third));
        Assert.Equal(40, world.Resources[far].Amount);
        Assert.Equal(40, world.Resources[gold].Amount);
    }

    private static int Tree(WorldSimulation world, float x, float z, int amount) =>
        world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Wood, Position = new SimVec3(x, 0f, z), Amount = amount, FootprintX = 1f, FootprintZ = 1f,
        });

    [Fact]
    public void VillagerDropsWoodAtTheNearerLumberCamp()
    {
        var (world, ticks) = NewEconomy();
        world.Data.LoadBuilding("lumber_camp", """
        {
          "building_type": "lumber_camp", "display_name": "Trại Gỗ", "age": "bronze", "max_hp": 600,
          "armor": 0, "line_of_sight": 4, "cost": { "wood": 100 }, "build_time": 20, "size_class": "small",
          "footprint": { "x": 3, "z": 3 }, "collision_size": { "x": 3, "y": 2, "z": 3 },
          "interaction_radius": 1, "population_cap": 0, "drop_off": ["wood"], "trains": [],
          "researches": [], "icon": "i", "glb_path": "g", "scene_path": "s", "exit_offset": { "x": 0, "y": 0, "z": 2 }
        }
        """);
        Assert.Empty(world.Data.Errors);
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "lumber_camp", Position = new SimVec3(5f, 0f, 0f),
            Status = BuildingStatus.Complete, MaxHp = 600, CurrentHp = 600,
        });
        int tree = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Wood, Position = new SimVec3(2f, 0f, 0f), Amount = 40, FootprintX = 1f, FootprintZ = 1f,
        });
        int id = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, SimVec3.Zero));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        ticks.Enqueue(new GatherCommand(1, new[] { id }, tree));
        for (int t = 0; t < 1200; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);

        Assert.Equal(40, world.Stockpiles[1].Wood);
        Assert.True(world.Units[id].Position.X > 1f);
    }

    [Fact]
    public void FullVillagerWaitsWhenNoDropOffExists()
    {
        var (world, ticks) = NewEconomy(dropOff: false);
        int tree = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Wood, Position = new SimVec3(2f, 0f, 0f), Amount = 40, FootprintX = 1f, FootprintZ = 1f,
        });
        int id = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(0f, 0f, 0f)));
        ticks.Enqueue(new GatherCommand(1, new[] { id }, tree));
        for (int t = 0; t < 200; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);

        var unit = world.Units[id];
        Assert.Equal(10, unit.CarriedAmount);
        Assert.Equal(UnitBehavior.Idle, unit.Behavior);
        Assert.Equal(30, world.Resources[tree].Amount);
        Assert.Equal(0, world.Stockpiles.TryGetValue(1, out var pile) ? pile.Wood : 0);
    }

    [Fact]
    public void GoldNodeFillsCarryAndShrinks()
    {
        var (world, ticks) = NewEconomy();
        int mine = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Gold, Position = new SimVec3(2f, 0f, 0f), Amount = 40, FootprintX = 2f, FootprintZ = 2f,
        });
        int id = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(0f, 0f, 0f)));
        ticks.Enqueue(new GatherCommand(1, new[] { id }, mine));
        for (int t = 0; t < 3; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);

        Assert.Equal(ResourceType.Gold, world.Units[id].CarriedResourceType);
        Assert.True(world.Units[id].CarriedAmount > 0);
        Assert.Equal(40 - world.Units[id].CarriedAmount, world.Resources[mine].Amount);
    }

    [Fact]
    public void FarmUsesFiniteFoodAndStaysStanding()
    {
        var (world, ticks) = NewEconomy();
        world.Data.LoadBuilding("farm", """
        {
          "building_type": "farm", "display_name": "Ruộng", "age": "bronze", "max_hp": 480,
          "armor": 0, "line_of_sight": 1.0, "cost": { "wood": 35 }, "build_time": 15, "size_class": "small",
          "footprint": { "x": 3.0, "z": 3.0 }, "collision_size": { "x": 3, "y": 0.6, "z": 3 },
          "interaction_radius": 1.0, "population_cap": 0, "drop_off": [], "trains": [],
          "researches": [], "food_source": { "per_tick": 1 }, "icon": "i", "glb_path": "g", "scene_path": "s",
          "exit_offset": { "x": 0, "y": 0, "z": 2 }
        }
        """);
        Assert.Empty(world.Data.Errors);
        int plot = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "farm", Position = new SimVec3(0f, 0f, 0f),
            Status = BuildingStatus.Complete, MaxHp = 480, CurrentHp = 480,
        });
        int id = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(2f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        ticks.Enqueue(new GatherCommand(1, new[] { id }, 0, plot));

        for (int t = 0; t < 12; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);

        Assert.Equal(0, world.Stockpiles[1].Food);
        Assert.Equal(10, world.Units[id].CarriedAmount);
        Assert.True(world.Buildings.ContainsKey(plot));
        Assert.Equal(480, world.Buildings[plot].CurrentHp);
        Assert.Equal(plot, world.Units[id].GatheringBuildingId);
        Assert.Equal(250, world.Buildings[plot].FoodCapacity);
        Assert.Equal(240, world.Buildings[plot].FoodRemaining);
    }

    [Fact]
    public void DeerHerdChainsLikeAGrove()
    {
        var (world, ticks) = NewEconomy();
        int first = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Food, Position = new SimVec3(2f, 0f, 0f), Amount = 5, FootprintX = 1f, FootprintZ = 1f,
        });
        int second = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Food, Position = new SimVec3(4.4f, 0f, 0f), Amount = 5, FootprintX = 1f, FootprintZ = 1f,
        });
        int id = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(0f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 0 };
        ticks.Enqueue(new GatherCommand(1, new[] { id }, first));

        bool started = false;
        for (int t = 0; t < 2000; t++)
        {
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
            if (world.Units[id].Behavior != UnitBehavior.Idle)
                started = true;
            if (started && world.Units[id].Behavior == UnitBehavior.Idle && world.Units[id].GatheringResourceId is null)
                break;
        }

        Assert.True(started);
        Assert.Equal(10, world.Stockpiles[1].Food);
        Assert.False(world.Resources.ContainsKey(first));
        Assert.False(world.Resources.ContainsKey(second));
    }

    private static (WorldSimulation World, TickSystem Ticks) NewEconomy(bool dropOff = true)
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
          "armor": 3, "cost": {}, "build_time": 150, "size_class": "large",
          "footprint": { "x": 4.0, "z": 4.0 }, "collision_size": { "x": 4, "y": 4, "z": 4 },
          "interaction_radius": 2.0, "population_cap": 10, "drop_off": ["wood", "food"], "trains": [],
          "researches": [], "icon": "i", "glb_path": "g", "scene_path": "s", "exit_offset": { "x": 0, "y": 0, "z": 3 }
        }
        """);
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        if (dropOff)
            world.SpawnBuilding(new BuildingState
            {
                PlayerId = 1, BuildingType = "town_center", Position = new SimVec3(-8f, 0f, 0f), Status = BuildingStatus.Complete,
                CurrentHp = 2400, MaxHp = 2400,
            });
        return (world, new TickSystem(world));
    }
}

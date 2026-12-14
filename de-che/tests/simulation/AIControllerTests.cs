using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class AIControllerTests
{
    [Fact]
    public void IdleVillagersAreSplitAcrossFoodWoodAndGold()
    {
        var (world, ai) = World();
        int food = Node(world, ResourceType.Food, 4f, 0f);
        int wood = Node(world, ResourceType.Wood, 0f, 4f);
        int gold = Node(world, ResourceType.Gold, -4f, 0f);
        int a = Villager(world, 1);
        int b = Villager(world, 2);
        int c = Villager(world, 3);
        TownCenter(world, 2, 10);

        var commands = ai.DecideActions(world, 2, 5).OfType<GatherCommand>().ToList();

        Assert.Equal(3, commands.Count);
        Assert.Equal(new[] { food, wood, gold }.Order(), commands.Select(c => c.ResourceId).Order());
        Assert.Equal(new[] { a, b, c }.Order(), commands.Select(c => c.UnitIds.Single()).Order());
        Assert.All(world.Units.Values, u => Assert.Null(u.GatheringResourceId));
    }

    [Fact]
    public void AdvancesAgeWhenTownCenterAndFoodAreReady()
    {
        var (world, ai) = World();
        TownCenter(world, 2);
        world.Stockpiles[2] = new Stockpile { PlayerId = 2, Food = 500 };
        world.TechTrees[2] = new TechTreeState { PlayerId = 2, CurrentAge = Age.Bronze };

        var age = Assert.Single(ai.DecideActions(world, 2, 5).OfType<AdvanceAgeCommand>());

        Assert.Equal(2, age.PlayerId);
    }

    [Fact]
    public void HouseIsOrderedWhenTheNextVillagerWouldFillTheCap()
    {
        var (world, ai) = World();
        for (int i = 0; i < 9; i++)
            Villager(world, i);
        TownCenter(world, 2);
        world.Stockpiles[2] = new Stockpile { PlayerId = 2, Wood = 25 };

        var build = Assert.Single(ai.DecideActions(world, 2, 5).OfType<BuildCommand>());

        Assert.Equal("house", build.BuildingType);
        Assert.True(PlacementSystem.IsValid(world, build.Position, "house", 2));
    }

    [Fact]
    public void FewVillagersAreTrainedBeforeSoldiers()
    {
        var (world, ai) = World();
        Villager(world, 1);
        Villager(world, 2);
        for (int i = 0; i < 8; i++)
            Soldier(world, i);
        var home = TownCenter(world, 2);
        Barracks(world, 2);
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 2, BuildingType = "house", Position = new SimVec3(0f, 0f, -14f),
            Status = BuildingStatus.Complete, MaxHp = 100, CurrentHp = 100,
        });
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 2, BuildingType = "house", Position = new SimVec3(14f, 0f, 0f),
            Status = BuildingStatus.Complete, MaxHp = 100, CurrentHp = 100,
        });
        world.Stockpiles[2] = new Stockpile { PlayerId = 2, Food = 200 };

        var trained = Assert.Single(ai.DecideActions(world, 2, 5).OfType<ProduceUnitCommand>());

        Assert.Equal("villager", trained.UnitType);
        Assert.Equal(home, trained.BuildingId);
    }

    [Fact]
    public void BarracksTrainsASpearmanOnceAMilitiamanExists()
    {
        var (world, ai) = World();
        for (int i = 0; i < 8; i++)
            Villager(world, i);
        TownCenter(world, 2);
        Barracks(world, 2);
        world.Stockpiles[2] = new Stockpile { PlayerId = 2, Food = 200, Wood = 200 };

        var first = Assert.Single(ai.DecideActions(world, 2, 5).OfType<ProduceUnitCommand>());
        Assert.Equal("militiaman", first.UnitType);

        Soldier(world, 8f);
        var second = Assert.Single(ai.DecideActions(world, 2, 10).OfType<ProduceUnitCommand>());
        Assert.Equal("spearman", second.UnitType);
    }

    [Fact]
    public void ALumberCampIsPlacedBesideTheWood()
    {
        var (world, ai) = World();
        world.Data.LoadBuilding("lumber_camp", """
        {
          "building_type": "lumber_camp", "display_name": "Trại Gỗ", "age": "bronze", "max_hp": 600,
          "armor": 0, "cost": { "wood": 100 }, "build_time": 20, "size_class": "small",
          "footprint": { "x": 3, "z": 3 }, "collision_size": { "x": 3, "y": 2, "z": 3 },
          "interaction_radius": 1, "population_cap": 0, "drop_off": ["wood"], "trains": [],
          "researches": [], "icon": "i", "glb_path": "g", "scene_path": "s", "exit_offset": { "x": 0, "y": 0, "z": 2 }
        }
        """);
        int wood = Node(world, ResourceType.Wood, 16f, 0f);
        Villager(world, 1);
        Villager(world, 2);
        TownCenter(world, 2);
        world.Stockpiles[2] = new Stockpile { PlayerId = 2, Wood = 100 };

        var build = Assert.Single(ai.DecideActions(world, 2, 5).OfType<BuildCommand>());

        Assert.Equal("lumber_camp", build.BuildingType);
        Assert.True(SimVec3.DistanceXZ(build.Position, world.Resources[wood].Position) < 8f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFarmIsOrderedWhenFiniteFoodIsGone(bool depletedPlot)
    {
        var (world, ai) = World();
        world.Data.LoadBuilding("farm", """
        {
          "building_type": "farm", "display_name": "Ruộng", "age": "bronze", "max_hp": 480,
          "armor": 0, "cost": { "wood": 35 }, "build_time": 15, "size_class": "small",
          "footprint": { "x": 3, "z": 3 }, "collision_size": { "x": 3, "y": 1, "z": 3 },
          "interaction_radius": 1, "population_cap": 0, "drop_off": [], "trains": [],
          "researches": [], "food_source": { "per_tick": 1 }, "icon": "i", "glb_path": "g", "scene_path": "s",
          "exit_offset": { "x": 0, "y": 0, "z": 2 }
        }
        """);
        Villager(world, 1);
        Villager(world, 2);
        TownCenter(world, 2);
        world.Stockpiles[2] = new Stockpile { PlayerId = 2, Wood = 60 };

        if (depletedPlot)
            world.SpawnBuilding(new BuildingState { PlayerId = 2, BuildingType = "farm", Position = new(10, 0, 10),
                Status = BuildingStatus.Complete, CurrentHp = 480, MaxHp = 480, FoodRemaining = 0 });

        var build = Assert.Single(ai.DecideActions(world, 2, 5).OfType<BuildCommand>());

        Assert.Equal("farm", build.BuildingType);
    }

    [Fact]
    public void ArcheryRangeTrainsAnArcherAfterTheFirstMilitiaman()
    {
        var (world, ai) = World();
        world.Data.LoadUnit("archer", """
        {
          "unit_type": "archer", "display_name": "Cung", "age": "bronze", "armor_class": "infantry",
          "max_hp": 30, "damage": 4, "armor": 0, "attack_range": 6, "speed": 4.5, "cooldown": 2.5,
          "damage_bonus": {}, "cost": { "wood": 25, "gold": 45 }, "train_time": 35, "population": 1, "carry_capacity": 0,
          "can_attack": true, "is_gatherer": false, "collision_radius": 0.4, "collision_height": 1.75,
          "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        world.Data.LoadBuilding("archery_range", """
        {
          "building_type": "archery_range", "display_name": "Trường", "age": "bronze", "max_hp": 1200,
          "armor": 0, "cost": { "wood": 175 }, "build_time": 50, "size_class": "medium",
          "footprint": { "x": 6, "z": 6 }, "collision_size": { "x": 6, "y": 3, "z": 6 },
          "interaction_radius": 2, "population_cap": 0, "drop_off": [], "trains": ["archer"],
          "researches": [], "icon": "i", "glb_path": "g", "scene_path": "s", "exit_offset": { "x": 0, "y": 0, "z": 4 }
        }
        """);
        for (int i = 0; i < 8; i++)
            Villager(world, i);
        TownCenter(world, 2);
        Barracks(world, 2);
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 2, BuildingType = "archery_range", Position = new SimVec3(0f, 0f, -16f),
            Status = BuildingStatus.Complete, MaxHp = 100, CurrentHp = 100,
        });
        world.Stockpiles[2] = new Stockpile { PlayerId = 2, Food = 200, Wood = 200, Gold = 200 };

        var first = Assert.Single(ai.DecideActions(world, 2, 5).OfType<ProduceUnitCommand>());
        Assert.Equal("militiaman", first.UnitType);

        Soldier(world, 8f);
        var second = Assert.Single(ai.DecideActions(world, 2, 10).OfType<ProduceUnitCommand>());
        Assert.Equal("archer", second.UnitType);
    }

    [Fact]
    public void FiveSoldiersAttackTheEnemyTownCenterOnce()
    {
        var (world, ai) = World();
        for (int i = 0; i < 6; i++)
            Villager(world, i);
        var army = Enumerable.Range(0, 5).Select(_ => Soldier(world, 0)).ToArray();
        TownCenter(world, 2);
        int enemy = TownCenter(world, 1, 30f);
        // This test exercises attack-wave selection after scouting the target.
        world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(25f, 0, 0)));

        var first = ai.DecideActions(world, 2, 5).OfType<AttackCommand>().Single();
        Assert.Equal(enemy, first.TargetId);
        Assert.Equal(army.Order(), first.UnitIds.Order());

        var second = ai.DecideActions(world, 2, 10).OfType<AttackCommand>();
        Assert.Empty(second);
    }

    [Fact]
    public void ArchersBesiegeAShootingTownCenterWithoutTheMilitia()
    {
        var (world, ai) = World();
        world.Data.LoadUnit("archer", """
        {
          "unit_type": "archer", "display_name": "Cung", "age": "bronze", "armor_class": "infantry",
          "max_hp": 30, "damage": 4, "armor": 0, "attack_range": 6.0, "speed": 4.5, "cooldown": 2.5,
          "damage_bonus": {}, "cost": { "wood": 25, "gold": 45 }, "train_time": 35, "population": 1,
          "carry_capacity": 0, "can_attack": true, "is_gatherer": false, "collision_radius": 0.4,
          "collision_height": 1.8, "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        Assert.Empty(world.Data.Errors);
        for (int i = 0; i < 6; i++)
            Villager(world, i);
        var militia = Enumerable.Range(0, 5).Select(i => Soldier(world, i)).ToArray();
        var archers = Enumerable.Range(0, 5).Select(i =>
            world.SpawnUnit(world.Data.CreateUnitState("archer", 2, new SimVec3(i, 0f, 4f)))).ToArray();
        TownCenter(world, 2);
        int enemy = TownCenter(world, 1, 30f);
        world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(25f, 0, 0)));

        var attack = ai.DecideActions(world, 2, 5).OfType<AttackCommand>().Single();

        Assert.Equal(enemy, attack.TargetId);
        Assert.Equal(archers.Order(), attack.UnitIds.Order());
        Assert.DoesNotContain(attack.UnitIds, id => militia.Contains(id));
    }

    [Fact]
    public void ANearbyEnemyPullsTheClosestSoldier()
    {
        var (world, ai) = World();
        TownCenter(world, 2, 10);
        int far = Soldier(world, 20f);
        int near = Soldier(world, 2f);
        int foe = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(1f, 0f, 0f)));

        var attack = Assert.Single(ai.DecideActions(world, 2, 1).OfType<AttackCommand>());

        Assert.Equal(new[] { near }, attack.UnitIds);
        Assert.Equal(foe, attack.TargetId);
        Assert.NotEqual(far, near);
    }

    [Fact]
    public void ABrokenDecisionIsSkippedAndTheMatchContinues()
    {
        var (world, ticks) = Ticks();
        int id = Villager(world, 1);
        world.AddOpponent(2, new BrokenAI());

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));

        Assert.Contains(diff!.Alerts, a => a.Type == AlertEventType.Error && a.Message.Contains("AI bỏ lượt"));
        Assert.True(world.Units.ContainsKey(id));
        Assert.Equal(1, world.CurrentTick);
    }

    private sealed class BrokenAI : AIController
    {
        public BrokenAI() : base(AiDifficulty.Normal) { }

        protected override IReadOnlyList<IGameCommand> Plan(WorldSimulation world, int playerId, int currentTick) =>
            throw new InvalidOperationException("boom");
    }

    private static int Villager(WorldSimulation world, int index) =>
        world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(20f + index, 0f, 20f)));

    private static int Soldier(WorldSimulation world, float x) =>
        world.SpawnUnit(world.Data.CreateUnitState("militiaman", 2, new SimVec3(x, 0f, 0f)));

    private static int Node(WorldSimulation world, ResourceType type, float x, float z) =>
        world.SpawnResource(new ResourceNodeState
        {
            Type = type, Position = new SimVec3(x, 0f, z), Amount = 100, FootprintX = 1f, FootprintZ = 1f,
        });

    private static int TownCenter(WorldSimulation world, int player, float x = 0f) =>
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = player, BuildingType = "town_center", Position = new SimVec3(x, 0f, 0f),
            Status = BuildingStatus.Complete, MaxHp = 100, CurrentHp = 100,
        });

    private static int Barracks(WorldSimulation world, int player) =>
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = player, BuildingType = "barracks", Position = new SimVec3(0f, 0f, 14f),
            Status = BuildingStatus.Complete, MaxHp = 100, CurrentHp = 100,
        });

    private static (WorldSimulation World, AIController AI) World()
    {
        var (world, _) = Ticks();
        return (world, new AIController(AiDifficulty.Normal));
    }

    private static (WorldSimulation World, TickSystem Ticks) Ticks()
    {
        var registry = new DataRegistry();
        registry.LoadUnit("villager", """
        {
          "unit_type": "villager", "display_name": "Dân", "age": "bronze", "armor_class": "infantry",
          "max_hp": 25, "damage": 3, "armor": 0, "attack_range": 1.0, "speed": 3.5, "cooldown": 2.0,
          "damage_bonus": {}, "cost": { "food": 50 }, "train_time": 25, "population": 1, "carry_capacity": 10,
          "can_attack": true, "is_gatherer": true, "collision_radius": 0.4, "collision_height": 1.75,
          "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        registry.LoadUnit("spearman", """
        {
          "unit_type": "spearman", "display_name": "Giáo", "age": "bronze", "armor_class": "infantry",
          "max_hp": 45, "damage": 3, "armor": 0, "attack_range": 1.2, "speed": 4.0, "cooldown": 2.0,
          "damage_bonus": {}, "cost": { "food": 35, "wood": 25 }, "train_time": 22, "population": 1, "carry_capacity": 0,
          "can_attack": true, "is_gatherer": false, "collision_radius": 0.45, "collision_height": 1.8,
          "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        registry.LoadUnit("militiaman", """
        {
          "unit_type": "militiaman", "display_name": "Quân", "age": "bronze", "armor_class": "infantry",
          "max_hp": 40, "damage": 4, "armor": 0, "attack_range": 1.0, "speed": 4.0, "cooldown": 2.0,
          "damage_bonus": {}, "cost": { "food": 60 }, "train_time": 21, "population": 1, "carry_capacity": 0,
          "can_attack": true, "is_gatherer": false, "collision_radius": 0.45, "collision_height": 1.8,
          "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        registry.LoadBuilding("town_center", """
        {
          "building_type": "town_center", "display_name": "Nhà", "age": "bronze", "max_hp": 400,
          "armor": 0, "cost": {}, "build_time": 150, "size_class": "large",
          "footprint": { "x": 8.0, "z": 8.0 }, "collision_size": { "x": 8, "y": 4, "z": 8 },
          "attack": { "damage": 5, "range": 6.0, "cooldown": 2.0 },
          "interaction_radius": 2.0, "population_cap": 10, "drop_off": ["food", "wood", "gold"], "trains": ["villager"],
          "researches": [], "icon": "i", "glb_path": "g", "scene_path": "s", "exit_offset": { "x": 0, "y": 0, "z": 4 }
        }
        """);
        registry.LoadBuilding("house", """
        {
          "building_type": "house", "display_name": "Nhà", "age": "bronze", "max_hp": 100,
          "armor": 0, "cost": { "wood": 25 }, "build_time": 20, "size_class": "small",
          "footprint": { "x": 4.0, "z": 4.0 }, "collision_size": { "x": 4, "y": 2, "z": 4 },
          "interaction_radius": 2.0, "population_cap": 5, "drop_off": [], "trains": [],
          "researches": [], "icon": "i", "glb_path": "g", "scene_path": "s", "exit_offset": { "x": 0, "y": 0, "z": 2 }
        }
        """);
        registry.LoadBuilding("barracks", """
        {
          "building_type": "barracks", "display_name": "Trại", "age": "bronze", "max_hp": 200,
          "armor": 0, "cost": { "wood": 175 }, "build_time": 50, "size_class": "medium",
          "footprint": { "x": 6.0, "z": 6.0 }, "collision_size": { "x": 6, "y": 3, "z": 6 },
          "interaction_radius": 2.0, "population_cap": 0, "drop_off": [], "trains": ["militiaman"],
          "researches": [], "icon": "i", "glb_path": "g", "scene_path": "s", "exit_offset": { "x": 0, "y": 0, "z": 4 }
        }
        """);
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        return (world, new TickSystem(world));
    }
}

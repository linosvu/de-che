using CsCheck;
using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class CombatSystemTests
{
    [Fact]
    public void DamageIsAtLeastOneAfterArmorAndBonus()
    {
        Gen.Int[0, 80].Select(Gen.Int[0, 40], Gen.Int[0, 30]).Sample(packed =>
        {
            var (damage, armor, bonus) = packed;
            Assert.Equal(Math.Max(1, damage + bonus - armor), CombatSystem.CalcDamage(damage, bonus, armor));
        }, iter: 100);
    }

    [Fact]
    public void HeightBonusFollowsTheBands()
    {
        Gen.Float[-20f, 30f].Sample(deltaY =>
        {
            float bonus = CombatSystem.CalcHeightBonus(deltaY);
            if (deltaY > 10f)
                Assert.Equal(1.5f, bonus);
            else if (deltaY > 5f)
                Assert.Equal(1.25f, bonus);
            else
                Assert.Equal(1f, bonus);
        }, iter: 100);
        Assert.Equal(1f, CombatSystem.CalcHeightBonus(5f));
        Assert.Equal(1.25f, CombatSystem.CalcHeightBonus(10f));
        Assert.Equal(1.5f, CombatSystem.CalcHeightBonus(10.01f));
    }

    [Fact]
    public void AutoAttackWaitsOneTickThenRespectsCooldown()
    {
        var (world, ticks, foe) = NewFight();
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(25, world.Units[foe].CurrentHp);

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(22, world.Units[foe].CurrentHp);
        int quiet = 0;
        while (world.Units[foe].CurrentHp == 22 && quiet < 45)
        {
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
            quiet++;
        }
        Assert.InRange(quiet, 39, 42);
        Assert.Equal(19, world.Units[foe].CurrentHp);
    }

    [Fact]
    public void OrderedHitUsesArmorClassBonusAndHeightAndRemovesTheDead()
    {
        var (world, ticks, foe) = NewFight(gap: 0.6f);
        var attacker = world.Units.Values.Single(u => u.PlayerId == 1);
        world.Units[attacker.UnitId] = attacker with
        {
            Damage = 4,
            Position = attacker.Position with { Y = 12f },
            DamageBonus = new Dictionary<ArmorClass, int> { [ArmorClass.Infantry] = 2 },
        };
        world.Units[foe] = world.Units[foe] with { Armor = 1, ArmorClass = ArmorClass.Infantry, MaxHp = 8, CurrentHp = 8 };
        ticks.Enqueue(new AttackCommand(1, new[] { attacker.UnitId }, foe));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));
        Assert.DoesNotContain(diff!.RemovedUnitIds, id => id == foe);
        Assert.Equal(8 - 7, world.Units[foe].CurrentHp);

        world.Units[attacker.UnitId] = world.Units[attacker.UnitId] with { Damage = 40, CooldownRemaining = 0f, Position = attacker.Position };
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out var killed);
        Assert.False(world.Units.ContainsKey(foe));
        Assert.Contains(killed!.RemovedUnitIds, id => id == foe);
        Assert.Equal(1, world.Stockpiles[1].CurrentPopulation);
    }

    [Fact]
    public void HoldPositionFightsWithoutMoving()
    {
        var (world, ticks, foe) = NewFight();
        var attacker = world.Units.Values.Single(u => u.PlayerId == 1);
        world.Units[attacker.UnitId] = attacker with { Behavior = UnitBehavior.HoldPosition };
        for (int t = 0; t < 5; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.True(world.Units[foe].CurrentHp < 25);
        Assert.Equal(attacker.Position, world.Units[attacker.UnitId].Position);
        Assert.Equal(CombatStance.StandGround, world.Units[attacker.UnitId].Combat!.Stance);
    }

    [Fact]
    public void OrderedAttackChasesUntilItIsInRange()
    {
        var (world, ticks, foe) = NewFight(gap: 6f);
        var attacker = world.Units.Values.Single(u => u.PlayerId == 1);
        ticks.Enqueue(new AttackCommand(1, new[] { attacker.UnitId }, foe));
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(UnitBehavior.Moving, world.Units[attacker.UnitId].Behavior);
        Assert.True(world.Units[attacker.UnitId].AttackOrdered);
        Assert.Equal(25, world.Units[foe].CurrentHp);
    }

    [Fact]
    public void AMovingSoldierIgnoresEnemyAndReachesGoal()
    {
        // Lệnh đi thuần: không dừng đánh dù địch trong tầm — theo chiến thuật người chơi.
        var (world, ticks, foe) = NewFight(gap: 0.6f);
        var walker = world.Units.Values.Single(u => u.PlayerId == 1);
        int foeHp = world.Units[foe].CurrentHp;
        var goal = new SimVec3(20f, 0f, 0f);
        ticks.Enqueue(new MoveCommand(1, new[] { walker.UnitId }, goal));

        for (int t = 0; t < 80; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);

        var done = world.Units[walker.UnitId];
        Assert.True(world.Units.ContainsKey(foe));
        Assert.Equal(foeHp, world.Units[foe].CurrentHp);
        Assert.True(done.Position.X > 10f, $"expected march past foe, x={done.Position.X}");
        Assert.Equal(20f, done.TargetPosition.X);
    }

    [Fact]
    public void AttackMoveStillEngagesEnemyInRange()
    {
        var (world, ticks, foe) = NewFight(gap: 0.6f);
        var walker = world.Units.Values.Single(u => u.PlayerId == 1);
        world.Units[foe] = world.Units[foe] with { CurrentHp = 1, MaxHp = 1 };
        ticks.Enqueue(new AttackMoveCommand(1, new[] { walker.UnitId }, new SimVec3(20f, 0f, 0f)));

        for (int t = 0; t < 40; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);

        Assert.False(world.Units.ContainsKey(foe));
    }

    [Fact]
    public void ASoldierWalksToAnEnemyInsideLineOfSight()
    {
        var (world, ticks, soldier, foe) = NewWatch(4f);
        for (int t = 0; t < 80 && world.Units[foe].CurrentHp == 25; t++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.True(world.Units[foe].CurrentHp < 25);
        Assert.True(world.Units[soldier].Position.X > 1f);
    }

    [Fact]
    public void ASoldierIgnoresAnEnemyBeyondSightOrBehindTerrain()
    {
        var (far, farTicks, farSoldier, farFoe) = NewWatch(8f);
        for (int t = 0; t < 20; t++)
            farTicks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(25, far.Units[farFoe].CurrentHp);
        Assert.True(far.Units[farSoldier].Position.X < 0.2f);

        var (world, ticks, soldier, foe) = NewWatch(4f, new WallPathService());
        for (int t = 0; t < 20; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(25, world.Units[foe].CurrentHp);
        Assert.True(world.Units[soldier].Position.X < 0.2f);
    }

    [Fact]
    public void AVillagerDoesNotLeaveItsSpotToChase()
    {
        var (world, ticks, foe) = NewFight(gap: 4f);
        var villager = world.Units.Values.Single(u => u.PlayerId == 1);
        for (int t = 0; t < 20; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(25, world.Units[foe].CurrentHp);
        Assert.True(world.Units[villager.UnitId].Position.X < 0.2f);
    }

    [Fact]
    public void HoldPositionDoesNotChaseIntoSight()
    {
        var (world, ticks, soldier, foe) = NewWatch(4f);
        world.Units[soldier] = world.Units[soldier] with { Behavior = UnitBehavior.HoldPosition };
        for (int t = 0; t < 20; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(25, world.Units[foe].CurrentHp);
        Assert.Equal(UnitBehavior.HoldPosition, world.Units[soldier].Behavior);
    }

    [Fact]
    public void AMarchingSoldierDoesNotDivertToSightedEnemy()
    {
        var (world, ticks, soldier, foe) = NewWatch(4f);
        int foeHp = world.Units[foe].CurrentHp;
        ticks.Enqueue(new MoveCommand(1, new[] { soldier }, new SimVec3(20f, 0f, 0f)));
        for (int t = 0; t < 80; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.True(world.Units.ContainsKey(foe));
        Assert.Equal(foeHp, world.Units[foe].CurrentHp);
        var done = world.Units[soldier];
        Assert.Equal(20f, done.TargetPosition.X);
        Assert.True(done.Position.X > 10f);
    }

    private static (WorldSimulation World, TickSystem Ticks, int Soldier, int Foe) NewWatch(float gap, IPathService? paths = null)
    {
        var registry = new DataRegistry();
        registry.LoadUnit("spearman", """
        {
          "unit_type": "spearman", "display_name": "Giáo", "age": "bronze", "armor_class": "infantry",
          "max_hp": 45, "damage": 3, "armor": 0, "attack_range": 1.0, "speed": 4.0, "cooldown": 2.0,
          "line_of_sight": 6, "damage_bonus": {}, "cost": {}, "train_time": 22, "population": 1, "carry_capacity": 0,
          "can_attack": true, "is_gatherer": false, "collision_radius": 0.45,
          "collision_height": 1.8, "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        registry.LoadUnit("villager", """
        {
          "unit_type": "villager", "display_name": "Dân", "age": "bronze", "armor_class": "infantry",
          "max_hp": 25, "damage": 3, "armor": 0, "attack_range": 1.0, "speed": 3.5, "cooldown": 2.0,
          "line_of_sight": 6, "damage_bonus": {}, "cost": {}, "train_time": 25, "population": 1, "carry_capacity": 10,
          "can_attack": true, "is_gatherer": true, "collision_radius": 0.4,
          "collision_height": 1.75, "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(paths ?? new StraightLinePathService()) { Data = registry };
        int soldier = world.SpawnUnit(registry.CreateUnitState("spearman", 1, SimVec3.Zero));
        int foe = world.SpawnUnit(registry.CreateUnitState("villager", 2, new SimVec3(gap, 0f, 0f)));
        return (world, new TickSystem(world), soldier, foe);
    }

    private sealed class WallPathService : IPathService
    {
        public SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float agentRadius) => new[] { to };
        public SimVec3 FindNearestReachable(SimVec3 destination, float searchRadius = 4f) => destination;
        public bool IsWalkable(SimVec3 position) => position.X < 1.5f || position.X > 2.5f;
        public float SampleHeight(float x, float z) => 0f;
    }

    private static (WorldSimulation World, TickSystem Ticks, int Foe) NewFight(float gap = 0.6f)
    {
        var registry = new DataRegistry();
        registry.LoadUnit("villager", """
        {
          "unit_type": "villager", "display_name": "Dân", "age": "bronze", "armor_class": "infantry",
          "max_hp": 25, "damage": 3, "armor": 0, "attack_range": 1.0, "speed": 3.5, "cooldown": 2.0,
          "damage_bonus": { "siege": 2 }, "cost": {}, "train_time": 25, "population": 1, "carry_capacity": 10,
          "can_attack": true, "is_gatherer": true, "collision_radius": 0.4,
          "collision_height": 1.75, "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        world.SpawnUnit(registry.CreateUnitState("villager", 1, SimVec3.Zero));
        int foe = world.SpawnUnit(registry.CreateUnitState("villager", 2, new SimVec3(gap, 0f, 0f)));
        return (world, new TickSystem(world), foe);
    }

    [Fact]
    public void BuildingWaitsOneTickThenHitsTheNearestEnemy()
    {
        var (world, ticks) = NewYard("tower", """{ "damage": 5, "range": 6, "cooldown": 2 }""", BuildingStatus.Complete);
        var origin = world.Buildings.Values.Single().Position;
        int friendly = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(1f, 0f, 0f)));
        int near = world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(3f, 0f, 0f)));
        int far = world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(0f, 0f, 4f)));

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(25, world.Units[near].CurrentHp);
        Assert.Equal(origin, world.Buildings.Values.Single().Position);

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(20, world.Units[near].CurrentHp);
        Assert.Equal(25, world.Units[far].CurrentHp);
        Assert.Equal(25, world.Units[friendly].CurrentHp);
        Assert.Equal(origin, world.Buildings.Values.Single().Position);
    }

    [Fact]
    public void BuildingBreaksRangeTiesBySmallerUnitId()
    {
        var (world, ticks) = NewYard("tower", """{ "damage": 5, "range": 6, "cooldown": 2 }""", BuildingStatus.Complete);
        int low = world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(0f, 0f, 3f)));
        int high = world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(3f, 0f, 0f)));
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(20, world.Units[low].CurrentHp);
        Assert.Equal(25, world.Units[high].CurrentHp);
    }

    [Fact]
    public void BuildingShotUsesHeightAndRemovesTheDead()
    {
        var (world, ticks) = NewYard("tower", """{ "damage": 4, "range": 6, "cooldown": 2 }""", BuildingStatus.Complete, 12f);
        int foe = world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(1f, 0f, 0f)));
        world.Units[foe] = world.Units[foe] with { Armor = 1, MaxHp = 8, CurrentHp = 8 };
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(4, world.Units[foe].CurrentHp);

        world.Units[foe] = world.Units[foe] with { CurrentHp = 4 };
        world.Buildings[world.Buildings.Keys.Single()] = world.Buildings.Values.Single() with { CooldownRemaining = 0f };
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.False(world.Units.ContainsKey(foe));
    }

    [Fact]
    public void SilentOrUnfinishedBuildingDoesNotShoot()
    {
        var (silent, silentTicks) = NewYard("house", "", BuildingStatus.Complete);
        int foe = silent.SpawnUnit(silent.Data.CreateUnitState("villager", 2, new SimVec3(1f, 0f, 0f)));
        silentTicks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        silentTicks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(25, silent.Units[foe].CurrentHp);

        var (site, siteTicks) = NewYard("tower", """{ "damage": 5, "range": 6, "cooldown": 2 }""", BuildingStatus.UnderConstruction);
        int rising = site.SpawnUnit(site.Data.CreateUnitState("villager", 2, new SimVec3(1f, 0f, 0f)));
        siteTicks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        siteTicks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(25, site.Units[rising].CurrentHp);

        var (yard, yardTicks) = NewYard("tower", """{ "damage": 5, "range": 6, "cooldown": 2 }""", BuildingStatus.Complete);
        int outside = yard.SpawnUnit(yard.Data.CreateUnitState("villager", 2, new SimVec3(6.2f, 0f, 0f)));
        yardTicks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        yardTicks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(25, yard.Units[outside].CurrentHp);
        Assert.Null(yard.Buildings.Values.Single().AttackTargetId);
    }

    [Fact]
    public void ArcherStopsOutsideAShootingBuildingAndStillDamagesIt()
    {
        var (world, ticks) = NewYard("tower", """{ "damage": 5, "range": 6, "cooldown": 2 }""", BuildingStatus.Complete);
        int tower = world.Buildings.Keys.Single();
        int archer = world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(20f, 0f, 0f)));
        world.Units[archer] = world.Units[archer] with { AttackRange = 6f, Damage = 4, Cooldown = 2f };
        ticks.Enqueue(new AttackCommand(2, new[] { archer }, tower));

        for (int i = 0; i < 200 && world.Buildings[tower].CurrentHp == 400; i++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));

        var shot = world.Units[archer];
        float fromCenter = SimVec3.DistanceXZ(shot.Position, world.Buildings[tower].Position);
        Assert.True(world.Buildings[tower].CurrentHp < 400);
        Assert.Equal(25, shot.CurrentHp);
        Assert.True(fromCenter > 6f, $"cung thủ đứng ở {fromCenter}");
        Assert.True(ResourceSystem.DistanceToFootprint(shot.Position, world.Buildings[tower].Position, 4f, 4f) <= 6f);
    }

    [Fact]
    public void ArcherOrderedOntoABuildingShootsAnEnemyThatStepsIn()
    {
        var (world, ticks) = NewYard("tower", """{ "damage": 5, "range": 6, "cooldown": 2 }""", BuildingStatus.Complete);
        int tower = world.Buildings.Keys.Single();
        int archer = world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(12f, 0f, 0f)));
        world.Units[archer] = world.Units[archer] with { AttackRange = 6f, Damage = 4, Cooldown = 1f, Speed = 4.5f, MaxHp = 30, CurrentHp = 30 };
        int press = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(10f, 0f, 0f)));
        world.Units[press] = world.Units[press] with { MaxHp = 40, CurrentHp = 40, Speed = 4f };
        ticks.Enqueue(new AttackCommand(2, new[] { archer }, tower));

        for (int i = 0; i < 30; i++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));

        Assert.True(!world.Units.ContainsKey(press) || world.Units[press].CurrentHp < 40);
        Assert.Equal(30, world.Units[archer].CurrentHp);
        Assert.True(world.Units[archer].Position.X > 12f);
        Assert.Equal(tower, world.Units[archer].AttackTargetId);
    }

    private static (WorldSimulation World, TickSystem Ticks) NewYard(string type, string attackJson, BuildingStatus status, float height = 0f)
    {
        var registry = new DataRegistry();
        registry.LoadUnit("villager", """
        {
          "unit_type": "villager", "display_name": "Dân", "age": "bronze", "armor_class": "infantry",
          "max_hp": 25, "damage": 3, "armor": 0, "attack_range": 1.0, "speed": 3.5, "cooldown": 2.0,
          "damage_bonus": { "siege": 2 }, "cost": {}, "train_time": 25, "population": 1, "carry_capacity": 10,
          "can_attack": true, "is_gatherer": true, "collision_radius": 0.4,
          "collision_height": 1.75, "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        string attack = attackJson.Length == 0 ? "" : $", \"attack\": {attackJson}";
        registry.LoadBuilding(type, $$"""
        {
          "building_type": "{{type}}", "display_name": "N", "age": "bronze", "max_hp": 400,
          "armor": 1, "cost": {}, "build_time": 10, "size_class": "large",
          "footprint": {"x": 4, "z": 4}, "collision_size": {"x": 4, "y": 4, "z": 4},
          "population_cap": 0, "drop_off": [], "trains": [], "researches": [],
          "icon": "i", "glb_path": "g", "scene_path": "s", "exit_offset": {"x": 0, "y": 0, "z": 2}{{attack}}
        }
        """);
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = type, Position = new SimVec3(0f, height, 0f),
            Status = status, MaxHp = 400, CurrentHp = 400,
        });
        return (world, new TickSystem(world));
    }
}

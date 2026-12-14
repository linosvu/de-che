using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class PatrolTests
{
    [Fact]
    public void FewerThanTwoPointsLeavesTheUnitAlone()
    {
        var (world, ticks, id) = Walker();
        ticks.Enqueue(new MoveCommand(1, new[] { id }, new SimVec3(20f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(UnitBehavior.Moving, world.Units[id].Behavior);

        ticks.Enqueue(new PatrolCommand(1, new[] { id }, new[] { SimVec3.Zero }));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));
        Assert.Equal(UnitBehavior.Moving, world.Units[id].Behavior);
        Assert.Empty(world.Units[id].PatrolPoints);
        Assert.Contains(diff!.Alerts, alert => alert.Message == "Cần ít nhất 2 điểm tuần tra");
    }

    [Fact]
    public void UnitWalksToTheFarPointThenComesBack()
    {
        var (world, ticks, id) = Walker();
        var far = new SimVec3(10f, 0f, 0f);
        ticks.Enqueue(new PatrolCommand(1, new[] { id }, new[] { SimVec3.Zero, far }));
        float peak = 0f;
        bool cameBack = false;
        for (int t = 0; t < 80; t++)
        {
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
            float x = world.Units[id].Position.X;
            peak = MathF.Max(peak, x);
            if (peak > 6f && x < 2f)
                cameBack = true;
        }
        Assert.True(peak > 6f);
        Assert.True(cameBack);
        Assert.Equal(2, world.Units[id].PatrolPoints.Length);
    }

    [Fact]
    public void StopAndAttackDropTheRoute()
    {
        var (world, ticks, id) = Walker();
        ticks.Enqueue(new PatrolCommand(1, new[] { id }, new[] { SimVec3.Zero, new SimVec3(12f, 0f, 0f) }));
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(2, world.Units[id].PatrolPoints.Length);

        ticks.Enqueue(new StopCommand(1, new[] { id }));
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Empty(world.Units[id].PatrolPoints);
        float stopped = world.Units[id].Position.X;
        for (int t = 0; t < 20; t++)
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.InRange(world.Units[id].Position.X, stopped - 0.2f, stopped + 0.2f);

        world.Data.LoadUnit("villager", """
        {
          "unit_type": "villager", "display_name": "Dân", "age": "bronze", "armor_class": "infantry",
          "max_hp": 25, "damage": 3, "armor": 0, "attack_range": 1.0, "speed": 10.0, "cooldown": 2.0,
          "damage_bonus": {}, "cost": {}, "train_time": 25, "population": 1, "carry_capacity": 10,
          "can_attack": true, "is_gatherer": true, "collision_radius": 0.4,
          "collision_height": 1.75, "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        world.Units[id] = world.Units[id] with { UnitType = "villager" };
        ticks.Enqueue(new PatrolCommand(1, new[] { id }, new[] { world.Units[id].Position, world.Units[id].Position + new SimVec3(10f, 0f, 0f) }));
        int foe = world.SpawnUnit(new UnitState { PlayerId = 2, UnitType = "villager", Speed = 3.5f, MaxHp = 25, CurrentHp = 25, Position = world.Units[id].Position + new SimVec3(4f, 0f, 0f) });
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        ticks.Enqueue(new AttackCommand(1, new[] { id }, foe));
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Empty(world.Units[id].PatrolPoints);
        Assert.True(world.Units[id].AttackOrdered);
    }

    [Fact]
    public void PatrolFightsAnEnemyInRangeThenContinues()
    {
        var registry = new DataRegistry();
        registry.LoadUnit("villager", """
        {
          "unit_type": "villager", "display_name": "Dân", "age": "bronze", "armor_class": "infantry",
          "max_hp": 25, "damage": 3, "armor": 0, "attack_range": 1.0, "speed": 4.0, "cooldown": 2.0,
          "damage_bonus": {}, "cost": {}, "train_time": 25, "population": 1, "carry_capacity": 10,
          "can_attack": true, "is_gatherer": true, "collision_radius": 0.4,
          "collision_height": 1.75, "icon": "i", "glb_paths": {}, "scene_path": "s", "animations": {}
        }
        """);
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        int id = world.SpawnUnit(registry.CreateUnitState("villager", 1, SimVec3.Zero));
        int foe = world.SpawnUnit(registry.CreateUnitState("villager", 2, new SimVec3(4f, 0f, 0f)));
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 2, BuildingType = "town_center", Position = new SimVec3(40f, 0f, 40f),
            Status = BuildingStatus.Complete, MaxHp = 100, CurrentHp = 100,
        });
        world.Units[foe] = world.Units[foe] with { CurrentHp = 3, MaxHp = 3 };
        var ticks = new TickSystem(world);
        ticks.Enqueue(new PatrolCommand(1, new[] { id }, new[] { SimVec3.Zero, new SimVec3(12f, 0f, 0f) }));

        bool struck = false;
        for (int t = 0; t < 40 && world.Units.ContainsKey(foe); t++)
        {
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
            if (!world.Units.ContainsKey(foe) || world.Units[foe].CurrentHp < 3)
                struck = true;
        }
        Assert.True(struck);
        Assert.False(world.Units.ContainsKey(foe));
        Assert.Equal(2, world.Units[id].PatrolPoints.Length);

        bool continued = false;
        for (int t = 0; t < 40; t++)
        {
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
            if (world.Units[id].Position.X > 6f)
                continued = true;
        }
        Assert.True(continued);
    }

    private static (WorldSimulation World, TickSystem Ticks, int Id) Walker()
    {
        var world = new WorldSimulation(new StraightLinePathService());
        int id = world.SpawnUnit(new UnitState { PlayerId = 1, Speed = 10f, MaxHp = 25, CurrentHp = 25, Position = SimVec3.Zero, AgentRadius = 0.4f });
        return (world, new TickSystem(world), id);
    }
}

using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class CombatBehaviorRegressionTests
{
    private static WorldSimulation World(IPathService? paths = null)
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        foreach (string file in Directory.GetFiles(Path.Combine(root, "units"), "*.json")) data.LoadUnit(file, File.ReadAllText(file));
        foreach (string file in Directory.GetFiles(Path.Combine(root, "buildings"), "*.json")) data.LoadBuilding(file, File.ReadAllText(file));
        return new WorldSimulation(paths ?? new StraightLinePathService()) { Data = data };
    }

    private static int Unit(WorldSimulation world, int player, float x, string type = "militiaman", float z = 0)
    {
        var unit = world.Data.CreateUnitState(type, player, new SimVec3(x, 0, z)) with { Speed = 4, Cooldown = 0.2f };
        if (player == 2) unit = unit with { Combat = new() { Stance = CombatStance.NoAttack } };
        return world.SpawnUnit(unit);
    }
    private static void Step(WorldSimulation world, int count, params IGameCommand[] commands)
    {
        for (int tick = 0; tick < count; tick++) world.ProcessTick(tick == 0 ? commands : Array.Empty<IGameCommand>(), 1);
    }

    [Fact]
    public void StandGroundShootsWithoutMovingAndDoesNotChase()
    {
        var world = World();
        int archer = Unit(world, 1, 0, "archer"), foe = Unit(world, 2, 3);
        Step(world, 12, new HoldPositionCommand(1, new[] { archer }));
        Assert.True(world.Units[foe].CurrentHp < world.Units[foe].MaxHp);
        Assert.Equal(SimVec3.Zero, world.Units[archer].Position);
        world.Units[foe] = world.Units[foe] with { Position = new SimVec3(15, 0, 0) };
        Step(world, 50);
        Assert.Equal(SimVec3.Zero, world.Units[archer].Position);
        Assert.Equal(UnitBehavior.HoldPosition, world.Units[archer].Behavior);
    }

    [Fact]
    public void NoAttackDoesNotFireButStillObeysMovement()
    {
        var world = World();
        int archer = Unit(world, 1, 0, "archer"), foe = Unit(world, 2, 2);
        Step(world, 20, new SetCombatStanceCommand(1, new[] { archer }, CombatStance.NoAttack));
        Assert.Equal(world.Units[foe].MaxHp, world.Units[foe].CurrentHp);
        Step(world, 40, new MoveCommand(1, new[] { archer }, new SimVec3(-10, 0, 0)));
        Assert.True(world.Units[archer].Position.X < -5);
        Assert.Equal(world.Units[foe].MaxHp, world.Units[foe].CurrentHp);
    }

    [Fact]
    public void DefensiveChaseReturnsToAnchorWhenLuredTooFar()
    {
        var world = World();
        int soldier = Unit(world, 1, 0), foe = Unit(world, 2, 4);
        Step(world, 8, new SetCombatStanceCommand(1, new[] { soldier }, CombatStance.Defensive));
        Assert.True(world.Units[soldier].Position.X > 0);
        world.Units[foe] = world.Units[foe] with { Position = new SimVec3(20, 0, 0) };
        Step(world, 100);
        Assert.InRange(world.Units[soldier].Position.X, -0.05f, 0.05f);
        Assert.Null(world.Units[soldier].AttackTargetId);
        Assert.Equal(CombatStance.Defensive, world.Units[soldier].Combat!.Stance);
    }

    [Fact]
    public void AttackMoveKeepsItsOrderThroughTwoSeparateEngagements()
    {
        var world = World();
        int soldier = Unit(world, 1, 0), first = Unit(world, 2, 3), second = Unit(world, 2, 12);
        world.Units[soldier] = world.Units[soldier] with { Damage = 100 };
        Step(world, 220, new AttackMoveCommand(1, new[] { soldier }, new SimVec3(20, 0, 0)));
        Assert.False(world.Units.ContainsKey(first));
        Assert.False(world.Units.ContainsKey(second));
        Assert.InRange(world.Units[soldier].Position.X, 19.9f, 20.1f);
    }

    private sealed class SelectiveFire : IPathService
    {
        public SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float radius) => new[] { to };
        public SimVec3 FindNearestReachable(SimVec3 point, float radius = 4) => point;
        public bool IsWalkable(SimVec3 point) => true;
        public float SampleHeight(float x, float z) => 0;
        public bool HasLineOfFire(SimVec3 from, SimVec3 to) => to.X <= 0;
    }

    [Fact]
    public void BlockedNearestShotDoesNotHideOtherValidTargets()
    {
        var world = World(new SelectiveFire());
        int archer = Unit(world, 1, 0, "archer"), blocked = Unit(world, 2, 2), open = Unit(world, 2, -3);
        Step(world, 8, new HoldPositionCommand(1, new[] { archer }));
        Assert.Equal(open, world.Units[archer].AttackTargetId);
        Assert.Equal(world.Units[blocked].MaxHp, world.Units[blocked].CurrentHp);
        Assert.True(world.Units[open].CurrentHp < world.Units[open].MaxHp);
    }

    [Fact]
    public void ArchersCanShootAcrossUnwalkableForest()
    {
        var grid = WalkabilityGrid.OpenFlat(16);
        grid.SetBlocked(2, 0, 0.5f, 3);
        var world = World(new GridBackedPathService(new StraightLinePathService(), grid));
        int archer = Unit(world, 1, 0, "archer"), foe = Unit(world, 2, 4);
        Step(world, 8, new HoldPositionCommand(1, new[] { archer }));
        Assert.True(world.Units[foe].CurrentHp < world.Units[foe].MaxHp);
        Assert.Equal(SimVec3.Zero, world.Units[archer].Position);
    }

    [Fact]
    public void UnreachableOrderedTargetIsAbandonedForAnAccessibleEnemy()
    {
        var grid = WalkabilityGrid.OpenFlat(16);
        grid.SetBlocked(2, 0, 0.5f, 16);
        var world = World(new GridBackedPathService(new StraightLinePathService(), grid));
        int soldier = Unit(world, 1, 0), blocked = Unit(world, 2, 4), open = Unit(world, 2, -3);
        Step(world, 180, new AttackCommand(1, new[] { soldier }, blocked));
        Assert.Equal(world.Units[blocked].MaxHp, world.Units[blocked].CurrentHp);
        Assert.True(!world.Units.ContainsKey(open) || world.Units[open].CurrentHp < world.Units[open].MaxHp);
    }

    [Fact]
    public void ExplicitAttackDoesNotTrackAnEnemyAfterItLeavesVision()
    {
        var world = World();
        int soldier = Unit(world, 1, 0), foe = Unit(world, 2, 4);
        Step(world, 5, new AttackCommand(1, new[] { soldier }, foe));
        world.Units[foe] = world.Units[foe] with { Position = new SimVec3(30, 0, 0) };
        Step(world, 1);
        Assert.Null(world.Units[soldier].AttackTargetId);
        Assert.True(world.Units[soldier].TargetPosition.X < 10);
    }

    [Fact]
    public void AiScoutsInsteadOfOrderingAnAttackOnAnUnseenTownCenter()
    {
        var world = World();
        world.SpawnBuilding(new BuildingState { PlayerId = 1, BuildingType = "town_center", Position = new SimVec3(-30, 0, 0), CurrentHp = 2400, MaxHp = 2400, Status = BuildingStatus.Complete });
        world.SpawnBuilding(new BuildingState { PlayerId = 2, BuildingType = "town_center", Position = new SimVec3(30, 0, 0), CurrentHp = 2400, MaxHp = 2400, Status = BuildingStatus.Complete });
        for (int i = 0; i < 5; i++) Unit(world, 1, -25, z: i);
        var ai = new AIController(AiDifficulty.Normal);
        var commands = ai.DecideActions(world, 1, 5);
        Assert.Empty(commands.OfType<AttackCommand>());
        Assert.NotEmpty(commands.OfType<AttackMoveCommand>());
        Assert.Empty(ai.KnownBuildings);
    }

    [Fact]
    public void SaveRoundtripPreservesStanceOrderAndAiKnowledge()
    {
        var world = World();
        int soldier = Unit(world, 1, 0);
        Step(world, 1, new SetCombatStanceCommand(1, new[] { soldier }, CombatStance.Defensive),
            new AttackMoveCommand(1, new[] { soldier }, new SimVec3(20, 0, 0)));
        var saved = world.Capture(1);
        var snapshot = SaveSystem.FromJson(SaveSystem.ToJson(saved));
        Assert.Equal(world.Units[soldier].Combat, Assert.Single(snapshot.Units).Combat);
        var ai = new AIController(AiDifficulty.Normal);
        ai.RestoreKnowledge(new[] { new ObservedBuilding(50, "town_center", new SimVec3(20, 0, 0)) }, 7);
        world.AddOpponent(1, ai);
        var restored = World();
        restored.Restore(SaveSystem.FromJson(SaveSystem.ToJson(world.Capture(1))));
        var opponent = Assert.Single(restored.Capture(1).Opponents);
        Assert.Equal(7, opponent.ExplorationIndex);
        Assert.Equal(50, Assert.Single(opponent.KnownBuildings!).BuildingId);
    }

    [Fact]
    public void AiRemembersHiddenBuildingsUntilTheirOldPositionIsScoutedAgain()
    {
        var world = World();
        int home = world.SpawnBuilding(new BuildingState { PlayerId = 1, BuildingType = "town_center", Position = new SimVec3(-30, 0, 0), CurrentHp = 2400, MaxHp = 2400, Status = BuildingStatus.Complete });
        int enemy = world.SpawnBuilding(new BuildingState { PlayerId = 2, BuildingType = "town_center", Position = new SimVec3(30, 0, 0), CurrentHp = 2400, MaxHp = 2400, Status = BuildingStatus.Complete });
        int scout = Unit(world, 1, 25);
        for (int i = 0; i < 5; i++) Unit(world, 1, -25, z: i);
        var ai = new AIController(AiDifficulty.Normal);
        ai.DecideActions(world, 1, 5);
        Assert.Equal(enemy, Assert.Single(ai.KnownBuildings).BuildingId);
        world.Units[scout] = world.Units[scout] with { Position = new SimVec3(-25, 0, 0) };
        world.Buildings.Remove(enemy);
        ai.RestoreWave(-AIController.AttackWaveTicks);
        var investigate = ai.DecideActions(world, 1, 10).OfType<AttackMoveCommand>();
        Assert.NotEmpty(investigate);
        Assert.Equal(enemy, Assert.Single(ai.KnownBuildings).BuildingId);
        world.Units[scout] = world.Units[scout] with { Position = new SimVec3(25, 0, 0) };
        ai.DecideActions(world, 1, 15);
        Assert.Empty(ai.KnownBuildings);
    }

    [Fact]
    public void SavesWithoutTheNewOptionalFieldsStillLoad()
    {
        var world = World();
        int unit = Unit(world, 1, 0);
        world.Units[unit] = world.Units[unit] with { Combat = null };
        world.AddOpponent(1, AiDifficulty.Normal);
        string json = SaveSystem.ToJson(world.Capture(1));
        Assert.DoesNotContain("\"Combat\":", json);
        Assert.DoesNotContain("\"KnownBuildings\":", json);
        Assert.DoesNotContain("\"ExplorationIndex\":", json);
        Assert.Null(Assert.Single(SaveSystem.FromJson(json).Units).Combat);
    }

    private sealed class Hill : IPathService
    {
        public SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float radius) => new[] { to };
        public SimVec3 FindNearestReachable(SimVec3 point, float radius = 4) => point;
        public bool IsWalkable(SimVec3 point) => true;
        public float SampleHeight(float x, float z) => x > 1.5f && x < 2.5f ? 10 : 0;
    }

    [Fact]
    public void RaisedTerrainBlocksShotsIndependentlyOfWalkability()
    {
        var world = World(new Hill());
        int archer = Unit(world, 1, 0, "archer"), foe = Unit(world, 2, 4);
        Step(world, 15, new HoldPositionCommand(1, new[] { archer }));
        Assert.Equal(world.Units[foe].MaxHp, world.Units[foe].CurrentHp);
        Assert.Null(world.Units[archer].AttackTargetId);
    }

    [Fact]
    public void UpdatingAnEngagementDoesNotUndoDamageFromEarlierAttackers()
    {
        var world = World();
        int first = Unit(world, 1, 0), second = Unit(world, 2, 0.5f);
        world.Units[second] = world.Units[second] with { Combat = null };
        Step(world, 1, new AttackCommand(1, new[] { first }, second), new AttackCommand(2, new[] { second }, first));
        Assert.True(world.Units[first].CurrentHp < world.Units[first].MaxHp);
        Assert.True(world.Units[second].CurrentHp < world.Units[second].MaxHp);
        // Force an intent update on the later unit while both attack again.
        world.Units[first] = world.Units[first] with { CooldownRemaining = 0, Position = new SimVec3(0.1f, 0, 0) };
        world.Units[second] = world.Units[second] with { CooldownRemaining = 0 };
        int hp = world.Units[second].CurrentHp;
        Step(world, 1);
        Assert.True(world.Units[second].CurrentHp < hp);
    }

    [Fact]
    public void DefensiveUnitReturnsAfterDefeatingItsAutomaticTarget()
    {
        var world = World();
        int soldier = Unit(world, 1, 0), foe = Unit(world, 2, 4);
        world.Units[soldier] = world.Units[soldier] with { Damage = 100 };
        Step(world, 100, new SetCombatStanceCommand(1, new[] { soldier }, CombatStance.Defensive));
        Assert.False(world.Units.ContainsKey(foe));
        Assert.InRange(world.Units[soldier].Position.X, -0.05f, 0.05f);
        Assert.Null(world.Units[soldier].AttackTargetId);
    }

    [Fact]
    public void AutomaticPursuitHasABudgetEvenWhenTheEnemyRemainsVisible()
    {
        var world = World();
        int soldier = Unit(world, 1, 0), foe = Unit(world, 2, 4);
        int observer = Unit(world, 1, 0, "villager", 3);
        world.Units[observer] = world.Units[observer] with { LineOfSight = 100, Combat = new() { Stance = CombatStance.NoAttack } };
        bool acquired = false, released = false;
        for (int tick = 0; tick < CombatSystem.AutomaticChaseTicks + 5; tick++)
        {
            world.Units[foe] = world.Units[foe] with { Position = world.Units[soldier].Position + new SimVec3(4, 0, 0) };
            Step(world, 1);
            if (world.Units[soldier].AttackTargetId is not null) acquired = true;
            else if (acquired) { released = true; break; }
        }
        Assert.True(released);
        Step(world, 1);
        Assert.Null(world.Units[soldier].AttackTargetId);
        Assert.True(world.Units[soldier].Position.X < 18);
    }

    [Fact]
    public void LateExplicitOrderStartsItsOwnProgressTimeout()
    {
        var world = World();
        int soldier = Unit(world, 1, 0), foe = Unit(world, 2, 4);
        Step(world, 200, new SetCombatStanceCommand(1, new[] { soldier }, CombatStance.NoAttack));
        Step(world, 1, new AttackCommand(1, new[] { soldier }, foe));
        Assert.True(world.Units[soldier].AttackOrdered);
        Assert.Equal(foe, world.Units[soldier].AttackTargetId);
        Assert.True(world.Units[soldier].Position.X > 0);
    }
}

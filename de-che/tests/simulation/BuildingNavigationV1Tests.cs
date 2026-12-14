using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class BuildingNavigationV1Tests
{
    private static WorldSimulation World()
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        foreach (var file in Directory.GetFiles(Path.Combine(root, "units"), "*.json")) data.LoadUnit(file, File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(root, "buildings"), "*.json")) data.LoadBuilding(file, File.ReadAllText(file));
        var grid = WalkabilityGrid.OpenFlat(24);
        return new WorldSimulation(new GridBackedPathService(new StraightLinePathService(), grid)) { Data = data, WalkGrid = grid };
    }

    private static BuildingState Building(string kind, BuildingStatus status = BuildingStatus.Complete) => new()
    {
        PlayerId = 1, BuildingType = kind, Position = SimVec3.Zero,
        CurrentHp = 100, MaxHp = 100, Status = status,
    };

    [Theory]
    [InlineData("house", BuildingStatus.UnderConstruction, true)]
    [InlineData("house", BuildingStatus.Complete, true)]
    [InlineData("stone_wall", BuildingStatus.UnderConstruction, true)]
    [InlineData("stone_wall", BuildingStatus.Complete, true)]
    [InlineData("farm", BuildingStatus.UnderConstruction, false)]
    [InlineData("farm", BuildingStatus.Complete, false)]
    [InlineData("house", BuildingStatus.Placing, false)]
    [InlineData("house", BuildingStatus.Destroyed, false)]
    public void WalkingAndLandReservationHaveSeparatePolicies(string kind, BuildingStatus status, bool blocked)
    {
        var world = World();
        int id = world.SpawnBuilding(Building(kind, status));
        Assert.Equal(!blocked, world.WalkGrid!.IsWalkable(SimVec3.Zero));
        bool reserves = status is BuildingStatus.UnderConstruction or BuildingStatus.Complete;
        Assert.Equal(!reserves, PlacementSystem.IsValid(world, SimVec3.Zero, "house", 1));
        var saved = SaveSystem.FromJson(SaveSystem.ToJson(world.Capture(1)));
        world.Restore(saved);
        Assert.Equal(!blocked, world.WalkGrid.IsWalkable(SimVec3.Zero));
        Assert.Equal(blocked, world.Buildings[id].BlocksMovement);
    }

    [Fact]
    public void FarmCompletionDoesNotReintroduceWalkingObstacle()
    {
        var world = World();
        int farm = world.SpawnBuilding(Building("farm", BuildingStatus.UnderConstruction) with { CurrentHp = 99, BuildCredit = 98 });
        int worker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(-2.5f, 0, 0)));
        world.Units[worker] = world.Units[worker] with { ConstructionBuildingId = farm, Behavior = UnitBehavior.Building };
        var ticks = new TickSystem(world);
        for (int i = 0; i < 20; i++) ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(BuildingStatus.Complete, world.Buildings[farm].Status);
        Assert.True(world.WalkGrid!.IsWalkable(SimVec3.Zero));
        Assert.False(PlacementSystem.IsValid(world, SimVec3.Zero, "house", 1));
    }

    [Fact]
    public void SoldierWalksAcrossAnActiveFarm()
    {
        var world = World();
        world.SpawnBuilding(Building("farm"));
        int unit = world.SpawnUnit(world.Data.CreateUnitState("militiaman", 1, new SimVec3(-8, 0, 0)));
        var ticks = new TickSystem(world);
        ticks.Enqueue(new MoveCommand(1, [unit], new SimVec3(8, 0, 0)));
        bool crossed = false;
        for (int i = 0; i < 240; i++)
        {
            ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
            var p = world.Units[unit].Position;
            crossed |= Math.Abs(p.X) < 1 && Math.Abs(p.Z) < 1;
        }
        Assert.True(crossed);
        Assert.True(world.Units[unit].Position.X > 7);
    }

    [Fact]
    public void LethalHitOnFoundationReleasesWalkingSpaceInSameTick()
    {
        var world = World();
        int site = world.SpawnBuilding(Building("house", BuildingStatus.UnderConstruction) with { CurrentHp = 1 });
        int enemy = world.SpawnUnit(world.Data.CreateUnitState("militiaman", 2, new SimVec3(-2.75f, 0, 0)));
        world.Units[enemy] = world.Units[enemy] with { AttackTargetId = site, AttackOrdered = true, Damage = 1000 };
        var ticks = new TickSystem(world);
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.Equal(0, world.Buildings[site].CurrentHp);
        Assert.True(world.WalkGrid!.IsWalkable(SimVec3.Zero));
        ticks.TryAdvance(TickSystem.BaseTickSeconds, out _);
        Assert.False(world.Buildings.ContainsKey(site));
    }

    private static MovementTickResult Step(DefaultMovementAlgorithm movement, Dictionary<int, UnitState> units,
        params MovementDirective[] directives)
    {
        var result = movement.Advance(new(units.Values.ToArray(), directives));
        foreach (var update in result.Updates) units[update.State.UnitId] = update.State;
        return result;
    }

    private static UnitState Walker(int id = 1) => new()
    {
        UnitId = id, PlayerId = 2, Position = new SimVec3(-10, 0, 0),
        TargetPosition = new SimVec3(-10, 0, 0), Speed = 4, AgentRadius = .4f,
        CurrentHp = 100, MaxHp = 100,
    };

    [Fact]
    public void NewObstacleReplansImmediatelyWithoutLosingDestination()
    {
        var grid = WalkabilityGrid.OpenFlat(24);
        var movement = new DefaultMovementAlgorithm(new GridBackedPathService(new StraightLinePathService(), grid));
        var units = new Dictionary<int, UnitState> { [1] = Walker() };
        var goal = new SimVec3(10, 0, 0);
        Step(movement, units, new MoveUnits([1], goal));
        var assignedGoal = units[1].TargetPosition;
        grid.SetEntityBlocked(99, SimVec3.Zero, 1, 4);
        var changed = Step(movement, units);
        Assert.True(changed.PathRequests > 0);
        Assert.Equal(assignedGoal, units[1].TargetPosition);
        Assert.Contains(units[1].Waypoints, p => Math.Abs(p.Z) > 4);
        for (int i = 0; i < 300; i++)
        {
            Step(movement, units);
            Assert.True(grid.IsWalkable(units[1].Position));
        }
        Assert.True(units[1].Position.X > 9);
    }

    [Fact]
    public void OpeningWallResumesAnActiveBlockedOrder()
    {
        var grid = WalkabilityGrid.OpenFlat(24);
        var movement = new DefaultMovementAlgorithm(new GridBackedPathService(new StraightLinePathService(), grid));
        var units = new Dictionary<int, UnitState> { [1] = Walker() };
        var goal = new SimVec3(10, 0, 0);
        Step(movement, units, new MoveUnits([1], goal));
        grid.SetEntityBlocked(99, SimVec3.Zero, 1, 24);
        for (int i = 0; i < 15; i++) Step(movement, units);
        grid.ClearEntity(99);
        Assert.True(Step(movement, units).PathRequests > 0);
        for (int i = 0; i < 260; i++) Step(movement, units);
        Assert.True(units[1].Position.X > 9);
    }

    [Fact]
    public void FullySealedRouteEventuallyStopsWithOneAlert()
    {
        var grid = WalkabilityGrid.OpenFlat(24);
        var movement = new DefaultMovementAlgorithm(new GridBackedPathService(new StraightLinePathService(), grid));
        var units = new Dictionary<int, UnitState> { [1] = Walker() };
        Step(movement, units, new MoveUnits([1], new SimVec3(10, 0, 0)));
        grid.SetEntityBlocked(99, SimVec3.Zero, 1, 24);
        int alerts = 0;
        for (int i = 0; i < 300; i++)
        {
            alerts += Step(movement, units).Alerts.Count(a => a.Type == AlertEventType.PathBlocked);
            Assert.True(units[1].Position.X < 0);
            Assert.True(grid.IsWalkable(units[1].Position));
        }
        Assert.True(units[1].Behavior == UnitBehavior.Idle,
            $"Position={units[1].Position}, stuck={units[1].StuckTicks}, mark={units[1].ProgressMark}, alerts={alerts}");
        Assert.Equal(1, alerts);
    }

    [Fact]
    public void TopologyReplanningHonorsPerTickBudgetAndRetainsStrategicGoal()
    {
        var grid = WalkabilityGrid.OpenFlat(24);
        var movement = new DefaultMovementAlgorithm(new GridBackedPathService(new StraightLinePathService(), grid)) { MaxPlansPerTick = 2 };
        var strategic = new SimVec3(20, 0, 20);
        var units = Enumerable.Range(1, 6).ToDictionary(id => id, id => Walker(id) with
        { Position = new SimVec3(-10, 0, id * 1.5f - 5), TargetPosition = strategic, Behavior = UnitBehavior.AttackMoving });
        Step(movement, units, new MoveUnits(units.Keys.ToArray(), new SimVec3(10, 0, 0), KeepGoal: true, AttackMove: true));
        for (int i = 0; i < 10; i++) Step(movement, units);
        grid.SetEntityBlocked(99, SimVec3.Zero, 1, 4);
        int requests = 0;
        for (int i = 0; i < 6; i++)
        {
            var result = Step(movement, units);
            Assert.InRange(result.PathRequests, 0, 2);
            requests += result.PathRequests;
        }
        Assert.Equal(6, requests);
        Assert.All(units.Values, u => Assert.Equal(strategic, u.TargetPosition));
    }
}

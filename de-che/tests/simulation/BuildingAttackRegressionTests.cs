using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class BuildingAttackRegressionTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ExactApproachIsOptInAndNeverEntersABlockedCell(bool precise, bool blocked)
    {
        var grid = WalkabilityGrid.OpenFlat(16);
        grid.SetBlocked(0, 0, 4, 4);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var movement = new DefaultMovementAlgorithm(paths);
        var destination = new SimVec3(0, 0, blocked ? 4.1f : 4.85f);
        var unit = new UnitState { UnitId = 1, PlayerId = 2, Position = new SimVec3(0, 0, 10),
            Speed = 2, AgentRadius = 0.45f, CurrentHp = 40 };
        for (int tick = 0; tick < 160; tick++)
        {
            var result = movement.Advance(new(new[] { unit }, tick == 0
                ? new MovementDirective[] { new MoveUnits(new[] { 1 }, destination, PreciseArrival: precise) }
                : Array.Empty<MovementDirective>()));
            foreach (var update in result.Updates) unit = update.State;
            Assert.True(grid.IsWalkable(unit.Position));
        }
        if (precise && !blocked)
            Assert.InRange(SimVec3.DistanceXZ(unit.Position, destination), 0, 0.05f);
        else
            Assert.True(unit.Position.Z >= 5.2f, unit.Position.ToString());
    }

    [Theory]
    [InlineData(0f, 0f, 1f)]
    [InlineData(0.25f, 0f, 1f)]
    [InlineData(0f, 0f, -1f)]
    [InlineData(0f, 1f, 0f)]
    [InlineData(0f, -1f, 0f)]
    [InlineData(0f, 1f, 1f)]
    [InlineData(0f, -1f, -1f)]
    [InlineData(0.1f, 1f, -1f)]
    public void GroupSettlesIntoBuildingAttackWithoutRepeatedMovement(float offset, float dx, float dz)
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        foreach (string type in new[] { "militiaman", "spearman" })
            data.LoadUnit(type, File.ReadAllText(Path.Combine(root, "units", type + ".json")));
        data.LoadBuilding("town_center", File.ReadAllText(Path.Combine(root, "buildings/town_center.json")));
        var grid = WalkabilityGrid.OpenFlat(32);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var world = new WorldSimulation(new DefaultMovementAlgorithm(paths) { MaxPlansPerTick = 2, EagerJoinPaths = false })
            { Data = data, Paths = paths, WalkGrid = grid };
        int home = world.SpawnBuilding(new BuildingState { PlayerId = 1, BuildingType = "town_center",
            Position = new SimVec3(offset, 0, offset), Status = BuildingStatus.Complete, MaxHp = 100000, CurrentHp = 100000 });
        int[] army = Enumerable.Range(0, 5).Select(i => world.SpawnUnit(data.CreateUnitState(
            i % 2 == 0 ? "militiaman" : "spearman", 2, new SimVec3(dx * (12 + i % 2) + dz * (i - 2), 0,
                dz * (12 + i % 2) - dx * (i - 2))) with
            { MaxHp = 100000, CurrentHp = 100000 })).ToArray();
        var changes = army.ToDictionary(id => id, _ => 0);
        var previous = army.ToDictionary(id => id, _ => UnitBehavior.Idle);
        var attacking = new HashSet<int>();
        for (int tick = 0; tick < 800; tick++)
        {
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new AttackCommand(2, army, home) } : Array.Empty<IGameCommand>(), 1);
            foreach (int id in army)
            {
                var unit = world.Units[id];
                if (unit.Behavior == UnitBehavior.Attacking) attacking.Add(id);
                if (tick >= 400 && previous[id] != unit.Behavior) changes[id]++;
                previous[id] = unit.Behavior;
            }
        }
        foreach (int id in army)
            output.WriteLine($"{id}: {world.Units[id].Position}, state={world.Units[id].Behavior}, changes={changes[id]}, attacked={attacking.Contains(id)}");
        Assert.Equal(army.Length, attacking.Count);
        Assert.All(changes.Values, count => Assert.InRange(count, 0, 1));
        Assert.All(army, id => Assert.Equal(UnitBehavior.Attacking, world.Units[id].Behavior));
        Assert.True(world.Buildings[home].CurrentHp < 100000);
        Assert.All(army, id => Assert.InRange(ResourceSystem.DistanceToFootprint(world.Units[id].Position,
            world.Buildings[home].Position, 8, 8), 0, world.Units[id].AttackRange));

        // A fresh player order must still interrupt combat and clear the target.
        var destination = new SimVec3(dx * 20, 0, dz * 20);
        world.ProcessTick(new IGameCommand[] { new MoveCommand(2, army, destination) }, 1);
        Assert.All(army, id =>
        {
            Assert.Equal(UnitBehavior.Moving, world.Units[id].Behavior);
            Assert.Null(world.Units[id].AttackTargetId);
        });
    }
}

using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class SiegeInterruptionRegressionTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static (WorldSimulation World, int Town, int[] Army, int[] Villagers) Create(int count, string type, int hp = 400, int villagerHp = 4)
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        foreach (string file in Directory.GetFiles(Path.Combine(root, "units"), "*.json")) data.LoadUnit(file, File.ReadAllText(file));
        foreach (string file in Directory.GetFiles(Path.Combine(root, "buildings"), "*.json")) data.LoadBuilding(file, File.ReadAllText(file));
        var grid = WalkabilityGrid.OpenFlat(32);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var world = new WorldSimulation(new DefaultMovementAlgorithm(paths) { MaxPlansPerTick = 2, EagerJoinPaths = false })
            { Data = data, Paths = paths, WalkGrid = grid };
        int town = world.SpawnBuilding(new BuildingState { PlayerId = 1, BuildingType = "town_center", Position = SimVec3.Zero,
            Status = BuildingStatus.Complete, MaxHp = 2400, CurrentHp = 2400 });
        int[] army = Enumerable.Range(0, count).Select(i => world.SpawnUnit(data.CreateUnitState(type == "mixed"
            ? i % 2 == 0 ? "militiaman" : "archer" : type, 2, new SimVec3(i - count * 0.5f, 0, 12)) with
            { MaxHp = hp, CurrentHp = hp })).ToArray();
        int[] villagers = Enumerable.Range(0, 3).Select(i => world.SpawnUnit(data.CreateUnitState("villager", 1,
            new SimVec3(i - 1, 0, 8)) with { CurrentHp = villagerHp, Combat = new() { Stance = CombatStance.NoAttack } })).ToArray();
        return (world, town, army, villagers);
    }

    [Theory]
    [InlineData(1, "militiaman")]
    [InlineData(5, "militiaman")]
    [InlineData(5, "spearman")]
    [InlineData(5, "archer")]
    [InlineData(5, "mixed")]
    public void AttackMoveArmyResumesSiegeAfterKillingTheLastVillager(int count, string type)
    {
        var (world, town, army, villagers) = Create(count, type);
        int clearedAt = -1;
        for (int tick = 0; tick < 500; tick++)
        {
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new AttackMoveCommand(2, army, SimVec3.Zero) } : Array.Empty<IGameCommand>(), 1);
            if (clearedAt < 0 && villagers.All(id => !world.Units.ContainsKey(id))) clearedAt = tick;
        }
        output.WriteLine($"villagers cleared at={clearedAt}, town_hp={world.Buildings[town].CurrentHp}, survivors={army.Count(world.Units.ContainsKey)}");
        foreach (int id in army.Where(world.Units.ContainsKey))
            output.WriteLine($"{id}: {world.Units[id].Behavior}, target={world.Units[id].AttackTargetId}, order={world.Units[id].Combat?.Order}, position={world.Units[id].Position}");
        Assert.InRange(clearedAt, 0, 300);
        Assert.True(world.Buildings[town].CurrentHp < 2400, "After villagers die the army must engage the town center instead of idling under its arrows.");
        Assert.Contains(army, id => world.Units.TryGetValue(id, out var unit) && unit.AttackTargetId == town);
    }

    [Theory]
    [InlineData("militiaman")]
    [InlineData("mixed")]
    public void SurvivorsWithNormalHealthDoNotWaitForAnotherFiveUnitWave(string type)
    {
        var (world, town, army, villagers) = Create(5, type, 40, 25);
        for (int tick = 0; tick < 400 && world.Buildings[town].CurrentHp == 2400; tick++)
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new AttackMoveCommand(2, army, SimVec3.Zero) } : Array.Empty<IGameCommand>(), 1);
        Assert.All(villagers, id => Assert.False(world.Units.ContainsKey(id)));
        Assert.True(world.Buildings[town].CurrentHp < 2400, "Normal-health attackers idled until the town center killed them.");
    }

    [Theory]
    [InlineData(CombatStance.StandGround)]
    [InlineData(CombatStance.NoAttack)]
    public void StationaryStancesDoNotStartAnAutomaticSiege(CombatStance stance)
    {
        var (world, town, army, _) = Create(1, "archer");
        var position = world.Units[army[0]].Position;
        for (int tick = 0; tick < 180; tick++)
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new SetCombatStanceCommand(2, army, stance) } : Array.Empty<IGameCommand>(), 1);
        Assert.Equal(2400, world.Buildings[town].CurrentHp);
        Assert.Equal(position, world.Units[army[0]].Position);
    }

    [Fact]
    public void PureMoveDoesNotGetReplacedByAutomaticBuildingAcquisition()
    {
        var (world, town, army, villagers) = Create(5, "mixed");
        for (int tick = 0; tick < 200; tick++)
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new MoveCommand(2, army, new SimVec3(0, 0, 24)) } : Array.Empty<IGameCommand>(), 1);
        Assert.Equal(2400, world.Buildings[town].CurrentHp);
        Assert.All(villagers, id => Assert.True(world.Units.ContainsKey(id)));
        Assert.All(army, id => Assert.True(world.Units[id].Position.Z > 20));
    }

    [Fact]
    public void OrderedArchersKeepTheirBuildingTargetAfterClearingNearbyVillagers()
    {
        var (world, town, army, villagers) = Create(5, "archer");
        for (int tick = 0; tick < 400; tick++)
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new AttackCommand(2, army, town) } : Array.Empty<IGameCommand>(), 1);
        Assert.All(villagers, id => Assert.False(world.Units.ContainsKey(id)));
        Assert.True(world.Buildings[town].CurrentHp < 2400);
        Assert.Contains(army, id => world.Units[id].AttackTargetId == town);
    }
}

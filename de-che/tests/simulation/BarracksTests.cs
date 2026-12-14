using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class BarracksTests
{
    private static readonly string DataDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));

    private static DataRegistry Load()
    {
        var registry = new DataRegistry();
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "units"), "*.json"))
            registry.LoadUnit(file, File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(DataDir, "buildings"), "*.json"))
            registry.LoadBuilding(file, File.ReadAllText(file));
        return registry;
    }

    [Fact]
    public void PlacingBarracksSpendsWoodAndStartsAFoundation()
    {
        var registry = Load();
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 175 };
        int builder = world.SpawnUnit(registry.CreateUnitState("villager", 1, new SimVec3(0f, 0f, 20f)));
        var ticks = new TickSystem(world);
        ticks.Enqueue(new BuildCommand(1, new[] { builder }, "barracks", new SimVec3(10f, 0f, 20f)));

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        var site = Assert.Single(world.Buildings.Values);
        Assert.Equal("barracks", site.BuildingType);
        Assert.Equal(BuildingStatus.UnderConstruction, site.Status);
        Assert.Equal(1, site.CurrentHp);
        Assert.Equal(0, world.Stockpiles[1].Wood);
    }

    [Fact]
    public void BarracksTrainsMilitiaThenSpearmanAndRejectsOtherUnits()
    {
        var registry = Load();
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 200, Wood = 50, Gold = 45 };
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "town_center", Position = new SimVec3(-40f, 0f, 0f),
            Status = BuildingStatus.Complete, MaxHp = 2400, CurrentHp = 2400,
        });
        int camp = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "barracks", Position = new SimVec3(30f, 0f, 0f),
            Status = BuildingStatus.Complete, MaxHp = 1200, CurrentHp = 1200,
            ExitOffset = registry.Buildings["barracks"].ExitOffset,
        });
        var ticks = new TickSystem(world);
        ticks.Enqueue(new ProduceUnitCommand(1, camp, "villager"));
        ticks.Enqueue(new ProduceUnitCommand(1, camp, "archer"));
        ticks.Enqueue(new ProduceUnitCommand(1, camp, "militiaman"));
        ticks.Enqueue(new ProduceUnitCommand(1, camp, "spearman"));

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));
        Assert.Equal(new[] { "militiaman", "spearman" }, world.Buildings[camp].ConstructionQueue.Select(item => item.EntityType));
        Assert.Equal(105, world.Stockpiles[1].Food);
        Assert.Equal(25, world.Stockpiles[1].Wood);
        Assert.Equal(45, world.Stockpiles[1].Gold);
        Assert.Equal(2, diff!.Alerts.Count(alert => alert.Message == "Công trình không đào tạo đơn vị này"));

        var seen = new HashSet<int>();
        var types = new List<string>();
        for (int t = 0; t < 1200 && types.Count < 2; t++)
        {
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
            foreach (var unit in world.Units.Values.OrderBy(u => u.UnitId))
            {
                if (!seen.Add(unit.UnitId))
                    continue;
                types.Add(unit.UnitType);
                world.Units[unit.UnitId] = unit with { Position = new SimVec3(80f + types.Count, 0f, 80f) };
            }
        }

        Assert.Equal(new[] { "militiaman", "spearman" }, types);
        var militia = world.Units.Values.Single(u => u.UnitType == "militiaman");
        Assert.Equal(40, militia.MaxHp);
        Assert.Equal(4, militia.Damage);
        Assert.Equal(1f, militia.AttackRange);
        var spear = world.Units.Values.Single(u => u.UnitType == "spearman");
        Assert.Equal(45, spear.MaxHp);
        Assert.Equal(12, spear.DamageBonus[ArmorClass.Cavalry]);
    }
}

using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class StableAndWallTechTests
{
    [Fact]
    public void LightCavalryAndKnightUpgradeReplaceStableUnits()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Castle };
        world.SpawnBuilding(Yard("town_center"));
        int stable = world.SpawnBuilding(Yard("stable"));
        int scout = world.SpawnUnit(world.Data.CreateUnitState("scout_cavalry", 1, SimVec3.Zero));
        int knight = world.SpawnUnit(world.Data.CreateUnitState("knight", 1, new SimVec3(4f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 450, Gold = 100 };

        ticks.Enqueue(new ResearchCommand(1, stable, "light_cavalry"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[stable] = world.Buildings[stable] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var light));
        Assert.Contains(light!.Alerts, a => a.Message == "Đã nghiên cứu Kỵ binh nhẹ");
        Assert.Equal("light_cavalry", world.Units[scout].UnitType);
        Assert.Equal(60, world.Units[scout].MaxHp);
        Assert.Equal(3f, world.Units[scout].Speed, 3);

        ticks.Enqueue(new ResearchCommand(1, stable, "knight_upgrade"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[stable] = world.Buildings[stable] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var steel));
        Assert.Contains(steel!.Alerts, a => a.Message == "Đã nghiên cứu Nâng Cavalier");
        Assert.Equal("cavalier", world.Units[knight].UnitType);
        Assert.Equal(120, world.Units[knight].MaxHp);
        Assert.Equal(12, world.Units[knight].Damage);

        int bornScout = world.SpawnUnit(world.Data.CreateUnitState("scout_cavalry", 1, new SimVec3(8f, 0f, 0f)));
        int bornKnight = world.SpawnUnit(world.Data.CreateUnitState("knight", 1, new SimVec3(12f, 0f, 0f)));
        Assert.Equal("light_cavalry", world.Units[bornScout].UnitType);
        Assert.Equal("cavalier", world.Units[bornKnight].UnitType);
    }

    [Fact]
    public void FortifiedWallDoublesWatchTowerHitPoints()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Imperial };
        world.SpawnBuilding(Yard("town_center"));
        int campus = world.SpawnBuilding(Yard("university"));
        int tower = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "watch_tower", Status = BuildingStatus.Complete,
            MaxHp = 500, CurrentHp = 400, Armor = 3,
        });
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Stone = 150 };
        ticks.Enqueue(new ResearchCommand(1, campus, "fortified_wall"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[campus] = world.Buildings[campus] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var done));
        Assert.Contains(done!.Alerts, a => a.Message == "Đã nghiên cứu Tường vững");
        Assert.Equal(1000, world.Buildings[tower].MaxHp);
        Assert.Equal(800, world.Buildings[tower].CurrentHp);

        world.Stockpiles[1] = world.Stockpiles[1] with { Stone = 125 };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "watch_tower", new SimVec3(30f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        int site = world.Buildings.Values.Single(b => b.BuildingType == "watch_tower" && b.Status == BuildingStatus.UnderConstruction).BuildingId;
        Assert.Equal(1000, world.Buildings[site].MaxHp);
    }

    private static (WorldSimulation World, TickSystem Ticks) World()
    {
        var registry = new DataRegistry();
        string dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        foreach (var file in Directory.GetFiles(Path.Combine(dir, "units"), "*.json"))
            registry.LoadUnit(file, File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(dir, "buildings"), "*.json"))
            registry.LoadBuilding(file, File.ReadAllText(file));
        registry.LoadTechTree(Path.Combine(dir, "tech_tree.json"), File.ReadAllText(Path.Combine(dir, "tech_tree.json")));
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        return (world, new TickSystem(world));
    }

    private static BuildingState Yard(string kind) => new()
    {
        PlayerId = 1, BuildingType = kind, Status = BuildingStatus.Complete, MaxHp = 1500, CurrentHp = 1500,
    };
}

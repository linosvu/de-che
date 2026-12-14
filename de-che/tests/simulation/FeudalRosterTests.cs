using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class FeudalRosterTests
{
    [Fact]
    public void StableStaysClosedUntilFeudalThenCostsItsWood()
    {
        var (world, ticks) = World();
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 175 };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "stable", SimVec3.Zero));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var early));
        Assert.Contains(early!.Alerts, alert => alert.Message == "Chưa tới thời đại này");
        Assert.Empty(world.Buildings);
        Assert.Equal(175, world.Stockpiles[1].Wood);

        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "stable", SimVec3.Zero));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var placed));
        Assert.DoesNotContain(placed!.Alerts, alert => alert.Type == AlertEventType.Error);
        Assert.Equal("stable", world.Buildings.Values.Single().BuildingType);
        Assert.Equal(BuildingStatus.UnderConstruction, world.Buildings.Values.Single().Status);
        Assert.Equal(0, world.Stockpiles[1].Wood);
    }

    [Fact]
    public void AFeudalStableTrainsAScoutThatHitsVillagersHarderAndDiesToSpears()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        world.SpawnBuilding(Yard("town_center"));
        int stable = world.SpawnBuilding(Yard("stable"));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 80 };
        ticks.Enqueue(new ProduceUnitCommand(1, stable, "scout_cavalry"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var trained));
        Assert.DoesNotContain(trained!.Alerts, alert => alert.Type == AlertEventType.Error);
        Assert.Equal("scout_cavalry", world.Buildings[stable].ConstructionQueue[0].EntityType);
        Assert.Equal(0, world.Stockpiles[1].Food);

        var scout = world.Data.CreateUnitState("scout_cavalry", 1, SimVec3.Zero);
        var villager = world.Data.CreateUnitState("villager", 2, SimVec3.Zero);
        var spear = world.Data.CreateUnitState("spearman", 2, SimVec3.Zero);
        Assert.Equal(5, CombatSystem.HitAmount(scout, villager));
        Assert.Equal(3, CombatSystem.HitAmount(scout, spear));
        Assert.Equal(15, CombatSystem.HitAmount(spear, scout));
    }

    [Fact]
    public void AFinishedRangeAndStableOpenTheCastleAge()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        world.SpawnBuilding(Yard("town_center"));
        world.SpawnBuilding(Yard("barracks"));
        world.SpawnBuilding(Yard("house"));
        world.SpawnBuilding(Yard("archery_range"));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 800, Gold = 200 };
        ticks.Enqueue(new AdvanceAgeCommand(1));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var held));
        Assert.Contains(held!.Alerts, alert => alert.Message == "Cần 2 công trình Phong Kiến đã xây xong: trường bắn, chuồng ngựa, lò rèn, tháp canh");

        Assert.Equal(800, world.Stockpiles[1].Food);

        world.SpawnBuilding(Yard("stable"));
        ticks.Enqueue(new AdvanceAgeCommand(1));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var opened));
        Assert.DoesNotContain(opened!.Alerts, alert => alert.Type == AlertEventType.Error);
        Assert.True(world.TechTrees[1].IsAdvancingAge);
        Assert.Equal(0, world.Stockpiles[1].Food);
        Assert.Equal(0, world.Stockpiles[1].Gold);
    }

    [Fact]
    public void AWatchTowerCostsStoneAndShootsInTheFeudalAge()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Bronze };
        world.SpawnBuilding(Yard("town_center"));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Stone = 125 };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "watch_tower", new SimVec3(20f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var early));
        Assert.Contains(early!.Alerts, alert => alert.Message == "Chưa tới thời đại này");
        Assert.DoesNotContain(world.Buildings.Values, b => b.BuildingType == "watch_tower");
        Assert.Equal(125, world.Stockpiles[1].Stone);

        world.TechTrees[1] = world.TechTrees[1] with { CurrentAge = Age.Feudal };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "watch_tower", new SimVec3(20f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var placed));
        Assert.DoesNotContain(placed!.Alerts, alert => alert.Type == AlertEventType.Error);
        int site = world.Buildings.Values.Single(b => b.BuildingType == "watch_tower").BuildingId;
        Assert.Equal(BuildingStatus.UnderConstruction, world.Buildings[site].Status);
        Assert.Equal(0, world.Stockpiles[1].Stone);
        Assert.Equal(3, world.Buildings[site].Armor);

        world.Buildings[site] = world.Buildings[site] with
        {
            Status = BuildingStatus.Complete, CurrentHp = 500, MaxHp = 500, Armor = 3,
        };
        int foe = world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(22f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(foe, world.Buildings[site].AttackTargetId);
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(0, world.Units.ContainsKey(foe) ? world.Units[foe].CurrentHp : 0);
        Assert.False(world.Units.ContainsKey(foe));
    }

    [Fact]
    public void CrossbowResearchTurnsArchersIntoCrossbows()

    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        world.SpawnBuilding(Yard("town_center"));
        int range = world.SpawnBuilding(Yard("archery_range"));
        int archer = world.SpawnUnit(world.Data.CreateUnitState("archer", 1, SimVec3.Zero));
        world.Units[archer] = world.Units[archer] with { CurrentHp = 20 };
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 125, Gold = 75 };
        ticks.Enqueue(new ResearchCommand(1, range, "crossbow"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[range] = world.Buildings[range] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var done));
        Assert.Contains(done!.Alerts, alert => alert.Type == AlertEventType.ResearchComplete && alert.Message == "Đã nghiên cứu Nâng Nỏ");
        Assert.Equal("crossbowman", world.Units[archer].UnitType);
        Assert.Equal(5, world.Units[archer].Damage);
        Assert.Equal(10f, world.Units[archer].AttackRange);
        Assert.Equal(25, world.Units[archer].CurrentHp);
        Assert.Equal(35, world.Units[archer].MaxHp);

        world.Stockpiles[1] = world.Stockpiles[1] with { Wood = 25, Gold = 45 };
        ticks.Enqueue(new ProduceUnitCommand(1, range, "archer"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal("crossbowman", world.Buildings[range].ConstructionQueue[0].EntityType);
        Assert.Equal(0, world.Stockpiles[1].Wood);
        Assert.Equal(0, world.Stockpiles[1].Gold);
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
        PlayerId = 1, BuildingType = kind, Status = BuildingStatus.Complete, MaxHp = 1200, CurrentHp = 1200,
    };
}

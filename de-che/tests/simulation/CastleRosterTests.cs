using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class CastleRosterTests
{
    [Fact]
    public void AStableTrainsKnightsOnlyInTheCastleAge()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        world.SpawnBuilding(Yard("town_center"));
        int stable = world.SpawnBuilding(Yard("stable"));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 60, Gold = 75 };
        ticks.Enqueue(new ProduceUnitCommand(1, stable, "knight"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var early));
        Assert.Contains(early!.Alerts, alert => alert.Message == "Chưa tới thời đại này");
        Assert.Empty(world.Buildings[stable].ConstructionQueue);
        Assert.Equal(60, world.Stockpiles[1].Food);
        Assert.Equal(75, world.Stockpiles[1].Gold);

        world.TechTrees[1] = world.TechTrees[1] with { CurrentAge = Age.Castle };
        ticks.Enqueue(new ProduceUnitCommand(1, stable, "knight"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var trained));
        Assert.DoesNotContain(trained!.Alerts, alert => alert.Type == AlertEventType.Error);
        Assert.Equal("knight", world.Buildings[stable].ConstructionQueue[0].EntityType);
        Assert.Equal(0, world.Stockpiles[1].Food);
        Assert.Equal(0, world.Stockpiles[1].Gold);

        var knight = world.Data.CreateUnitState("knight", 1, SimVec3.Zero);
        var villager = world.Data.CreateUnitState("villager", 2, SimVec3.Zero);
        var spear = world.Data.CreateUnitState("spearman", 2, SimVec3.Zero);
        Assert.Equal(10, CombatSystem.HitAmount(knight, villager));
        Assert.Equal(10, CombatSystem.HitAmount(knight, spear));
        Assert.Equal(12, CombatSystem.HitAmount(spear, knight));
    }

    [Fact]
    public void ACastleRangeTrainsHeavyCavalryArchersAndAWorkshopTrainsRams()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        world.SpawnBuilding(Yard("town_center"));
        int range = world.SpawnBuilding(Yard("archery_range"));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 70, Gold = 80, Wood = 200 };
        ticks.Enqueue(new ProduceUnitCommand(1, range, "heavy_cavalry_archer"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var earlyBow));
        Assert.Contains(earlyBow!.Alerts, alert => alert.Message == "Chưa tới thời đại này");
        Assert.Empty(world.Buildings[range].ConstructionQueue);

        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "siege_workshop", new SimVec3(20f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var earlyYard));
        Assert.Contains(earlyYard!.Alerts, alert => alert.Message == "Chưa tới thời đại này");
        Assert.DoesNotContain(world.Buildings.Values, b => b.BuildingType == "siege_workshop");
        Assert.Equal(200, world.Stockpiles[1].Wood);

        world.TechTrees[1] = world.TechTrees[1] with { CurrentAge = Age.Castle };
        ticks.Enqueue(new ProduceUnitCommand(1, range, "heavy_cavalry_archer"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var bow));
        Assert.DoesNotContain(bow!.Alerts, alert => alert.Type == AlertEventType.Error);
        Assert.Equal("heavy_cavalry_archer", world.Buildings[range].ConstructionQueue[0].EntityType);
        Assert.Equal(0, world.Stockpiles[1].Food);
        Assert.Equal(0, world.Stockpiles[1].Gold);

        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "siege_workshop", new SimVec3(20f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var yard));
        Assert.DoesNotContain(yard!.Alerts, alert => alert.Type == AlertEventType.Error);
        int workshop = world.Buildings.Values.Single(b => b.BuildingType == "siege_workshop").BuildingId;
        Assert.Equal(BuildingStatus.UnderConstruction, world.Buildings[workshop].Status);
        Assert.Equal(0, world.Stockpiles[1].Wood);

        world.Buildings[workshop] = world.Buildings[workshop] with { Status = BuildingStatus.Complete, CurrentHp = 1200 };
        world.Stockpiles[1] = world.Stockpiles[1] with { Wood = 160 };
        ticks.Enqueue(new ProduceUnitCommand(1, workshop, "battering_ram"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var ram));
        Assert.DoesNotContain(ram!.Alerts, alert => alert.Type == AlertEventType.Error);
        Assert.Equal("battering_ram", world.Buildings[workshop].ConstructionQueue[0].EntityType);
        Assert.Equal(0, world.Stockpiles[1].Wood);

        var horseBow = world.Data.CreateUnitState("heavy_cavalry_archer", 1, SimVec3.Zero);
        var siege = world.Data.CreateUnitState("battering_ram", 1, SimVec3.Zero);
        var villager = world.Data.CreateUnitState("villager", 2, SimVec3.Zero);
        var spear = world.Data.CreateUnitState("spearman", 2, SimVec3.Zero);
        Assert.Equal(6, CombatSystem.HitAmount(horseBow, villager));
        Assert.Equal(14, CombatSystem.HitAmount(spear, horseBow));
        Assert.Equal(2, CombatSystem.HitAmount(siege, villager));
        Assert.Equal(1, CombatSystem.HitAmount(spear, siege));

        var house = new BuildingState
        {
            PlayerId = 2, BuildingType = "house", Status = BuildingStatus.Complete, MaxHp = 550, CurrentHp = 550, Armor = 0,
        };
        Assert.Equal(40, CombatSystem.HitAmount(siege, house));
        Assert.Equal(6, CombatSystem.HitAmount(horseBow, house));
    }

    [Fact]
    public void ACastleCostsStoneRaisesPopCapAndShootsInTheCastleAge()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        world.SpawnBuilding(Yard("town_center"));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Stone = 650 };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "castle", new SimVec3(30f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var early));
        Assert.Contains(early!.Alerts, alert => alert.Message == "Chưa tới thời đại này");
        Assert.DoesNotContain(world.Buildings.Values, b => b.BuildingType == "castle");
        Assert.Equal(650, world.Stockpiles[1].Stone);

        world.TechTrees[1] = world.TechTrees[1] with { CurrentAge = Age.Castle };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "castle", new SimVec3(30f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var placed));
        Assert.DoesNotContain(placed!.Alerts, alert => alert.Type == AlertEventType.Error);
        int site = world.Buildings.Values.Single(b => b.BuildingType == "castle").BuildingId;
        Assert.Equal(BuildingStatus.UnderConstruction, world.Buildings[site].Status);
        Assert.Equal(0, world.Stockpiles[1].Stone);
        Assert.Equal(6, world.Buildings[site].Armor);

        world.Buildings[site] = world.Buildings[site] with
        {
            Status = BuildingStatus.Complete, CurrentHp = 4800, MaxHp = 4800, Armor = 6,
        };
        Assert.Equal(30, PopulationSystem.ComputePopCap(world.Buildings.Values, world.Data, 1));

        int foe = world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(34f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(foe, world.Buildings[site].AttackTargetId);
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.True(world.Units[foe].CurrentHp < world.Units[foe].MaxHp);
    }

    [Fact]
    public void ThreeCastleBuildingsOpenTheImperialAge()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Castle };
        world.SpawnBuilding(Yard("town_center"));
        world.SpawnBuilding(Yard("siege_workshop"));
        world.SpawnBuilding(Yard("castle"));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 1000, Gold = 800 };
        ticks.Enqueue(new AdvanceAgeCommand(1));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var held));
        Assert.Contains(held!.Alerts, alert => alert.Message == "Cần 3 công trình Lâu Đài đã xây xong: xưởng công thành, lâu đài, tu viện, đại học");
        Assert.Equal(1000, world.Stockpiles[1].Food);

        world.SpawnBuilding(Yard("monastery"));
        ticks.Enqueue(new AdvanceAgeCommand(1));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var opened));
        Assert.DoesNotContain(opened!.Alerts, alert => alert.Type == AlertEventType.Error);
        Assert.True(world.TechTrees[1].IsAdvancingAge);
        Assert.Equal(0, world.Stockpiles[1].Food);
        Assert.Equal(0, world.Stockpiles[1].Gold);

        world.Stockpiles[1] = world.Stockpiles[1] with { Wood = 200 };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "university", new SimVec3(40f, 0f, 0f)));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var campus));
        Assert.DoesNotContain(campus!.Alerts, alert => alert.Type == AlertEventType.Error);
        Assert.Contains(world.Buildings.Values, b => b.BuildingType == "university" && b.Status == BuildingStatus.UnderConstruction);
        Assert.Equal(0, world.Stockpiles[1].Wood);
    }

    [Fact]
    public void LongSwordResearchUpgradesMenAtArmsAfterTheSwordLine()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Castle };
        world.SpawnBuilding(Yard("town_center"));
        int yard = world.SpawnBuilding(Yard("barracks"));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 150, Gold = 65 };
        ticks.Enqueue(new ResearchCommand(1, yard, "long_sword"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var blocked));
        Assert.Contains(blocked!.Alerts, alert => alert.Message.Contains("Cần hoàn thành"));
        Assert.Equal(150, world.Stockpiles[1].Food);

        world.TechTrees[1] = world.TechTrees[1] with { CompletedResearch = new HashSet<string> { "man_at_arms" } };
        int soldier = world.SpawnUnit(world.Data.CreateUnitState("man_at_arms", 1, SimVec3.Zero));
        world.Units[soldier] = world.Units[soldier] with { CurrentHp = 40 };
        ticks.Enqueue(new ResearchCommand(1, yard, "long_sword"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[yard] = world.Buildings[yard] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var done));
        Assert.Contains(done!.Alerts, alert => alert.Type == AlertEventType.ResearchComplete && alert.Message == "Đã nghiên cứu Nâng Kiếm Dài");
        Assert.Equal("long_swordsman", world.Units[soldier].UnitType);
        Assert.Equal(9, world.Units[soldier].Damage);
        Assert.Equal(2, world.Units[soldier].Armor);
        Assert.Equal(50, world.Units[soldier].CurrentHp);
        Assert.Equal(70, world.Units[soldier].MaxHp);

        world.Stockpiles[1] = world.Stockpiles[1] with { Food = 60, Gold = 20 };
        ticks.Enqueue(new ProduceUnitCommand(1, yard, "man_at_arms"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal("long_swordsman", world.Buildings[yard].ConstructionQueue[0].EntityType);
        Assert.Equal(0, world.Stockpiles[1].Food);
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

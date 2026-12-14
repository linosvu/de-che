using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class ImperialRosterTests
{
    [Fact]
    public void ChampionAndPaladinResearchUpgradeTheCastleLineInImperial()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState
        {
            PlayerId = 1,
            CurrentAge = Age.Imperial,
            CompletedResearch = new HashSet<string> { "man_at_arms", "long_sword" },
        };
        world.SpawnBuilding(Yard("town_center"));
        int barracks = world.SpawnBuilding(Yard("barracks"));
        int stable = world.SpawnBuilding(Yard("stable"));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 450, Gold = 300 };

        int blade = world.SpawnUnit(world.Data.CreateUnitState("long_swordsman", 1, SimVec3.Zero));
        world.Units[blade] = world.Units[blade] with { CurrentHp = 50 };
        ticks.Enqueue(new ResearchCommand(1, barracks, "champion"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[barracks] = world.Buildings[barracks] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var champDone));
        Assert.Contains(champDone!.Alerts, a => a.Type == AlertEventType.ResearchComplete && a.Message == "Đã nghiên cứu Nâng Đấu Sĩ");
        Assert.Equal("champion", world.Units[blade].UnitType);
        Assert.Equal(13, world.Units[blade].Damage);
        Assert.Equal(3, world.Units[blade].Armor);
        Assert.Equal(60, world.Units[blade].CurrentHp);
        Assert.Equal(80, world.Units[blade].MaxHp);

        world.TechTrees[1] = world.TechTrees[1] with
        {
            CompletedResearch = new HashSet<string>(world.TechTrees[1].CompletedResearch) { "knight_upgrade" },
        };
        int horse = world.SpawnUnit(world.Data.CreateUnitState("cavalier", 1, new SimVec3(4f, 0f, 0f)));
        world.Units[horse] = world.Units[horse] with { CurrentHp = 80 };
        ticks.Enqueue(new ResearchCommand(1, stable, "paladin"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[stable] = world.Buildings[stable] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var palDone));
        Assert.Contains(palDone!.Alerts, a => a.Type == AlertEventType.ResearchComplete && a.Message == "Đã nghiên cứu Nâng Paladin");
        Assert.Equal("paladin", world.Units[horse].UnitType);
        Assert.Equal(14, world.Units[horse].Damage);
        Assert.Equal(5, world.Units[horse].Armor);
        Assert.Equal(120, world.Units[horse].CurrentHp);
        Assert.Equal(160, world.Units[horse].MaxHp);
        Assert.Equal(2.7f, world.Units[horse].Speed);

        world.Stockpiles[1] = world.Stockpiles[1] with { Food = 60, Gold = 20 };
        ticks.Enqueue(new ProduceUnitCommand(1, barracks, "man_at_arms"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal("champion", world.Buildings[barracks].ConstructionQueue[0].EntityType);

        world.Stockpiles[1] = world.Stockpiles[1] with { Food = 60, Gold = 95 };
        ticks.Enqueue(new ProduceUnitCommand(1, stable, "knight"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal("paladin", world.Buildings[stable].ConstructionQueue[0].EntityType);
    }

    [Fact]
    public void ACastleTrainsTrebuchetsOnlyInImperialAndTheyDeployBeforeFiring()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Castle };
        world.SpawnBuilding(Yard("town_center"));
        int keep = world.SpawnBuilding(Yard("castle"));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 200, Gold = 200 };
        ticks.Enqueue(new ProduceUnitCommand(1, keep, "trebuchet"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var early));
        Assert.Contains(early!.Alerts, a => a.Message == "Chưa tới thời đại này");
        Assert.Empty(world.Buildings[keep].ConstructionQueue);
        Assert.Equal(200, world.Stockpiles[1].Wood);
        Assert.Equal(200, world.Stockpiles[1].Gold);

        world.TechTrees[1] = world.TechTrees[1] with { CurrentAge = Age.Imperial };
        ticks.Enqueue(new ProduceUnitCommand(1, keep, "trebuchet"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var queued));
        Assert.DoesNotContain(queued!.Alerts, a => a.Type == AlertEventType.Error);
        Assert.Equal("trebuchet", world.Buildings[keep].ConstructionQueue[0].EntityType);
        Assert.Equal(0, world.Stockpiles[1].Wood);
        Assert.Equal(0, world.Stockpiles[1].Gold);

        var siege = world.Data.CreateUnitState("trebuchet", 1, SimVec3.Zero);
        Assert.Equal(5f, siege.DeployTime);
        Assert.Equal(32f, siege.AttackRange);
        Assert.Equal(198, siege.DamageBonus[ArmorClass.Building]);
        var house = new BuildingState
        {
            PlayerId = 2, BuildingType = "house", Status = BuildingStatus.Complete, MaxHp = 550, CurrentHp = 550, Armor = 0,
        };
        Assert.Equal(200, CombatSystem.HitAmount(siege, house));
        Assert.Equal(2, CombatSystem.HitAmount(siege, world.Data.CreateUnitState("villager", 2, SimVec3.Zero)));

        int gun = world.SpawnUnit(world.Data.CreateUnitState("trebuchet", 1, new SimVec3(0f, 0f, 0f)));
        int site = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 2, BuildingType = "house", Status = BuildingStatus.Complete,
            Position = new SimVec3(10f, 0f, 0f), MaxHp = 550, CurrentHp = 550, Armor = 0,
        });
        ticks.Enqueue(new AttackCommand(1, new[] { gun }, site));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.True(world.Units[gun].DeployCredit > 0f);
        Assert.Equal(550, world.Buildings[site].CurrentHp);

        // 5s deploy = 100 tick; tick cuối cùng mới đủ credit, tick kế mới bắn.
        for (int i = 0; i < 99; i++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(5f, world.Units[gun].DeployCredit);
        Assert.Equal(550, world.Buildings[site].CurrentHp);

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(350, world.Buildings[site].CurrentHp);

        ticks.Enqueue(new StopCommand(1, new[] { gun }));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(0f, world.Units[gun].DeployCredit);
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

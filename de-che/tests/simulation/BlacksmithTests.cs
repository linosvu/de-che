using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class BlacksmithTests
{
    [Fact]
    public void ABlacksmithOpensOnlyInFeudalAndHostsFletching()
    {
        var (world, ticks) = World();
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 150, Food = 100, Gold = 75 };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "blacksmith", SimVec3.Zero));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var early));
        Assert.Contains(early!.Alerts, alert => alert.Message == "Chưa tới thời đại này");
        Assert.Empty(world.Buildings);

        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "blacksmith", SimVec3.Zero));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var placed));
        Assert.DoesNotContain(placed!.Alerts, alert => alert.Type == AlertEventType.Error);
        int forge = world.Buildings.Values.Single(b => b.BuildingType == "blacksmith").BuildingId;
        world.Buildings[forge] = world.Buildings[forge] with { Status = BuildingStatus.Complete, CurrentHp = 1500 };

        int bow = world.SpawnUnit(world.Data.CreateUnitState("archer", 1, SimVec3.Zero));
        float range = world.Units[bow].AttackRange;
        int damage = world.Units[bow].Damage;
        ticks.Enqueue(new ResearchCommand(1, forge, "fletching"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[forge] = world.Buildings[forge] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var done));
        Assert.Contains(done!.Alerts, a => a.Type == AlertEventType.ResearchComplete && a.Message == "Đã nghiên cứu Gắn mũi tên");
        Assert.Equal(damage + 1, world.Units[bow].Damage);
        Assert.Equal(range + 1f, world.Units[bow].AttackRange);

        int born = world.SpawnUnit(world.Data.CreateUnitState("archer", 1, new SimVec3(2f, 0f, 0f)));
        Assert.Equal(world.Units[bow].Damage, world.Units[born].Damage);
        Assert.Equal(world.Units[bow].AttackRange, world.Units[born].AttackRange);
    }

    [Fact]
    public void ScaleAndChainMailStackOnInfantryAndSurviveSwordUpgrade()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState
        {
            PlayerId = 1,
            CurrentAge = Age.Castle,
            CompletedResearch = new HashSet<string> { "scale_mail", "man_at_arms" },
        };
        world.SpawnBuilding(Yard("town_center"));
        int forge = world.SpawnBuilding(Yard("blacksmith"));
        int barracks = world.SpawnBuilding(Yard("barracks"));
        int soldier = world.SpawnUnit(world.Data.CreateUnitState("man_at_arms", 1, SimVec3.Zero));
        Assert.Equal(3, world.Units[soldier].Armor);

        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 350, Gold = 165 };
        ticks.Enqueue(new ResearchCommand(1, forge, "chain_mail"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[forge] = world.Buildings[forge] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(4, world.Units[soldier].Armor);

        ticks.Enqueue(new ResearchCommand(1, barracks, "long_sword"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[barracks] = world.Buildings[barracks] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal("long_swordsman", world.Units[soldier].UnitType);
        Assert.Equal(4, world.Units[soldier].Armor);
    }

    [Fact]
    public void TowerShieldAddsArmorOnlyAgainstRangedHits()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Castle };
        int forge = world.SpawnBuilding(Yard("blacksmith"));
        int sword = world.SpawnUnit(world.Data.CreateUnitState("man_at_arms", 1, SimVec3.Zero));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 150, Gold = 150 };
        ticks.Enqueue(new ResearchCommand(1, forge, "tower_shield"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[forge] = world.Buildings[forge] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var done));
        Assert.Contains(done!.Alerts, a => a.Message == "Đã nghiên cứu Khiên tháp");
        Assert.Equal(1, world.Units[sword].ArmorVsRanged);

        var archer = world.Data.CreateUnitState("archer", 2, SimVec3.Zero);
        var spear = world.Data.CreateUnitState("spearman", 2, SimVec3.Zero);
        int vsMelee = CombatSystem.HitAmount(spear, world.Units[sword]);
        int vsRanged = CombatSystem.HitAmount(archer, world.Units[sword]);
        Assert.Equal(CombatSystem.HitAmount(spear.Damage, 0, world.Units[sword].Armor, 0f), vsMelee);
        Assert.Equal(CombatSystem.HitAmount(archer.Damage, 0, world.Units[sword].Armor + 1, 0f), vsRanged);
        Assert.True(vsRanged < CombatSystem.HitAmount(archer, world.Units[sword] with { ArmorVsRanged = 0 }));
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

using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class ResearchTests
{
    [Fact]
    public void MissingPrerequisiteAndFoodAreBothNamedAndNothingIsSpent()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        int mine = world.SpawnBuilding(Camp("mining_camp"));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        ticks.Enqueue(new ResearchCommand(1, mine, "mining_upgrade"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var denied));
        Assert.Contains(denied!.Alerts, alert => alert.Message != null && alert.Message.Contains("Khai thác vàng") && alert.Message.Contains("lương thực"));
        Assert.Equal(0, world.Stockpiles[1].Food);
        Assert.Equal("", world.Buildings[mine].ActiveResearchId);

        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 175, Wood = 50 };
        int center = world.SpawnBuilding(Camp("town_center"));
        world.TechTrees[1] = world.TechTrees[1] with { CurrentAge = Age.Bronze };
        ticks.Enqueue(new ResearchCommand(1, center, "wheelbarrow"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var early));
        Assert.Contains(early!.Alerts, alert => alert.Message == "Chưa tới thời đại này");
        Assert.Equal(175, world.Stockpiles[1].Food);
    }

    [Fact]
    public void OneBuildingResearchesOneSubjectAndCancelReturnsHalf()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        int mine = world.SpawnBuilding(Camp("mining_camp"));
        int yard = world.SpawnBuilding(Camp("lumber_camp"));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 400, Gold = 200 };
        ticks.Enqueue(new ResearchCommand(1, mine, "gold_mining"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal("gold_mining", world.Buildings[mine].ActiveResearchId);
        Assert.Equal(600, world.Buildings[mine].ResearchTicksLeft);
        Assert.Equal(300, world.Stockpiles[1].Food);

        ticks.Enqueue(new ResearchCommand(1, yard, "lumber_upgrade"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var both));
        Assert.Equal("lumber_upgrade", world.Buildings[yard].ActiveResearchId);
        Assert.Equal(599, world.Buildings[mine].ResearchTicksLeft);
        Assert.DoesNotContain(both!.Alerts, alert => alert.Type == AlertEventType.Error);

        ticks.Enqueue(new ResearchCommand(1, mine, "mining_upgrade"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var busy));
        Assert.Contains(busy!.Alerts, alert => alert.Message == "Đang nghiên cứu");
        Assert.Equal("gold_mining", world.Buildings[mine].ActiveResearchId);

        int food = world.Stockpiles[1].Food;
        ticks.Enqueue(new CancelProductionCommand(1, mine, -1));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal("", world.Buildings[mine].ActiveResearchId);
        Assert.Equal(food + 50, world.Stockpiles[1].Food);
        Assert.Equal("lumber_upgrade", world.Buildings[yard].ActiveResearchId);
    }

    [Fact]
    public void FinishingManAtArmsTurnsLivingMilitiaIntoSwordsmen()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        world.SpawnBuilding(Camp("town_center"));
        int yard = world.SpawnBuilding(Camp("barracks"));
        int soldier = world.SpawnUnit(world.Data.CreateUnitState("militiaman", 1, SimVec3.Zero));
        world.Units[soldier] = world.Units[soldier] with { CurrentHp = 30 };
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 100, Gold = 40 };
        ticks.Enqueue(new ResearchCommand(1, yard, "man_at_arms"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[yard] = world.Buildings[yard] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var done));
        Assert.Contains(done!.Alerts, alert => alert.Type == AlertEventType.ResearchComplete && alert.Message == "Đã nghiên cứu Nâng Lính Kiếm");
        Assert.Equal("man_at_arms", world.Units[soldier].UnitType);
        Assert.Equal(7, world.Units[soldier].Damage);
        Assert.Equal(2, world.Units[soldier].Armor);
        Assert.Equal(50, world.Units[soldier].CurrentHp);
        Assert.Equal(60, world.Units[soldier].MaxHp);
        Assert.Contains("man_at_arms", world.TechTrees[1].CompletedResearch);

        world.Stockpiles[1] = world.Stockpiles[1] with { Food = 60, Gold = 20 };
        ticks.Enqueue(new ProduceUnitCommand(1, yard, "militiaman"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal("man_at_arms", world.Buildings[yard].ConstructionQueue[0].EntityType);
        Assert.Equal(0, world.Stockpiles[1].Food);
        Assert.Equal(0, world.Stockpiles[1].Gold);
    }

    [Fact]
    public void WheelbarrowSpeedsVillagersAndLetsThemCarryThirteen()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        int center = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "town_center", Status = BuildingStatus.Complete,
            Position = SimVec3.Zero, MaxHp = 2400, CurrentHp = 2400,
        });
        int villager = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(0f, 0f, 80f)));
        float baseSpeed = world.Units[villager].Speed;
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 175, Wood = 50 };
        ticks.Enqueue(new ResearchCommand(1, center, "wheelbarrow"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[center] = world.Buildings[center] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(baseSpeed * 1.1f, world.Units[villager].Speed, 3);
        int born = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(2f, 0f, 80f)));
        Assert.Equal(world.Units[villager].Speed, world.Units[born].Speed, 3);

        int tree = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Wood, Position = new SimVec3(0f, 0f, 80f), Amount = 40, FootprintX = 1f, FootprintZ = 1f,
        });
        world.Units[villager] = world.Units[villager] with { GatheringResourceId = tree, GatherType = ResourceType.Wood };
        // Allow the upgraded cargo to fill at the new 1 wood/second base rate.
        for (int i = 0; i < 320; i++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(13, world.Units[villager].CarriedAmount);
    }

    [Fact]
    public void HandCartStacksOnWheelbarrowSpeedAndCarry()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState
        {
            PlayerId = 1,
            CurrentAge = Age.Castle,
            CompletedResearch = new HashSet<string> { "wheelbarrow" },
        };
        int center = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "town_center", Status = BuildingStatus.Complete,
            Position = SimVec3.Zero, MaxHp = 2400, CurrentHp = 2400,
        });
        int villager = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(0f, 0f, 80f)));
        float afterCart = world.Data.Units["villager"].Speed * 1.1f;
        Assert.Equal(afterCart, world.Units[villager].Speed, 3);
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 300, Wood = 200 };
        ticks.Enqueue(new ResearchCommand(1, center, "hand_cart"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[center] = world.Buildings[center] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var done));
        Assert.Contains(done!.Alerts, alert => alert.Type == AlertEventType.ResearchComplete && alert.Message == "Đã nghiên cứu Xe đẩy tay");
        Assert.Equal(afterCart * 1.15f, world.Units[villager].Speed, 3);
        int born = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(2f, 0f, 80f)));
        Assert.Equal(world.Units[villager].Speed, world.Units[born].Speed, 2);

        int tree = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Wood, Position = new SimVec3(0f, 0f, 80f), Amount = 40, FootprintX = 1f, FootprintZ = 1f,
        });
        world.Units[villager] = world.Units[villager] with { GatheringResourceId = tree, GatherType = ResourceType.Wood, CarriedAmount = 0, GatherMilli = 0 };
        for (int i = 0; i < 500; i++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(19, world.Units[villager].CarriedAmount);
    }

    [Fact]
    public void SiegeEngineersBoostRamDamageAndSpeed()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Castle };
        world.SpawnBuilding(Camp("town_center"));
        int campus = world.SpawnBuilding(Camp("university"));
        int ram = world.SpawnUnit(world.Data.CreateUnitState("battering_ram", 1, SimVec3.Zero));
        Assert.Equal(1f, world.Units[ram].Speed);
        Assert.Equal(40, CombatSystem.HitAmount(world.Units[ram], new BuildingState
        {
            PlayerId = 2, BuildingType = "house", Status = BuildingStatus.Complete, MaxHp = 550, CurrentHp = 550, Armor = 0,
        }));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 400, Gold = 250 };
        ticks.Enqueue(new ResearchCommand(1, campus, "siege_engineers"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        world.Buildings[campus] = world.Buildings[campus] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var done));
        Assert.Contains(done!.Alerts, alert => alert.Type == AlertEventType.ResearchComplete && alert.Message == "Đã nghiên cứu Kỹ sư công thành");
        Assert.Equal(1.5f, world.Units[ram].Speed);
        Assert.Equal(48, CombatSystem.HitAmount(world.Units[ram], new BuildingState
        {
            PlayerId = 2, BuildingType = "house", Status = BuildingStatus.Complete, MaxHp = 550, CurrentHp = 550, Armor = 0,
        }));

        int fresh = world.SpawnUnit(world.Data.CreateUnitState("battering_ram", 1, new SimVec3(4f, 0f, 0f)));
        Assert.Equal(1.5f, world.Units[fresh].Speed);
        Assert.Equal(48, CombatSystem.HitAmount(world.Units[fresh], new BuildingState
        {
            PlayerId = 2, BuildingType = "house", Status = BuildingStatus.Complete, MaxHp = 550, CurrentHp = 550, Armor = 0,
        }));
    }

    [Fact]
    public void GoldMiningPaysOneExtraUnitAcrossTenTicks()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState
        {
            PlayerId = 1,
            CompletedResearch = new HashSet<string> { "gold_mining", "wheelbarrow" },
        };
        int mine = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Gold, Position = SimVec3.Zero, Amount = 40, FootprintX = 1f, FootprintZ = 1f,
        });
        int villager = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, SimVec3.Zero));
        world.Units[villager] = world.Units[villager] with { GatheringResourceId = mine, GatherType = ResourceType.Gold };
        for (int i = 0; i < 10; i++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(11, world.Units[villager].CarriedAmount);
        Assert.Equal(29, world.Resources[mine].Amount);
    }

    [Fact]
    public void ASavedResearchContinuesOnTheNextTick()
    {
        var (world, ticks) = World();
        int mine = world.SpawnBuilding(Camp("mining_camp"));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 100 };
        ticks.Enqueue(new ResearchCommand(1, mine, "gold_mining"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(599, world.Buildings[mine].ResearchTicksLeft);

        var restored = new WorldSimulation(new StraightLinePathService()) { Data = world.Data };
        restored.Restore(SaveSystem.FromJson(SaveSystem.ToJson(world.Capture(1f))));
        Assert.Equal(599, restored.Buildings[mine].ResearchTicksLeft);
        restored.ProcessTick(Array.Empty<IGameCommand>(), 1f);
        Assert.Equal(598, restored.Buildings[mine].ResearchTicksLeft);
        Assert.Equal("gold_mining", restored.Buildings[mine].ActiveResearchId);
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

    private static BuildingState Camp(string kind) => new()
    {
        PlayerId = 1, BuildingType = kind, Status = BuildingStatus.Complete, MaxHp = 600, CurrentHp = 600,
    };
}

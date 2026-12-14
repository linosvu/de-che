using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class AgeAdvanceTests
{
    [Fact]
    public void BronzeNeedsAFinishedTownCenterAndFiveHundredFood()
    {
        var (world, ticks) = Match();
        ticks.Enqueue(new AdvanceAgeCommand(1));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var denied));
        Assert.Contains(denied!.Alerts, alert => alert.Message == "Cần nhà chính đã xây xong");

        int center = world.SpawnBuilding(Center(1));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 499 };
        ticks.Enqueue(new AdvanceAgeCommand(1));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var poor));
        Assert.Contains(poor!.Alerts, alert => alert.Message != null && alert.Message.Contains("lương thực"));
        Assert.Contains(poor.PlayerAgeUpdates, update => update.PlayerId == 1 && update.Block == "food" && update.FoodCost == 500 && update.NextAge == (int)Age.Feudal);
        Assert.Equal(499, world.Stockpiles[1].Food);
        Assert.Equal(Age.Bronze, world.TechTrees[1].CurrentAge);

        world.Stockpiles[1] = world.Stockpiles[1] with { Food = 500 };
        ticks.Enqueue(new AdvanceAgeCommand(1));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var started));
        Assert.Equal(0, world.Stockpiles[1].Food);
        Assert.True(world.TechTrees[1].IsAdvancingAge);
        Assert.Equal(0f, world.TechTrees[1].AgeAdvanceProgress);
        Assert.Contains(started!.PlayerAgeUpdates, update => update.PlayerId == 1 && update.AdvanceInProgress && update.Block == "" && update.SecondsTotal == 60f);
        Assert.DoesNotContain(started.Alerts, alert => alert.Type == AlertEventType.Error);
        _ = center;
    }

    [Fact]
    public void TheAdvanceFinishesAfterSixtySecondsAndUnlocksTheFeudalUnit()
    {
        var (world, ticks) = ReadyBronze();
        ticks.Enqueue(new AdvanceAgeCommand(1));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        for (int i = 0; i < 1199; i++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(Age.Bronze, world.TechTrees[1].CurrentAge);

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var done));
        Assert.Equal(Age.Feudal, world.TechTrees[1].CurrentAge);
        Assert.False(world.TechTrees[1].IsAdvancingAge);
        Assert.Contains(done!.Alerts, alert => alert.Type == AlertEventType.AgeAdvanceComplete && alert.Message == "Đã lên Phong Kiến");

        int yard = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "barracks", Status = BuildingStatus.Complete, MaxHp = 100, CurrentHp = 100,
        });
        world.TechTrees[1] = world.TechTrees[1] with { CurrentAge = Age.Bronze };
        ticks.Enqueue(new ProduceUnitCommand(1, yard, "man_at_arms"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var locked));
        Assert.Contains(locked!.Alerts, alert => alert.Message == "Chưa tới thời đại này");
        Assert.Empty(world.Buildings[yard].ConstructionQueue);

        world.TechTrees[1] = world.TechTrees[1] with { CurrentAge = Age.Feudal };
        world.Stockpiles[1] = world.Stockpiles[1] with { Food = 60, Gold = 20 };
        ticks.Enqueue(new ProduceUnitCommand(1, yard, "man_at_arms"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var open));
        Assert.DoesNotContain(open!.Alerts, alert => alert.Type == AlertEventType.Error);
        Assert.Equal("man_at_arms", world.Buildings[yard].ConstructionQueue[0].EntityType);
    }

    [Fact]
    public void AFeudalBuildingCannotBePlacedInTheBronzeAge()
    {
        var (world, ticks) = ReadyBronze();
        world.Data.LoadBuilding("stable", """
        {
          "building_type": "stable", "display_name": "Chuồng", "age": "feudal", "max_hp": 100, "armor": 0,
          "cost": { "food": 0, "wood": 100, "gold": 0, "stone": 0 }, "build_time": 30, "size_class": "medium",
          "footprint": { "x": 6, "z": 6 }, "collision_size": { "x": 6, "y": 3, "z": 6 }, "population_cap": 0,
          "drop_off": [], "trains": [], "researches": [], "icon": "i", "glb_path": "g", "scene_path": "s",
          "exit_offset": { "x": 0, "y": 0, "z": 4 }
        }
        """);
        world.Stockpiles[1] = world.Stockpiles[1] with { Wood = 100 };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "stable", SimVec3.Zero));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));
        Assert.Contains(diff!.Alerts, alert => alert.Message == "Chưa tới thời đại này");
        Assert.Equal(100, world.Stockpiles[1].Wood);
        Assert.DoesNotContain(world.Buildings.Values, building => building.BuildingType == "stable");
    }

    [Fact]
    public void CastleNeedsTwoFeudalBuildingsAndTheListedResources()
    {
        var (world, ticks) = ReadyBronze();
        world.Data.LoadBuilding("stable", """
        {
          "building_type": "stable", "display_name": "Chuồng", "age": "feudal", "max_hp": 100, "armor": 0,
          "cost": { "food": 0, "wood": 0, "gold": 0, "stone": 0 }, "build_time": 1, "size_class": "medium",
          "footprint": { "x": 4, "z": 4 }, "collision_size": { "x": 4, "y": 3, "z": 4 }, "population_cap": 0,
          "drop_off": [], "trains": [], "researches": [], "icon": "i", "glb_path": "g", "scene_path": "s",
          "exit_offset": { "x": 0, "y": 0, "z": 2 }
        }
        """);
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 800, Gold = 200 };
        world.SpawnBuilding(FeudalYard(1));
        ticks.Enqueue(new AdvanceAgeCommand(1));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var one));
        Assert.Contains(one!.Alerts, alert => alert.Message == "Cần 2 công trình Phong Kiến đã xây xong: trường bắn, chuồng ngựa, lò rèn, tháp canh");

        Assert.Equal(800, world.Stockpiles[1].Food);

        world.SpawnBuilding(FeudalYard(1));
        ticks.Enqueue(new AdvanceAgeCommand(1));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.True(world.TechTrees[1].IsAdvancingAge);
        Assert.Equal(0, world.Stockpiles[1].Food);
        Assert.Equal(0, world.Stockpiles[1].Gold);
    }

    [Fact]
    public void HardAiFinishesInFortyEightSecondsAndASavedAdvanceContinues()
    {
        var (world, ticks) = ReadyBronze();
        world.AddOpponent(1, AiDifficulty.Hard);
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 500 };
        ticks.Enqueue(new AdvanceAgeCommand(1));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        for (int i = 0; i < 100; i++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(Age.Bronze, world.TechTrees[1].CurrentAge);

        var saved = SaveSystem.FromJson(SaveSystem.ToJson(world.Capture(1f)));
        var restored = new WorldSimulation(new StraightLinePathService()) { Data = world.Data };
        restored.Restore(saved);
        for (int i = 0; i < 859; i++)
            restored.ProcessTick(Array.Empty<IGameCommand>(), 1f);
        Assert.Equal(Age.Bronze, restored.TechTrees[1].CurrentAge);
        var finished = restored.ProcessTick(Array.Empty<IGameCommand>(), 1f);
        Assert.Equal(Age.Feudal, restored.TechTrees[1].CurrentAge);
        Assert.Contains(finished.Alerts, alert => alert.Message == "Đã lên Phong Kiến");
    }

    private static (WorldSimulation World, TickSystem Ticks) Match()
    {
        var registry = new DataRegistry();
        registry.LoadUnit("man_at_arms", File.ReadAllText(Path.Combine(DataDir(), "units", "man_at_arms.json")));
        registry.LoadBuilding("town_center", File.ReadAllText(Path.Combine(DataDir(), "buildings", "town_center.json")));
        registry.LoadBuilding("barracks", File.ReadAllText(Path.Combine(DataDir(), "buildings", "barracks.json")));
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        return (world, new TickSystem(world));
    }

    private static (WorldSimulation World, TickSystem Ticks) ReadyBronze()
    {
        var (world, ticks) = Match();
        world.SpawnBuilding(Center(1));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 500 };
        return (world, ticks);
    }

    private static BuildingState Center(int player) => new()
    {
        PlayerId = player, BuildingType = "town_center", Status = BuildingStatus.Complete, MaxHp = 2400, CurrentHp = 2400,
    };

    private static BuildingState FeudalYard(int player) => new()
    {
        PlayerId = player, BuildingType = "stable", Status = BuildingStatus.Complete, MaxHp = 100, CurrentHp = 100,
    };

    private static string DataDir() =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
}

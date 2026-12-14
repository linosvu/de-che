using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class WonderRelicTests
{
    [Fact]
    public void AWonderCostsHugeResourcesAndOnlyOpensInImperial()
    {
        var (world, ticks) = World(new WinConditionConfig(WinMode.Wonder, 5, 0.15f));
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Castle };
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 8000, Gold = 5000, Stone = 8000 };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "wonder", SimVec3.Zero));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var early));
        Assert.Contains(early!.Alerts, a => a.Message == "Chưa tới thời đại này");
        Assert.Empty(world.Buildings);

        world.TechTrees[1] = world.TechTrees[1] with { CurrentAge = Age.Imperial };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "wonder", SimVec3.Zero));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var placed));
        Assert.DoesNotContain(placed!.Alerts, a => a.Type == AlertEventType.Error);
        Assert.Equal("wonder", world.Buildings.Values.Single().BuildingType);
        Assert.Equal(0, world.Stockpiles[1].Wood);
        Assert.Equal(0, world.Stockpiles[1].Gold);
        Assert.Equal(0, world.Stockpiles[1].Stone);
    }

    [Fact]
    public void HoldingAFinishedWonderLongEnoughWinsTheMatch()
    {
        float need = (float)TickSystem.BaseTickSeconds * 2f;
        var (world, ticks) = World(new WinConditionConfig(WinMode.Wonder, 5, need));
        SeedPlayers(world);
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "wonder", Status = BuildingStatus.Complete,
            Position = new SimVec3(10f, 0f, 0f), MaxHp = 4800, CurrentHp = 4800,
        });
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var first));
        Assert.Null(first!.GameResult);
        Assert.True(world.WonderHoldSeconds[1] > 0f);
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var won));
        Assert.NotNull(won!.GameResult);
        Assert.Equal(1, won.GameResult.WinnerPlayerId);
        Assert.Equal(WinMode.Wonder, won.GameResult.Mode);
        Assert.True(world.IsFinished);
    }

    [Fact]
    public void VillagersDeliverRelicsToAMonasteryAndHoldingEnoughWins()
    {
        float need = (float)TickSystem.BaseTickSeconds * 2f;
        var (world, ticks) = World(new WinConditionConfig(WinMode.Relics, 1, need));
        SeedPlayers(world);
        Assert.Contains(ResourceType.Relic, world.Data.Buildings["monastery"].DropOff);
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "monastery", Status = BuildingStatus.Complete,
            Position = SimVec3.Zero, MaxHp = 900, CurrentHp = 900,
        });
        int relic = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Relic, Position = SimVec3.Zero, Amount = 1, FootprintX = 1f, FootprintZ = 1f,
        });
        int villager = world.Units.Values.First(u => u.PlayerId == 1 && u.UnitType == "villager").UnitId;
        world.Units[villager] = world.Units[villager] with
        {
            Position = SimVec3.Zero,
            GatheringResourceId = relic,
            GatherType = ResourceType.Relic,
            GatherAnchor = SimVec3.Zero,
        };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var delivered));
        Assert.True(world.HeldRelics.TryGetValue(1, out int kept) && kept >= 1);
        Assert.Equal(0, world.Units[villager].CarriedAmount);
        Assert.Null(delivered!.GameResult);
        Assert.True(world.RelicHoldSeconds[1] > 0f);

        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var won));
        Assert.NotNull(won!.GameResult);
        Assert.Equal(1, won.GameResult.WinnerPlayerId);
        Assert.Equal(WinMode.Relics, won.GameResult.Mode);
    }

    [Fact]
    public void VictoryHoldPublishTracksLocalWonderProgress()
    {
        float need = (float)TickSystem.BaseTickSeconds * 2f;
        var (world, ticks) = World(new WinConditionConfig(WinMode.Wonder, 5, need));
        SeedPlayers(world);
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "wonder", Status = BuildingStatus.Complete,
            Position = new SimVec3(10f, 0f, 0f), MaxHp = 4800, CurrentHp = 4800,
        });
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var diff));
        var hold = Assert.Single(diff!.VictoryHoldUpdates, h => h.PlayerId == 1);
        Assert.Equal(WinMode.Wonder, hold.Mode);
        Assert.True(hold.Active);
        Assert.True(hold.HoldSeconds > 0f);
        Assert.Equal(need, hold.DurationSeconds);
    }

    [Fact]
    public void DyingWhileCarryingARelicDropsItBackOntoTheMap()
    {
        var (world, ticks) = World(new WinConditionConfig(WinMode.Relics, 5, 600f));
        SeedPlayers(world);
        int carrier = world.Units.Values.First(u => u.PlayerId == 1 && u.UnitType == "villager").UnitId;
        world.Units[carrier] = world.Units[carrier] with
        {
            Position = SimVec3.Zero,
            CurrentHp = 1,
            CarriedAmount = 1,
            CarriedResourceType = ResourceType.Relic,
        };
        int foe = world.Units.Values.First(u => u.PlayerId == 2 && u.UnitType == "villager").UnitId;
        world.Units[foe] = world.Units[foe] with { Position = new SimVec3(0.5f, 0f, 0f), CooldownRemaining = 0f };
        ticks.Enqueue(new AttackCommand(2, new[] { foe }, carrier));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.False(world.Units.ContainsKey(carrier));
        Assert.Contains(world.Resources.Values, r => r.Type == ResourceType.Relic && r.Amount == 1);
    }

    private static void SeedPlayers(WorldSimulation world)
    {
        world.MatchPlayers.Add(1);
        world.MatchPlayers.Add(2);
        world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(-8f, 0f, 0f)));
        world.SpawnUnit(world.Data.CreateUnitState("villager", 2, new SimVec3(20f, 0f, 0f)));
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "town_center", Status = BuildingStatus.Complete,
            Position = new SimVec3(-12f, 0f, 0f), MaxHp = 2400, CurrentHp = 2400,
        });
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 2, BuildingType = "town_center", Status = BuildingStatus.Complete,
            Position = new SimVec3(24f, 0f, 0f), MaxHp = 2400, CurrentHp = 2400,
        });
    }

    private static (WorldSimulation World, TickSystem Ticks) World(WinConditionConfig win)
    {
        var registry = new DataRegistry();
        string dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        foreach (var file in Directory.GetFiles(Path.Combine(dir, "units"), "*.json"))
            registry.LoadUnit(file, File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(dir, "buildings"), "*.json"))
            registry.LoadBuilding(file, File.ReadAllText(file));
        registry.LoadTechTree(Path.Combine(dir, "tech_tree.json"), File.ReadAllText(Path.Combine(dir, "tech_tree.json")));
        Assert.Empty(registry.Errors);
        var world = new WorldSimulation(new StraightLinePathService(), win) { Data = registry };
        return (world, new TickSystem(world));
    }
}

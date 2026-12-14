using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class MarketTests
{
    [Fact]
    public void AMarketCostsWoodAndOpensInFeudal()
    {
        var (world, ticks) = World();
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 150 };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "market", SimVec3.Zero));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var early));
        Assert.Contains(early!.Alerts, alert => alert.Message == "Chưa tới thời đại này");
        Assert.Empty(world.Buildings);
        Assert.Equal(150, world.Stockpiles[1].Wood);

        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "market", SimVec3.Zero));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var placed));
        Assert.DoesNotContain(placed!.Alerts, alert => alert.Type == AlertEventType.Error);
        var site = world.Buildings.Values.Single(b => b.BuildingType == "market");
        Assert.Equal(BuildingStatus.UnderConstruction, site.Status);
        Assert.Equal(1200, site.MaxHp);
        Assert.Equal(0, world.Stockpiles[1].Wood);
    }

    [Fact]
    public void AFinishedMarketSellsFoodAndBuysWoodInBatchesOf100()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        int market = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "market", Status = BuildingStatus.Complete,
            Position = SimVec3.Zero, MaxHp = 1200, CurrentHp = 1200,
        });
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 250, Gold = 100 };

        ticks.Enqueue(new TradeCommand(1, market, Sell: true, ResourceType.Food, Batches: 2));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var sold));
        Assert.DoesNotContain(sold!.Alerts, alert => alert.Type == AlertEventType.Error);
        Assert.Equal(50, world.Stockpiles[1].Food);
        Assert.Equal(140, world.Stockpiles[1].Gold);

        ticks.Enqueue(new TradeCommand(1, market, Sell: false, ResourceType.Wood));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var bought));
        Assert.DoesNotContain(bought!.Alerts, alert => alert.Type == AlertEventType.Error);
        Assert.Equal(60, world.Stockpiles[1].Gold);
        Assert.Equal(100, world.Stockpiles[1].Wood);
    }

    [Fact]
    public void TradeRejectsGoldAndIncompleteMarkets()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState { PlayerId = 1, CurrentAge = Age.Feudal };
        int site = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "market", Status = BuildingStatus.UnderConstruction,
            Position = SimVec3.Zero, MaxHp = 1200, CurrentHp = 100,
        });
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Food = 200, Gold = 200 };

        ticks.Enqueue(new TradeCommand(1, site, Sell: true, ResourceType.Food));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var unfinished));
        Assert.Contains(unfinished!.Alerts, alert => alert.Message == "Cần chợ đã xây xong");
        Assert.Equal(200, world.Stockpiles[1].Food);

        world.Buildings[site] = world.Buildings[site] with { Status = BuildingStatus.Complete, CurrentHp = 1200 };
        ticks.Enqueue(new TradeCommand(1, site, Sell: true, ResourceType.Gold));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var gold));
        Assert.Contains(gold!.Alerts, alert => alert.Message == "Không giao dịch vàng");
        Assert.Equal(200, world.Stockpiles[1].Gold);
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
}

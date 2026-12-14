using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class MillTests
{
    [Fact]
    public void AMillCostsWoodAndHostsCropRotationFromBronze()
    {
        var (world, ticks) = World();
        world.Stockpiles[1] = new Stockpile { PlayerId = 1, Wood = 200, Food = 150 };
        ticks.Enqueue(new BuildCommand(1, Array.Empty<int>(), "mill", SimVec3.Zero));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var placed));
        Assert.DoesNotContain(placed!.Alerts, alert => alert.Type == AlertEventType.Error);
        int mill = world.Buildings.Values.Single(b => b.BuildingType == "mill").BuildingId;
        Assert.Equal(BuildingStatus.UnderConstruction, world.Buildings[mill].Status);
        Assert.Equal(100, world.Stockpiles[1].Wood);

        world.Buildings[mill] = world.Buildings[mill] with { Status = BuildingStatus.Complete, CurrentHp = 600 };
        ticks.Enqueue(new ResearchCommand(1, mill, "crop_rotation"));
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal("crop_rotation", world.Buildings[mill].ActiveResearchId);
        Assert.Equal(0, world.Stockpiles[1].Food);
        Assert.Equal(0, world.Stockpiles[1].Wood);

        world.Buildings[mill] = world.Buildings[mill] with { ResearchTicksLeft = 1 };
        Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out var done));
        Assert.Contains(done!.Alerts, a => a.Message == "Đã nghiên cứu Luân canh");
        Assert.Contains("crop_rotation", world.TechTrees[1].CompletedResearch);
    }

    [Fact]
    public void CropRotationAndHeavyPlowOnlySpeedFarmFoodNotDeer()
    {
        var (world, ticks) = World();
        world.TechTrees[1] = new TechTreeState
        {
            PlayerId = 1,
            CurrentAge = Age.Feudal,
            CompletedResearch = new HashSet<string> { "crop_rotation", "heavy_plow" },
        };
        world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "town_center", Status = BuildingStatus.Complete,
            Position = new SimVec3(-20f, 0f, 0f), MaxHp = 2400, CurrentHp = 2400,
        });
        int farm = world.SpawnBuilding(new BuildingState
        {
            PlayerId = 1, BuildingType = "farm", Status = BuildingStatus.Complete,
            Position = SimVec3.Zero, MaxHp = 480, CurrentHp = 480,
        });
        int farmer = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(2f, 0f, 0f)));
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        ticks.Enqueue(new GatherCommand(1, new[] { farmer }, 0, farm));
        for (int i = 0; i < 5; i++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(6, world.Units[farmer].CarriedAmount);


        int deer = world.SpawnResource(new ResourceNodeState
        {
            Type = ResourceType.Food, Position = new SimVec3(40f, 0f, 0f), Amount = 40, FootprintX = 1f, FootprintZ = 1f,
        });
        int hunter = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, new SimVec3(40f, 0f, 0f)));
        ticks.Enqueue(new GatherCommand(1, new[] { hunter }, deer));
        for (int i = 0; i < 10; i++)
            Assert.True(ticks.TryAdvance(TickSystem.BaseTickSeconds, out _));
        Assert.Equal(10, world.Units[hunter].CarriedAmount);
        Assert.Equal(30, world.Resources[deer].Amount);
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

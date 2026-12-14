using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class MiningDropOffRegressionTests
{
    private static WorldSimulation Create()
    {
        var data = new DataRegistry();
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        data.LoadUnit("villager", File.ReadAllText(Path.Combine(root, "units/villager.json")));
        data.LoadBuilding("mining_camp", File.ReadAllText(Path.Combine(root, "buildings/mining_camp.json")));
        var grid = WalkabilityGrid.OpenFlat(128);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        var world = new WorldSimulation(paths) { Data = data, WalkGrid = grid };
        world.Stockpiles[1] = new Stockpile { PlayerId = 1 };
        return world;
    }

    private static int Camp(WorldSimulation w, SimVec3 at) => w.SpawnBuilding(new BuildingState
    {
        PlayerId = 1, BuildingType = "mining_camp", Status = BuildingStatus.Complete,
        Position = at, MaxHp = 600, CurrentHp = 600,
    });

    private static int Worker(WorldSimulation w, ResourceType type, SimVec3 at, SimVec3 source)
    {
        int node = w.SpawnResource(new ResourceNodeState { Type = type, Position = source,
            Amount = 1000, FootprintX = 4, FootprintZ = 4, WorksiteId = 1 });
        int id = w.SpawnUnit(w.Data.CreateUnitState("villager", 1, at));
        w.Units[id] = w.Units[id] with { GatheringResourceId = node, GatherType = type,
            GatherWorksiteId = 1, GatherAnchor = source, CarriedAmount = 10, CarriedResourceType = type };
        return id;
    }

    [Theory]
    [InlineData(ResourceType.Gold)]
    [InlineData(ResourceType.Stone)]
    public void ReportedFractionalCampCoordinatesDoNotSendCargoToTheDistantCamp(ResourceType type)
    {
        var w = Create();
        // Camp positions from the reported local match; neither is unfinished.
        int far = Camp(w, new(-71.4069f, 0, -18.0835f));
        int near = Camp(w, new(-90.3048f, 0, -24.7023f));
        int worker = Worker(w, type, new(-84.75f, 0, -20.25f), new(-88, 0, -20));
        w.ProcessTick([], 1);
        Assert.Equal(near, w.Units[worker].GatherDropOffId);
        Assert.NotEqual(far, w.Units[worker].GatherDropOffId);
        Assert.InRange(ResourceSystem.DistanceToFootprint(w.Units[worker].TargetPosition,
            w.Buildings[near].Position, 4, 4), 0, 0.86f);
    }

    public static IEnumerable<object[]> FractionalPlacements()
    {
        foreach (var type in new[] { ResourceType.Gold, ResourceType.Stone })
            foreach (float x in new[] { 0f, .1f, .2f, .25f, .3f, .4f })
                foreach (float z in new[] { 0f, .1f, .2f, .25f, .3f, .4f }) yield return [type, x, z];
    }

    [Theory, MemberData(nameof(FractionalPlacements))]
    public void ShortRangeCampSelectionIsIndependentOfItsGridAlignment(ResourceType type, float x, float z)
    {
        var w = Create();
        int far = Camp(w, new(24, 0, 0));
        int near = Camp(w, new(x, 0, z));
        int worker = Worker(w, type, new(-7, 0, 0), new(-12, 0, 0));
        w.ProcessTick([], 1);
        Assert.Equal(near, w.Units[worker].GatherDropOffId);
        Assert.NotEqual(far, w.Units[worker].GatherDropOffId);
    }

    [Theory]
    [InlineData(ResourceType.Gold)]
    [InlineData(ResourceType.Stone)]
    public void RepeatedLoadsReachTheNearbyFractionalCampAndReturnToTheirSource(ResourceType type)
    {
        var w = Create();
        int far = Camp(w, new(24, 0, 0));
        int near = Camp(w, new(.2f, 0, .3f));
        int worker = Worker(w, type, new(-7, 0, 0), new(-12, 0, 0));
        int source = w.Units[worker].GatheringResourceId!.Value;
        int deposits = 0;
        for (int tick = 0; tick < 1200 && deposits < 3; tick++)
        {
            int before = type == ResourceType.Gold ? w.Stockpiles[1].Gold : w.Stockpiles[1].Stone;
            var at = w.Units[worker].Position;
            w.ProcessTick([], 1);
            int after = type == ResourceType.Gold ? w.Stockpiles[1].Gold : w.Stockpiles[1].Stone;
            if (after > before)
            {
                deposits++;
                Assert.InRange(ResourceSystem.DistanceToFootprint(at, w.Buildings[near].Position, 4, 4), 0, 1);
                Assert.True(ResourceSystem.DistanceToFootprint(at, w.Buildings[far].Position, 4, 4) > 10);
            }
            Assert.Equal(source, w.Units[worker].GatheringResourceId);
        }
        Assert.Equal(3, deposits);
    }

    [Fact]
    public void ASealedWallStillExcludesTheNearbyCamp()
    {
        var w = Create();
        w.WalkGrid!.SetBlocked(0, 0, 1, 128);
        int near = Camp(w, new(8.2f, 0, .3f));
        int far = Camp(w, new(-20.2f, 0, .3f));
        int worker = Worker(w, ResourceType.Gold, new(-4, 0, 0), new(-30, 0, 0));
        w.ProcessTick([], 1);
        Assert.Equal(far, w.Units[worker].GatherDropOffId);
        Assert.NotEqual(near, w.Units[worker].GatherDropOffId);
    }
}

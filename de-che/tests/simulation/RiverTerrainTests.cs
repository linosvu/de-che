using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Map;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class RiverTerrainTests
{
    private static DataRegistry Data()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data"));
        var data = new DataRegistry();
        foreach (string file in Directory.GetFiles(Path.Combine(root, "units"), "*.json")) data.LoadUnit(file, File.ReadAllText(file));
        foreach (string file in Directory.GetFiles(Path.Combine(root, "buildings"), "*.json")) data.LoadBuilding(file, File.ReadAllText(file));
        Assert.Empty(data.Errors);
        return data;
    }

    [Theory]
    [InlineData(256, 2, 7)]
    [InlineData(384, 4, 11)]
    [InlineData(512, 8, 71)]
    public void GeneratedRiversKeepStartsDryResourcesOffWaterAndCrossingsOpen(int size, int players, int seed)
    {
        var data = Data();
        Assert.True(MapGenerator.TryGenerate(seed, size, players, data, out var map, out var errors, "rivers"), string.Join(";", errors));
        var terrain = Assert.IsType<MapTerrain>(map.Terrain);
        foreach (var player in map.Players)
        {
            Assert.False(terrain.IsWater(player.Start.X, player.Start.Z));
            Assert.Equal(0f, terrain.Height(player.Start.X, player.Start.Z));
        }
        Assert.All(map.Resources, r => Assert.True(terrain.ResourceSafe(r.Position, r.FootprintX, r.FootprintZ)));
        Assert.True(map.Resources.Count(r => r.Type == "food") >= players * 16);
        Assert.True(map.Resources.Count(r => r.Type == "wood") >= players * 190);
        var paths = Assert.IsType<MapRiver[]>(terrain.Rivers);
        foreach (var ford in paths.Where(r => r.Shallow))
        {
            float x = (ford.Points[0].X + ford.Points[^1].X) * 0.5f;
            float z = (ford.Points[0].Z + ford.Points[^1].Z) * 0.5f;
            Assert.False(terrain.IsDeepWater(x, z));
            Assert.DoesNotContain(map.Resources, r => terrain.IsCrossing(r.Position.X, r.Position.Z));
        }
        Assert.Equal(MapLoader.ToJson(map), MapLoader.ToJson(RoundTrip(map, data)));
    }

    [Fact]
    public void GeneratedRiversAreWideVaryInWidthAndChangeDirectionWithTheSeed()
    {
        var a = MapTerrain.Generate(7, 448, 448, []);
        var b = MapTerrain.Generate(71, 448, 448, []);
        var copy = MapTerrain.Generate(7, 448, 448, []);
        var points = a.Rivers![0].Points;
        Assert.True(points.Average(p => p.Width) > a.RiverHalfWidth * 2 * 2.5f);
        Assert.True(points.Max(p => p.Width) - points.Min(p => p.Width) > 12f);
        Assert.NotEqual(points[8], b.Rivers![0].Points[8]);
        Assert.Equal(points, copy.Rivers![0].Points);
        Assert.Equal(3, a.Rivers.Count(r => r.Shallow));
    }

    [Fact]
    public void CustomHorizontalRiverBlocksTheGridAndPaintedFordAllowsCrossingAfterSaveLoad()
    {
        var terrain = new MapTerrain { Style = "flat", SizeX = 128, SizeZ = 128, Rivers = [
            new() { Points = [new(-80, 10, 28), new(80, 10, 44)] },
            new() { Shallow = true, Points = [new(15, -20, 12), new(15, 45, 12)] }] };
        var world = World(terrain);
        Assert.False(world.Paths.IsWalkable(new SimVec3(-35, 0, 10)));
        Assert.True(world.Paths.IsWalkable(new SimVec3(15, 0, 10)));
        Assert.False(PlacementSystem.IsValid(world, new SimVec3(15, 0, 10), "house", 1));
        var save = SaveSystem.FromJson(SaveSystem.ToJson(world.Capture(1)));
        var restored = World(new MapTerrain { Style = "flat", SizeX = 128, SizeZ = 128 });
        restored.Restore(save);
        Assert.False(restored.Paths.IsWalkable(new SimVec3(-35, 0, 10)));
        Assert.True(restored.Paths.IsWalkable(new SimVec3(15, 0, 10)));
        Assert.Equal(2, restored.Terrain!.Rivers!.Length);
        Assert.Equal(44f, restored.Terrain.Rivers[0].Points[^1].Width);
    }

    [Fact]
    public void WideGeneratedRiverCanBeCrossedAtItsRandomizedFord()
    {
        var terrain = MapTerrain.Generate(7, 256, 256, []);
        var world = World(terrain);
        var ford = terrain.Rivers![2];
        var start = new SimVec3(ford.Points[0].X, 0, ford.Points[0].Z);
        var target = new SimVec3(ford.Points[^1].X, 0, ford.Points[^1].Z);
        int worker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, start));
        bool crossed = false;
        for (int tick = 0; tick < 1800; tick++)
        {
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new MoveCommand(1, [worker], target) } : [], 1);
            var p = world.Units[worker].Position;
            Assert.False(terrain.IsDeepWater(p.X, p.Z));
            if (terrain.IsWater(p.X, p.Z)) crossed = true;
            if (SimVec3.DistanceXZ(p, target) < 1f) break;
        }
        Assert.True(crossed);
        Assert.InRange(SimVec3.DistanceXZ(world.Units[worker].Position, target), 0, 1f);
    }

    private static MapDocument RoundTrip(MapDocument map, DataRegistry data)
    {
        Assert.True(MapLoader.TryLoad(MapLoader.ToJson(map), data, out var copy, out var errors), string.Join(";", errors));
        return copy;
    }

    private static WorldSimulation World(MapTerrain terrain)
    {
        var grid = WalkabilityGrid.OpenFlat(terrain.SizeX * 0.5f);
        terrain.Apply(grid);
        var paths = new GridBackedPathService(new StraightLinePathService(), grid);
        return new WorldSimulation(paths) { Terrain = terrain, WalkGrid = grid, Data = Data() };
    }

    [Fact]
    public void DeepWaterBlocksLandUnitsAndRoutesGoThroughFords()
    {
        var terrain = new MapTerrain { SizeX = 256, SizeZ = 256 };
        var world = World(terrain);
        float z = 34f, center = terrain.RiverCenter(z);
        var start = new SimVec3(center - 22, 0, z);
        var target = new SimVec3(center + 22, 0, z);
        Assert.False(world.WalkGrid!.IsWalkable(new SimVec3(center, 0, z)));
        int worker = world.SpawnUnit(world.Data.CreateUnitState("villager", 1, start));
        bool crossed = false;
        for (int tick = 0; tick < 1800; tick++)
        {
            world.ProcessTick(tick == 0 ? new IGameCommand[] { new MoveCommand(1, [worker], target) } : [], 1);
            var p = world.Units[worker].Position;
            Assert.False(terrain.IsDeepWater(p.X, p.Z));
            Assert.InRange(MathF.Abs(p.Y - TerrainSurface.For(terrain).Sample(p.X, p.Z)), 0, 0.001f);
            if (terrain.IsWater(p.X, p.Z)) crossed = true;
            if (SimVec3.DistanceXZ(p, target) < 1f) break;
        }
        Assert.True(crossed);
        Assert.InRange(SimVec3.DistanceXZ(world.Units[worker].Position, target), 0, 1f);
    }

    [Fact]
    public void WaterAndFordsRejectBuildingsWhileLevelSummitsCanBeBuiltOn()
    {
        var terrain = new MapTerrain { SizeX = 256, SizeZ = 256 };
        var world = World(terrain);
        Assert.False(PlacementSystem.IsValid(world, new SimVec3(terrain.RiverCenter(34), 0, 34), "house", 1));
        Assert.False(PlacementSystem.IsValid(world, new SimVec3(terrain.RiverCenter(0), 0, 0), "house", 1));
        var summit = new SimVec3(-0.23f * 256, 5.5f, 0.08f * 256);
        Assert.True(PlacementSystem.IsValid(world, summit, "house", 1));
        var slope = summit + new SimVec3(16, 0, 0);
        Assert.False(PlacementSystem.IsValid(world, slope, "castle", 1));
    }

    [Fact]
    public void RestoringIntoAnotherMapRebuildsRiverAndHeightsWithoutUnblockingWater()
    {
        var terrain = new MapTerrain { SizeX = 256, SizeZ = 256, Seed = 71 };
        var original = World(terrain);
        int worker = original.SpawnUnit(original.Data.CreateUnitState("villager", 1, new SimVec3(-58, 0, 20)));
        var saved = SaveSystem.FromJson(SaveSystem.ToJson(original.Capture(1)));
        var restored = World(new MapTerrain { Style = "hills", SizeX = 512, SizeZ = 512 });
        restored.Restore(saved);
        Assert.Equal(256, restored.Terrain!.SizeX);
        Assert.Equal(original.Units[worker].Position, restored.Units[worker].Position);
        float z = 34, x = terrain.RiverCenter(z);
        Assert.False(restored.Paths.IsWalkable(new SimVec3(x, 0, z)));
        Assert.Equal(terrain.Height(-58, 20), restored.Paths.SampleHeight(-58, 20));
        restored.WalkGrid!.ClearEntities();
        Assert.False(restored.Paths.IsWalkable(new SimVec3(x, 0, z)));
        var flat = new WorldSimulation(new StraightLinePathService()) { Data = original.Data };
        restored.Restore(flat.Capture(1));
        Assert.Null(restored.Terrain);
        Assert.True(restored.Paths.IsWalkable(new SimVec3(x, 0, z)));
    }
}

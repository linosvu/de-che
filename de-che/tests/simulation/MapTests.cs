using DeChe.Core.Data;
using DeChe.Core.Map;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Systems;
using Xunit;

namespace DeChe.Core.Tests;

public class MapTests
{
    private sealed class ElevatedNavigation(float height) : IPathService
    {
        public SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float radius) => new[] { to };
        public SimVec3 FindNearestReachable(SimVec3 point, float searchRadius = 4) => point with { Y = height };
        public bool IsWalkable(SimVec3 point) => true;
        public float SampleHeight(float x, float z) => height;
    }

    [Fact]
    public void NewMapUnitsStartOnItsGroundBeforeAnyCommandOrNavigationRebind()
    {
        var previousNavigation = new ElevatedNavigation(2f);
        var world = new WorldSimulation(previousNavigation) { Data = Load() };
        var map = new MapDocument(1, "spawn-height", 64, 64,
            new[] { new MapPlayer(1, new SimVec3(10, 0, 0), 3, 200, 200, 0, 0) },
            new[] { new MapBuilding("town_center", 1, SimVec3.Zero) }, Array.Empty<MapResource>());
        MapSpawner.Apply(world, map);
        Assert.All(world.Units.Values, unit =>
        {
            Assert.Equal(0f, unit.Position.Y);
            Assert.Equal(0f, unit.TargetPosition.Y);
        });
        var paths = new GridBackedPathService(previousNavigation, world.WalkGrid!);
        world.Paths = paths;
        world.ReplaceMovement(new DeChe.Core.Movement.DefaultMovementAlgorithm(paths));
        int id = world.Units.Keys.First();
        var initial = world.Units[id].Position;
        world.ProcessTick(Array.Empty<DeChe.Core.Commands.IGameCommand>(), 1);
        Assert.Equal(initial.Y, world.Units[id].Position.Y);
        world.ProcessTick(new DeChe.Core.Commands.IGameCommand[] {
            new DeChe.Core.Commands.MoveCommand(1, new[] { id }, initial + new SimVec3(4, 0, 0)) }, 1);
        Assert.Equal(initial.Y, world.Units[id].Position.Y);
    }

    [Fact]
    public void SpawnRespectsNonzeroGridTerrainAndKeepsNavigationHeightWithoutAGrid()
    {
        var world = new WorldSimulation(new ElevatedNavigation(7f)) { Data = Load() };
        var template = world.Data.CreateUnitState("villager", 1, new SimVec3(2, 99, 2));
        int ungridded = world.SpawnUnit(template);
        Assert.Equal(7f, world.Units[ungridded].Position.Y);
        world.WalkGrid = WalkabilityGrid.OpenFlat(16);
        world.WalkGrid.SetHeight(2, 2, 3.5f);
        int grounded = world.SpawnUnit(template);
        Assert.Equal(3.5f, world.Units[grounded].Position.Y);
        Assert.Equal(3.5f, world.Units[grounded].TargetPosition.Y);
    }
    private static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));

    private static DataRegistry Load()
    {
        var registry = new DataRegistry();
        foreach (var file in Directory.GetFiles(Path.Combine(Root, "data", "units"), "*.json"))
            registry.LoadUnit(file, File.ReadAllText(file));
        foreach (var file in Directory.GetFiles(Path.Combine(Root, "data", "buildings"), "*.json"))
            registry.LoadBuilding(file, File.ReadAllText(file));
        Assert.Empty(registry.Errors);
        return registry;
    }

    [Fact]
    public void ResourceCapScalesWithArea()
    {
        // Gấp đôi trần cũ theo diện tích, kẹp 800..24000.
        Assert.Equal(2048, ResourceNodePlacer.MaxNodesFor(256, 2));
        Assert.Equal(2048, ResourceNodePlacer.MaxNodesFor(128, 2)); // sàn theo 256
        Assert.Equal(4608, ResourceNodePlacer.MaxNodesFor(384, 4));
        Assert.Equal(8192, ResourceNodePlacer.MaxNodesFor(512, 8));
        Assert.Equal(24000, ResourceNodePlacer.MaxNodesFor(1024, 8));
        Assert.Equal(24000, ResourceNodePlacer.MaxNodesFor(4096, 8));
    }

    [Fact]
    public void SizeAndPlayerTablesFollowAoeScale()
    {
        // 1 ô AoE2 = 2 wu: tiny 120 ô → 256 wu / 2 phe … giant 240 ô → 512 wu / 8 phe.
        Assert.Equal(256, MapGenerator.SizeForPlayers(2));
        Assert.Equal(384, MapGenerator.SizeForPlayers(4));
        Assert.Equal(512, MapGenerator.SizeForPlayers(8));
        Assert.Equal(2, MapGenerator.RecommendedPlayers(256));
        Assert.Equal(6, MapGenerator.RecommendedPlayers(448));
        Assert.Equal(8, MapGenerator.RecommendedPlayers(1024));
        Assert.Equal(5, ResourceNodePlacer.RelicCountFor(2));
        Assert.Equal(11, ResourceNodePlacer.RelicCountFor(8));
    }

    [Theory]
    [InlineData(256, 2)]
    [InlineData(384, 4)]
    [InlineData(512, 8)]
    public void EveryPlayerGetsAnArabiaStartAndNeighboursKeepDistance(int size, int players)
    {
        var registry = Load();
        Assert.True(MapGenerator.TryGenerate(11, size, players, registry, out var map, out var errors), string.Join("; ", errors));
        Assert.Equal(players, map.Players.Count);
        Assert.Equal(players, map.Buildings.Count(b => b.Type == "town_center"));
        Assert.True(map.Resources.Count <= ResourceNodePlacer.MaxNodesFor(size, players));
        Assert.Equal(ResourceNodePlacer.RelicCountFor(players), map.Resources.Count(r => r.Type == "relic"));

        var towns = map.Buildings.Where(b => b.Type == "town_center").Select(b => b.Position).ToList();
        for (int i = 0; i < towns.Count; i++)
        {
            for (int j = i + 1; j < towns.Count; j++)
                Assert.True(SimVec3.DistanceXZ(towns[i], towns[j]) >= 120f, $"TC {i} và {j} quá gần");
        }

        foreach (var town in towns)
        {
            var near = map.Resources.Where(r => SimVec3.DistanceXZ(r.Position, town) <= ResourceNodePlacer.BaseRadius).ToList();
            // 3 woodline × 70 cây (trừ vài cây bị chồng), 20 node food (6 berries + 8 cừu + 2 heo + 4 hươu), 3 vàng, 2 đá.
            Assert.True(near.Count(r => r.Type == "wood") >= 3 * ResourceNodePlacer.TreesPerWoodline - 10, $"gỗ gần TC chỉ {near.Count(r => r.Type == "wood")}");
            Assert.Equal(ResourceNodePlacer.FoodNodesPerPlayer, near.Count(r => r.Type == "food"));
            Assert.Equal(3, near.Count(r => r.Type == "gold"));
            Assert.Equal(2, near.Count(r => r.Type == "stone"));
            Assert.Equal(12000, near.Where(r => r.Type == "gold").Sum(r => r.Amount));
            Assert.Equal(3150, near.Where(r => r.Type == "stone").Sum(r => r.Amount));
            Assert.Equal(2790, near.Where(r => r.Type == "food").Sum(r => r.Amount));
        }
    }

    [Fact]
    public void DensityStaysNearOneNodePerHundredSquareWu()
    {
        var registry = Load();
        foreach (var (size, players) in new[] { (256, 2), (384, 4), (512, 8) })
        {
            Assert.True(MapGenerator.TryGenerate(3, size, players, registry, out var map, out var errors), string.Join("; ", errors));
            float perNode = (float)size * size / map.Resources.Count;
            Assert.True(perNode is >= 40f and <= 160f, $"{size}/{players}p: 1 node / {perNode:0} wu² ({map.Resources.Count} node)");
        }
    }

    [Fact]
    public void SampleMapLoadsAndSpawnsTheSameMatchTwice()
    {
        var registry = Load();
        string json = File.ReadAllText(Path.Combine(Root, "maps", "skirmish.json"));
        Assert.True(MapLoader.TryLoad(json, registry, out var map, out var errors), string.Join("; ", errors));
        Assert.Equal("skirmish", map.Id);
        Assert.Equal(448, map.SizeX); // Match the current sample fixture.

        var first = Open(registry, map);
        var second = Open(registry, map);
        Assert.Equal(6, first.Units.Count);
        Assert.Equal(2, first.Buildings.Count);
        Assert.True(first.Resources.Count >= 500);
        Assert.True(first.Resources.Count <= ResourceNodePlacer.MaxNodesFor(map.SizeX, map.Players.Count));
        Assert.Contains(first.Resources.Values, r => r.Type == ResourceType.Wood);
        Assert.Contains(first.Resources.Values, r => r.Type == ResourceType.Food);
        Assert.Contains(first.Resources.Values, r => r.Type == ResourceType.Gold);
        Assert.Contains(first.Resources.Values, r => r.Type == ResourceType.Stone);
        Assert.Equal(200, first.Stockpiles[1].Food);
        Assert.Equal(
            first.Buildings.Values.Select(b => (b.PlayerId, b.Position.X, b.Position.Z)).OrderBy(b => b.PlayerId),
            second.Buildings.Values.Select(b => (b.PlayerId, b.Position.X, b.Position.Z)).OrderBy(b => b.PlayerId));
        Assert.Equal(
            first.Resources.Values.Select(r => (r.Type, r.Position.X, r.Position.Z, r.Amount)).OrderBy(r => r.X).ThenBy(r => r.Z),
            second.Resources.Values.Select(r => (r.Type, r.Position.X, r.Position.Z, r.Amount)).OrderBy(r => r.X).ThenBy(r => r.Z));
    }

    [Fact]
    public void LoaderRejectsAMissingTownCenterOverlapOutsideAndUnknownType()
    {
        var registry = Load();
        Assert.False(MapLoader.TryLoad(Json(players: true, centers: 0), registry, out _, out var missing));
        Assert.Contains(missing, e => e.Contains("nhà chính"));

        Assert.False(MapLoader.TryLoad(Json(players: true, centers: 2), registry, out _, out var doubled));
        Assert.Contains(doubled, e => e.Contains("nhà chính") || e.Contains("chồng"));

        Assert.False(MapLoader.TryLoad(Json(players: true, centers: 1, outside: true), registry, out _, out var outside));
        Assert.Contains(outside, e => e.Contains("ngoài bản đồ"));

        Assert.False(MapLoader.TryLoad(Json(players: true, centers: 1, badResource: true), registry, out _, out var unknown));
        Assert.Contains(unknown, e => e.Contains("Không có tài nguyên"));
    }

    [Fact]
    public void SameSeedBuildsTheSameMapAndAnotherSeedCanDiffer()
    {
        var registry = Load();
        Assert.True(MapGenerator.TryGenerate(7, 1024, registry, out var a, out var errors), string.Join("; ", errors));
        Assert.True(MapGenerator.TryGenerate(7, 1024, registry, out var b, out _));
        Assert.Equal(MapLoader.ToJson(a), MapLoader.ToJson(b));
        Assert.True(MapGenerator.TryGenerate(8, 1024, registry, out var other, out _));
        Assert.NotEqual(MapLoader.ToJson(a), MapLoader.ToJson(other));
        Assert.Equal(2, a.Buildings.Count(b => b.Type == "town_center"));
        Assert.Equal(6, a.Players.Sum(p => p.Villagers));
        int cap = ResourceNodePlacer.MaxNodesFor(1024, 2);
        Assert.True(a.Resources.Count <= cap);
        Assert.True(a.Resources.Count(r => r.Type == "wood") >= 100);
        Assert.True(a.Resources.Count(r => r.Type == "gold") >= 6);
        Assert.True(a.Resources.Count(r => r.Type == "stone") >= 4);
        Assert.True(a.Resources.Count(r => r.Type == "food") >= 12);
        Assert.Contains(a.Resources, r => r.Type == "gold" && r.Amount == ResourceNodePlacer.GoldMainAmount);
        Assert.Contains(a.Resources, r => r.Type == "stone" && r.Amount == ResourceNodePlacer.StoneMainAmount);
        foreach (var town in a.Buildings.Where(b => b.Type == "town_center"))
        {
            Assert.Contains(a.Resources, r =>
                r.Type == "gold"
                && MathF.Abs(r.Position.X - town.Position.X) < 100f
                && MathF.Abs(r.Position.Z - town.Position.Z) < 100f);
            Assert.Equal(ResourceNodePlacer.FoodNodesPerPlayer, a.Resources.Count(r =>
                r.Type == "food" && SimVec3.DistanceXZ(r.Position, town.Position) <= ResourceNodePlacer.BaseRadius));
        }
    }

    [Fact]
    public void PlacerKeepsTotalAtOrUnderCapAndAvoidsOverlapWithTownCenter()
    {
        int cap = ResourceNodePlacer.MaxNodesFor(512, 2);
        var town = new SimVec3(-120f, 0f, -120f);
        var resources = new List<MapResource>();
        var occupied = new List<(float X, float Z, float SX, float SZ)> { (town.X, town.Z, 8f, 8f) };
        ResourceNodePlacer.PlaceStartingBase(resources, occupied, town, facing: 2, size: 512, cap);
        ResourceNodePlacer.PlaceSharedField(resources, occupied, size: 512, seed: 42, cap, new[] { town });
        Assert.True(resources.Count <= cap);
        Assert.DoesNotContain(resources, r =>
            MathF.Abs(r.Position.X - town.X) < (r.FootprintX + 8f) * 0.5f
            && MathF.Abs(r.Position.Z - town.Z) < (r.FootprintZ + 8f) * 0.5f);
        Assert.True(resources.Count(r => r.Type == "wood") >= 200);
        Assert.Equal(ResourceNodePlacer.FoodNodesPerPlayer, resources.Count(r => r.Type == "food"));
        Assert.Equal(ResourceNodePlacer.RelicCount, resources.Count(r => r.Type == "relic"));
    }

    private static WorldSimulation Open(DataRegistry registry, MapDocument map)
    {
        var world = new WorldSimulation(new StraightLinePathService()) { Data = registry };
        MapSpawner.Apply(world, map);
        return world;
    }

    private static string Json(bool players, int centers, bool outside = false, bool badResource = false)
    {
        float x = outside ? 400f : -40f;
        var buildings = string.Join(",", Enumerable.Range(0, centers).Select(i =>
            "{ \"type\": \"town_center\", \"player\": 1, \"x\": " + (x + i * 3).ToString(System.Globalization.CultureInfo.InvariantCulture) + ", \"y\": 0, \"z\": -40 }"));
        string resource = badResource
            ? "{ \"type\": \"iron\", \"x\": 0, \"y\": 0, \"z\": 0, \"amount\": 1, \"footprint\": [1, 1] }"
            : "";
        string player = players
            ? "\"players\": [{ \"slot\": 1, \"start\": { \"x\": -40, \"y\": 0, \"z\": -30 }, \"villagers\": 1, \"stockpile\": { \"food\": 1, \"wood\": 1, \"gold\": 0, \"stone\": 0 } }],"
            : "\"players\": [],";
        return "{ \"format\": 1, \"id\": \"bad\", \"size\": { \"x\": 512, \"z\": 512 }, " + player
            + " \"buildings\": [" + buildings + "], \"resources\": [" + resource + "] }";
    }
}

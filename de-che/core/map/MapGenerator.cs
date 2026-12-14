using DeChe.Core.Data;
using DeChe.Core.Models;

namespace DeChe.Core.Map;

// Sinh bản đồ phẳng đối xứng từ hạt giống, cùng schema với file mẫu. Không spawn vào thế giới.
// Thang đo: 1 ô AoE2 = 2 wu. Cỡ map theo AoE2: tiny 120 ô ≈ 256 wu (2 phe) … giant 240 ô ≈ 512 wu (8 phe);
// 1024+ là "ludicrous"/thử tải. Các phe đứng trên vòng tròn bán kính RingRatio × size, phe 1 ở góc tây-bắc.
public static class MapGenerator
{
    public static readonly int[] Sizes = [256, 320, 384, 448, 512, 1024, 2048, 4096];

    public const int MinPlayers = 2;
    public const int MaxPlayers = 8;
    public const float RingRatio = 0.33f;

    public static int RecommendedPlayers(int size) => size switch
    {
        <= 256 => 2,
        <= 320 => 3,
        <= 384 => 4,
        <= 448 => 6,
        _ => 8,
    };

    public static int SizeForPlayers(int players) => Math.Clamp(players, MinPlayers, MaxPlayers) switch
    {
        <= 2 => 256,
        3 => 320,
        4 => 384,
        <= 6 => 448,
        _ => 512,
    };

    public static bool TryGenerate(int seed, int size, DataRegistry data, out MapDocument map, out IReadOnlyList<string> errors) =>
        TryGenerate(seed, size, MinPlayers, data, out map, out errors);

    public static bool TryGenerate(int seed, int size, int playerCount, DataRegistry data, out MapDocument map, out IReadOnlyList<string> errors, string terrainStyle = "flat")
    {
        map = MapDocument.Empty;
        if (!Sizes.Contains(size))
        {
            errors = new[] { $"Cỡ {size} không có trong danh sách bản đồ" };
            return false;
        }
        if (playerCount < MinPlayers || playerCount > MaxPlayers)
        {
            errors = new[] { $"Số phe {playerCount} phải trong {MinPlayers}..{MaxPlayers}" };
            return false;
        }
        if (!data.TryGetBuilding("town_center", out var townDef))
        {
            errors = new[] { "Không có nhà chính trong data" };
            return false;
        }

        var towns = TownPositions(size, playerCount);
        var terrain = terrainStyle == "flat" ? null : terrainStyle == "rivers" ? MapTerrain.Generate(seed, size, size, towns)
            : new MapTerrain { Style = terrainStyle, Seed = seed, SizeX = size, SizeZ = size, Bases = towns };
        if (terrainStyle is not ("flat" or "hills" or "rivers"))
        {
            errors = new[] { "Địa hình không hợp lệ" };
            return false;
        }
        var buildings = new List<MapBuilding>();
        var players = new List<MapPlayer>();
        var facings = new int[playerCount];
        for (int i = 0; i < playerCount; i++)
        {
            int slot = i + 1;
            facings[i] = FacingOutward(towns[i]);
            buildings.Add(new MapBuilding("town_center", slot, towns[i]));
            players.Add(new MapPlayer(slot, towns[i] + Rot(new SimVec3(0f, 0f, 8f), facings[i]), 3, 200, 200, 100, 0));
        }

        var occupied = new List<(float X, float Z, float SX, float SZ)>();
        foreach (var building in buildings)
            occupied.Add((building.Position.X, building.Position.Z, townDef.FootprintX, townDef.FootprintZ));
        foreach (var player in players)
        {
            var home = buildings.First(b => b.Player == player.Slot);
            foreach (var spot in MapSpawner.VillagerSpots(player, home))
                occupied.Add((spot.X, spot.Z, 0.8f, 0.8f));
        }

        int maxNodes = ResourceNodePlacer.MaxNodesFor(size, playerCount);
        var resources = new List<MapResource>();
        for (int i = 0; i < playerCount; i++)
            ResourceNodePlacer.PlaceStartingBase(resources, occupied, towns[i], facings[i], size, maxNodes);
        ResourceNodePlacer.PlaceSharedField(resources, occupied, size, seed ^ unchecked((int)0xA5A5_5A5A), maxNodes, towns);
        if (terrain is not null)
            resources.RemoveAll(r => !terrain.ResourceSafe(r.Position, r.FootprintX, r.FootprintZ));

        var draft = new MapDocument(
            MapDocument.CurrentFormat,
            $"random_{seed}_{size}_{playerCount}p",
            size,
            size,
            players,
            buildings,
            resources) { Terrain = terrain };
        return MapLoader.TryLoad(MapLoader.ToJson(draft), data, out map, out errors);
    }

    // Phe i đứng ở góc -135° + i·360°/N trên vòng bán kính RingRatio·size: 2 phe chéo góc, 4 phe bốn góc.
    public static SimVec3[] TownPositions(int size, int playerCount)
    {
        float radius = size * RingRatio;
        var towns = new SimVec3[playerCount];
        for (int i = 0; i < playerCount; i++)
        {
            float angle = -0.75f * MathF.PI + MathF.Tau * i / playerCount;
            towns[i] = new SimVec3(
                MathF.Round(MathF.Cos(angle) * radius),
                0f,
                MathF.Round(MathF.Sin(angle) * radius));
        }
        return towns;
    }

    // Local +Z sau xoay hướng ra mép map (xa tâm) để woodline ở sau TC, mặt trước thoáng.
    private static int FacingOutward(SimVec3 town)
    {
        float ax = MathF.Abs(town.X), az = MathF.Abs(town.Z);
        if (az >= ax)
            return town.Z >= 0f ? 0 : 2;
        return town.X >= 0f ? 3 : 1;
    }

    private static SimVec3 Rot(SimVec3 offset, int quarter) => quarter switch
    {
        1 => new SimVec3(-offset.Z, 0f, offset.X),
        2 => new SimVec3(-offset.X, 0f, -offset.Z),
        3 => new SimVec3(offset.Z, 0f, -offset.X),
        _ => offset,
    };
}

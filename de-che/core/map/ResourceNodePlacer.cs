using DeChe.Core.Models;

namespace DeChe.Core.Map;

// Đặt tài nguyên kiểu Arabia (hybrid): mỗi cây = 1 node 1×1 wu cách nhau 2 wu (1 ô AoE); mỏ gold/stone = 1 node 4×4 wu
// với amount gộp cả cụm; thú (cừu/heo/hươu) là node food tĩnh. Không spawn vào WorldSimulation.
// Tọa độ cục bộ mỗi phe: x = ngang, +z = ra sau TC (về mép map), -z = mặt trước (hướng vào giữa).
public static class ResourceNodePlacer
{
    // Tương thích cũ: trần mặc định cho map nhỏ.
    public const int MaxNodes = 800;

    public const int WoodAmount = 125;
    public const int FoodAmount = 125;
    public const int SheepAmount = 100;
    public const int BoarAmount = 340;
    public const int DeerAmount = 140;
    public const int GoldMainAmount = 5600;
    public const int GoldSideAmount = 3200;
    public const int GoldMidAmount = 2400;
    public const int StoneMainAmount = 1750;
    public const int StoneSideAmount = 1400;
    public const int StoneMidAmount = 1050;

    public const int BerriesPerPlayer = 6;
    public const int SheepPerPlayer = 8;
    public const int BoarsPerPlayer = 2;
    public const int DeerPerPlayer = 4;
    public const int FoodNodesPerPlayer = BerriesPerPlayer + SheepPerPlayer + BoarsPerPlayer + DeerPerPlayer;
    public const int TreesPerWoodline = 70;
    public const int WoodlinesPerPlayer = 3;
    public const int WoodlineColumns = 7;

    // Bán kính vùng nhà (wu) — rừng chung không mọc trong này.
    public const float BaseRadius = 60f;
    public const float MineFootprint = 4f;

    // Gấp đôi trần cũ theo diện tích, kẹp 800..24000 (≈ 1 node / 32 wu²).
    public static int MaxNodesFor(int size, int playerCount)
    {
        int map = Math.Max(256, size);
        long cap = (long)map * map / 64 * 2;
        return (int)Math.Clamp(cap, 800, 24000);
    }

    public static int RelicCountFor(int playerCount) => Math.Clamp(playerCount + 3, RelicCount, 11);

    public static void PlaceStartingBase(
        List<MapResource> resources,
        List<(float X, float Z, float SX, float SZ)> occupied,
        SimVec3 town,
        int facing,
        int size,
        int maxNodes)
    {
        // 3 woodline sau/hông TC (AoE: 3 rừng ~60–100 cây, 8–14 ô), mặt trước để trống.
        AddWoodline(resources, occupied, town, facing, back: 20f, side: -24f, TreesPerWoodline, maxNodes);
        AddWoodline(resources, occupied, town, facing, back: 26f, side: 24f, TreesPerWoodline, maxNodes);
        AddWoodline(resources, occupied, town, facing, back: 36f, side: 0f, TreesPerWoodline, maxNodes);

        // Berries share a patch; animals remain separate from berries.
        int berriesSite = resources.Count + 1;
        // Berries 6 bụi ở 6–8 ô.
        for (int i = 0; i < BerriesPerPlayer; i++)
            TryAdd(resources, occupied, Food(town + Rot(new SimVec3(12f + (i % 3) * 2f, 0f, 10f + (i / 3) * 2f), facing), FoodAmount) with { WorksiteId = berriesSite }, maxNodes);

        // Cừu: 4 sát TC, 4 rải ở ~14–15 ô.
        foreach (var at in new[] { (-7f, -7f), (7f, -7f), (-8f, 2f), (0f, -9f), (-28f, -6f), (30f, -4f), (10f, -30f), (-14f, 30f) })
            TryAdd(resources, occupied, Food(town + Rot(new SimVec3(at.Item1, 0f, at.Item2), facing), SheepAmount) with { WorksiteId = resources.Count + 1 }, maxNodes);

        // Heo rừng 2 con ở ~12 ô, hươu 4 con thành bầy ở ~16 ô.
        foreach (var at in new[] { (-18f, -18f), (20f, -22f) })
            TryAdd(resources, occupied, Food(town + Rot(new SimVec3(at.Item1, 0f, at.Item2), facing), BoarAmount) with { WorksiteId = resources.Count + 1 }, maxNodes);
        int deerSite = resources.Count + 1;
        foreach (var at in new[] { (-32f, -28f), (-30f, -32f), (-34f, -32f), (-32f, -36f) })
            TryAdd(resources, occupied, Food(town + Rot(new SimVec3(at.Item1, 0f, at.Item2), facing), DeerAmount) with { WorksiteId = deerSite }, maxNodes);

        // 3 cụm vàng + 2 cụm đá (amount AOE-gộp): chính 7–8 ô, phụ 14–16 ô, xa 20–28 ô.
        TryAdd(resources, occupied, Mine("gold", town + Rot(new SimVec3(16f, 0f, -6f), facing), GoldMainAmount), maxNodes);
        TryAdd(resources, occupied, Mine("gold", town + Rot(new SimVec3(28f, 0f, 14f), facing), GoldSideAmount), maxNodes);
        float far = Math.Clamp(size * 0.16f, 40f, 56f);
        TryAdd(resources, occupied, Mine("gold", town + Rot(new SimVec3(far, 0f, far * 0.25f), facing), GoldSideAmount), maxNodes);
        TryAdd(resources, occupied, Mine("stone", town + Rot(new SimVec3(20f, 0f, 4f), facing), StoneMainAmount), maxNodes);
        TryAdd(resources, occupied, Mine("stone", town + Rot(new SimVec3(36f, 0f, -10f), facing), StoneSideAmount), maxNodes);
    }

    // Overload giữ chữ ký cũ (2 phe).
    public static void PlaceStartingBase(
        List<MapResource> resources,
        List<(float X, float Z, float SX, float SZ)> occupied,
        SimVec3 town,
        int facing,
        int size) =>
        PlaceStartingBase(resources, occupied, town, facing, size, MaxNodesFor(size, 2));

    // Vùng chung: relic quanh tâm, mỏ trung lập giữa các phe, rừng rải theo diện tích (tránh vùng nhà).
    public static void PlaceSharedField(
        List<MapResource> resources,
        List<(float X, float Z, float SX, float SZ)> occupied,
        int size,
        int seed,
        int maxNodes,
        IReadOnlyList<SimVec3> towns)
    {
        var rng = new Rng(seed == 0 ? 1 : seed);
        float half = size * 0.5f;
        int players = Math.Max(2, towns.Count);
        float ring = size * MapGenerator.RingRatio;

        float relicRadius = Math.Clamp(size * 0.06f, 14f, 40f);
        PlaceRelicsNearCenter(resources, occupied, maxNodes, RelicCountFor(players), relicRadius);

        // Mỏ trung lập ở góc giữa hai phe kề nhau: vàng 0,55R, đá 0,25R; ≥4 phe thêm vàng ngoài vòng 1,25R.
        for (int i = 0; i < players; i++)
        {
            float angle = -0.75f * MathF.PI + MathF.Tau * (i + 0.5f) / players;
            var dir = new SimVec3(MathF.Cos(angle), 0f, MathF.Sin(angle));
            TryAdd(resources, occupied, Mine("gold", Snap(dir * (ring * 0.55f)), GoldMidAmount), maxNodes);
            TryAdd(resources, occupied, Mine("stone", Snap(dir * (ring * 0.25f)), StoneMidAmount), maxNodes);
            float outer = ring * 1.25f;
            if (players >= 4 && outer < half - 16f)
                TryAdd(resources, occupied, Mine("gold", Snap(dir * outer), GoldMidAmount), maxNodes);
        }

        // Rừng chung: ~1 cụm / 6000 wu², mỗi cụm 4–7 × 4–7 cây, thưa 20 %.
        int patches = (int)Math.Clamp((long)size * size / 6000, 4, 64);
        float limit = half - 24f;
        int cells = Math.Max(1, (int)(limit)); // bước 2 wu
        for (int p = 0; p < patches; p++)
        {
            SimVec3 center = default;
            bool found = false;
            for (int attempt = 0; attempt < 6 && !found; attempt++)
            {
                center = new SimVec3(-limit + rng.Int(cells) * 2f, 0f, -limit + rng.Int(cells) * 2f);
                found = center.LengthXZ() > relicRadius + 24f && !NearAnyTown(center, towns, BaseRadius);
            }
            if (!found)
                continue;
            int site = resources.Count + 1;
            int cols = 4 + rng.Int(4);
            int rows = 4 + rng.Int(4);
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    if (rng.Int(5) == 0)
                        continue;
                    var at = center + new SimVec3(c * 2f - (cols - 1), 0f, r * 2f - (rows - 1));
                    if (MathF.Abs(at.X) > half - 2f || MathF.Abs(at.Z) > half - 2f)
                        continue;
                    TryAdd(resources, occupied, Tree(at) with { WorksiteId = site }, maxNodes);
                }
            }
        }
    }

    public static void PlaceSharedField(
        List<MapResource> resources,
        List<(float X, float Z, float SX, float SZ)> occupied,
        int size,
        int seed,
        int maxNodes) =>
        PlaceSharedField(resources, occupied, size, seed, maxNodes, Array.Empty<SimVec3>());

    public static void PlaceSharedField(
        List<MapResource> resources,
        List<(float X, float Z, float SX, float SZ)> occupied,
        int size,
        int seed) =>
        PlaceSharedField(resources, occupied, size, seed, MaxNodesFor(size, 2), Array.Empty<SimVec3>());

    private static bool NearAnyTown(SimVec3 at, IReadOnlyList<SimVec3> towns, float radius)
    {
        foreach (var town in towns)
        {
            if (SimVec3.DistanceXZ(at, town) < radius)
                return true;
        }
        return false;
    }

    private static SimVec3 Snap(SimVec3 v) => new(MathF.Round(v.X), 0f, MathF.Round(v.Z));

    private static void AddWoodline(
        List<MapResource> resources,
        List<(float X, float Z, float SX, float SZ)> occupied,
        SimVec3 town,
        int facing,
        float back,
        float side,
        int treeCount,
        int maxNodes)
    {
        // back > 0 = ra phía sau TC. Lưới cols × rows, bước 2 wu, tâm ngang tại side.
        int site = resources.Count + 1;
        int cols = WoodlineColumns;
        for (int i = 0; i < treeCount; i++)
        {
            float x = side + (i % cols) * 2f - (cols - 1);
            float z = back + (i / cols) * 2f;
            TryAdd(resources, occupied, Tree(town + Rot(new SimVec3(x, 0f, z), facing)) with { WorksiteId = site }, maxNodes);
        }
    }

    private static bool TryAdd(
        List<MapResource> resources,
        List<(float X, float Z, float SX, float SZ)> occupied,
        MapResource node,
        int maxNodes)
    {
        if (resources.Count >= maxNodes)
            return false;
        var box = (node.Position.X, node.Position.Z, node.FootprintX, node.FootprintZ);
        foreach (var other in occupied)
        {
            if (Overlaps(box, other))
                return false;
        }
        occupied.Add(box);
        resources.Add(node.WorksiteId == 0 ? node with { WorksiteId = resources.Count + 1 } : node);
        return true;
    }

    private static bool Overlaps(
        (float X, float Z, float SX, float SZ) a,
        (float X, float Z, float SX, float SZ) b) =>
        MathF.Abs(a.X - b.X) < (a.SX + b.SX) * 0.5f && MathF.Abs(a.Z - b.Z) < (a.SZ + b.SZ) * 0.5f;

    public const int RelicCount = 5;

    // Relic quanh tâm map để thắng Relics có thể bắt đầu.
    public static void PlaceRelicsNearCenter(
        List<MapResource> resources,
        List<(float X, float Z, float SX, float SZ)> occupied,
        int maxNodes,
        int count = RelicCount,
        float radius = 14f)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = i * (MathF.PI * 2f / count);
            var at = new SimVec3(MathF.Cos(angle) * radius, 0f, MathF.Sin(angle) * radius);
            TryAdd(resources, occupied, Relic(at), maxNodes);
        }
    }

    private static MapResource Tree(SimVec3 at) => new("wood", at, WoodAmount, 1f, 1f);
    private static MapResource Food(SimVec3 at, int amount) => new("food", at, amount, 1f, 1f);
    private static MapResource Mine(string type, SimVec3 at, int amount) => new(type, at, amount, MineFootprint, MineFootprint);
    private static MapResource Relic(SimVec3 at) => new("relic", at, 1, 1f, 1f);

    private static SimVec3 Rot(SimVec3 offset, int quarter) => quarter switch
    {
        1 => new SimVec3(-offset.Z, 0f, offset.X),
        2 => new SimVec3(-offset.X, 0f, -offset.Z),
        3 => new SimVec3(offset.Z, 0f, -offset.X),
        _ => offset,
    };

    private sealed class Rng
    {
        private uint _state;

        public Rng(int seed) => _state = unchecked((uint)seed) == 0 ? 1u : unchecked((uint)seed);

        public int Int(int count)
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (int)(_state % (uint)count);
        }
    }
}

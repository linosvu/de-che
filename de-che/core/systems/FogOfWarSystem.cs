using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;

namespace DeChe.Core.Systems;

/// <summary>
/// Fog tối giản: lưới thô 4 wu, đánh dấu ô nhìn thấy theo LineOfSight unit/nhà mỗi phe.
/// Buffer pixel được dùng lại giữa các tick — tránh cấp byte[cells] mỗi tick trên map lớn.
/// </summary>
public static class FogOfWarSystem
{
    public const float CellSize = 4f;
    public const float DefaultHalfExtent = 256f;
    /// <summary>Chỉ đẩy fog sang diff mỗi N tick (vẫn tính mỗi tick để IsVisible đúng).</summary>
    public const int PublishStride = 4;

    public static void Compute(WorldSimulation world)
    {
        ResolveGrid(world, out float originX, out float originZ, out int width, out int depth);
        int cells = width * depth;
        var pool = world.FogBufferPool;
        if (world.FogBufferWidth != width || world.FogBufferDepth != depth)
        {
            pool.Clear();
            world.FogBufferWidth = width;
            world.FogBufferDepth = depth;
        }
        var players = new SortedSet<int>(world.MatchPlayers);
        foreach (var unit in world.Units.Values)
            if (unit.PlayerId > 0)
                players.Add(unit.PlayerId);
        foreach (var building in world.Buildings.Values)
            if (building.PlayerId > 0)
                players.Add(building.PlayerId);

        world.FogStates.Clear();
        foreach (int playerId in players)
        {
            if (!pool.TryGetValue(playerId, out var pixels) || pixels.Length != cells)
            {
                pixels = new byte[cells];
                pool[playerId] = pixels;
            }
            else
                Array.Clear(pixels);
            world.FogStates.Add(new FogOfWarState
            {
                PlayerId = playerId,
                MapWidthPixels = width,
                MapHeightPixels = depth,
                PixelData = pixels,
            });
        }
        // Mark all owners in one traversal instead of rescanning the army per player.
        foreach (var unit in world.Units.Values)
        {
            if (unit.PlayerId <= 0 || unit.CurrentHp <= 0 || unit.Behavior == UnitBehavior.Dead) continue;
            float los = unit.LineOfSight > 0f ? unit.LineOfSight : DataRegistry.DefaultLineOfSight;
            MarkDisk(pool[unit.PlayerId], originX, originZ, width, depth, unit.Position.X, unit.Position.Z, los);
        }
        foreach (var building in world.Buildings.Values)
        {
            if (building.PlayerId <= 0 || building.CurrentHp <= 0 || building.Status == BuildingStatus.Destroyed) continue;
            float los = DataRegistry.DefaultLineOfSight;
            if (world.Data.TryGetBuilding(building.BuildingType, out var def) && def.LineOfSight > 0f) los = def.LineOfSight;
            MarkDisk(pool[building.PlayerId], originX, originZ, width, depth, building.Position.X, building.Position.Z, los);
        }
    }

    public static bool ShouldPublish(int tick) => tick % PublishStride == 0;

    public static bool IsVisible(WorldSimulation world, int playerId, SimVec3 position)
    {
        var fog = world.FogStates.FirstOrDefault(f => f.PlayerId == playerId);
        if (fog is null || fog.PixelData.Length == 0 || fog.MapWidthPixels <= 0 || fog.MapHeightPixels <= 0)
            return true;
        ResolveGrid(world, out float originX, out float originZ, out int width, out int depth);
        if (fog.MapWidthPixels != width || fog.MapHeightPixels != depth)
        {
            width = fog.MapWidthPixels;
            depth = fog.MapHeightPixels;
        }
        int x = (int)MathF.Floor((position.X - originX) / CellSize);
        int z = (int)MathF.Floor((position.Z - originZ) / CellSize);
        if (x < 0 || z < 0 || x >= width || z >= depth)
            return false;
        int index = z * width + x;
        return index >= 0 && index < fog.PixelData.Length && fog.PixelData[index] != 0;
    }

    private static void ResolveGrid(WorldSimulation world, out float originX, out float originZ, out int width, out int depth)
    {
        if (world.WalkGrid is { } walk)
        {
            float halfX = walk.Width * walk.CellSize * 0.5f;
            float halfZ = walk.Depth * walk.CellSize * 0.5f;
            float extent = MathF.Max(halfX, halfZ);
            if (extent < 1f)
                extent = DefaultHalfExtent;
            originX = -extent;
            originZ = -extent;
            width = Math.Max(1, (int)MathF.Ceiling(extent * 2f / CellSize));
            depth = width;
            return;
        }
        originX = -DefaultHalfExtent;
        originZ = -DefaultHalfExtent;
        width = Math.Max(1, (int)MathF.Ceiling(DefaultHalfExtent * 2f / CellSize));
        depth = width;
    }

    private static void MarkDisk(byte[] pixels, float originX, float originZ, int width, int depth, float worldX, float worldZ, float radius)
    {
        int minX = Math.Max(0, (int)MathF.Floor((worldX - radius - originX) / CellSize));
        int maxX = Math.Min(width - 1, (int)MathF.Floor((worldX + radius - originX) / CellSize));
        int minZ = Math.Max(0, (int)MathF.Floor((worldZ - radius - originZ) / CellSize));
        int maxZ = Math.Min(depth - 1, (int)MathF.Floor((worldZ + radius - originZ) / CellSize));
        float r2 = radius * radius;
        for (int z = minZ; z <= maxZ; z++)
        {
            float cz = originZ + (z + 0.5f) * CellSize;
            float dz = cz - worldZ;
            for (int x = minX; x <= maxX; x++)
            {
                float cx = originX + (x + 0.5f) * CellSize;
                float dx = cx - worldX;
                if (dx * dx + dz * dz <= r2)
                    pixels[z * width + x] = 1;
            }
        }
    }
}

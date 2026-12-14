using DeChe.Core.Models;

namespace DeChe.Core.Systems;

/// <summary>
/// Lưới bitmask đi-được + heightmap phía C#. IsWalkable/SampleHeight là tra mảng O(1).
/// NavigationServer3D chỉ còn dùng cho MapGetPath.
/// </summary>
public sealed class WalkabilityGrid
{
    /// <summary>Half-extent tối thiểu khi carve resource (khớp MapSpawner).</summary>
    public const float ResourceBlockMinHalf = 0.4f;

    // Refcount: 0 = đi được. Clear một cây không mở ô vẫn bị cây/nhà khác chiếm.
    private readonly short[] _blocks;
    private float[]? _height;
    private readonly byte[] _clearance1;
    private readonly byte[] _clearance2;
    private readonly Dictionary<int, (SimVec3 Position, float HalfX, float HalfZ)> _entities = new();

    public WalkabilityGrid(float originX, float originZ, int width, int depth, float cellSize)
    {
        if (cellSize <= 0f)
            throw new ArgumentOutOfRangeException(nameof(cellSize));
        if (width <= 0 || depth <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        OriginX = originX;
        OriginZ = originZ;
        Width = width;
        Depth = depth;
        CellSize = cellSize;
        _blocks = new short[width * depth];
        _clearance1 = new byte[width * depth];
        _clearance2 = new byte[width * depth];
    }

    public float OriginX { get; }
    public float OriginZ { get; }
    public int Width { get; }
    public int Depth { get; }
    public float CellSize { get; }
    public long Revision { get; private set; }
    public DeChe.Core.Map.MapTerrain? Terrain { get; set; }

    public static WalkabilityGrid OpenFlat(float halfExtent, float cellSize = 0.5f)
    {
        int cells = Math.Max(1, (int)MathF.Ceiling(halfExtent * 2f / cellSize));
        return new WalkabilityGrid(-halfExtent, -halfExtent, cells, cells, cellSize);
    }

    // Entity footprints are registered once. Completion, map spawn and restore
    // may register the same entity without double-counting overlapping cells.
    public void SetEntityBlocked(int entityId, SimVec3 position, float halfX, float halfZ)
    {
        var footprint = (position, halfX, halfZ);
        if (_entities.TryGetValue(entityId, out var previous) && previous == footprint)
            return;
        ClearEntity(entityId);
        _entities[entityId] = footprint;
        SetBlocked(position.X, position.Z, halfX, halfZ);
    }

    public void ClearEntity(int entityId)
    {
        if (_entities.Remove(entityId, out var footprint))
            ClearBlocked(footprint.Position.X, footprint.Position.Z, footprint.HalfX, footprint.HalfZ);
    }

    public void ClearEntities()
    {
        foreach (int id in _entities.Keys.ToArray()) ClearEntity(id);
    }

    public void SetBlocked(float worldX, float worldZ, float halfExtentX, float halfExtentZ) =>
        AdjustBlocks(worldX, worldZ, halfExtentX, halfExtentZ, +1);

    public void ClearBlocked(float worldX, float worldZ, float halfExtentX, float halfExtentZ) =>
        AdjustBlocks(worldX, worldZ, halfExtentX, halfExtentZ, -1);

    public void BlockResource(float worldX, float worldZ, float footprintX, float footprintZ) =>
        SetBlocked(worldX, worldZ, ResourceHalf(footprintX), ResourceHalf(footprintZ));

    public void ClearResource(float worldX, float worldZ, float footprintX, float footprintZ) =>
        ClearBlocked(worldX, worldZ, ResourceHalf(footprintX), ResourceHalf(footprintZ));

    public static float ResourceHalf(float footprint) => Math.Max(ResourceBlockMinHalf, footprint * 0.5f);

    private void AdjustBlocks(float worldX, float worldZ, float halfExtentX, float halfExtentZ, int delta)
    {
        int minX = CellX(worldX - halfExtentX), maxX = CellX(worldX + halfExtentX);
        int minZ = CellZ(worldZ - halfExtentZ), maxZ = CellZ(worldZ + halfExtentZ);
        for (int z = minZ; z <= maxZ; z++)
        {
            if (z < 0 || z >= Depth)
                continue;
            for (int x = minX; x <= maxX; x++)
            {
                if (x < 0 || x >= Width)
                    continue;
                int i = z * Width + x;
                int next = _blocks[i] + delta;
                short adjusted = (short)Math.Clamp(next, 0, short.MaxValue);
                if ((_blocks[i] == 0) != (adjusted == 0))
                {
                    Revision++;
                    UpdateClearance(x, z, adjusted == 0 ? -1 : 1);
                }
                _blocks[i] = adjusted;
            }
        }
    }

    private void UpdateClearance(int x, int z, int delta)
    {
        for (int nz = Math.Max(0, z - 2); nz <= Math.Min(Depth - 1, z + 2); nz++)
            for (int nx = Math.Max(0, x - 2); nx <= Math.Min(Width - 1, x + 2); nx++)
            {
                int index = nz * Width + nx;
                _clearance2[index] = (byte)(_clearance2[index] + delta);
                if (Math.Abs(nx - x) <= 1 && Math.Abs(nz - z) <= 1)
                    _clearance1[index] = (byte)(_clearance1[index] + delta);
            }
    }

    public bool IsCellClear(int x, int z, int pad)
    {
        if (pad <= 0) return IsCellWalkable(x, z);
        if (x < pad || z < pad || x >= Width - pad || z >= Depth - pad) return false;
        if (pad == 1) return _clearance1[z * Width + x] == 0;
        if (pad == 2) return _clearance2[z * Width + x] == 0;
        for (int nz = z - pad; nz <= z + pad; nz++)
            for (int nx = x - pad; nx <= x + pad; nx++)
                if (!IsCellWalkable(nx, nz)) return false;
        return true;
    }

    public void SetHeight(float worldX, float worldZ, float y)
    {
        if (!TryIndex(worldX, worldZ, out int i))
            return;
        if (_height is null && y == 0f) return;
        if (_height is not null && _height[i] == y) return;
        (_height ??= new float[Width * Depth])[i] = y;
        Revision++;
    }

    public bool IsWalkable(SimVec3 position)
    {
        if (!TryIndex(position.X, position.Z, out int i))
            return false;
        return _blocks[i] == 0;
    }

    public float SampleHeight(SimVec3 position)
    {
        if (!TryIndex(position.X, position.Z, out int i))
            return position.Y;
        return _height?[i] ?? (Terrain is { } terrain ? DeChe.Core.Map.TerrainSurface.For(terrain).Sample(position.X, position.Z) : 0f);
    }

    /// <summary>Ô đi được gần nhất quanh đích (xoắn ốc theo ô). Trả destination nếu đã đi được hoặc không tìm thấy trong bán kính.</summary>
    public SimVec3 FindNearestWalkable(SimVec3 destination, float searchRadius = 4.0f)
    {
        if (IsWalkable(destination))
            return destination;
        int maxRing = Math.Max(1, (int)MathF.Ceiling(searchRadius / CellSize));
        int cx = CellX(destination.X);
        int cz = CellZ(destination.Z);
        float bestDist = float.MaxValue;
        int bestX = cx, bestZ = cz;
        bool found = false;
        for (int ring = 1; ring <= maxRing; ring++)
        {
            for (int dz = -ring; dz <= ring; dz++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Abs(dx) != ring && Math.Abs(dz) != ring)
                        continue;
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= Width || z >= Depth)
                        continue;
                    if (_blocks[z * Width + x] != 0)
                        continue;
                    float cellX = OriginX + (x + 0.5f) * CellSize;
                    float cellZ = OriginZ + (z + 0.5f) * CellSize;
                    float dist = (cellX - destination.X) * (cellX - destination.X) + (cellZ - destination.Z) * (cellZ - destination.Z);
                    if (dist >= bestDist)
                        continue;
                    bestDist = dist;
                    bestX = x;
                    bestZ = z;
                    found = true;
                }
            }
            if (found)
                break;
        }
        if (!found)
            return destination;
        return CellCenter(bestX, bestZ);
    }

    public bool TryCell(float worldX, float worldZ, out int cellX, out int cellZ)
    {
        cellX = CellX(worldX);
        cellZ = CellZ(worldZ);
        return cellX >= 0 && cellZ >= 0 && cellX < Width && cellZ < Depth;
    }

    public bool IsCellWalkable(int cellX, int cellZ)
    {
        if (cellX < 0 || cellZ < 0 || cellX >= Width || cellZ >= Depth)
            return false;
        return _blocks[cellZ * Width + cellX] == 0;
    }

    public SimVec3 CellCenter(int cellX, int cellZ)
    {
        float x = OriginX + (cellX + 0.5f) * CellSize;
        float z = OriginZ + (cellZ + 0.5f) * CellSize;
        float y = Terrain is { } terrain ? DeChe.Core.Map.TerrainSurface.For(terrain).Sample(x, z) : 0f;
        int i = cellZ * Width + cellX;
        if (_height is not null && (uint)i < (uint)_height.Length)
            y = _height[i];
        return new SimVec3(x, y, z);
    }

    private bool TryIndex(float x, float z, out int index)
    {
        int cx = CellX(x), cz = CellZ(z);
        if (cx < 0 || cz < 0 || cx >= Width || cz >= Depth)
        {
            index = -1;
            return false;
        }
        index = cz * Width + cx;
        return true;
    }

    private int CellX(float x) => (int)MathF.Floor((x - OriginX) / CellSize);
    private int CellZ(float z) => (int)MathF.Floor((z - OriginZ) / CellSize);
}

/// <summary>Bọc IPathService: IsWalkable + A* trên WalkGrid; inner (navmesh) chỉ còn fallback khi lưới không có đường.</summary>
public sealed class GridBackedPathService : IPathService
{
    private readonly IPathService _inner;
    private readonly WalkabilityGrid _grid;

    private readonly float _heuristicWeight;

    public GridBackedPathService(IPathService inner, WalkabilityGrid grid, float heuristicWeight = 1f)
    {
        _heuristicWeight = Math.Clamp(heuristicWeight, 1f, 1.5f);
        _inner = inner;
        _grid = grid;
    }

    public WalkabilityGrid Grid => _grid;
    public IPathService Inner => _inner;

    public SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float agentRadius)
    {
        var path = GridPathfinder.Search(_grid, from, to, agentRadius, _heuristicWeight);
        if (path is { Length: > 0 })
            return path;
        // Đứng trong ô bị chặn: thoát ra ô đủ chỗ đứng, không đường thẳng xuyên cây.
        if (!_grid.IsWalkable(from))
        {
            var escape = FindNearestReachable(from, Math.Max(12f, agentRadius * 16f));
            var escapePath = GridPathfinder.Search(_grid, from, escape, agentRadius, _heuristicWeight);
            if (escapePath is { Length: > 0 })
                return escapePath;
        }
        return null;
    }

    public SimVec3 FindNearestReachable(SimVec3 destination, float searchRadius = 4.0f)
    {
        float radius = Math.Max(searchRadius, 8f);
        int pad = agentPad();
        if (GridPathfinder.FindNearestClear(_grid, destination, pad, radius, out int cx, out int cz))
            return _grid.CellCenter(cx, cz);
        if (pad > 0 && GridPathfinder.FindNearestClear(_grid, destination, 0, radius, out cx, out cz))
            return _grid.CellCenter(cx, cz);
        return _grid.FindNearestWalkable(destination, radius);
    }

    private static int agentPad() => 1; // khớp ClearanceCells(0.5, ~0.4) — FindNearestReachable không nhận radius agent.

    public bool IsWalkable(SimVec3 position) => _grid.IsWalkable(position);

    public float SampleHeight(float x, float z) => _grid.SampleHeight(new SimVec3(x, 0f, z));
}

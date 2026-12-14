using DeChe.Core.Models;

namespace DeChe.Core.Systems;

/// <summary>Bounded cache of routes for identical endpoints and agent radius.</summary>
public sealed class PathCache
{
    private readonly Dictionary<(SimVec3 From, SimVec3 To, float Radius), SimVec3[]> _cache = new();
    public int Hits { get; private set; }
    public int Misses { get; private set; }

    public bool TryGet(SimVec3 from, SimVec3 to, out SimVec3[] path, float agentRadius = 0f)
    {
        if (_cache.TryGetValue((from, to, agentRadius), out path!))
        {
            Hits++;
            return true;
        }
        Misses++;
        path = Array.Empty<SimVec3>();
        return false;
    }

    public void Put(SimVec3 from, SimVec3 to, SimVec3[] path, float agentRadius = 0f)
    {
        if (path.Length == 0) return;
        if (_cache.Count >= 4096) _cache.Clear();
        _cache[(from, to, agentRadius)] = path;
    }

    public void Clear() => _cache.Clear();
}

/// <summary>Lưới chiếm chỗ cho kiểm tra slot đội hình O(1).</summary>
public sealed class OccupancyGrid
{
    private readonly HashSet<long> _occupied = new();
    private readonly float _cell;

    public OccupancyGrid(float cellSize = 1f) => _cell = cellSize;

    public void Clear() => _occupied.Clear();

    public void Mark(SimVec3 position) => _occupied.Add(Key(position));

    public bool IsFree(SimVec3 position, float radius = 0.5f)
    {
        int reach = Math.Max(0, (int)MathF.Ceiling(radius / _cell));
        int cx = Cell(position.X), cz = Cell(position.Z);
        for (int dz = -reach; dz <= reach; dz++)
            for (int dx = -reach; dx <= reach; dx++)
                if (_occupied.Contains(Pack(cx + dx, cz + dz)))
                    return false;
        return true;
    }

    private long Key(SimVec3 p) => Pack(Cell(p.X), Cell(p.Z));
    private int Cell(float v) => (int)MathF.Floor(v / _cell);
    private static long Pack(int x, int z) => ((long)x << 32) | (uint)z;
}

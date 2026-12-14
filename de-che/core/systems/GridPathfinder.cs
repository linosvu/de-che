using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using DeChe.Core.Models;

namespace DeChe.Core.Systems;

/// <summary>
/// A* 8 hướng trên WalkabilityGrid. Navmesh Godot không biết cây/nhà đã carve — đường đi phải qua lưới này.
/// </summary>
public static class GridPathfinder
{
    private const int MaxExpansions = 80_000;
    private const float Diagonal = 1.41421356f;
    private static readonly ConditionalWeakTable<WalkabilityGrid, ConcurrentBag<SearchWorkspace>> Workspaces = new();

    // Lazily allocated pages plus generation stamps avoid clearing arrays for
    // millions of map cells when a query only visits a few hundred nodes.
    private sealed class SearchWorkspace
    {
        private const int Shift = 10;
        private const int Mask = (1 << Shift) - 1;
        private sealed class Page
        {
            public readonly int[] Parent = new int[1 << Shift];
            public readonly float[] Cost = new float[1 << Shift];
            public readonly int[] Stamp = new int[1 << Shift];
        }
        private readonly Page?[] _pages;
        private int _generation;
        public readonly PriorityQueue<int, float> Open = new();
        public SearchWorkspace(int cells) => _pages = new Page?[(cells + Mask) >> Shift];
        public void Begin()
        {
            if (_generation == int.MaxValue)
            {
                foreach (var page in _pages) if (page is not null) Array.Clear(page.Stamp);
                _generation = 0;
            }
            _generation++;
            Open.Clear();
        }
        public float CostOf(int id)
        {
            var page = _pages[id >> Shift];
            if (page is null) return float.PositiveInfinity;
            int stamp = page.Stamp[id & Mask];
            return stamp == _generation || stamp == -_generation ? page.Cost[id & Mask] : float.PositiveInfinity;
        }
        public bool IsClosed(int id) => _pages[id >> Shift]?.Stamp[id & Mask] == -_generation;
        public void Close(int id) => _pages[id >> Shift]!.Stamp[id & Mask] = -_generation;
        public int ParentOf(int id) => _pages[id >> Shift]!.Parent[id & Mask];
        public void Visit(int id, float cost, int parent)
        {
            var page = _pages[id >> Shift] ??= new Page();
            int index = id & Mask;
            page.Stamp[index] = _generation;
            page.Cost[index] = cost;
            page.Parent[index] = parent;
        }
    }

    /// <summary>Polyline tâm ô tới đích (hoặc ô đủ clearance gần nhất). null = không có đường.</summary>
    public static SimVec3[]? Search(WalkabilityGrid grid, SimVec3 from, SimVec3 to, float agentRadius, float heuristicWeight = 1f)
    {
        int pad = ClearanceCells(grid.CellSize, agentRadius);
        var wide = SearchWithPad(grid, from, to, pad, heuristicWeight);
        if (wide is { Length: > 0 })
            return wide;
        // Chỉ nới pad=0 khi đứng sát vật cản / tiếp cận mỏ-cây (≤8 wu). Đường dài xuyên kẽ rừng → kẹt.
        float dist = SimVec3.DistanceXZ(from, to);
        bool startClear = grid.TryCell(from.X, from.Z, out int fx, out int fz) && IsClear(grid, fx, fz, pad);
        if (pad > 0 && (dist <= 8f || !startClear))
            return SearchWithPad(grid, from, to, 0, heuristicWeight);
        return null;
    }

    private static SimVec3[]? SearchWithPad(WalkabilityGrid grid, SimVec3 from, SimVec3 to, int pad, float heuristicWeight)
    {
        if (!ResolveEnd(grid, from, pad, out int sx, out int sz))
            return null;
        if (!ResolveEnd(grid, to, pad, out int gx, out int gz))
            return null;
        if (sx == gx && sz == gz)
            return new[] { grid.CellCenter(gx, gz) };

        var startPoint = grid.CellCenter(sx, sz);
        var goalPoint = grid.CellCenter(gx, gz);
        if (HasLos(grid, startPoint, goalPoint, pad))
            return new[] { startPoint, goalPoint };

        int w = grid.Width;
        int n = w * grid.Depth;
        var pool = Workspaces.GetValue(grid, static _ => new ConcurrentBag<SearchWorkspace>());
        if (!pool.TryTake(out var workspace)) workspace = new SearchWorkspace(n);
        workspace.Begin();
        try
        {
            int start = sz * w + sx;
            int goal = gz * w + gx;
            workspace.Visit(start, 0f, -1);
            var open = workspace.Open;
            open.Enqueue(start, Heuristic(sx, sz, gx, gz) * heuristicWeight);

            int expanded = 0;
            while (open.TryDequeue(out int current, out _))
            {
                if (workspace.IsClosed(current))
                    continue;
                workspace.Close(current);
                if (++expanded > MaxExpansions)
                    break;
                if (current == goal)
                    return Smooth(grid, Reconstruct(grid, workspace, current), pad);

                int cx = current % w;
                int cz = current / w;
                float currentCost = workspace.CostOf(current);
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0)
                            continue;
                        int nx = cx + dx;
                        int nz = cz + dz;
                        if ((uint)nx >= (uint)grid.Width || (uint)nz >= (uint)grid.Depth)
                            continue;
                        if (!IsClear(grid, nx, nz, pad))
                            continue;
                        // Không cắt góc qua ô blocked.
                        if (dx != 0 && dz != 0
                            && (!IsClear(grid, cx + dx, cz, pad) || !IsClear(grid, cx, cz + dz, pad)))
                            continue;
                        int ni = nz * w + nx;
                        if (workspace.IsClosed(ni))
                            continue;
                        float step = dx == 0 || dz == 0 ? 1f : Diagonal;
                        float tentative = currentCost + step;
                        if (tentative >= workspace.CostOf(ni))
                            continue;
                        workspace.Visit(ni, tentative, current);
                        open.Enqueue(ni, tentative + Heuristic(nx, nz, gx, gz) * heuristicWeight);
                    }
                }
            }
            return null;
        }
        finally
        {
            pool.Add(workspace);
        }
    }

    private static bool ResolveEnd(WalkabilityGrid grid, SimVec3 p, int pad, out int cx, out int cz)
    {
        if (grid.TryCell(p.X, p.Z, out cx, out cz) && IsClear(grid, cx, cz, pad))
            return true;
        return FindNearestClear(grid, p, pad, 32f, out cx, out cz);
    }

    /// <summary>Ô tâm gần p sao cho vùng pad quanh ô đi được (không kẹt kẽ 1 ô giữa hai cây).</summary>
    public static bool FindNearestClear(WalkabilityGrid grid, SimVec3 p, int pad, float searchRadius, out int cx, out int cz)
    {
        cx = cz = 0;
        if (!grid.TryCell(p.X, p.Z, out int ox, out int oz))
            return false;
        int maxRing = Math.Max(1, (int)MathF.Ceiling(searchRadius / grid.CellSize));
        float best = float.MaxValue;
        bool found = false;
        int bx = ox, bz = oz;
        for (int ring = 0; ring <= maxRing; ring++)
        {
            for (int dz = -ring; dz <= ring; dz++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (ring > 0 && Math.Abs(dx) != ring && Math.Abs(dz) != ring)
                        continue;
                    int x = ox + dx, z = oz + dz;
                    if (!IsClear(grid, x, z, pad))
                        continue;
                    var c = grid.CellCenter(x, z);
                    float dist = SimVec3.DistanceXZ(p, c);
                    if (dist >= best)
                        continue;
                    best = dist;
                    bx = x;
                    bz = z;
                    found = true;
                }
            }
            if (found)
                break;
        }
        if (!found)
            return false;
        cx = bx;
        cz = bz;
        return true;
    }

    private static int ClearanceCells(float cellSize, float agentRadius)
    {
        if (agentRadius <= 0f || cellSize <= 0f)
            return 0;
        // Ceiling (không Floor): agent ~0.4 + ô 0.5 → pad 1 — tránh luồn kẽ 1 ô giữa hai cây rồi kẹt trong rừng.
        return Math.Max(0, (int)MathF.Ceiling(agentRadius / cellSize));
    }

    private static bool IsClear(WalkabilityGrid grid, int cx, int cz, int pad) =>
        grid.IsCellClear(cx, cz, pad);

    private static float Heuristic(int x, int z, int gx, int gz)
    {
        int dx = Math.Abs(x - gx);
        int dz = Math.Abs(z - gz);
        int mn = Math.Min(dx, dz);
        int mx = Math.Max(dx, dz);
        return mn * Diagonal + (mx - mn);
    }

    private static List<SimVec3> Reconstruct(WalkabilityGrid grid, SearchWorkspace workspace, int current)
    {
        var points = new List<SimVec3>();
        int w = grid.Width;
        while (current >= 0)
        {
            points.Add(grid.CellCenter(current % w, current / w));
            current = workspace.ParentOf(current);
        }
        points.Reverse();
        return points;
    }

    private static SimVec3[] Smooth(WalkabilityGrid grid, List<SimVec3> raw, int pad)
    {
        if (raw.Count <= 2)
            return raw.ToArray();
        var outPts = new List<SimVec3> { raw[0] };
        int i = 0;
        while (i < raw.Count - 1)
        {
            int farthest = i + 1;
            for (int j = raw.Count - 1; j > i + 1; j--)
            {
                if (HasLos(grid, raw[i], raw[j], pad))
                {
                    farthest = j;
                    break;
                }
            }
            outPts.Add(raw[farthest]);
            i = farthest;
        }
        return outPts.ToArray();
    }

    private static bool HasLos(WalkabilityGrid grid, SimVec3 a, SimVec3 b, int pad)
    {
        float dist = SimVec3.DistanceXZ(a, b);
        if (dist < 1e-3f)
            return true;
        float step = grid.CellSize * 0.5f;
        int samples = Math.Max(2, (int)MathF.Ceiling(dist / step));
        for (int s = 0; s <= samples; s++)
        {
            float t = s / (float)samples;
            float x = a.X + (b.X - a.X) * t;
            float z = a.Z + (b.Z - a.Z) * t;
            if (!grid.TryCell(x, z, out int cx, out int cz) || !IsClear(grid, cx, cz, pad))
                return false;
        }
        return true;
    }
}

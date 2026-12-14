using DeChe.Core.Models;
using DeChe.Core.Systems;

namespace DeChe.Core.Movement;

// Va chạm mềm trong một tick: các unit đang di chuyển đẩy nhau và đẩy unit đứng yên.
// Unit HoldPosition không bao giờ bị đẩy. Mọi vị trí mới phải đi được.
public static class LocalSeparation
{
    public const float NarrowScale = 0.6f;
    public const float StandingDistance = 1.5f;
    private const float Skin = 0.05f;
    private const int Passes = 2;
    private const float MaxShift = 0.15f;

    public readonly record struct Body(int Id, SimVec3 Position, SimVec3 Forward, float Radius, bool Moving, bool Pushable, bool Narrow, bool Crowded, bool CanRelax = false);

    public static Dictionary<int, SimVec3> Resolve(IReadOnlyList<Body> bodies, Func<SimVec3, bool> walkable) =>
        new Solver().Resolve(bodies, walkable);

    /// <summary>
    /// Giữ lại các dictionary/lưới giữa các tick: với 3000 unit mỗi bảng ~100–200 KB, cấp mới mỗi tick
    /// rơi vào Large Object Heap và kéo gen2 GC vài tick một lần (spike 30–60 ms).
    /// Kết quả trả về thuộc về solver và bị ghi đè ở lần Resolve kế tiếp.
    /// </summary>
    public sealed class Solver
    {
        private readonly Dictionary<int, SimVec3> _result = new();
        private SimVec3[] _positions = Array.Empty<SimVec3>();
        private SimVec3[] _origins = Array.Empty<SimVec3>();
        private readonly BodyGrid _grid = new();
        private readonly List<int> _neighbors = new();
        private readonly List<Body> _ordered = new();

        public Dictionary<int, SimVec3> Resolve(IReadOnlyList<Body> bodies, Func<SimVec3, bool> walkable,
            Func<int, SimVec3, bool>? canRestAt = null)
        {
            _ordered.Clear();
            foreach (var body in bodies) _ordered.Add(body);
            _ordered.Sort(static (a, b) => a.Id.CompareTo(b.Id));
            int count = _ordered.Count;
            if (_positions.Length < count)
            {
                int capacity = Math.Max(count, _positions.Length * 2);
                Array.Resize(ref _positions, capacity);
                Array.Resize(ref _origins, capacity);
            }
            for (int i = 0; i < count; i++) _positions[i] = _origins[i] = _ordered[i].Position;
            Run(_ordered, _positions, _origins, _grid, _neighbors, walkable, canRestAt);
            _result.Clear();
            for (int i = 0; i < count; i++) _result[_ordered[i].Id] = _positions[i];
            return _result;
        }
    }

    // Dense body indices are internal to this solver. Unit IDs remain stable in
    // the returned result; broad-phase positions no longer need a second hash map.
    private sealed class BodyGrid
    {
        private const float CellSize = 2f;
        private readonly Dictionary<long, List<int>> _cells = new();
        private readonly Stack<List<int>> _pool = new();
        private SimVec3[] _points = Array.Empty<SimVec3>();
        public void Clear()
        {
            foreach (var list in _cells.Values) { list.Clear(); _pool.Push(list); }
            _cells.Clear();
        }
        public void Insert(int index, SimVec3 position)
        {
            if (index >= _points.Length) Array.Resize(ref _points, Math.Max(index + 1, Math.Max(64, _points.Length * 2)));
            _points[index] = position;
            long key = Key(Cell(position.X), Cell(position.Z));
            if (!_cells.TryGetValue(key, out var list))
            {
                list = _pool.Count > 0 ? _pool.Pop() : new List<int>();
                _cells[key] = list;
            }
            list.Add(index);
        }
        public void QueryRadius(SimVec3 center, float radius, List<int> results)
        {
            results.Clear();
            float reach = radius + 1e-3f, squared = radius * radius;
            int minX = Cell(center.X - reach), maxX = Cell(center.X + reach);
            int minZ = Cell(center.Z - reach), maxZ = Cell(center.Z + reach);
            for (int x = minX; x <= maxX; x++)
                for (int z = minZ; z <= maxZ; z++)
                    if (_cells.TryGetValue(Key(x, z), out var list))
                        foreach (int index in list)
                        {
                            var p = _points[index];
                            float dx = p.X - center.X, dz = p.Z - center.Z;
                            if (dx * dx + dz * dz <= squared) results.Add(index);
                        }
            results.Sort();
        }
        private static int Cell(float value) => (int)MathF.Floor(value / CellSize);
        private static long Key(int x, int z) => ((long)x << 32) | (uint)z;
    }

    private static void Run(List<Body> ordered, SimVec3[] positions, SimVec3[] origins,
        BodyGrid grid, List<int> neighbors, Func<SimVec3, bool> walkable, Func<int, SimVec3, bool>? canRestAt)
    {
        float maxRadius = 0f;
        foreach (var body in ordered) maxRadius = Math.Max(maxRadius, body.Radius);
        for (int pass = 0; pass < Passes; pass++)
        {
            grid.Clear();
            for (int i = 0; i < ordered.Count; i++) grid.Insert(i, positions[i]);
            for (int index = 0; index < ordered.Count; index++)
            {
                var body = ordered[index];
                if (!body.Moving && !body.CanRelax) continue;
                var pos = positions[index];
                // Only contacts can change this solver. Include the maximum other
                // radius and both ends of its bounded displacement since grid build.
                // Keep the old outer limit/order; prune provably non-contact pairs.
                float contactReach = Math.Max(StandingDistance, body.Radius + maxRadius + 0.15f)
                    + 2f * MaxShift + 1e-3f;
                float queryRadius=body.Moving
                    ? Math.Min(body.Radius*4f,body.Radius+maxRadius-Skin+2f*MaxShift+1e-3f)
                    : contactReach;
                grid.QueryRadius(pos, queryRadius, neighbors);
                foreach (int otherIndex in neighbors)
                {
                    if (otherIndex == index) continue;
                    var other = ordered[otherIndex];
                    // Stationary workers/idle units relax once per pair. Moving
                    // units handle their own contacts; Hold/attack anchors never move.
                    if (!body.Moving && (other.Moving || (other.CanRelax && index >= otherIndex))) continue;
                    float needed = ContactDistance(body, other);
                    var away = positions[otherIndex] - pos;
                    float distanceSquared = away.X * away.X + away.Z * away.Z;
                    if (needed <= 0f || distanceSquared >= needed * needed) continue;
                    float dist = MathF.Sqrt(distanceSquared);
                    float overlap = needed - dist;
                    float nx, nz;
                    if (dist > 1e-4f) { nx = away.X / dist; nz = away.Z / dist; }
                    else
                    {
                        float angle = (body.Id * 2 + other.Id) * 0.78539816f;
                        nx = MathF.Cos(angle); nz = MathF.Sin(angle);
                    }
                    bool otherMoves = other.Moving;
                    if (!body.Moving)
                    {
                        float share=other.CanRelax ? 0.5f : 1f;
                        if (other.CanRelax)
                            TryRestMove(positions, origins, otherIndex, nx * overlap * share, nz * overlap * share,
                                walkable, canRestAt, other.Id);
                        TryRestMove(positions, origins, index, -nx * overlap * share, -nz * overlap * share,
                            walkable, canRestAt, body.Id);
                        pos = positions[index];
                        continue;
                    }
                    float ahead = dist > 1e-4f ? nx * body.Forward.X + nz * body.Forward.Z : 1f;
                    bool push = other.Pushable && body.Crowded && ahead > 0.5f;
                    if (otherMoves && index < otherIndex)
                        TryMove(positions, origins, otherIndex, nx * overlap * 0.5f, nz * overlap * 0.5f, walkable);
                    else if (push)
                        TryMove(positions, origins, otherIndex, nx * overlap, nz * overlap, walkable);
                    if (otherMoves && index < otherIndex)
                        Nudge(positions, origins, index, body, -nx * overlap * 0.5f, -nz * overlap * 0.5f, walkable);
                    else if (!other.Pushable || !push)
                        Nudge(positions, origins, index, body, -nx * overlap, -nz * overlap, walkable);
                    pos = positions[index];
                }
            }
        }
    }

    private static float ContactDistance(Body a, Body b)
    {
        if (!a.Moving && !b.Moving && (a.CanRelax || b.CanRelax))
            return Math.Max(StandingDistance,a.Radius+b.Radius+0.15f);
        float scale=a.Narrow && b.Narrow ? NarrowScale : 1f;
        return (a.Radius+b.Radius)*scale-Skin;
    }

    // Unit đang đi chỉ được nhích sang ngang, không bị kéo ngược hướng di chuyển.
    private static void Nudge(SimVec3[] positions, SimVec3[] origins, int index, Body body, float dx, float dz, Func<SimVec3, bool> walkable)
    {
        float along = dx * body.Forward.X + dz * body.Forward.Z;
        if (along < 0f)
        {
            dx -= body.Forward.X * along;
            dz -= body.Forward.Z * along;
        }
        TryMove(positions, origins, index, dx, dz, walkable);
    }

    // Trượt dọc biên: nếu cả bước đụng vật cản thì thử từng trục, để unit không bị dính vào mép.
    // Nhiều unit cùng đẩy một unit trong một tick không được cộng dồn thành cú nhảy.
    private static void TryRestMove(SimVec3[] positions, SimVec3[] origins, int index, float dx, float dz,
        Func<SimVec3,bool> walkable, Func<int,SimVec3,bool>? canRestAt, int unitId)
    {
        var before=positions[index];
        TryMove(positions,origins,index,dx,dz,walkable,canRestAt,unitId);
        if (SimVec3.DistanceXZ(before,positions[index])>1e-4f || dx*dx+dz*dz<1e-4f) return;
        // At a flat building wall the escape vector can be normal to the wall.
        // Slide along it instead of leaving three workers trapped on one line.
        float sign=(unitId&1)==0 ? 1f : -1f;
        TryMove(positions,origins,index,-dz*sign,dx*sign,walkable,canRestAt,unitId);
        if (positions[index]==before)
            TryMove(positions,origins,index,dz*sign,-dx*sign,walkable,canRestAt,unitId);
    }

    private static void TryMove(SimVec3[] positions, SimVec3[] origins, int id, float dx, float dz, Func<SimVec3, bool> walkable,
        Func<int, SimVec3, bool>? canRestAt = null, int unitId = 0)
    {
        var current = positions[id];
        var origin = origins[id];
        for (int attempt = 0; attempt < 3; attempt++)
        {
            float sx = attempt == 2 ? 0f : dx;
            float sz = attempt == 1 ? 0f : dz;
            var next = current with { X = current.X + sx, Z = current.Z + sz };
            float ox = next.X - origin.X, oz = next.Z - origin.Z;
            float shift = MathF.Sqrt(ox * ox + oz * oz);
            if (shift > MaxShift)
                next = origin with { X = origin.X + ox / shift * MaxShift, Z = origin.Z + oz / shift * MaxShift };
            if (MathF.Abs(sx) + MathF.Abs(sz) > 1e-5f && walkable(next)
                && (canRestAt is null || canRestAt(unitId,next)))
            {
                positions[id] = next;
                return;
            }
        }
    }
}

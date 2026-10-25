using DeChe.Core.Models;

namespace DeChe.Core.Systems;

// Lưới băm trên mặt XZ cho truy vấn lân cận. Dựng lại mỗi tick; kết quả luôn sắp theo id (determinism).
public sealed class SpatialHashGrid
{
    private const float CellEpsilon = 1e-3f;

    private readonly Dictionary<long, List<int>> _cells = new();
    private readonly Dictionary<int, SimVec3> _positions = new();
    private readonly Stack<List<int>> _pool = new();

    public SpatialHashGrid(float cellSize)
    {
        if (cellSize <= 0f)
            throw new ArgumentOutOfRangeException(nameof(cellSize));
        CellSize = cellSize;
    }

    public float CellSize { get; }
    public int Count => _positions.Count;

    public void Clear()
    {
        foreach (var list in _cells.Values)
        {
            list.Clear();
            _pool.Push(list);
        }
        _cells.Clear();
        _positions.Clear();
    }

    public void Insert(int id, SimVec3 position)
    {
        if (_positions.ContainsKey(id))
            throw new ArgumentException($"id {id} đã có trong lưới", nameof(id));
        _positions[id] = position;
        long key = Key(Cell(position.X), Cell(position.Z));
        if (!_cells.TryGetValue(key, out var list))
        {
            list = _pool.Count > 0 ? _pool.Pop() : new List<int>();
            _cells[key] = list;
        }
        list.Add(id);
    }

    // Ghi id có khoảng cách XZ ≤ radius vào results (xóa trước), sắp tăng dần.
    public void QueryRadius(SimVec3 center, float radius, List<int> results)
    {
        results.Clear();
        float r2 = radius * radius;
        float reach = radius + CellEpsilon;   // dx² có thể underflow về 0 với điểm sát biên ô
        int minX = Cell(center.X - reach), maxX = Cell(center.X + reach);
        int minZ = Cell(center.Z - reach), maxZ = Cell(center.Z + reach);
        for (int cx = minX; cx <= maxX; cx++)
        {
            for (int cz = minZ; cz <= maxZ; cz++)
            {
                if (!_cells.TryGetValue(Key(cx, cz), out var list))
                    continue;
                foreach (int id in list)
                {
                    var p = _positions[id];
                    float dx = p.X - center.X, dz = p.Z - center.Z;
                    if (dx * dx + dz * dz <= r2)
                        results.Add(id);
                }
            }
        }
        results.Sort();
    }

    private int Cell(float v) => (int)MathF.Floor(v / CellSize);

    private static long Key(int cx, int cz) => ((long)cx << 32) | (uint)cz;
}

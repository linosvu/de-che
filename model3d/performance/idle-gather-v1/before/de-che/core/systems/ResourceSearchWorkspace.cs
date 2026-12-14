using DeChe.Core.Models;

namespace DeChe.Core.Systems;

public readonly record struct ResourceApproach(int Cell, SimVec3 Point, float FinalLeg);

// Geometry only: crowding penalties and the winning target are never cached.
public sealed class ResourceSearchWorkspace
{
    public const int MaxGoalBuildCellsPerTick = 40_000;
    public int GoalBuildCells { get; private set; }
    public int CacheHits { get; private set; }
    private WalkabilityGrid? _grid;
    private long _revision;
    private object? _terrain;
    private readonly record struct Key(int Id, SimVec3 Position, float X, float Z, int Pad, float Range, bool Final);
    private sealed class Entry(IEnumerator<ResourceApproach?> source)
    {
        public readonly List<ResourceApproach> Goals = new();
        public readonly IEnumerator<ResourceApproach?> Source = source;
        public bool Complete;
    }
    private readonly Dictionary<Key, Entry> _entries = new();
    public void BeginTick() { GoalBuildCells = CacheHits = 0; }
    public void Clear()
    {
        foreach (var entry in _entries.Values) entry.Source.Dispose();
        _entries.Clear();
    }
    public bool TryGet(WalkabilityGrid grid, ResourceNodeState node, int pad, float range, bool final,
        Func<IEnumerable<ResourceApproach?>> create, out IReadOnlyList<ResourceApproach> goals)
    {
        if (_grid != grid || _revision != grid.Revision || !ReferenceEquals(_terrain, grid.Terrain))
        {
            Clear(); _grid = grid; _revision = grid.Revision; _terrain = grid.Terrain;
        }
        var key = new Key(node.ResourceId, node.Position, node.FootprintX, node.FootprintZ, pad, range, final);
        if (!_entries.TryGetValue(key, out var entry))
        {
            // Bound retained geometry. Eviction does not affect partial entries.
            if (_entries.Count >= 4096)
                foreach (var old in _entries.Where(p => p.Value.Complete).Take(512).Select(p => p.Key).ToArray())
                { _entries[old].Source.Dispose(); _entries.Remove(old); }
            if (_entries.Count >= 4096) { goals = Array.Empty<ResourceApproach>(); return false; }
            _entries[key] = entry = new Entry(create().GetEnumerator());
        }
        else if (entry.Complete) CacheHits++;
        while (!entry.Complete && GoalBuildCells < MaxGoalBuildCellsPerTick)
        {
            if (!entry.Source.MoveNext()) { entry.Complete = true; entry.Source.Dispose(); break; }
            GoalBuildCells++;
            if (entry.Source.Current is { } goal) entry.Goals.Add(goal);
        }
        goals = entry.Goals;
        return entry.Complete;
    }
}

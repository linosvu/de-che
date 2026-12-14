using DeChe.Core.Models;

namespace DeChe.Core.Systems;

public readonly record struct ResourceApproach(int Cell, SimVec3 Point, float FinalLeg);

// Geometry only: crowding penalties and the winning target are never cached.
public sealed class ResourceSearchWorkspace
{
    // Search scores are scratch, not cached decisions. Generation stamps avoid
    // rebuilding an 80,000-entry hash table every tick for waiting workers.
    internal sealed class SearchBuffer
    {
        private const int Shift = 10;
        private const int Mask = (1 << Shift) - 1;
        private sealed class Page
        {
            public readonly float[] Costs = new float[1 << Shift];
            public readonly int[] Stamps = new int[1 << Shift];
        }
        private Page?[] _pages = [];
        private int _generation;
        public readonly PriorityQueue<int, (float Estimate, float Cost, int Index)> Open = new();
        public void Begin(int cells)
        {
            int count = (cells + Mask) >> Shift;
            if (_pages.Length != count) _pages = new Page?[count];
            if (_generation == int.MaxValue)
            {
                foreach (var page in _pages) if (page is not null) Array.Clear(page.Stamps);
                _generation = 0;
            }
            _generation++;
            Open.Clear();
        }
        public float Cost(int index)
        {
            var page = _pages[index >> Shift];
            int offset = index & Mask;
            return page is not null && page.Stamps[offset] == _generation
                ? page.Costs[offset] : float.PositiveInfinity;
        }
        public void Visit(int index, float cost)
        {
            var page = _pages[index >> Shift] ??= new Page();
            int offset = index & Mask;
            page.Stamps[offset] = _generation;
            page.Costs[offset] = cost;
        }
    }
    internal readonly record struct SearchGoal(int Cell, int Node, SimVec3 Point, float FinalLeg);
    internal sealed class SearchJob(int start, int pad, SearchGoal[] goals)
    {
        public int Start { get; } = start;
        public int Pad { get; } = pad;
        public SearchGoal[] Goals { get; } = goals;
        public SearchBuffer Buffer { get; } = new();
        public Dictionary<int,float> Reached { get; } = new();
        public bool Initialized;
    }
    private readonly Dictionary<int,SearchJob> _searches = new();
    internal bool CanSearch(int worker) => _searches.Count < 4 || _searches.ContainsKey(worker);
    internal void ClearSearches() => _searches.Clear();
    internal void PruneSearches(IEnumerable<UnitState> units)
    {
        if (_searches.Count == 0) return;
        var waiting = units.Where(u => u.Behavior == UnitBehavior.Idle).Select(u => u.UnitId).ToHashSet();
        foreach (int id in _searches.Keys.Where(id => !waiting.Contains(id)).ToArray()) _searches.Remove(id);
    }
    internal bool TrySearch(int worker, int start, int pad, SearchGoal[] goals, out SearchJob job)
    {
        if (_searches.TryGetValue(worker, out var previous))
        {
            if (previous.Start == start && previous.Pad == pad && previous.Goals.AsSpan().SequenceEqual(goals))
            { job = previous; return true; }
            _searches.Remove(worker);
        }
        // Bound persistent frontier memory, not just work done in one tick.
        // New explicit orders clear stale background searches in the planner.
        if (_searches.Count >= 4) { job = null!; return false; }
        job = new SearchJob(start,pad,goals);
        _searches[worker] = job;
        return true;
    }
    internal void FinishSearch(int worker) => _searches.Remove(worker);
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
        _searches.Clear();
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

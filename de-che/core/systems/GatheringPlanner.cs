using DeChe.Core.Models;
using DeChe.Core.Data;

namespace DeChe.Core.Systems;

// Per-world transient planning budget and soft work-position reservations.
// No per-resource engine nodes, static state, or all-map scan per worker.
public sealed class GatheringPlanner
{
    public ResourceWorksites Worksites { get; } = new();
    public ResourceSearchWorkspace Workspace { get; } = new();
    public WorkerRecoveryQueue Recovery { get; } = new();
    private readonly Dictionary<int, (ResourceNodeState Node, SimVec3 Point, WalkabilityGrid? Grid, long Revision)> _approaches = new();
    public int ReusedApproaches { get; private set; }
    public bool HasUrgentOrders { get; private set; }
    private bool _newOrder;
    public void PrioritizeOrder()
    {
        HasUrgentOrders = _newOrder = true;
        Workspace.ClearSearches();
    }
    public void RememberApproach(int id, ResourceNodeState node, SimVec3 point, WalkabilityGrid? grid) =>
        _approaches[id] = (node, point, grid, grid?.Revision ?? 0);
    public bool TakeApproach(int id, ResourceNodeState node, WalkabilityGrid? grid, out SimVec3 point)
    {
        point = default;
        if (!_approaches.Remove(id, out var saved) || saved.Node != node || saved.Grid != grid || saved.Revision != (grid?.Revision ?? 0)) return false;
        point = saved.Point; ReusedApproaches++; return true;
    }
    public int Tick { get; private set; }
    public int Searches { get; private set; }
    public int Visits { get; private set; }
    public int LastSearchVisits { get; private set; }
    public const int MaxSearchesPerTick = 12;
    // Expensive unreachable searches continue next tick rather than consume
    // a full frame and restart from their first cell forever.
    public const int MaxVisitsPerTick = 80_000;
    public const int BackgroundVisitsPerTick = 8_000;
    private readonly SpatialHashGrid _claims = new(2);

    public void BeginTick(int tick, IEnumerable<UnitState> units)
    {
        Tick = tick;
        Searches = Visits = 0;
        ReusedApproaches = 0;
        HasUrgentOrders = false;
        _newOrder = false;
        Workspace.BeginTick();
        Workspace.PruneSearches(units);
        _approaches.Clear();
        _claims.Clear();
        _newClaims.Clear();
        _dropOffs.Clear();
        foreach (var u in units)
        {
            Recovery.Observe(u, tick);
            if (u.GatherOrder is { Arriving: true } && u.GatherRetryTick <= tick) HasUrgentOrders = true;
            if (u.GatheringResourceId is not null && u.CurrentHp > 0 && u.Behavior != UnitBehavior.Dead && u.GatherDropOffId is null)
                _claims.Insert(u.UnitId, u.Behavior == UnitBehavior.Gathering ? u.Position : u.TargetPosition);
        }
    }

    public ResourceNodeState? Find(IEnumerable<ResourceNodeState> candidates, UnitState unit, ResourceType type,
        WalkabilityGrid? grid, out SimVec3 point, out ResourceSearchStatus status,
        Func<ResourceNodeState, float>? radius = null, bool reserveWork = true, Func<SimVec3, float>? extraPenalty = null)
    {
        LastSearchVisits = 0;
        int visitBudget = _newOrder ? MaxVisitsPerTick : BackgroundVisitsPerTick;
        if (Searches >= MaxSearchesPerTick || Visits >= visitBudget || !Workspace.CanSearch(unit.UnitId))
        {
            point = unit.Position;
            status = ResourceSearchStatus.Deferred;
            return null;
        }
        Searches++;
        var near = new List<int>();
        float Penalty(SimVec3 p)
        {
            float cost = extraPenalty?.Invoke(p) ?? 0;
            if (!reserveWork) return cost;
            float reach = Math.Max(0.8f, unit.AgentRadius * 2.2f);
            _claims.QueryRadius(p, reach, near);
            int count = near.Count(id => id != unit.UnitId && !_newClaims.ContainsKey(id));
            count += _newClaims.Count(c => c.Key != unit.UnitId && SimVec3.DistanceXZ(c.Value, p) <= reach);
            return cost + count * 2f;
        }
        var found = ResourceSearch.Find(candidates, unit, type, unit.GatherAnchor, float.PositiveInfinity,
            null, grid, out point, out status, out int visits, Math.Min(40_000, visitBudget - Visits), Penalty, radius, Workspace,
            searchSlice: _newOrder ? 40_000 : 4_000);
        LastSearchVisits = visits;
        Visits += visits;
        if (found is not null && reserveWork)
        {
            // At most MaxSearchesPerTick overrides, avoiding hash rebuilds.
            _newClaims[unit.UnitId] = point;
        }
        return found;
    }

    private readonly Dictionary<int, SimVec3> _newClaims = new();
    private readonly Dictionary<(int Player, ResourceType Type), Dictionary<int, (BuildingState Building, BuildingDefinition Def)>> _dropOffs = new();

    public IReadOnlyDictionary<int, (BuildingState Building, BuildingDefinition Def)> DropOffs(
        IDictionary<int, BuildingState> buildings, DataRegistry data, int player, ResourceType type)
    {
        if (_dropOffs.TryGetValue((player, type), out var cached)) return cached;
        var result = new Dictionary<int, (BuildingState, BuildingDefinition)>();
        foreach (var b in buildings.Values.OrderBy(b => b.BuildingId))
            if (b.PlayerId == player && b.Status == BuildingStatus.Complete && b.CurrentHp > 0
                && data.TryGetBuilding(b.BuildingType, out var def) && def.DropOff.Contains(type))
                result[b.BuildingId] = (b, def);
        _dropOffs[(player, type)] = result;
        return result;
    }
}

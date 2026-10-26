using DeChe.Core.Models;
using DeChe.Core.Systems;

namespace DeChe.Core.Movement;

// Thuật toán mặc định: mọi leg đều là polyline do IPathService trả về.
// Có thể thay cả class này bằng thuật toán khác mà không đụng WorldSimulation.
public sealed class DefaultMovementAlgorithm : IMovementAlgorithm
{
    private const float TickSeconds = 0.05f;
    private const float ArrivalEpsilon = 1e-3f;
    private const float SlotGap = 0.05f;
    private const float FallbackTolerance = 0.5f;
    private const float ArrivalTolerance = 0.75f;
    private const float GridCellSize = 2f;
    private const float GridMargin = 1f;
    private const float WaypointAcceptRadius = 0.3f;
    private const float CollinearSine = 0.02f;
    private const float ProgressStep = 0.25f;
    private const int RepathTicks = 40;
    private const int GiveUpTicks = 100;
    private const int MaxRoutesPerUnit = 5;
    private const float GuideDistance = 4f;

    private readonly IPathService _paths;
    private readonly SpatialHashGrid _grid = new(GridCellSize);
    private readonly List<int> _neighbors = new();
    private readonly Dictionary<int, RouteMemory> _memory = new();

    public DefaultMovementAlgorithm(IPathService paths) => _paths = paths;

    public UnitState PrepareSpawn(UnitState template)
    {
        var pos = template.Position with { Y = _paths.SampleHeight(template.Position.X, template.Position.Z) };
        return template with { Position = pos, TargetPosition = pos, Behavior = UnitBehavior.Idle };
    }

    public MovementTickResult Advance(MovementTickInput input)
    {
        var states = input.Units.ToDictionary(u => u.UnitId, u => u);
        var updates = new SortedDictionary<int, MovementUpdateKind>();
        var alerts = new List<AlertEvent>();
        int requests = 0;
        RebuildGrid(states);

        foreach (var directive in input.Directives)
        {
            switch (directive)
            {
                case MoveUnits move:
                    requests += IssueGroup(states, updates, alerts, move);
                    break;
                case StopUnits stop:
                    foreach (int id in stop.UnitIds.Distinct().Order())
                        if (states.TryGetValue(id, out var unit))
                            Set(states, updates, ClearRoute(unit) with { Behavior = stop.FinalBehavior }, MovementUpdateKind.FullState);
                    break;
            }
        }

        var proposals = new List<Proposal>();
        foreach (var unit in states.Values.Where(u => u.Behavior == UnitBehavior.Moving).OrderBy(u => u.UnitId))
            proposals.Add(Propose(unit));
        Resolve(states, updates, proposals);
        requests += Recover(states, updates, alerts);
        PruneMemory(states);

        return new MovementTickResult(
            updates.Select(kv => new MovementUpdate(states[kv.Key], kv.Value)).ToList(),
            alerts,
            requests);
    }

    private int IssueGroup(Dictionary<int, UnitState> states, SortedDictionary<int, MovementUpdateKind> updates,
        List<AlertEvent> alerts, MoveUnits move)
    {
        var units = move.UnitIds.Distinct().Order().Where(states.ContainsKey).Select(id => states[id]).ToList();
        if (units.Count == 0)
            return 0;
        var targets = AssignTargets(states, units, move.Destination);
        int requests = 0;
        int firstFailed = -1;
        bool noPath = false;
        var used = new List<SimVec3[]>();
        for (int i = 0; i < units.Count; i++)
        {
            var (path, count, failed) = SelectRoute(units[i].Position, targets[i], move.Destination, units[i].AgentRadius, used);
            requests += count;
            noPath |= failed;
            if (path is null)
            {
                Set(states, updates, ClearRoute(units[i]) with { Behavior = UnitBehavior.Idle, TargetPosition = units[i].Position }, MovementUpdateKind.FullState);
                firstFailed = firstFailed < 0 ? units[i].UnitId : firstFailed;
                continue;
            }
            used.Add(path);
            var end = path[^1];
            bool near = SimVec3.DistanceXZ(end, targets[i]) <= FallbackTolerance
                || (units.Count > 1 && SimVec3.DistanceXZ(end, move.Destination) <= DestinationPlanner.MaxRadius + FallbackTolerance);
            if (!near && firstFailed < 0)
                firstFailed = units[i].UnitId;
            _memory[units[i].UnitId] = new RouteMemory(move.Destination, targets[i]);
            Set(states, updates, units[i] with
            {
                Waypoints = path, WaypointIndex = 0, TargetPosition = end, Behavior = UnitBehavior.Moving,
                StuckTicks = 0, ProgressMark = float.MaxValue,
            }, MovementUpdateKind.FullState);
        }
        if (firstFailed >= 0)
            alerts.Add(new AlertEvent
            {
                Type = AlertEventType.PathBlocked, EntityId = firstFailed, WorldPosition = move.Destination,
                Message = noPath ? "Không tìm được đường đi" : "Đích không tới được, quân đi tới điểm gần nhất",
            });
        return requests;
    }

    private SimVec3[] AssignTargets(Dictionary<int, UnitState> states, List<UnitState> units, SimVec3 destination)
    {
        if (units.Count == 1)
            return new[] { destination };
        float spacing = 2f * units.Max(u => u.AgentRadius) + SlotGap;
        var members = units.Select(u => u.UnitId).ToHashSet();
        return DestinationPlanner.Assign(units.Select(u => u.Position).ToList(), destination, spacing,
            slot => _paths.IsWalkable(slot) && !Occupied(states, slot, spacing * 0.5f, members));
    }

    private (SimVec3[]? Path, int Requests, bool NoPath) SelectRoute(
        SimVec3 start, SimVec3 slot, SimVec3 destination, float radius, List<SimVec3[]> used)
    {
        int requests = 0;
        SimVec3[]? best = null;
        float bestCost = float.MaxValue;
        foreach (var guide in Guides(start, slot, destination).Take(MaxRoutesPerUnit))
        {
            var (path, count) = RouteThrough(start, guide, slot, radius);
            requests += count;
            if (path is null)
                continue;
            float cost = Length(path) + 80f * Overlap(path, used);
            if (cost < bestCost)
            {
                bestCost = cost;
                best = path;
            }
        }
        return (best, requests, best is null);
    }

    private (SimVec3[]? Path, int Requests) RouteThrough(SimVec3 start, SimVec3? guide, SimVec3 slot, float radius)
    {
        var goal = _paths.IsWalkable(slot) ? slot : _paths.FindNearestReachable(slot);
        var points = guide is { } g ? new[] { start, g, goal } : new[] { start, goal };
        var all = new List<SimVec3>();
        int requests = 0;
        for (int i = 0; i < points.Length - 1; i++)
        {
            requests++;
            var leg = _paths.ComputePath(points[i], points[i + 1], radius);
            if (leg is not { Length: > 0 })
                return (null, requests);
            if (SimVec3.DistanceXZ(leg[^1], points[i + 1]) > FallbackTolerance)
            {
                if (i != points.Length - 2)
                    return (null, requests);
                points[i + 1] = leg[^1];
            }
            if (all.Count > 0 && SimVec3.DistanceXZ(all[^1], leg[0]) < 0.05f)
                all.AddRange(leg.Skip(1));
            else
                all.AddRange(leg);
        }
        return all.Count == 0 ? (null, requests) : (all.ToArray(), requests);
    }

    private IEnumerable<SimVec3?> Guides(SimVec3 start, SimVec3 slot, SimVec3 destination)
    {
        yield return null;
        var delta = slot - start;
        float len = Math.Max(1f, delta.LengthXZ());
        float nx = -delta.Z / len, nz = delta.X / len;
        var yielded = new List<SimVec3>();
        void Offer(SimVec3 candidate)
        {
            candidate = candidate with { Y = _paths.SampleHeight(candidate.X, candidate.Z) };
            if (!_paths.IsWalkable(candidate) || yielded.Any(p => SimVec3.DistanceXZ(p, candidate) < 1f))
                return;
            yielded.Add(candidate);
            // The yield below uses the stored list so duplicates stay suppressed.
        }
        foreach (float along in new[] { 0.5f })
        foreach (float distance in new[] { 24f, 40f })
        foreach (float side in new[] { 1f, -1f })
            Offer(new SimVec3(start.X + delta.X * along + nx * side * distance, destination.Y,
                start.Z + delta.Z * along + nz * side * distance));
        foreach (float along in new[] { 0.35f, 0.65f })
        foreach (float distance in new[] { 6f, 14f })
        foreach (float side in new[] { 1f, -1f })
            Offer(new SimVec3(start.X + delta.X * along + nx * side * distance, destination.Y,
                start.Z + delta.Z * along + nz * side * distance));
        foreach (float along in new[] { 0.35f, 0.65f })
        foreach (float side in new[] { 1f, -1f })
        foreach (float distance in new[] { 4f, 8f, 16f, 32f })
            Offer(new SimVec3(start.X + delta.X * along + nx * side * distance, destination.Y,
                start.Z + delta.Z * along + nz * side * distance));
        foreach (var candidate in yielded)
            yield return candidate;
    }

    private Proposal Propose(UnitState unit)
    {
        if (unit.WaypointIndex >= unit.Waypoints.Length)
            return new Proposal(unit.UnitId, unit.Position, unit.FacingY, unit.WaypointIndex, true);
        float budget = unit.Speed * TickSeconds;
        var pos = unit.Position;
        float facing = unit.FacingY;
        int index = unit.WaypointIndex;
        while (budget > 0f && index < unit.Waypoints.Length)
        {
            var wp = unit.Waypoints[index];
            var delta = wp - pos;
            float dist = delta.LengthXZ();
            if (dist > 1e-5f)
                facing = MathF.Atan2(delta.X, delta.Z);
            if (index < unit.Waypoints.Length - 1 && (dist <= WaypointAcceptRadius || (dist <= 1.2f && SegmentClear(pos, unit.Waypoints[index + 1]))))
            {
                index++;
                continue;
            }
            if (dist <= budget + ArrivalEpsilon)
            {
                if (!SegmentClear(pos, wp))
                    break;
                pos = wp;
                budget -= dist;
                index++;
            }
            else
            {
                float t = budget / dist;
                var step = new SimVec3(pos.X + delta.X * t, pos.Y, pos.Z + delta.Z * t);
                if (!SegmentClear(pos, step))
                {
                    var retreat = new SimVec3(pos.X - delta.X * t, pos.Y, pos.Z - delta.Z * t);
                    var lateral = new SimVec3(-delta.Z / dist, 0f, delta.X / dist);
                    float side = Math.Max(budget, unit.AgentRadius);
                    var left = new SimVec3(pos.X + lateral.X * side, pos.Y, pos.Z + lateral.Z * side);
                    var right = new SimVec3(pos.X - lateral.X * side, pos.Y, pos.Z - lateral.Z * side);
                    foreach (var candidate in unit.StuckTicks >= 20 ? new[] { left, right, retreat } : new[] { retreat })
                        if (SegmentClear(pos, candidate))
                        {
                            pos = candidate;
                            break;
                        }
                    break;
                }
                pos = step;
                budget = 0f;
            }
        }
        pos = pos with { Y = _paths.SampleHeight(pos.X, pos.Z) };
        return new Proposal(unit.UnitId, pos, facing, index, index >= unit.Waypoints.Length);
    }

    private void Resolve(Dictionary<int, UnitState> states, SortedDictionary<int, MovementUpdateKind> updates, List<Proposal> proposals)
    {
        var accepted = new Dictionary<int, SimVec3>();
        foreach (var proposal in proposals.OrderByDescending(p => states[p.Id].StuckTicks).ThenBy(p => p.Id))
        {
            var unit = states[proposal.Id];
            bool blocked = accepted.Any(kv => SimVec3.DistanceXZ(kv.Value, proposal.Position) < unit.AgentRadius + states[kv.Key].AgentRadius - 0.05f);
            var pos = blocked ? unit.Position : proposal.Position;
            int index = blocked ? unit.WaypointIndex : proposal.Index;
            bool arrived = !blocked && proposal.Arrived && SimVec3.DistanceXZ(pos, unit.TargetPosition) <= ArrivalTolerance;
            var next = unit with { Position = pos, FacingY = proposal.Facing, WaypointIndex = index };
            if (arrived)
                Set(states, updates, ClearRoute(next) with { Behavior = UnitBehavior.Idle }, MovementUpdateKind.FullState);
            else
                Set(states, updates, next, updates.GetValueOrDefault(unit.UnitId, MovementUpdateKind.MotionOnly));
        }
    }

    private int Recover(Dictionary<int, UnitState> states, SortedDictionary<int, MovementUpdateKind> updates, List<AlertEvent> alerts)
    {
        int requests = 0;
        foreach (var unit in states.Values.Where(u => u.Behavior == UnitBehavior.Moving).OrderBy(u => u.UnitId).ToList())
        {
            var current = states[unit.UnitId];
            if (!_memory.TryGetValue(current.UnitId, out var memory))
                continue;
            float remaining = Remaining(current);
            if (remaining < current.ProgressMark - ProgressStep)
            {
                states[current.UnitId] = current with { ProgressMark = remaining, StuckTicks = 0 };
                continue;
            }
            int stuck = current.StuckTicks + 1;
            if (stuck >= GiveUpTicks && SimVec3.DistanceXZ(current.Position, current.TargetPosition) <= ArrivalTolerance)
            {
                Set(states, updates, ClearRoute(current) with { Behavior = UnitBehavior.Idle }, MovementUpdateKind.FullState);
            }
            else if (stuck >= GiveUpTicks)
            {
                Set(states, updates, ClearRoute(current) with { Behavior = UnitBehavior.Idle, TargetPosition = current.Position }, MovementUpdateKind.FullState);
                alerts.Add(new AlertEvent { Type = AlertEventType.PathBlocked, EntityId = current.UnitId, WorldPosition = current.Position, Message = "Quân bị kẹt, đã dừng lại" });
            }
            else if (stuck % RepathTicks == 0)
            {
                var failed = new List<SimVec3[]> { current.Waypoints.Length == 0 ? new[] { current.Position } : current.Waypoints };
                var (path, count, _) = SelectRoute(current.Position, memory.Slot, memory.Destination, current.AgentRadius, failed);
                requests += count;
                states[current.UnitId] = path is null
                    ? current with { StuckTicks = stuck }
                    : current with { Waypoints = path, WaypointIndex = 0, TargetPosition = path[^1], StuckTicks = 0, ProgressMark = float.MaxValue };
            }
            else
                states[current.UnitId] = current with { StuckTicks = stuck };
        }
        return requests;
    }

    private bool Occupied(Dictionary<int, UnitState> states, SimVec3 point, float radius, HashSet<int> members)
    {
        _grid.QueryRadius(point, radius + 1f, _neighbors);
        return _neighbors.Any(id => states.TryGetValue(id, out var other) && !members.Contains(id)
            && other.Behavior is not (UnitBehavior.Moving or UnitBehavior.Dead)
            && SimVec3.DistanceXZ(other.Position, point) < radius + other.AgentRadius);
    }

    private void RebuildGrid(Dictionary<int, UnitState> states)
    {
        _grid.Clear();
        foreach (var (id, unit) in states.OrderBy(kv => kv.Key))
            if (unit.Behavior != UnitBehavior.Dead)
                _grid.Insert(id, unit.Position);
    }

    private bool SegmentClear(SimVec3 a, SimVec3 b)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(SimVec3.DistanceXZ(a, b) / 0.5f));
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            var p = new SimVec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
            if (!_paths.IsWalkable(p))
                return false;
        }
        return true;
    }

    private static List<SimVec3> Subdivide(List<SimVec3> path)
    {
        var result = new List<SimVec3>();
        foreach (var point in path)
        {
            if (result.Count > 0)
            {
                var prev = result[^1];
                float distance = SimVec3.DistanceXZ(prev, point);
                int pieces = Math.Max(1, (int)MathF.Ceiling(distance / 0.75f));
                for (int i = 1; i < pieces; i++)
                {
                    float t = i / (float)pieces;
                    result.Add(new SimVec3(prev.X + (point.X - prev.X) * t, prev.Y + (point.Y - prev.Y) * t,
                        prev.Z + (point.Z - prev.Z) * t));
                }
            }
            result.Add(point);
        }
        return result;
    }

    private SimVec3[] Simplify(SimVec3 start, SimVec3[] path)
    {
        var kept = new List<SimVec3>();
        var prev = start;
        for (int i = 0; i < path.Length - 1; i++)
        {
            var p = path[i];
            var next = path[i + 1];
            var a = p - prev;
            var b = next - p;
            float la = a.LengthXZ(), lb = b.LengthXZ();
            if (la < 1e-3f || lb < 1e-3f)
                continue;
            float sine = MathF.Abs(a.X * b.Z - a.Z * b.X) / (la * lb);
            if (a.X * b.X + a.Z * b.Z > 0f && sine < CollinearSine && SegmentClear(prev, next))
                continue;
            kept.Add(p);
            prev = p;
        }
        kept.Add(path[^1]);
        return kept.ToArray();
    }

    private static float Length(IReadOnlyList<SimVec3> path)
    {
        float total = 0f;
        for (int i = 1; i < path.Count; i++)
            total += SimVec3.DistanceXZ(path[i - 1], path[i]);
        return total;
    }

    private static float Overlap(IReadOnlyList<SimVec3> path, List<SimVec3[]> used)
    {
        const float cell = 2f;
        var mine = new HashSet<(int X, int Z)>();
        foreach (var p in path)
            mine.Add(((int)MathF.Floor(p.X / cell), (int)MathF.Floor(p.Z / cell)));
        int shared = 0;
        foreach (var route in used)
        foreach (var q in route)
            if (mine.Contains(((int)MathF.Floor(q.X / cell), (int)MathF.Floor(q.Z / cell))))
                shared++;
        return shared;
    }

    private static float Remaining(UnitState unit)
    {
        if (unit.WaypointIndex >= unit.Waypoints.Length)
            return 0f;
        float total = SimVec3.DistanceXZ(unit.Position, unit.Waypoints[unit.WaypointIndex]);
        for (int i = unit.WaypointIndex + 1; i < unit.Waypoints.Length; i++)
            total += SimVec3.DistanceXZ(unit.Waypoints[i - 1], unit.Waypoints[i]);
        return total;
    }

    private static UnitState ClearRoute(UnitState unit) =>
        unit with { Waypoints = Array.Empty<SimVec3>(), WaypointIndex = 0, StuckTicks = 0, ProgressMark = float.MaxValue };

    private static void Set(Dictionary<int, UnitState> states, SortedDictionary<int, MovementUpdateKind> updates, UnitState unit, MovementUpdateKind kind)
    {
        states[unit.UnitId] = unit;
        if (!updates.TryGetValue(unit.UnitId, out var existing) || existing == MovementUpdateKind.MotionOnly)
            updates[unit.UnitId] = kind;
    }

    private void PruneMemory(Dictionary<int, UnitState> states)
    {
        foreach (int id in _memory.Keys.Where(id => !states.TryGetValue(id, out var unit) || unit.Behavior != UnitBehavior.Moving).ToList())
            _memory.Remove(id);
    }

    private readonly record struct Proposal(int Id, SimVec3 Position, float Facing, int Index, bool Arrived);
    private readonly record struct RouteMemory(SimVec3 Destination, SimVec3 Slot);
}

using DeChe.Core.Models;
using DeChe.Core.Systems;

namespace DeChe.Core.Movement;

// Thuật toán mặc định theo mô hình AoE: cả nhóm dùng chung một tuyến do commander tìm,
// mỗi unit giữ một làn lệch và làn co lại ở chỗ hẹp. Có thể thay cả class này
// bằng thuật toán khác mà không đụng WorldSimulation.
public sealed class DefaultMovementAlgorithm : IMovementAlgorithm
{
    private const float TickSeconds = 0.05f;
    private const float ArrivalEpsilon = 1e-3f;
    private const float SlotGap = 0.05f;
    private const float FallbackTolerance = 0.25f;
    private const float ArrivalTolerance = 0.75f;
    private const float LookAhead = 3f;
    private const float ProgressStep = 0.25f;
    private const int RepathTicks = 40;
    private const int GiveUpTicks = 100;
    private const float LaneMargin = 0.4f;

    private readonly IPathService _paths;
    private readonly Dictionary<int, MoveMemory> _memory = new();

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
                        {
                            _memory.Remove(id);
                            Set(states, updates, ClearRoute(unit) with { Behavior = stop.FinalBehavior }, MovementUpdateKind.FullState);
                        }
                    break;
            }
        }

        var moving = states.Values.Where(u => u.Behavior == UnitBehavior.Moving).OrderBy(u => u.UnitId).ToList();
        var proposals = moving.Select(Propose).ToDictionary(p => p.Id, p => p);
        Separate(states, updates, proposals);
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
        float speed = units.Min(u => u.Speed);
        float radius = units.Max(u => u.AgentRadius);
        var centroid = new SimVec3(units.Average(u => u.Position.X), move.Destination.Y, units.Average(u => u.Position.Z));

        int requests = 0;
        requests++;
        var from = _paths.FindNearestReachable(centroid);
        var routePath = _paths.ComputePath(from, move.Destination, radius);
        var nearest = _paths.FindNearestReachable(move.Destination);
        requests++;
        var raw = routePath is { Length: > 0 } ? routePath : new[] { nearest };
        // Điểm dừng: đỉnh đi được, không bị navmesh kéo khỏi đường thẳng, gần đích nhất.
        // Không có đỉnh nào thì nhận điểm gần nhất miễn là nó không bị kéo.
        var stops = raw.Where(p => _paths.IsWalkable(p) && !Snapped(from, move.Destination, p)).ToArray();
        // Đích nằm trong chuồng khi ít nhất ba hướng gặp vật cản trong 6 wu.
        bool enclosed = new[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0f, -1f) }.Count(o =>
            Enumerable.Range(1, 12).Any(k => !_paths.IsWalkable(
                new SimVec3(move.Destination.X + o.Item1 * k * 0.5f, move.Destination.Y, move.Destination.Z + o.Item2 * k * 0.5f)))) >= 3;
        SimVec3 cut;
        if (stops.Length > 0 && !enclosed)
            cut = stops.OrderBy(p => SimVec3.DistanceXZ(p, move.Destination)).ThenBy(p => p.X).ThenBy(p => p.Z).First();
        else
        {
            requests++;
            var leg = _paths.ComputePath(from, nearest, 0.5f);
            var end = leg is { Length: > 0 } ? leg[^1] : nearest;
            cut = _paths.IsWalkable(end) ? end : from;
        }
        float cutDist = SimVec3.DistanceXZ(cut, move.Destination);
        var polyline = raw.TakeWhile(p => SimVec3.DistanceXZ(p, move.Destination) > cutDist + 0.01f).Append(cut).ToArray();
        if (polyline.Length == 1)
            polyline = new[] { polyline[0], polyline[0] };
        bool noRoute = routePath is not { Length: > 0 } && stops.Length == 0;
        var route = GroupRoute.Build(polyline, _paths, radius);

        var lanes = LaneOffsets(units, route);
        float band = Math.Max(radius, lanes.Max(MathF.Abs));
        int firstFailed = -1;
        bool noPath = noRoute;
        for (int i = 0; i < units.Count; i++)
        {
            var unit = units[i];
            var slot = targets[i];
            float tolerance = units.Count > 1 ? DestinationPlanner.MaxRadius + FallbackTolerance : FallbackTolerance;
            bool near = SimVec3.DistanceXZ(polyline[^1], move.Destination) <= tolerance;
            if (!near && firstFailed < 0)
                firstFailed = unit.UnitId;

            var goal = near ? slot : polyline[^1];
            float join = route.Project(unit.Position);
            var waypoints = route.Remaining(join, goal);
            if (!SegmentClear(unit.Position, waypoints[0]))
            {
                requests++;
                var leg = _paths.ComputePath(unit.Position, waypoints[0], unit.AgentRadius);
                if (leg is { Length: > 0 })
                    waypoints = leg.Concat(waypoints.Skip(1)).ToArray();
            }
            _memory[unit.UnitId] = new MoveMemory(move.Destination, goal, route, lanes[i], band, speed, join);
            Set(states, updates, unit with
            {
                Waypoints = waypoints, WaypointIndex = 0, TargetPosition = goal, Behavior = UnitBehavior.Moving,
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

    // Độ lệch ngang của từng unit so với tuyến, lấy theo vị trí tương đối lúc ra lệnh.
    private static float[] LaneOffsets(List<UnitState> units, GroupRoute route)
    {
        var frame = route.PointAt(0f, 0f);
        var ahead = route.PointAt(Math.Min(1f, route.Length), 0f);
        float len = Math.Max(1e-3f, SimVec3.DistanceXZ(frame, ahead));
        float nx = -(ahead.Z - frame.Z) / len, nz = (ahead.X - frame.X) / len;
        float cx = units.Average(u => u.Position.X), cz = units.Average(u => u.Position.Z);
        return units.Select(u => (u.Position.X - cx) * nx + (u.Position.Z - cz) * nz).ToArray();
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

    private Proposal Propose(UnitState unit)
    {
        if (!_memory.TryGetValue(unit.UnitId, out var memory))
            return new Proposal(unit.UnitId, unit.Position, unit.FacingY, unit.WaypointIndex, false, false);
        var route = memory.Route;
        float s = memory.Progress;
        float budget = memory.GroupSpeed * TickSeconds;
        var pos = unit.Position;
        float facing = unit.FacingY;
        bool finished = false;

        while (budget > ArrivalEpsilon && !finished)
        {
            (float min, float max) = route.Fit(s, -memory.Band, memory.Band, LaneMargin);
            float lateral = Math.Clamp(memory.Lane, min, max);
            // Chỗ hẹp hơn một thân thì đi giữa, kẻo unit ở làn sát tường bị kẹt ở mép.
            if (max - min < unit.AgentRadius * 2f)
                lateral = (min + max) * 0.5f;
            float aim = Math.Min(route.Length, s + LookAhead);
            var target = SimVec3.Zero;
            bool seen = false;
            // Lùi dần điểm nhìn tới chỗ gần nhất còn thấy được, để unit không đứng im khi điểm xa bị che.
            for (float back = aim; back > s + 0.2f && !seen; back = Math.Max(s + 0.2f, back - 0.5f))
            {
                foreach (var candidate in new[] { route.PointAt(back, lateral), route.PointAt(back, 0f) })
                    if (SegmentClear(pos, candidate))
                    {
                        target = candidate;
                        seen = true;
                        break;
                    }
                if (back <= s + 0.2f)
                    break;
            }
            if (!seen || s >= route.Length - ArrivalEpsilon)
            {
                if (SegmentClear(pos, memory.Goal) || SimVec3.DistanceXZ(pos, memory.Goal) <= ArrivalTolerance + 0.5f)
                {
                    target = memory.Goal;
                    seen = true;
                    finished = true;
                }
            }
            if (!seen)
            {
                // Kẹt ở mép: bước sang ngang về phía tuyến rồi đi tiếp.
                if (unit.StuckTicks >= 20)
                {
                    var back = route.PointAt(s, 0f);
                    var toward = back - pos;
                    float span = toward.LengthXZ();
                    if (span > 1e-3f)
                    {
                        float move = Math.Min(budget, span);
                        var side = new SimVec3(pos.X + toward.X / span * move, pos.Y, pos.Z + toward.Z / span * move);
                        if (_paths.IsWalkable(side))
                        {
                            pos = side;
                            s = Math.Max(s, route.Project(pos));
                        }
                    }
                }
                break;
            }

            var delta = target - pos;
            float dist = delta.LengthXZ();
            if (dist < 1e-4f)
            {
                s = Math.Min(route.Length, Math.Max(s, route.Project(pos)) + budget);
                if (s >= route.Length - ArrivalEpsilon)
                    finished = true;
                break;
            }
            facing = MathF.Atan2(delta.X, delta.Z);
            float step = Math.Min(budget, dist);
            var next = new SimVec3(pos.X + delta.X / dist * step, pos.Y, pos.Z + delta.Z / dist * step);
            if (!SegmentClear(pos, next))
                break;
            pos = next;
            budget -= step;
            // Tiến độ không nhảy cóc: unit bị đẩy khỏi tuyến phải đi men theo thay vì cắt tới điểm nhìn.
            s = Math.Min(Math.Max(s, route.Project(pos)), s + step + 1.5f);
        }

        pos = pos with { Y = _paths.SampleHeight(pos.X, pos.Z) };
        memory.Progress = s;
        memory.Ticks++;
        bool arrived = finished && SimVec3.DistanceXZ(pos, memory.Goal) <= ArrivalTolerance;
        var waypoints = route.Remaining(s, memory.Goal);
        int index = waypoints.Length > 1 && SimVec3.DistanceXZ(pos, waypoints[0]) < 0.3f ? 1 : 0;
        return new Proposal(unit.UnitId, pos, facing, index, arrived, route.Fit(s, -1f, 1f, LaneMargin).Max
            - route.Fit(s, -1f, 1f, LaneMargin).Min < 2f * unit.AgentRadius);
    }

    private void Separate(Dictionary<int, UnitState> states, SortedDictionary<int, MovementUpdateKind> updates, Dictionary<int, Proposal> proposals)
    {
        var bodies = states.Values.Where(u => u.Behavior != UnitBehavior.Dead).OrderBy(u => u.UnitId)
            .Select(u => new LocalSeparation.Body(
                u.UnitId,
                proposals.TryGetValue(u.UnitId, out var p) ? p.Position : u.Position,
                new SimVec3(MathF.Sin(u.FacingY), 0f, MathF.Cos(u.FacingY)),
                u.AgentRadius,
                u.Behavior == UnitBehavior.Moving,
                u.Behavior == UnitBehavior.Idle,
                proposals.TryGetValue(u.UnitId, out var n) && n.Narrow,
                u.StuckTicks >= 10))
            .ToList();
        var resolved = LocalSeparation.Resolve(bodies, _paths.IsWalkable);

        foreach (var proposal in proposals.Values.OrderBy(p => p.Id))
        {
            var unit = states[proposal.Id];
            var pos = resolved[proposal.Id];
            var waypoints = unit.Waypoints;
            if (_memory.TryGetValue(unit.UnitId, out var memory))
                waypoints = memory.Route.Remaining(memory.Progress, memory.Goal);
            bool arrived = proposal.Arrived && SimVec3.DistanceXZ(pos, unit.TargetPosition) <= ArrivalTolerance;
            // Tick nhận lệnh luôn báo Moving; unit tới nơi thì dừng từ tick sau.
            bool sameTick = _memory.TryGetValue(proposal.Id, out var mem) && mem.Ticks <= 1;
            if (arrived && sameTick)
                arrived = false;
            // Đã vào tầm một bước thì đứng đúng slot để không đè lên nhau. Slot phải nằm trong vùng đích.
            bool slotInZone = _memory.TryGetValue(unit.UnitId, out var slotMem) && SimVec3.DistanceXZ(unit.TargetPosition, slotMem.Destination) <= DestinationPlanner.MaxRadius;
            if (arrived && slotInZone && _paths.IsWalkable(unit.TargetPosition) && SegmentClear(pos, unit.TargetPosition))
                pos = unit.TargetPosition;
            var next = unit with { Position = pos, FacingY = proposal.Facing, Waypoints = waypoints, WaypointIndex = proposal.Index };
            if (arrived)
            {
                _memory.Remove(unit.UnitId);
                next = ClearRoute(next) with { Behavior = UnitBehavior.Idle };
            }
            Set(states, updates, next, arrived ? MovementUpdateKind.FullState : MovementUpdateKind.MotionOnly);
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
            float remaining = SimVec3.DistanceXZ(current.Position, memory.Goal) + Math.Max(0f, memory.Route.Length - memory.Progress);
            if (remaining < current.ProgressMark - ProgressStep)
            {
                states[current.UnitId] = current with { ProgressMark = remaining, StuckTicks = 0 };
                continue;
            }
            int stuck = current.StuckTicks + 1;
            if (stuck >= GiveUpTicks && SimVec3.DistanceXZ(current.Position, current.TargetPosition) <= ArrivalTolerance)
            {
                _memory.Remove(current.UnitId);
                Set(states, updates, ClearRoute(current) with { Behavior = UnitBehavior.Idle }, MovementUpdateKind.FullState);
            }
            else if (stuck >= GiveUpTicks)
            {
                _memory.Remove(current.UnitId);
                Set(states, updates, ClearRoute(current) with { Behavior = UnitBehavior.Idle, TargetPosition = current.Position }, MovementUpdateKind.FullState);
                alerts.Add(new AlertEvent { Type = AlertEventType.PathBlocked, EntityId = current.UnitId, WorldPosition = current.Position, Message = "Quân bị kẹt, đã dừng lại" });
            }
            else if (stuck % RepathTicks == 0 || stuck == 20)
            {
                requests++;
                var path = _paths.ComputePath(current.Position, memory.Goal, current.AgentRadius);
                if (path is { Length: > 0 })
                {
                    var route = GroupRoute.Build(path, _paths, current.AgentRadius);
                    _memory[current.UnitId] = memory with { Route = route, Progress = 0f };
                    states[current.UnitId] = current with
                    {
                        Waypoints = route.Remaining(0f, memory.Goal), WaypointIndex = 0, StuckTicks = 0, ProgressMark = float.MaxValue,
                    };
                }
                else
                    states[current.UnitId] = current with { StuckTicks = stuck };
            }
            else
                states[current.UnitId] = current with { StuckTicks = stuck };
        }
        return requests;
    }

    private bool Occupied(Dictionary<int, UnitState> states, SimVec3 point, float radius, HashSet<int> members) =>
        states.Values.Any(u => !members.Contains(u.UnitId) && u.Behavior is not (UnitBehavior.Moving or UnitBehavior.Dead)
            && SimVec3.DistanceXZ(u.Position, point) < radius + u.AgentRadius);

    // Navmesh kéo điểm nằm trong vật cản ra mép, nên điểm đó lệch khỏi đoạn thẳng.
    private static bool Snapped(SimVec3 from, SimVec3 to, SimVec3 point)
    {
        float len = SimVec3.DistanceXZ(from, to);
        if (len < 1e-3f)
            return false;
        float t = Math.Clamp(((point.X - from.X) * (to.X - from.X) + (point.Z - from.Z) * (to.Z - from.Z)) / (len * len), 0f, 1f);
        float dx = point.X - (from.X + (to.X - from.X) * t);
        float dz = point.Z - (from.Z + (to.Z - from.Z) * t);
        return dx * dx + dz * dz > 0.25f;
    }

    private bool SegmentClear(SimVec3 a, SimVec3 b)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(SimVec3.DistanceXZ(a, b) / 0.2f));
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            var p = new SimVec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
            if (!_paths.IsWalkable(p))
                return false;
        }
        return true;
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

    private readonly record struct Proposal(int Id, SimVec3 Position, float Facing, int Index, bool Arrived, bool Narrow);

    private sealed record MoveMemory(SimVec3 Destination, SimVec3 Goal, GroupRoute Route, float Lane, float Band, float GroupSpeed, float StartProgress)
    {
        public float Progress { get; set; } = StartProgress;
        public int Ticks { get; set; }
    }
}

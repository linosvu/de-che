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
    // Spec Req 5.4 / AoE: khoảng cách ô đích ~2 wu. Chỉ siết khi khối vượt MaxRadius.
    private const float FormationSpacing = 2.0f;
    private const float ReachTolerance = 0.05f;
    private const int SettleTicks = 10;
    private const float LocalSeparationSlack = 0.3f;
    private const float HomingDistance = 6f;
    private const float FallbackTolerance = 0.25f;
    /// <summary>Đích không đi được (cây/mỏ) nhưng điểm thay thế trong tầm này = gather bình thường, không spam alert.</summary>
    private const float AdjacentGoalTolerance = 2.5f;
    private const float ArrivalTolerance = 0.75f;
    private const float LookAhead = 3f;
    private const float ProgressStep = 0.25f;
    private const int RepathTicks = 40;
    private const int GiveUpTicks = 100;
    private const float LaneMargin = 0.4f;

    private readonly IPathService _paths;
    private readonly Dictionary<int, MoveMemory> _memory = new();
    private readonly HashSet<int> _settled = new();
    private readonly PathCache _pathCache = new();
    private long _navigationRevision = -1;
    private int _lastTopologyUnitId;
    private SpatialHashGrid? _stationary;
    private float _stationaryMaxAgent;
    private readonly List<int> _stationaryHits = new();
    // Bộ đệm dùng lại giữa các tick (3000 unit → mỗi bảng >85 KB, cấp mới mỗi tick gây gen2 GC).
    private readonly Dictionary<int, UnitState> _states = new();
    private readonly Dictionary<int, MovementUpdateKind> _updates = new();
    private readonly List<int> _changedIds = new();
    private readonly List<LocalSeparation.Body> _bodies = new();
    private readonly Dictionary<int, Proposal> _proposals = new();
    private readonly LocalSeparation.Solver _separation = new();
    private readonly Dictionary<int, (SimVec3 Position, UnitBehavior Behavior, float Radius, UnitOrder Order, CombatStance Stance, int Interaction)> _restingPoses = new();
    private bool _restRelaxing;
    private Func<int, SimVec3, bool>? _canRestAt;
    public const int MaxFormationGroup = 100;
    public int MaxPlansPerTick { get; init; } = int.MaxValue;
    public bool EagerJoinPaths { get; init; } = true;
    public bool ParallelProposals { get; init; }
    private Proposal[] _proposalBuffer = Array.Empty<Proposal>();
    private readonly ParallelOptions _proposalParallelism = new()
        { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };
    public bool Profile { get; set; }
    public double[] StageMs { get; } = new double[4];
    public int MaxPlanningGroupSize { get; init; } = MaxFormationGroup;
    private int _plansUsed;
    private long _planningSerial;
    private readonly PriorityQueue<(long Token, MoveUnits Move), (int Priority, long Age, long Sequence)> _pendingMoves = new();
    private readonly Dictionary<int, long> _pendingTokens = new();
    private readonly Dictionary<int, long> _pendingAges = new();

    public DefaultMovementAlgorithm(IPathService paths) => _paths = paths;
    public void Reset()
    {
        _restingPoses.Clear();
        _restRelaxing = false;
        _pendingMoves.Clear();
        _pendingTokens.Clear();
        _pendingAges.Clear();
        _planningSerial = 0;
        _memory.Clear();
        _settled.Clear();
        _pathCache.Clear();
        _navigationRevision = -1;
        _lastTopologyUnitId = 0;
    }

    public UnitState PrepareSpawn(UnitState template)
    {
        var pos = template.Position with { Y = _paths.SampleHeight(template.Position.X, template.Position.Z) };
        return template with { Position = pos, TargetPosition = pos, Behavior = UnitBehavior.Idle };
    }

    public MovementTickResult Advance(MovementTickInput input)
    {
        _canRestAt=input.CanRestAt;
        long profileStamp = Profile ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        void Stage(int index)
        {
            if (!Profile) return;
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            StageMs[index] += (now - profileStamp) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            profileStamp = now;
        }
        var states = _states;
        states.Clear();
        foreach (var u in input.Units)
            states[u.UnitId] = u;
        var updates = _updates;
        updates.Clear();
        var alerts = new List<AlertEvent>();
        int requests = 0;
        _plansUsed = 0;
        _stationary = null; // dựng lười trong Occupied, chỉ khi tick có lệnh nhóm

        // Cached routes are valid only for the current obstacle layout.
        long revision = (_paths as GridBackedPathService)?.Grid.Revision ?? 0;
        if (revision != _navigationRevision)
        {
            _restingPoses.Clear();
            _pathCache.Clear();
            _navigationRevision = revision;
        }

        foreach (var directive in input.Directives)
        {
            switch (directive)
            {
                case MoveUnits move:
                    if (MaxPlansPerTick < int.MaxValue)
                        QueueMove(states, updates, move);
                    else
                        requests += IssueGroup(states, updates, alerts, move);
                    break;
                case StopUnits stop:
                    foreach (int id in stop.UnitIds.Distinct().Order())
                        if (states.TryGetValue(id, out var unit))
                        {
                            _pendingTokens.Remove(id);
                            _pendingAges.Remove(id);
                            _memory.Remove(id);
                            Set(states, updates, ClearRoute(unit) with { Behavior = stop.FinalBehavior }, MovementUpdateKind.FullState);
                        }
                    break;
            }
        }

        while (_pendingMoves.Count > 0 && _plansUsed < Math.Max(1, MaxPlansPerTick))
        {
            var (token, move) = _pendingMoves.Dequeue();
            var ids = move.UnitIds.Where(id => _pendingTokens.TryGetValue(id, out long current) && current == token
                && states.TryGetValue(id, out var u) && u.Behavior is UnitBehavior.Moving or UnitBehavior.AttackMoving).ToArray();
            foreach (int id in move.UnitIds)
                if (_pendingTokens.TryGetValue(id, out long current) && current == token)
                {
                    _pendingTokens.Remove(id);
                    _pendingAges.Remove(id);
                }
            if (ids.Length == 0) continue;
            _plansUsed++;
            requests += IssueGroup(states, updates, alerts, move with { UnitIds = ids });
        }

        var moving = states.Values
            .Where(u => u.Behavior is UnitBehavior.Moving or UnitBehavior.AttackMoving)
            .Where(u => !_pendingTokens.ContainsKey(u.UnitId))
            .ToList(); // SortedDictionary đã theo UnitId
        // Route memory is transient (e.g. after loading or replacing movement).
        // Rebuild a tactical leg without replacing an attack-move's strategic goal.
        foreach (var unit in moving)
            if (!_memory.ContainsKey(unit.UnitId))
            {
                var goal = unit.Waypoints.Length > 0 ? unit.Waypoints[^1] : unit.TargetPosition;
                var restored = new MoveUnits(new[] { unit.UnitId }, goal, KeepGoal: true,
                    AttackMove: unit.Behavior == UnitBehavior.AttackMoving);
                if (MaxPlansPerTick < int.MaxValue)
                    QueueMove(states, updates, restored);
                else
                    requests += IssueSingle(states, updates, alerts, restored, unit);
            }
        moving.RemoveAll(u => _pendingTokens.ContainsKey(u.UnitId));
        requests += RefreshChangedRoutes(states, updates, moving);
        Stage(0);
        if (moving.Count == 0)
        {
            if (_restRelaxing || RestingPosesChanged(states))
            {
                _proposals.Clear();
                Separate(states, updates, _proposals);
                _restingPoses.Clear();
                foreach (var u in states.Values)
                    _restingPoses[u.UnitId] = RestPose(u);
            }
            PruneMemory(states);
            return BuildResult(states, updates, alerts, requests);
        }
        var proposals = _proposals;
        proposals.Clear();
        // This phase only reads the grid/routes and writes each unit's private
        // memory slot. Join before collision resolution or any world mutation.
        // Godot navigation services stay on the caller thread.
        if (ParallelProposals && _paths is GridBackedPathService && moving.Count >= 512)
        {
            if (_proposalBuffer.Length < moving.Count)
                Array.Resize(ref _proposalBuffer, Math.Max(moving.Count, _proposalBuffer.Length * 2));
            const int batchSize = 64;
            Parallel.For(0, (moving.Count + batchSize - 1) / batchSize, _proposalParallelism, batch =>
            {
                int end = Math.Min(moving.Count, (batch + 1) * batchSize);
                for (int i = batch * batchSize; i < end; i++)
                    _proposalBuffer[i] = Propose(states[moving[i].UnitId]);
            });
            // Publish in the same order as the serial path, independent of worker scheduling.
            for (int i = 0; i < moving.Count; i++) proposals[moving[i].UnitId] = _proposalBuffer[i];
        }
        else
            foreach (var unit in moving)
                proposals[unit.UnitId] = Propose(states[unit.UnitId]);
        Stage(1);
        Separate(states, updates, proposals);
        Stage(2);
        requests += Recover(states, updates, alerts);
        PruneMemory(states);
        Stage(3);

        return BuildResult(states, updates, alerts, requests);
    }

    private MovementTickResult BuildResult(Dictionary<int, UnitState> states,
        Dictionary<int, MovementUpdateKind> updates, List<AlertEvent> alerts, int requests)
    {
        _changedIds.Clear();
        _changedIds.AddRange(updates.Keys);
        _changedIds.Sort();
        // Exact capacity avoids growing a 5,000-unit output list into the LOH.
        var result = new List<MovementUpdate>(_changedIds.Count);
        foreach (int id in _changedIds) result.Add(new MovementUpdate(states[id], updates[id]));
        return new MovementTickResult(result, alerts, requests);
    }

    private void QueueMove(Dictionary<int, UnitState> states, Dictionary<int, MovementUpdateKind> updates, MoveUnits move)
    {
        var ids = move.UnitIds.Distinct().Order().Where(states.ContainsKey).ToArray();
        int size = Math.Max(1, Math.Min(MaxFormationGroup, MaxPlanningGroupSize));
        for (int first = 0; first < ids.Length; first += size)
        {
            var members = ids.Skip(first).Take(size).ToArray();
            long token = ++_planningSerial;
            // Replacing an unplanned order updates its destination without sending
            // that group to the back forever under repeated mass retargeting.
            long age = token;
            foreach (int id in members)
                if (_pendingAges.TryGetValue(id, out long waitingSince)) age = Math.Min(age, waitingSince);
            _pendingMoves.Enqueue((token, move with { UnitIds = members }), (-move.Priority, age, token));
            foreach (int id in members)
            {
                var unit = states[id];
                _pendingTokens[id] = token;
                _pendingAges[id] = age;
                _memory.Remove(id);
                _settled.Remove(id);
                Set(states, updates, ClearRoute(unit) with
                {
                    Behavior = move.AttackMove || unit.Behavior == UnitBehavior.AttackMoving
                        ? UnitBehavior.AttackMoving : UnitBehavior.Moving,
                    TargetPosition = move.KeepGoal ? unit.TargetPosition : move.Destination,
                }, MovementUpdateKind.FullState);
            }
        }
    }

    private int IssueSingle(Dictionary<int, UnitState> states, Dictionary<int, MovementUpdateKind> updates,
        List<AlertEvent> alerts, MoveUnits move, UnitState unit)
    {
        int requests = 0;
        _settled.Remove(unit.UnitId);
        SimVec3[] path;
        if (_pathCache.TryGet(unit.Position, move.Destination, out var cached, unit.AgentRadius))
        {
            path = cached;
        }
        else
        {
            requests++;
            var computed = _paths.ComputePath(unit.Position, move.Destination, unit.AgentRadius);
            path = FromStart(unit.Position, computed) ?? Array.Empty<SimVec3>();
            if (path.Length == 0)
            {
                // Không có A* tới đích: tìm ô gần đích rồi path thật — không đi thẳng xuyên rừng.
                requests++;
                var nearest = _paths.FindNearestReachable(move.Destination, 12f);
                var leg = FromStart(unit.Position, _paths.ComputePath(unit.Position, nearest, unit.AgentRadius));
                path = leg is { Length: > 0 } ? leg : new[] { _paths.IsWalkable(unit.Position) ? unit.Position : nearest };
            }
            _pathCache.Put(unit.Position, move.Destination, path, unit.AgentRadius);
        }
        if (path.Length == 1)
            path = new[] { path[0], path[0] };
        var goal = path[^1];
        bool blocked = !_paths.IsWalkable(move.Destination)
            || SimVec3.DistanceXZ(goal, move.Destination) > FallbackTolerance
            || Snapped(unit.Position, move.Destination, goal);
        if (blocked)
        {
            requests++;
            goal = _paths.FindNearestReachable(move.Destination);
            if (!_paths.IsWalkable(goal))
                goal = unit.Position;
            // A snapped endpoint still needs a real route; a direct segment can
            // discard the detour around a wall or forest computed above.
            if (SimVec3.DistanceXZ(path[^1], goal) > FallbackTolerance || !_paths.IsWalkable(path[^1]))
            {
                requests++;
                path = FromStart(unit.Position, _paths.ComputePath(unit.Position, goal, unit.AgentRadius))
                    ?? new[] { unit.Position, unit.Position };
                goal = path[^1];
            }
            else
                goal = path[^1];
            // Cây/mỏ: đích nằm trên footprint → chỉ báo khi điểm thay thế quá xa hoặc navmesh kéo lệch.
            float gap = SimVec3.DistanceXZ(goal, move.Destination);
            if (gap > AdjacentGoalTolerance || Snapped(unit.Position, move.Destination, goal))
            {
                alerts.Add(new AlertEvent
                {
                    Type = AlertEventType.PathBlocked, EntityId = unit.UnitId, WorldPosition = move.Destination,
                    Message = "Đích không tới được, quân đi tới điểm gần nhất",
                });
            }
        }
        // Building combat needs the exact stand point: the grid's conservative
        // clearance can round a reachable endpoint beyond weapon range. Keep
        // the obstacle-aware route and add only a short, walkable final leg.
        if (move.PreciseArrival && _paths is GridBackedPathService gridPaths
            && SimVec3.DistanceXZ(goal, move.Destination) <= gridPaths.Grid.CellSize * 2f
            && SegmentClear(goal, move.Destination))
        {
            goal = move.Destination;
            path = path.Append(goal).ToArray();
        }
        var route = GroupRoute.Build(path, _paths, unit.AgentRadius, profileClearance: false);
        _memory[unit.UnitId] = new MoveMemory(move.Destination, goal, route, 0f, unit.AgentRadius, unit.Speed, 0f)
            { NavigationRevision = _navigationRevision };
        var travel = move.AttackMove || unit.Behavior == UnitBehavior.AttackMoving
            ? UnitBehavior.AttackMoving
            : UnitBehavior.Moving;
        Set(states, updates, unit with
        {
            Waypoints = path, WaypointIndex = 0, TargetPosition = move.KeepGoal ? unit.TargetPosition : goal, Behavior = travel,
            StuckTicks = 0, ProgressMark = float.MaxValue,
        }, MovementUpdateKind.FullState);
        return requests;
    }

    private int IssueGroup(Dictionary<int, UnitState> states, Dictionary<int, MovementUpdateKind> updates,
        List<AlertEvent> alerts, MoveUnits move)
    {
        var units = move.UnitIds.Distinct().Order().Where(states.ContainsKey).Select(id => states[id]).ToList();
        if (units.Count == 0)
            return 0;
        // Nhóm lớn: chia thành các nhóm con để tránh O(N²) slot search.
        if (units.Count > MaxFormationGroup)
        {
            int splitRequests = 0;
            for (int i = 0; i < units.Count; i += MaxFormationGroup)
            {
                var slice = units.Skip(i).Take(MaxFormationGroup).Select(u => u.UnitId).ToArray();
                splitRequests += IssueGroup(states, updates, alerts, move with { UnitIds = slice });
            }
            return splitRequests;
        }
        // Fast-path: một unit (gather/chase/build) — bỏ clearance profile + enclosure probe.
        if (units.Count == 1)
            return IssueSingle(states, updates, alerts, move, units[0]);
        float speed = units.Min(u => u.Speed);
        float radius = units.Max(u => u.AgentRadius);
        var centroid = new SimVec3(units.Average(u => u.Position.X), move.Destination.Y, units.Average(u => u.Position.Z));

        int requests = 0;
        requests++;
        // Tuyến chung đi từ unit gần trọng tâm nhất: nhóm đứng hai bên tường thì trọng tâm nằm trong tường.
        var from = units.OrderBy(u => SimVec3.DistanceXZ(u.Position, centroid)).ThenBy(u => u.UnitId).First().Position;
        var found = _paths.ComputePath(from, move.Destination, radius);
        var routePath = FromStart(from, found);
        var nearest = _paths.FindNearestReachable(move.Destination);
        requests++;
        var raw = routePath is { Length: > 0 } ? routePath : new[] { nearest };
        // Điểm dừng: đỉnh đi được, không bị navmesh kéo khỏi đường thẳng, gần đích nhất.
        // Không có đỉnh nào thì nhận điểm gần nhất miễn là nó không bị kéo.
        var stops = (found is { Length: > 0 } ? found : raw).Where(p => _paths.IsWalkable(p) && !Snapped(from, move.Destination, p)).ToArray();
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
        float tolerance = units.Count > 1 ? DestinationPlanner.MaxRadius + FallbackTolerance : FallbackTolerance;
        bool near = SimVec3.DistanceXZ(polyline[^1], move.Destination) <= tolerance;
        var targets = Formation(states, units, route, near ? move.Destination : polyline[^1], polyline[^1], lanes, centroid);
        int firstFailed = near ? -1 : units[0].UnitId;
        bool noPath = noRoute;
        for (int i = 0; i < units.Count; i++)
        {
            var unit = units[i];
            _settled.Remove(unit.UnitId);
            var goal = targets[i];
            float join = route.Project(unit.Position);
            var own = route;
            var waypoints = route.Remaining(join, goal);
            // Unit không thấy tuyến chung (sau tường, sau khối) đi đoạn gia nhập rồi nhập tuyến.
            if (EagerJoinPaths && !SegmentClear(unit.Position, route.PointAt(join, 0f)))
            {
                requests++;
                var leg = FromStart(unit.Position, _paths.ComputePath(unit.Position, waypoints[0], unit.AgentRadius));
                if (leg is { Length: > 0 })
                {
                    waypoints = leg.Concat(waypoints.Skip(1)).ToArray();
                    own = GroupRoute.Build(waypoints, _paths, radius);
                    join = 0f;
                }
            }
            if (!EagerJoinPaths && !SegmentClear(unit.Position, route.PointAt(join, 0f)))
            {
                join = 0f;
                waypoints = route.Remaining(join, goal);
            }
            _memory[unit.UnitId] = new MoveMemory(move.Destination, goal, own, lanes[i], band, speed, join)
                { NavigationRevision = _navigationRevision };
            var travel = move.AttackMove || unit.Behavior == UnitBehavior.AttackMoving
                ? UnitBehavior.AttackMoving
                : UnitBehavior.Moving;
            Set(states, updates, unit with
            {
                Waypoints = waypoints, WaypointIndex = 0, TargetPosition = move.KeepGoal ? unit.TargetPosition : goal, Behavior = travel,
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

    // Đội hình kiểu AoE: khối hàng × cột quay theo hướng đoạn cuối tuyến, tâm ở đích.
    // Unit đi đầu nhận hàng đầu, trong một hàng xếp trái → phải theo làn, nên không ai phải cắt qua ai.
    // Ô bị chặn đổi sang ô trống gần nhất — không bao giờ gán nhiều unit cùng một điểm (tránh dồn cục).
    private SimVec3[] Formation(Dictionary<int, UnitState> states, List<UnitState> units, GroupRoute route,
        SimVec3 center, SimVec3 anchor, float[] lanes, SimVec3 centroid)
    {
        int n = units.Count;
        if (n == 1)
            return new[] { center };
        float radius = units.Max(u => u.AgentRadius);
        int cols = (int)MathF.Ceiling(MathF.Sqrt(n));
        int rows = (n + cols - 1) / cols;
        float reach = MathF.Sqrt(MathF.Pow((cols - 1) * 0.5f, 2) + MathF.Pow((rows - 1) * 0.5f, 2));
        float minSpacing = 2f * radius + SlotGap;
        float fitSpacing = DestinationPlanner.MaxRadius / Math.Max(reach, 1e-3f);
        float spacing = Math.Clamp(Math.Min(FormationSpacing, fitSpacing), minSpacing, FormationSpacing);

        var forward = route.EndDirection();
        if (forward.LengthXZ() < 0.5f)
        {
            var toward = center - centroid;
            float len = toward.LengthXZ();
            forward = len > 1e-3f ? new SimVec3(toward.X / len, 0f, toward.Z / len) : new SimVec3(0f, 0f, 1f);
        }
        var side = new SimVec3(-forward.Z, 0f, forward.X);

        var along = units.Select(u => route.Project(u.Position)).ToArray();
        var order = Enumerable.Range(0, n).OrderByDescending(i => along[i]).ThenBy(i => units[i].UnitId).ToList();
        var members = units.Select(u => u.UnitId).ToHashSet();
        var used = new List<SimVec3>();
        // Ưu tiên ô nối được từ mút tuyến; nếu bị cây/nhà chặn vẫn nhận ô walkable riêng (không đổ về center).
        // Free/Reach chỉ phụ thuộc vào điểm p (không đổi trong một lần xếp hình) nên cache được theo ô dự phòng;
        // chỉ UsedOk thay đổi khi từng unit nhận ô.
        bool Free(SimVec3 p) => _paths.IsWalkable(p) && !Occupied(states, p, spacing * 0.45f, members);
        // Near a wall only part of the destination disk is usable. Compress the
        // formation before sending overflow slots far away from the click.
        int Capacity() => DestinationPlanner.Slots(center, spacing, DestinationPlanner.MaxRadius)
            .Count(p => Free(p) && SegmentClear(anchor, p));
        bool constrained = DestinationPlanner.Slots(center, spacing, DestinationPlanner.MaxRadius)
            .Any(p => !_paths.IsWalkable(p));
        while (constrained && spacing > minSpacing + 1e-3f && Capacity() < n)
            spacing = Math.Max(minSpacing, spacing * 0.85f);
        bool compact = constrained && Capacity() >= n;
        bool Reach(SimVec3 p) => SegmentClear(anchor, p);
        bool UsedOk(SimVec3 p)
        {
            for (int k = 0; k < used.Count; k++)
                if (SimVec3.DistanceXZ(p, used[k]) < spacing - 1e-3f)
                    return false;
            return true;
        }
        bool Ideal(SimVec3 p) => Free(p) && UsedOk(p) && Reach(p)
            && (!compact || SimVec3.DistanceXZ(center, p) <= DestinationPlanner.MaxRadius);
        bool Loose(SimVec3 p) => Ideal(p);

        var targets = new SimVec3[n];
        // Tập ô dự phòng chỉ phụ thuộc center/spacing: sinh một lần cho cả nhóm, từng unit chỉ sắp lại theo ô mong muốn.
        SimVec3[]? candidates = null;
        sbyte[]? freeCache = null, reachCache = null;
        for (int row = 0; row < rows; row++)
        {
            var rank = order.Skip(row * cols).Take(cols).OrderBy(i => lanes[i]).ThenBy(i => units[i].UnitId).ToList();
            float ahead = ((rows - 1) * 0.5f - row) * spacing;
            for (int j = 0; j < rank.Count; j++)
            {
                float lateral = (j - (rank.Count - 1) * 0.5f) * spacing;
                var wanted = new SimVec3(center.X + forward.X * ahead + side.X * lateral, center.Y,
                    center.Z + forward.Z * ahead + side.Z * lateral);
                SimVec3 slot;
                // Compact slots must all use the same lattice. Mixing ideal
                // square slots with triangular fallback slots wastes capacity.
                if (!compact && Ideal(wanted))
                    slot = wanted;
                else
                {
                    if (candidates is null)
                    {
                        candidates = DestinationPlanner.Slots(center, spacing, compact ? DestinationPlanner.MaxRadius : DestinationPlanner.MaxRadius * 2f).ToArray();
                        freeCache = new sbyte[candidates.Length];
                        reachCache = new sbyte[candidates.Length];
                        Array.Fill(freeCache, (sbyte)-1);
                        Array.Fill(reachCache, (sbyte)-1);
                    }
                    slot = FindUniqueSlot(candidates, freeCache!, reachCache!, center, wanted, spacing, used, Free, Reach, UsedOk, Loose);
                }
                used.Add(slot);
                targets[rank[j]] = slot;
            }
        }
        return targets;
    }

    // Không bao giờ trả về cùng một điểm đã dùng: tránh DefaultIfEmpty(center) làm cả nhóm chồng lên nhau.
    // `candidates` theo thứ tự của DestinationPlanner.Slots (gần tâm → X → Z); ô được chọn là ô hợp lệ gần `wanted`
    // nhất, hòa thì lấy ô đứng trước — cùng kết quả với OrderBy ổn định cũ nhưng không sort/LINQ cho từng unit.
    private SimVec3 FindUniqueSlot(SimVec3[] candidates, sbyte[] freeCache, sbyte[] reachCache, SimVec3 center, SimVec3 wanted,
        float spacing, List<SimVec3> used, Func<SimVec3, bool> free, Func<SimVec3, bool> reach, Func<SimVec3, bool> usedOk,
        Func<SimVec3, bool> loose)
    {
        static bool Cached(sbyte[] cache, int index, SimVec3 p, Func<SimVec3, bool> predicate)
        {
            if (cache[index] < 0)
                cache[index] = predicate(p) ? (sbyte)1 : (sbyte)0;
            return cache[index] == 1;
        }
        // Chọn ô hợp lệ gần `wanted` nhất (hòa → chỉ số nhỏ hơn, tức gần tâm hơn) bằng một lượt quét: cùng kết quả
        // với sắp xếp rồi lấy ô đầu tiên đạt, nhưng không sort cho từng unit.
        int bestIdeal = -1, bestLoose = -1;
        float bestIdealDist = float.PositiveInfinity, bestLooseDist = float.PositiveInfinity;
        for (int index = 0; index < candidates.Length; index++)
        {
            var candidate = candidates[index];
            float dist = SimVec3.DistanceXZ(candidate, wanted);
            if (dist >= bestLooseDist && dist >= bestIdealDist)
                continue;
            if (!Cached(freeCache, index, candidate, free) || !usedOk(candidate))
                continue;
            if (dist < bestLooseDist)
            {
                bestLooseDist = dist;
                bestLoose = index;
            }
            if (dist < bestIdealDist && Cached(reachCache, index, candidate, reach))
            {
                bestIdealDist = dist;
                bestIdeal = index;
            }
        }
        if (bestIdeal >= 0)
            return candidates[bestIdeal];
        if (bestLoose >= 0 && reach(candidates[bestLoose]))
            return candidates[bestLoose];
        // Vẫn phải unique: xoay quanh center theo số ô đã dùng.
        for (int ring = 1; ring <= 12; ring++)
        {
            int around = Math.Max(6, ring * 6);
            for (int k = 0; k < around; k++)
            {
                float ang = (k + used.Count) * (MathF.PI * 2f / around);
                var p = new SimVec3(center.X + MathF.Cos(ang) * spacing * ring, center.Y,
                    center.Z + MathF.Sin(ang) * spacing * ring);
                if (loose(p))
                    return p;
            }
        }
        // Cuối cùng: lệch theo index để không trùng tọa độ dù không walkable-perfect.
        int i = used.Count;
        return new SimVec3(center.X + (i % 3 - 1) * spacing, center.Y, center.Z + (i / 3) * spacing);
    }

    private Proposal Propose(UnitState unit)
    {
        if (!_memory.TryGetValue(unit.UnitId, out var memory))
            return new Proposal(unit.UnitId, unit.Position, unit.FacingY, unit.WaypointIndex, false, false);
        if (memory.NoRoute)
            return new Proposal(unit.UnitId, unit.Position, unit.FacingY, unit.WaypointIndex, false, false);
        var route = memory.Route;
        float s = memory.Progress;
        // Read cargo every tick: picking up/depositing resources changes gait
        // without permanently modifying Speed or stacking with later commands.
        float travelMultiplier = unit.UnitType == "villager" && unit.CarriedAmount == 0 ? 2f : 1f;
        float budget = memory.GroupSpeed * travelMultiplier * TickSeconds;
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
            // Gần đích mà thấy ô của mình thì rời tuyến đi thẳng vào ô; hàng sau không đi quá tâm rồi quay lại.
            bool homing = route.Length - s <= HomingDistance || SimVec3.DistanceXZ(pos, memory.Goal) <= HomingDistance;
            if (homing && Reachable(pos, memory.Goal, budget))
            {
                target = memory.Goal;
                seen = true;
                finished = true;
            }
            // Lùi dần điểm nhìn tới chỗ gần nhất còn thấy được, để unit không đứng im khi điểm xa bị che.
            // Navmesh đặt đỉnh tuyến đúng trên mép vát ở góc vật cản, nên điểm sau góc có thể bị che
            // trong khi chính đỉnh góc vẫn thấy: luôn thử đỉnh kế tiếp, đỉnh vừa qua và điểm chiếu.
            foreach (var candidate in seen ? Enumerable.Empty<SimVec3>() : Candidates(route, s, aim, lateral))
                if (Reachable(pos, candidate, budget))
                {
                    target = candidate;
                    seen = true;
                    break;
                }
            if (!finished && (!seen || s >= route.Length - ArrivalEpsilon))
            {
                if (Reachable(pos, memory.Goal, budget) || SimVec3.DistanceXZ(pos, memory.Goal) <= ArrivalTolerance + 0.5f)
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
        bool arrived = finished && SimVec3.DistanceXZ(pos, memory.Goal) <= ReachTolerance;
        // The published tail changes only when crossing a route vertex.
        // Keep immutable arrays between those crossings instead of allocating per unit/tick.
        int nextVertex = route.RemainingStart(s);
        var waypoints = unit.Waypoints;
        if (nextVertex != memory.PublishedWaypointStart)
        {
            waypoints = route.Remaining(s, memory.Goal);
            memory.PublishedWaypointStart = nextVertex;
        }
        int index = waypoints.Length > 1 && SimVec3.DistanceXZ(pos, waypoints[0]) < 0.3f ? 1 : 0;
        var fit = route.Fit(s, -1f, 1f, LaneMargin);
        return new Proposal(unit.UnitId, pos, facing, index, arrived, fit.Max - fit.Min < 2f * unit.AgentRadius, waypoints);
    }

    private static IEnumerable<SimVec3> Candidates(GroupRoute route, float s, float aim, float lateral)
    {
        if (s >= route.Length - ArrivalEpsilon)
            yield break;
        for (float back = aim; back > s + 0.2f; back -= 0.5f)
        {
            yield return route.PointAt(back, lateral);
            yield return route.PointAt(back, 0f);
        }
        float near = Math.Min(route.Length, s + 0.2f);
        yield return route.PointAt(near, lateral);
        yield return route.PointAt(near, 0f);
        float after = route.VertexAfter(s);
        if (after <= aim + 1e-3f)
            yield return route.PointAt(after, 0f);
        yield return route.PointAt(route.VertexBefore(s), 0f);
        yield return route.PointAt(s, 0f);
    }

    private static (SimVec3,UnitBehavior,float,UnitOrder,CombatStance,int) RestPose(UnitState unit)
    {
        int interaction=unit.ConstructionBuildingId ?? unit.GatheringBuildingId ?? unit.GatheringResourceId ?? 0;
        return (unit.Position,unit.Behavior,unit.AgentRadius,RestOrder(unit),RestStance(unit),interaction);
    }

    private static UnitOrder RestOrder(UnitState unit) => unit.Combat?.Order
        ?? (unit.AttackOrdered ? UnitOrder.Attack : unit.Behavior==UnitBehavior.AttackMoving
            ? UnitOrder.AttackMove : unit.PatrolPoints.Length>=2 ? UnitOrder.Patrol : UnitOrder.None);

    private static CombatStance RestStance(UnitState unit) => unit.Combat?.Stance
        ?? (unit.Behavior==UnitBehavior.HoldPosition ? CombatStance.StandGround : CombatStance.Aggressive);

    private static bool CanRelaxAtRest(UnitState unit)
    {
        if (unit.Behavior is UnitBehavior.Building or UnitBehavior.Gathering) return true;
        if (unit.Behavior!=UnitBehavior.Idle) return false;
        return RestOrder(unit)==UnitOrder.None && RestStance(unit) is CombatStance.Aggressive or CombatStance.Defensive;
    }

    private bool RestingPosesChanged(Dictionary<int, UnitState> states)
    {
        if (states.Count != _restingPoses.Count) return true;
        foreach (var u in states.Values)
            if (!_restingPoses.TryGetValue(u.UnitId, out var old)
                || old != RestPose(u)) return true;
        return false;
    }

    private void Separate(Dictionary<int, UnitState> states, Dictionary<int, MovementUpdateKind> updates, Dictionary<int, Proposal> proposals)
    {
        _restRelaxing = false;
        var bodies = _bodies;
        bodies.Clear();
        foreach (var u in states.Values)
        {
            if (u.Behavior == UnitBehavior.Dead)
                continue;
            bool proposed = proposals.TryGetValue(u.UnitId, out var p);
            bodies.Add(new LocalSeparation.Body(
                u.UnitId,
                proposed ? p.Position : u.Position,
                new SimVec3(MathF.Sin(proposed ? p.Facing : u.FacingY), 0f,
                    MathF.Cos(proposed ? p.Facing : u.FacingY)),
                u.AgentRadius,
                proposed,
                (u.Behavior == UnitBehavior.Idle || (u.Behavior is UnitBehavior.Moving or UnitBehavior.AttackMoving && _pendingTokens.ContainsKey(u.UnitId))) && !_settled.Contains(u.UnitId),
                proposed && p.Narrow,
                u.StuckTicks >= 10,
                CanRelaxAtRest(u)));
        }
        var resolved = _separation.Resolve(bodies, _paths.IsWalkable,_canRestAt);

        // The solver also displaces idle blockers. Publish those positions, or
        // every tick pushes a temporary copy and the blocker never yields.
        foreach (var body in bodies)
        {
            if (proposals.ContainsKey(body.Id))
                continue;
            var unit = states[body.Id];
            var pos = resolved[body.Id];
            if (pos != unit.Position)
            {
                _restRelaxing = true;
                Set(states, updates, unit with
                {
                    Position = pos with { Y = _paths.SampleHeight(pos.X, pos.Z) },
                }, MovementUpdateKind.MotionOnly);
            }
        }

        // `moving` đã theo UnitId tăng dần và proposals được chèn theo thứ tự đó (không xóa), nên Values giữ thứ tự.
        foreach (var proposal in proposals.Values)
        {
            var unit = states[proposal.Id];
            var pos = resolved[proposal.Id];
            // Separation can change X/Z after Propose sampled the slope.
            pos = pos with { Y = _paths.SampleHeight(pos.X, pos.Z) };
            var waypoints = proposal.Waypoints ?? unit.Waypoints;
            // Unit tự đi tới đúng ô rồi dừng, không dịch tức thời vào ô; va chạm mềm có thể lệch nó vài phân.
            bool arrived = proposal.Arrived && _memory.TryGetValue(proposal.Id, out var arrivalMemory)
                && SimVec3.DistanceXZ(pos, arrivalMemory.Goal) <= LocalSeparationSlack;
            // Tick nhận lệnh luôn báo Moving; unit tới nơi thì dừng từ tick sau.
            bool sameTick = _memory.TryGetValue(proposal.Id, out var mem) && mem.Ticks <= 1;
            if (arrived && sameTick)
                arrived = false;
            var next = unit with { Position = pos, FacingY = proposal.Facing, Waypoints = waypoints, WaypointIndex = proposal.Index };
            if (arrived)
            {
                _settled.Add(unit.UnitId);
                _memory.Remove(unit.UnitId);
                next = ClearRoute(next) with { Behavior = UnitBehavior.Idle };
            }
            Set(states, updates, next, arrived ? MovementUpdateKind.FullState : MovementUpdateKind.MotionOnly);
        }
    }

    // Rebuild active tactical legs after an obstacle appears/disappears. Retain
    // each formation slot and strategic TargetPosition; combat owns retargeting.
    // Round-robin prevents low IDs monopolizing the budget on a busy woodline.
    private int RefreshChangedRoutes(Dictionary<int, UnitState> states,
        Dictionary<int, MovementUpdateKind> updates, List<UnitState> moving)
    {
        int requests = 0;
        int budget = Math.Min(16, Math.Max(1, MaxPlansPerTick));
        foreach (var original in moving.OrderBy(u => u.UnitId <= _lastTopologyUnitId).ThenBy(u => u.UnitId))
        {
            if (!_memory.TryGetValue(original.UnitId, out var memory)
                || memory.NavigationRevision == _navigationRevision) continue;
            if (_plansUsed >= budget) break;
            _lastTopologyUnitId = original.UnitId;
            _plansUsed++;
            requests++;
            memory.NavigationRevision = _navigationRevision;
            var unit = states[original.UnitId];
            var path = FromStart(unit.Position, _paths.ComputePath(unit.Position, memory.Goal, unit.AgentRadius));
            // An unreachable destination must not replace the player's order
            // with a new target or oscillate between opposite sides of a wall.
            // Freeze instead of following stale vertices back and forth. The
            // bounded recovery timer can retry, or a new revision can reopen it.
            if (path is not { Length: > 0 })
            {
                memory.NoRoute = true;
                continue;
            }
            var route = GroupRoute.Build(path, _paths, unit.AgentRadius, profileClearance: false);
            _memory[unit.UnitId] = memory with
            {
                Route = route, Lane = 0f, Band = unit.AgentRadius, Progress = 0f,
                PublishedWaypointStart = -1, NoRoute = false,
            };
            Set(states, updates, unit with
            {
                Waypoints = route.Remaining(0f, memory.Goal), WaypointIndex = 0,
                ProgressMark = float.MaxValue,
            }, MovementUpdateKind.FullState);
        }
        return requests;
    }

    private int Recover(Dictionary<int, UnitState> states, Dictionary<int, MovementUpdateKind> updates, List<AlertEvent> alerts)
    {
        int requests = 0;
        foreach (var unit in states.Values.Where(u => u.Behavior is UnitBehavior.Moving or UnitBehavior.AttackMoving).ToList())
        {
            var current = states[unit.UnitId];
            if (_pendingTokens.ContainsKey(current.UnitId) || !_memory.TryGetValue(current.UnitId, out var memory))
                continue;
            float remaining = SimVec3.DistanceXZ(current.Position, memory.Goal) + Math.Max(0f, memory.Route.Length - memory.Progress);
            if (!memory.NoRoute && remaining < current.ProgressMark - ProgressStep)
            {
                states[current.UnitId] = current with { ProgressMark = remaining, StuckTicks = 0 };
                continue;
            }
            int stuck = current.StuckTicks + 1;
            // Sát ô mà bị chặn thì đứng tại chỗ. Ngưỡng phải hẹp hơn nửa spacing (~1 wu) kẻo nhóm dồn về giữa.
            float settleReach = Math.Min(ArrivalTolerance, FormationSpacing * 0.35f);
            if (stuck >= SettleTicks && SimVec3.DistanceXZ(current.Position, memory.Goal) <= settleReach)
            {
                _settled.Add(current.UnitId);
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
                if (_plansUsed >= Math.Max(1, MaxPlansPerTick))
                {
                    states[current.UnitId] = current;
                    continue;
                }
                _plansUsed++;
                requests++;
                // Đang đứng trong ô cây/blocked → thoát trước; không repath vào cùng chỗ kẹt.
                var repathGoal = memory.Goal;
                if (!_paths.IsWalkable(current.Position))
                    repathGoal = _paths.FindNearestReachable(current.Position, 12f);
                else if (!_paths.IsWalkable(repathGoal))
                    repathGoal = _paths.FindNearestReachable(repathGoal, 12f);
                var path = FromStart(current.Position, _paths.ComputePath(current.Position, repathGoal, current.AgentRadius));
                if (path is { Length: > 0 })
                {
                    // Tuyến riêng của một unit: đi giữa tuyến. Bộ đếm kẹt giữ nguyên để vẫn bỏ cuộc khi repath vô ích.
                    var route = GroupRoute.Build(path, _paths, current.AgentRadius);
                    _memory[current.UnitId] = memory with { Goal = repathGoal, Route = route, Lane = 0f, Band = current.AgentRadius, Progress = 0f, PublishedWaypointStart = -1, NoRoute = false };
                    states[current.UnitId] = current with
                    {
                        Waypoints = route.Remaining(0f, repathGoal), WaypointIndex = 0, StuckTicks = stuck,
                        ProgressMark = SimVec3.DistanceXZ(current.Position, repathGoal) + route.Length,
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

    // Lưới unit đứng yên dựng một lần mỗi tick có lệnh: slot search không quét toàn bộ N unit nữa.
    private bool Occupied(Dictionary<int, UnitState> states, SimVec3 point, float radius, HashSet<int> members)
    {
        if (_stationary is null)
        {
            _stationary = new SpatialHashGrid(2f);
            float maxAgent = 0f;
            foreach (var u in states.Values)
                if (u.Behavior is not (UnitBehavior.Moving or UnitBehavior.AttackMoving or UnitBehavior.Dead))
                {
                    _stationary.Insert(u.UnitId, u.Position);
                    maxAgent = MathF.Max(maxAgent, u.AgentRadius);
                }
            _stationaryMaxAgent = maxAgent;
        }
        _stationaryHits.Clear();
        _stationary.QueryRadius(point, radius + _stationaryMaxAgent, _stationaryHits);
        foreach (int id in _stationaryHits)
        {
            if (members.Contains(id) || !states.TryGetValue(id, out var u)
                || u.Behavior is UnitBehavior.Moving or UnitBehavior.AttackMoving or UnitBehavior.Dead)
                continue;
            if (SimVec3.DistanceXZ(u.Position, point) < radius + u.AgentRadius)
                return true;
        }
        return false;
    }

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

    // Đoạn lấy mẫu 0,2 wu có thể lọt qua mép vát trong khi chính bước đầu tiên rơi ra ngoài navmesh;
    // khi đó phải chọn điểm khác, nếu không unit nhắm mãi một điểm mà không bước được.
    private bool Reachable(SimVec3 from, SimVec3 to, float budget)
    {
        if (!SegmentClear(from, to))
            return false;
        float dist = SimVec3.DistanceXZ(from, to);
        if (dist <= budget)
            return true;
        float t = budget / dist;
        return SegmentClear(from, new SimVec3(from.X + (to.X - from.X) * t, from.Y, from.Z + (to.Z - from.Z) * t));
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

    // Path service bỏ điểm xuất phát; tuyến phải bắt đầu đúng chỗ unit đứng để tiến độ chiếu lên tuyến
    // không nhảy sang đoạn sau góc tường mà unit chưa nhìn thấy.
    private static SimVec3[]? FromStart(SimVec3 start, SimVec3[]? path) =>
        path is { Length: > 0 } && SimVec3.DistanceXZ(path[0], start) > 1e-3f ? path.Prepend(start).ToArray() : path;

    private static UnitState ClearRoute(UnitState unit) =>
        unit with { Waypoints = Array.Empty<SimVec3>(), WaypointIndex = 0, StuckTicks = 0, ProgressMark = float.MaxValue };

    private static void Set(Dictionary<int, UnitState> states, Dictionary<int, MovementUpdateKind> updates, UnitState unit, MovementUpdateKind kind)
    {
        states[unit.UnitId] = unit;
        if (!updates.TryGetValue(unit.UnitId, out var existing) || existing == MovementUpdateKind.MotionOnly)
            updates[unit.UnitId] = kind;
    }

    private void PruneMemory(Dictionary<int, UnitState> states)
    {
        _settled.RemoveWhere(id => !states.TryGetValue(id, out var unit) || unit.Behavior != UnitBehavior.Idle);
        foreach (int id in _memory.Keys.Where(id => !states.TryGetValue(id, out var unit) || unit.Behavior is not (UnitBehavior.Moving or UnitBehavior.AttackMoving)).ToList())
            _memory.Remove(id);
    }

    // Waypoints: phần tuyến còn lại đã tính trong Propose (null khi unit không có memory) — Separate dùng lại, không tính lần hai.
    private readonly record struct Proposal(int Id, SimVec3 Position, float Facing, int Index, bool Arrived, bool Narrow, SimVec3[]? Waypoints = null);

    private sealed record MoveMemory(SimVec3 Destination, SimVec3 Goal, GroupRoute Route, float Lane, float Band, float GroupSpeed, float StartProgress)
    {
        public float Progress { get; set; } = StartProgress;
        public int Ticks { get; set; }
        public int PublishedWaypointStart { get; set; } = -1;
        public long NavigationRevision { get; set; }
        public bool NoRoute { get; set; }
    }
}

using DeChe.Core.Commands;
using DeChe.Core.Models;
using DeChe.Core.Systems;

namespace DeChe.Core.Simulation;

public class WorldSimulation
{
    // Bước thời gian mô phỏng cố định; tốc độ game chỉ đổi nhịp gọi tick theo thời gian thực.
    public const float TickSeconds = 0.05f;
    private const float ArrivalEpsilon = 1e-3f;

    // Di chuyển nhóm và tránh nhau.
    private const float GridCellSize = 2f;
    private const float GridMargin = 1f;            // ≥ quãng đi tối đa một tick + lực đẩy tối đa
    private const float SlotGap = 0.05f;
    private const float FallbackTolerance = 0.5f;
    private const float AvoidLookahead = 0.6f;
    private const float SidestepWeight = 0.8f;
    private const float MaxPushPerTick = 0.25f;
    private const float ParallelPathSpread = 1.5f;
    private const float WaypointAcceptRadius = 0.3f;   // chỉ cho waypoint trung gian; đích cuối vẫn phải tới đúng
    private const float CollinearSine = 0.02f;          // ~1°: bỏ điểm gãy mà navmesh chèn khi cắt cạnh polygon

    // Phát hiện kẹt (tick). Repath tối đa mỗi RepathTicks, nên không bao giờ gọi pathfinding mỗi tick.
    private const float ProgressStep = 0.25f;
    private const float CrowdArriveDistance = 1.5f;
    public const int CrowdArriveTicks = 20;
    public const int RepathTicks = 40;
    public const int GiveUpTicks = 100;

    private readonly IPathService _paths;
    private readonly SortedSet<int> _dirtyUnits = new();
    private readonly SortedSet<int> _movedUnits = new();
    private readonly List<AlertEvent> _pendingAlerts = new();
    private readonly SpatialHashGrid _grid = new(GridCellSize);
    private readonly List<int> _neighbors = new();
    private float _maxAgentRadius;
    private int _nextEntityId = 1;

    public int CurrentTick { get; private set; }
    public int PathRequests { get; private set; }

    // SortedDictionary để thứ tự duyệt cố định theo id (determinism).
    public SortedDictionary<int, UnitState> Units { get; } = new();
    public SortedDictionary<int, BuildingState> Buildings { get; } = new();
    public SortedDictionary<int, ResourceNodeState> Resources { get; } = new();
    public SortedDictionary<int, Stockpile> Stockpiles { get; } = new();
    public SortedDictionary<int, TechTreeState> TechTrees { get; } = new();
    public List<FogOfWarState> FogStates { get; } = new();
    public WinConditionConfig WinConfig { get; }

    public WorldSimulation(IPathService paths, WinConditionConfig? winConfig = null)
    {
        _paths = paths;
        WinConfig = winConfig ?? new WinConditionConfig();
    }

    public int SpawnUnit(UnitState template)
    {
        int id = _nextEntityId++;
        var pos = template.Position with { Y = _paths.SampleHeight(template.Position.X, template.Position.Z) };
        Units[id] = template with
        {
            UnitId = id,
            Position = pos,
            TargetPosition = pos,
            Behavior = UnitBehavior.Idle,
            Waypoints = Array.Empty<SimVec3>(),
            WaypointIndex = 0,
            StuckTicks = 0,
            ProgressMark = float.MaxValue,
        };
        _dirtyUnits.Add(id);
        return id;
    }

    public void ReportAlert(AlertEvent alert) => _pendingAlerts.Add(alert);

    public SimulationDiff ProcessTick(IReadOnlyList<IGameCommand> commands, float gameSpeedMultiplier)
    {
        CurrentTick++;
        RebuildGrid();

        foreach (var command in commands)
            ApplyCommand(command);

        ProcessMovement();

        var diff = new SimulationDiff
        {
            Tick = CurrentTick,
            GameSpeedMultiplier = gameSpeedMultiplier,
            UpdatedUnits = _dirtyUnits.Where(Units.ContainsKey).Select(id => Units[id]).ToList(),
            MovedUnits = _movedUnits
                .Where(id => !_dirtyUnits.Contains(id) && Units.ContainsKey(id))
                .Select(id => new UnitMotion(id, Units[id].Position, Units[id].FacingY))
                .ToList(),
            Alerts = new List<AlertEvent>(_pendingAlerts),
        };
        _dirtyUnits.Clear();
        _movedUnits.Clear();
        _pendingAlerts.Clear();
        return diff;
    }

    private void ApplyCommand(IGameCommand command)
    {
        switch (command)
        {
            case MoveCommand move:
                IssueGroupMove(OwnedUnits(move.PlayerId, move.UnitIds).ToList(), move.Destination);
                break;
            case StopCommand stop:
                foreach (var unit in OwnedUnits(stop.PlayerId, stop.UnitIds))
                    SetUnit(ClearPath(unit) with { Behavior = UnitBehavior.Idle });
                break;
            case HoldPositionCommand hold:
                foreach (var unit in OwnedUnits(hold.PlayerId, hold.UnitIds))
                    SetUnit(ClearPath(unit) with { Behavior = UnitBehavior.HoldPosition });
                break;
        }
    }

    private IEnumerable<UnitState> OwnedUnits(int playerId, int[] unitIds)
    {
        foreach (int id in unitIds.Distinct().Order())
        {
            if (Units.TryGetValue(id, out var unit) && unit.PlayerId == playerId && unit.Behavior != UnitBehavior.Dead)
                yield return unit;
        }
    }

    private void IssueGroupMove(List<UnitState> units, SimVec3 destination)
    {
        if (units.Count == 0)
            return;

        SimVec3[] targets;
        if (units.Count == 1)
        {
            targets = new[] { destination };
        }
        else
        {
            float spacing = 2f * units.Max(u => u.AgentRadius) + SlotGap;
            var group = units.Select(u => u.UnitId).ToHashSet();
            targets = DestinationPlanner.Assign(
                units.Select(u => u.Position).ToList(), destination, spacing,
                slot => _paths.IsWalkable(slot) && !OccupiedByOthers(slot, spacing * 0.5f, group));
        }

        // Một path cho cả nhóm, rồi giữ khoảng cách đội khi vòng vật cản.
        // Path riêng từng unit đều chui qua cùng một đỉnh góc nên nhóm xếp hàng dù hai bên còn trống.
        SimVec3[]? basePath = null;
        var centroid = SimVec3.Zero;
        if (units.Count >= 2 && _paths.IsWalkable(destination))
        {
            float cx = 0f, cz = 0f;
            foreach (var unit in units)
            {
                cx += unit.Position.X;
                cz += unit.Position.Z;
            }
            centroid = new SimVec3(cx / units.Count, units[0].Position.Y, cz / units.Count);
            PathRequests++;
            basePath = ComputePath(centroid, destination, units.Max(u => u.AgentRadius));
        }

        int firstFailed = -1;
        bool noPath = false;
        for (int i = 0; i < units.Count; i++)
        {
            var unit = units[i];
            MoveResult result;
            var offset = new SimVec3(unit.Position.X - centroid.X, 0f, unit.Position.Z - centroid.Z);
            var parallel = basePath is null ? null : ParallelPath(unit.Position, centroid, basePath, offset, targets[i]);
            if (parallel is null)
            {
                result = IssueMove(unit, targets[i]);
            }
            else
            {
                var end = parallel[^1];
                SetUnit(unit with
                {
                    Waypoints = parallel,
                    WaypointIndex = 0,
                    TargetPosition = end,
                    Behavior = UnitBehavior.Moving,
                    StuckTicks = 0,
                    ProgressMark = float.MaxValue,
                });
                float fromSlot = SimVec3.DistanceXZ(end, targets[i]);
                float fromClick = SimVec3.DistanceXZ(end, destination);
                result = fromSlot <= FallbackTolerance || fromClick <= DestinationPlanner.MaxRadius + FallbackTolerance
                    ? MoveResult.Ok
                    : MoveResult.FellBack;
            }
            if (result == MoveResult.Ok)
                continue;
            noPath |= result == MoveResult.NoPath;
            if (firstFailed < 0)
                firstFailed = unit.UnitId;
        }

        // Một alert cho cả lệnh, không phải một alert cho mỗi unit.
        if (firstFailed >= 0)
        {
            _pendingAlerts.Add(new AlertEvent
            {
                Type = AlertEventType.PathBlocked,
                WorldPosition = destination,
                EntityId = firstFailed,
                Message = noPath ? "Không tìm được đường đi" : "Đích không tới được, quân đi tới điểm gần nhất",
            });
        }
    }

    private enum MoveResult { Ok, FellBack, NoPath }

    // Req 3.6: lệnh mới thay path cũ ngay trong tick nhận lệnh.
    private MoveResult IssueMove(UnitState unit, SimVec3 target)
    {
        PathRequests++;
        var goal = _paths.IsWalkable(target) ? target : _paths.FindNearestReachable(target);
        var path = ComputePath(unit.Position, goal, unit.AgentRadius);
        if (path is null)
        {
            SetUnit(ClearPath(unit) with { Behavior = UnitBehavior.Idle, TargetPosition = unit.Position });
            return MoveResult.NoPath;
        }

        var end = path[^1];
        SetUnit(unit with
        {
            Waypoints = path,
            WaypointIndex = 0,
            TargetPosition = end,
            Behavior = UnitBehavior.Moving,
            StuckTicks = 0,
            ProgressMark = float.MaxValue,
        });
        return SimVec3.DistanceXZ(end, target) <= FallbackTolerance ? MoveResult.Ok : MoveResult.FellBack;
    }

    // Waypoint trung gian giữ offset trong hệ trục của path, nên đội hình xoay theo khúc cua.
    // Nếu offset phía trong cua rơi vào tường, tiến thêm sau góc rồi mới bung ra.
    private SimVec3[]? ParallelPath(
        SimVec3 start, SimVec3 baseStart, SimVec3[] basePath, SimVec3 offset, SimVec3 slot)
    {
        var result = new List<SimVec3>(basePath.Length);
        var prev = start;
        var firstDelta = basePath[0] - baseStart;
        float firstLength = firstDelta.LengthXZ();
        if (firstLength < 1e-3f)
            return null;
        float firstX = firstDelta.X / firstLength, firstZ = firstDelta.Z / firstLength;
        float firstRightX = firstZ, firstRightZ = -firstX;
        float longitudinal = offset.X * firstX + offset.Z * firstZ;
        float lateral = (offset.X * firstRightX + offset.Z * firstRightZ) * ParallelPathSpread;

        for (int i = 0; i < basePath.Length; i++)
        {
            var anchor = basePath[i];
            SimVec3 desired;
            float tangentX = firstX, tangentZ = firstZ;
            if (i == basePath.Length - 1)
            {
                desired = slot;
            }
            else
            {
                var nextDelta = basePath[i + 1] - anchor;
                float nextLength = nextDelta.LengthXZ();
                if (nextLength > 1e-3f)
                {
                    tangentX = nextDelta.X / nextLength;
                    tangentZ = nextDelta.Z / nextLength;
                }
                float rightX = tangentZ, rightZ = -tangentX;
                desired = new SimVec3(
                    anchor.X + tangentX * longitudinal + rightX * lateral,
                    anchor.Y,
                    anchor.Z + tangentZ * longitudinal + rightZ * lateral);

                if (!_paths.IsWalkable(desired))
                {
                    // Đi qua đầu vật cản trước khi bung offset phía trong cua.
                    float clearance = MathF.Abs(lateral) + 0.75f;
                    desired = new SimVec3(
                        desired.X + tangentX * clearance,
                        anchor.Y,
                        desired.Z + tangentZ * clearance);
                }
            }
            var placed = Fit(anchor, desired);
            if (!SegmentClear(prev, placed))
            {
                if (SimVec3.DistanceXZ(prev, anchor) >= 0.05f && SegmentClear(prev, anchor))
                {
                    result.Add(anchor);
                    prev = anchor;
                    placed = Fit(anchor, desired);
                }
                if (!SegmentClear(prev, placed))
                    return null;
            }
            if (SimVec3.DistanceXZ(prev, placed) < 0.05f)
                continue;
            result.Add(placed);
            prev = placed;
        }
        return result.Count > 0 ? result.ToArray() : null;
    }

    private SimVec3 Fit(SimVec3 anchor, SimVec3 desired)
    {
        if (_paths.IsWalkable(desired))
            return desired with { Y = anchor.Y };
        var nearest = _paths.FindNearestReachable(desired) with { Y = anchor.Y };
        if (_paths.IsWalkable(nearest)
            && SimVec3.DistanceXZ(nearest, anchor) <= SimVec3.DistanceXZ(desired, anchor) + 0.1f)
            return nearest;
        return anchor;
    }

    private bool SegmentClear(SimVec3 a, SimVec3 b)
    {
        float dist = SimVec3.DistanceXZ(a, b);
        int steps = Math.Max(1, (int)MathF.Ceiling(dist / 0.5f));
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            var p = new SimVec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
            if (!_paths.IsWalkable(p))
                return false;
        }
        return true;
    }

    private SimVec3[]? ComputePath(SimVec3 start, SimVec3 goal, float agentRadius)
    {
        var raw = _paths.ComputePath(start, goal, agentRadius);
        return raw is { Length: > 0 } ? SimplifyPath(start, raw, SegmentClear) : null;
    }

    // Bỏ điểm trùng và điểm gần thẳng hàng (kể cả điểm trùng vị trí xuất phát); luôn giữ điểm cuối.
    // Không bỏ điểm nếu đoạn cắt qua nó đi vào tường.
    public static SimVec3[] SimplifyPath(SimVec3 start, SimVec3[] path, Func<SimVec3, SimVec3, bool>? segmentClear = null)
    {
        var kept = new List<SimVec3>(path.Length);
        var prev = start;
        for (int i = 0; i < path.Length - 1; i++)
        {
            var p = path[i];
            var next = path[i + 1];
            float ax = p.X - prev.X, az = p.Z - prev.Z;
            float bx = next.X - p.X, bz = next.Z - p.Z;
            float la = MathF.Sqrt(ax * ax + az * az), lb = MathF.Sqrt(bx * bx + bz * bz);
            if (la < 1e-3f || lb < 1e-3f)
                continue;
            float sine = MathF.Abs(ax * bz - az * bx) / (la * lb);
            bool forward = ax * bx + az * bz > 0f;
            if (forward && sine < CollinearSine && (segmentClear is null || segmentClear(prev, next)))
                continue;
            kept.Add(p);
            prev = p;
        }
        kept.Add(path[^1]);
        return kept.ToArray();
    }

    private bool OccupiedByOthers(SimVec3 point, float radius, HashSet<int> group)
    {
        _grid.QueryRadius(point, radius + _maxAgentRadius, _neighbors);
        foreach (int id in _neighbors)
        {
            if (group.Contains(id) || !Units.TryGetValue(id, out var other))
                continue;
            if (other.Behavior is UnitBehavior.Moving or UnitBehavior.Dead)
                continue;
            if (SimVec3.DistanceXZ(other.Position, point) < radius + other.AgentRadius)
                return true;
        }
        return false;
    }

    private void RebuildGrid()
    {
        _grid.Clear();
        _maxAgentRadius = 0f;
        foreach (var (id, unit) in Units)
        {
            if (unit.Behavior == UnitBehavior.Dead)
                continue;
            _grid.Insert(id, unit.Position);
            _maxAgentRadius = MathF.Max(_maxAgentRadius, unit.AgentRadius);
        }
    }

    private void ProcessMovement()
    {
        var movers = Units.Values.Where(u => u.Behavior == UnitBehavior.Moving).Select(u => u.UnitId).ToList();
        foreach (int id in movers)
            StepUnit(Units[id]);

        Separate();

        foreach (int id in movers)
        {
            if (Units.TryGetValue(id, out var unit) && unit.Behavior == UnitBehavior.Moving)
                UpdateProgress(unit);
        }
    }

    private void StepUnit(UnitState unit)
    {
        float budget = unit.Speed * TickSeconds;
        var pos = unit.Position;
        float facing = unit.FacingY;
        int index = unit.WaypointIndex;

        if (index < unit.Waypoints.Length)
        {
            var delta = unit.Waypoints[index] - pos;
            float dist = delta.LengthXZ();
            if (dist > 1e-5f)
            {
                float dirX = delta.X / dist, dirZ = delta.Z / dist;
                var (sideX, sideZ) = Sidestep(unit, dirX, dirZ);
                TrySteer(ref pos, ref facing, ref budget, dirX, dirZ, sideX, sideZ, dist);
            }
        }

        while (budget > 0f && index < unit.Waypoints.Length)
        {
            var waypoint = unit.Waypoints[index];
            var delta = waypoint - pos;
            float dist = delta.LengthXZ();
            if (dist > 1e-5f)
                facing = MathF.Atan2(delta.X, delta.Z);

            bool intermediate = index < unit.Waypoints.Length - 1;
            // Đã vào khoảng trống cạnh góc: không quay lại chạm đúng đỉnh nếu nhìn thấy waypoint sau.
            if (intermediate && dist <= 1.2f && SegmentClear(pos, unit.Waypoints[index + 1]))
            {
                index++;
                continue;
            }
            if (intermediate && dist <= WaypointAcceptRadius)
            {
                index++;
                continue;
            }
            if (dist <= budget + ArrivalEpsilon)
            {
                if (!TryProject(ref pos, waypoint))
                    break;
                budget -= dist;
                index++;
            }
            else
            {
                float t = budget / dist;
                var step = new SimVec3(pos.X + delta.X * t, pos.Y, pos.Z + delta.Z * t);
                var saved = pos;
                bool advanced = TryProject(ref pos, step) && SimVec3.DistanceXZ(pos, waypoint) < dist - 1e-3f;
                if (!advanced)
                {
                    pos = saved;
                    var next = intermediate ? unit.Waypoints[index + 1] : waypoint;
                    if (TryEscape(ref pos, waypoint) || (intermediate && TryEscape(ref pos, next)))
                    {
                        budget = 0f;
                        break;
                    }
                    if (intermediate && dist <= 1.25f && SegmentClear(pos, next))
                    {
                        index++;
                        continue;
                    }
                    break;
                }
                budget = 0f;
            }
        }

        pos = pos with { Y = _paths.SampleHeight(pos.X, pos.Z) };
        var moved = unit with { Position = pos, FacingY = facing, WaypointIndex = index };
        if (index >= unit.Waypoints.Length)
        {
            SetUnit(Arrive(moved));
        }
        else
        {
            Units[unit.UnitId] = moved;
            _movedUnits.Add(unit.UnitId);
        }
    }

    // Né unit đứng chắn phía trước sang phía trống hơn; thẳng hàng thì né phải.
    // Hai unit đi ngược chiều cùng né về bên phải của mình nên luôn tách ra, không khóa nhau.
    // Unit cùng chiều không né ở đây: nhóm đã được tách thành path song song lúc nhận lệnh.
    private (float X, float Z) Sidestep(UnitState unit, float dirX, float dirZ)
    {
        float rightX = dirZ, rightZ = -dirX;
        float reach = unit.AgentRadius + _maxAgentRadius + AvoidLookahead;
        _grid.QueryRadius(unit.Position, reach + GridMargin, _neighbors);

        float sx = 0f, sz = 0f;
        foreach (int id in _neighbors)
        {
            if (id == unit.UnitId || !Units.TryGetValue(id, out var other) || other.Behavior == UnitBehavior.Dead)
                continue;
            float ox = other.Position.X - unit.Position.X, oz = other.Position.Z - unit.Position.Z;
            float d = MathF.Sqrt(ox * ox + oz * oz);
            float limit = unit.AgentRadius + other.AgentRadius + AvoidLookahead;
            if (d >= limit || d < 1e-5f)
                continue;
            if (ox * dirX + oz * dirZ <= 0f)
                continue;
            float lateral = ox * rightX + oz * rightZ;
            if (MathF.Abs(lateral) >= unit.AgentRadius + other.AgentRadius)
                continue;
            if (other.Behavior == UnitBehavior.Moving
                && MathF.Sin(other.FacingY) * dirX + MathF.Cos(other.FacingY) * dirZ > 0.5f)
                continue;

            float sign = lateral > 0.05f ? -1f : 1f;
            float w = SidestepWeight * (1f - d / limit);
            sx += rightX * sign * w;
            sz += rightZ * sign * w;
        }
        return (sx, sz);
    }

    // Khi bước thẳng bị góc tường chặn, thử 8 hướng ngắn và lấy hướng lại gần đích hơn.
    private bool TryEscape(ref SimVec3 pos, SimVec3 goal)
    {
        var best = pos;
        float bestDist = SimVec3.DistanceXZ(pos, goal);
        bool found = false;
        foreach (float radius in new[] { 0.5f, 1.1f })
        for (int k = 0; k < 8; k++)
        {
            float angle = k * MathF.PI / 4f;
            var candidate = new SimVec3(pos.X + MathF.Cos(angle) * radius, pos.Y, pos.Z + MathF.Sin(angle) * radius);
            if (!_paths.IsWalkable(candidate))
                continue;
            float d = SimVec3.DistanceXZ(candidate, goal);
            if (d >= bestDist - 0.02f)
                continue;
            bestDist = d;
            best = candidate;
            found = true;
        }
        if (!found)
            return false;
        pos = best;
        return true;
    }

    // Bước lệch khỏi mép navmesh thì kéo lại. Lệch quá 0,35 wu là đang cắt tường, bỏ bước đó.
    private bool TryProject(ref SimVec3 pos, SimVec3 candidate)
    {
        if (_paths.IsWalkable(candidate))
        {
            pos = candidate;
            return true;
        }
        var snapped = _paths.FindNearestReachable(candidate);
        if (SimVec3.DistanceXZ(snapped, candidate) > 0.35f || !_paths.IsWalkable(snapped))
            return false;
        pos = snapped;
        return true;
    }

    private bool TrySteer(ref SimVec3 pos, ref float facing, ref float budget, float dirX, float dirZ, float sideX, float sideZ, float dist)
    {
        if ((sideX == 0f && sideZ == 0f) || budget <= 0f)
            return false;
        float sx = dirX + sideX, sz = dirZ + sideZ;
        float len = MathF.Sqrt(sx * sx + sz * sz);
        if (len < 1e-5f)
            return false;
        float step = MathF.Min(budget, dist);
        var candidate = new SimVec3(pos.X + sx / len * step, pos.Y, pos.Z + sz / len * step);
        if (!TryProject(ref pos, candidate))
            return false;
        facing = MathF.Atan2(sx, sz);
        budget = 0f;
        return true;
    }

    // Tách các cặp unit chồng nhau. Hold position không bị đẩy; unit đứng yên nhường nhiều hơn unit đang đi.
    private void Separate()
    {
        var pushes = new SortedDictionary<int, (float X, float Z)>();
        foreach (var (id, a) in Units)
        {
            if (a.Behavior == UnitBehavior.Dead)
                continue;
            _grid.QueryRadius(a.Position, a.AgentRadius + _maxAgentRadius + GridMargin, _neighbors);
            foreach (int otherId in _neighbors)
            {
                if (otherId <= id || !Units.TryGetValue(otherId, out var b) || b.Behavior == UnitBehavior.Dead)
                    continue;
                float wa = Mobility(a), wb = Mobility(b);
                if (wa + wb <= 0f)
                    continue;
                float ox = b.Position.X - a.Position.X, oz = b.Position.Z - a.Position.Z;
                float d = MathF.Sqrt(ox * ox + oz * oz);
                float overlap = a.AgentRadius + b.AgentRadius - d;
                if (overlap <= 0f)
                    continue;
                float nx = 1f, nz = 0f;
                if (d > 1e-5f)
                {
                    nx = ox / d;
                    nz = oz / d;
                }
                float shareA = overlap * wa / (wa + wb), shareB = overlap * wb / (wa + wb);
                AddPush(pushes, id, -nx * shareA, -nz * shareA);
                AddPush(pushes, otherId, nx * shareB, nz * shareB);
            }
        }

        foreach (var (id, (px, pz)) in pushes)
        {
            var unit = Units[id];
            float len = MathF.Sqrt(px * px + pz * pz);
            if (len < 1e-5f)
                continue;
            float scale = MathF.Min(1f, MaxPushPerTick / len);
            float x = unit.Position.X + px * scale, z = unit.Position.Z + pz * scale;
            var candidate = new SimVec3(x, _paths.SampleHeight(x, z), z);
            if (!_paths.IsWalkable(candidate))
                continue;
            Units[id] = unit with { Position = candidate };
            _movedUnits.Add(id);
        }
    }

    private static float Mobility(UnitState unit) => unit.Behavior switch
    {
        UnitBehavior.HoldPosition => 0f,
        UnitBehavior.Idle => 1f,
        _ => 0.5f,
    };

    private static void AddPush(SortedDictionary<int, (float X, float Z)> pushes, int id, float x, float z)
    {
        pushes.TryGetValue(id, out var p);
        pushes[id] = (p.X + x, p.Z + z);
    }

    private void UpdateProgress(UnitState unit)
    {
        float remaining = RemainingDistance(unit);
        if (remaining < unit.ProgressMark - ProgressStep)
        {
            Units[unit.UnitId] = unit with { ProgressMark = remaining, StuckTicks = 0 };
            return;
        }

        int stuck = unit.StuckTicks + 1;
        bool onLastLeg = unit.WaypointIndex == unit.Waypoints.Length - 1;
        if (stuck >= CrowdArriveTicks && onLastLeg && remaining <= CrowdArriveDistance)
        {
            // Đích bị đám đông chiếm: dừng ở mép đám đông thay vì chen mãi.
            SetUnit(Arrive(unit));
        }
        else if (stuck >= GiveUpTicks)
        {
            SetUnit(Arrive(unit));
            _pendingAlerts.Add(new AlertEvent
            {
                Type = AlertEventType.PathBlocked,
                WorldPosition = unit.TargetPosition,
                EntityId = unit.UnitId,
                Message = "Quân bị kẹt, đã dừng lại",
            });
        }
        else if (stuck % RepathTicks == 0)
        {
            PathRequests++;
            var path = ComputePath(unit.Position, unit.TargetPosition, unit.AgentRadius);
            Units[unit.UnitId] = path is not null
                ? unit with { Waypoints = path, WaypointIndex = 0, StuckTicks = stuck }
                : unit with { StuckTicks = stuck };
        }
        else
        {
            Units[unit.UnitId] = unit with { StuckTicks = stuck };
        }
    }

    private static float RemainingDistance(UnitState unit)
    {
        if (unit.WaypointIndex >= unit.Waypoints.Length)
            return 0f;
        float total = SimVec3.DistanceXZ(unit.Position, unit.Waypoints[unit.WaypointIndex]);
        for (int i = unit.WaypointIndex + 1; i < unit.Waypoints.Length; i++)
            total += SimVec3.DistanceXZ(unit.Waypoints[i - 1], unit.Waypoints[i]);
        return total;
    }

    private static UnitState Arrive(UnitState unit) =>
        ClearPath(unit) with { Behavior = UnitBehavior.Idle };

    private static UnitState ClearPath(UnitState unit) =>
        unit with { Waypoints = Array.Empty<SimVec3>(), WaypointIndex = 0, StuckTicks = 0, ProgressMark = float.MaxValue };

    private void SetUnit(UnitState unit)
    {
        Units[unit.UnitId] = unit;
        _dirtyUnits.Add(unit.UnitId);
    }

    // FNV-1a trên dữ liệu có ý nghĩa gameplay; không dùng HashCode vì bị random theo process.
    public ulong ComputeStateHash()
    {
        ulong hash = 14695981039346656037UL;
        void Mix(int value)
        {
            unchecked
            {
                for (int i = 0; i < 4; i++)
                {
                    hash ^= (byte)(value >> (i * 8));
                    hash *= 1099511628211UL;
                }
            }
        }
        void MixFloat(float value) => Mix(BitConverter.SingleToInt32Bits(value));

        Mix(CurrentTick);
        foreach (var u in Units.Values)
        {
            Mix(u.UnitId);
            Mix(u.PlayerId);
            MixFloat(u.Position.X);
            MixFloat(u.Position.Y);
            MixFloat(u.Position.Z);
            MixFloat(u.FacingY);
            Mix(u.WaypointIndex);
            Mix(u.Waypoints.Length);
            Mix(u.StuckTicks);
            Mix((int)u.Behavior);
            Mix(u.CurrentHp);
        }
        return hash;
    }
}

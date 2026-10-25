using DeChe.Core.Commands;
using DeChe.Core.Models;
using DeChe.Core.Systems;

namespace DeChe.Core.Simulation;

public class WorldSimulation
{
    // Bước thời gian mô phỏng cố định; tốc độ game chỉ đổi nhịp gọi tick theo thời gian thực.
    public const float TickSeconds = 0.05f;
    private const float ArrivalEpsilon = 1e-3f;

    private readonly IPathService _paths;
    private readonly SortedSet<int> _dirtyUnits = new();
    private readonly SortedSet<int> _movedUnits = new();
    private readonly List<AlertEvent> _pendingAlerts = new();
    private int _nextEntityId = 1;

    public int CurrentTick { get; private set; }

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
        };
        _dirtyUnits.Add(id);
        return id;
    }

    public void ReportAlert(AlertEvent alert) => _pendingAlerts.Add(alert);

    public SimulationDiff ProcessTick(IReadOnlyList<IGameCommand> commands, float gameSpeedMultiplier)
    {
        CurrentTick++;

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
                foreach (var unit in OwnedUnits(move.PlayerId, move.UnitIds))
                    IssueMove(unit, move.Destination);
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

    private void IssueMove(UnitState unit, SimVec3 destination)
    {
        var target = _paths.IsWalkable(destination) ? destination : _paths.FindNearestReachable(destination);
        var path = _paths.ComputePath(unit.Position, target, unit.AgentRadius);
        if (path is null || path.Length == 0)
        {
            _pendingAlerts.Add(new AlertEvent
            {
                Type = AlertEventType.PathBlocked,
                WorldPosition = destination,
                EntityId = unit.UnitId,
                Message = "Không tìm được đường đi",
            });
            return;
        }

        SetUnit(unit with
        {
            Waypoints = path,
            WaypointIndex = 0,
            TargetPosition = target,
            Behavior = UnitBehavior.Moving,
        });
    }

    private void ProcessMovement()
    {
        foreach (var unit in Units.Values.Where(u => u.Behavior == UnitBehavior.Moving).ToList())
        {
            float budget = unit.Speed * TickSeconds;
            var pos = unit.Position;
            float facing = unit.FacingY;
            int index = unit.WaypointIndex;

            while (budget > 0f && index < unit.Waypoints.Length)
            {
                var waypoint = unit.Waypoints[index];
                var delta = waypoint - pos;
                float dist = delta.LengthXZ();
                if (dist > 1e-5f)
                    facing = MathF.Atan2(delta.X, delta.Z);

                if (dist <= budget + ArrivalEpsilon)
                {
                    pos = waypoint;
                    budget -= dist;
                    index++;
                }
                else
                {
                    float t = budget / dist;
                    pos = new SimVec3(pos.X + delta.X * t, pos.Y, pos.Z + delta.Z * t);
                    budget = 0f;
                }
            }

            pos = pos with { Y = _paths.SampleHeight(pos.X, pos.Z) };
            bool arrived = index >= unit.Waypoints.Length;
            var moved = unit with { Position = pos, FacingY = facing, WaypointIndex = index };
            if (arrived)
            {
                SetUnit(ClearPath(moved) with { Behavior = UnitBehavior.Idle });
            }
            else
            {
                Units[unit.UnitId] = moved;
                _movedUnits.Add(unit.UnitId);
            }
        }
    }

    private static UnitState ClearPath(UnitState unit) =>
        unit with { Waypoints = Array.Empty<SimVec3>(), WaypointIndex = 0 };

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
            Mix((int)u.Behavior);
            Mix(u.CurrentHp);
        }
        return hash;
    }
}

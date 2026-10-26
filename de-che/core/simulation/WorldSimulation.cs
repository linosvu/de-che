using DeChe.Core.Commands;
using DeChe.Core.Models;
using DeChe.Core.Movement;
using DeChe.Core.Systems;

namespace DeChe.Core.Simulation;

public class WorldSimulation
{
    public const float TickSeconds = 0.05f;

    private readonly IMovementAlgorithm _movement;
    private readonly SortedSet<int> _dirtyUnits = new();
    private readonly SortedSet<int> _movedUnits = new();
    private readonly List<AlertEvent> _pendingAlerts = new();
    private int _nextEntityId = 1;

    public int CurrentTick { get; private set; }
    public int PathRequests { get; private set; }
    public SortedDictionary<int, UnitState> Units { get; } = new();
    public SortedDictionary<int, BuildingState> Buildings { get; } = new();
    public SortedDictionary<int, ResourceNodeState> Resources { get; } = new();
    public SortedDictionary<int, Stockpile> Stockpiles { get; } = new();
    public SortedDictionary<int, TechTreeState> TechTrees { get; } = new();
    public List<FogOfWarState> FogStates { get; } = new();
    public WinConditionConfig WinConfig { get; }

    public WorldSimulation(IMovementAlgorithm movement, WinConditionConfig? winConfig = null)
    {
        _movement = movement;
        WinConfig = winConfig ?? new WinConditionConfig();
    }

    public WorldSimulation(IPathService paths, WinConditionConfig? winConfig = null)
        : this(new DefaultMovementAlgorithm(paths), winConfig) { }

    public int SpawnUnit(UnitState template)
    {
        int id = _nextEntityId++;
        var prepared = _movement.PrepareSpawn(template) with
        {
            UnitId = id,
            Waypoints = Array.Empty<SimVec3>(),
            WaypointIndex = 0,
            StuckTicks = 0,
            ProgressMark = float.MaxValue,
        };
        Units[id] = prepared;
        _dirtyUnits.Add(id);
        return id;
    }

    public void ReportAlert(AlertEvent alert) => _pendingAlerts.Add(alert);

    public SimulationDiff ProcessTick(IReadOnlyList<IGameCommand> commands, float gameSpeedMultiplier)
    {
        CurrentTick++;
        var directives = new List<MovementDirective>();
        foreach (var command in commands)
            AddDirective(command, directives);

        var result = _movement.Advance(new MovementTickInput(Units.Values.ToList(), directives));
        PathRequests += result.PathRequests;
        foreach (var update in result.Updates)
        {
            Units[update.State.UnitId] = update.State;
            if (update.Kind == MovementUpdateKind.FullState)
                _dirtyUnits.Add(update.State.UnitId);
            else
                _movedUnits.Add(update.State.UnitId);
        }
        _pendingAlerts.AddRange(result.Alerts);

        var diff = new SimulationDiff
        {
            Tick = CurrentTick,
            GameSpeedMultiplier = gameSpeedMultiplier,
            UpdatedUnits = _dirtyUnits.Where(Units.ContainsKey).Select(id => Units[id]).ToList(),
            MovedUnits = _movedUnits.Where(id => !_dirtyUnits.Contains(id) && Units.ContainsKey(id))
                .Select(id => new UnitMotion(id, Units[id].Position, Units[id].FacingY)).ToList(),
            Alerts = new List<AlertEvent>(_pendingAlerts),
        };
        _dirtyUnits.Clear();
        _movedUnits.Clear();
        _pendingAlerts.Clear();
        return diff;
    }

    private void AddDirective(IGameCommand command, List<MovementDirective> directives)
    {
        switch (command)
        {
            case MoveCommand move:
                AddOwned(move.PlayerId, move.UnitIds, ids => directives.Add(new MoveUnits(ids, move.Destination)));
                break;
            case StopCommand stop:
                AddOwned(stop.PlayerId, stop.UnitIds, ids => directives.Add(new StopUnits(ids, UnitBehavior.Idle)));
                break;
            case HoldPositionCommand hold:
                AddOwned(hold.PlayerId, hold.UnitIds, ids => directives.Add(new StopUnits(ids, UnitBehavior.HoldPosition)));
                break;
        }
    }

    private void AddOwned(int playerId, int[] ids, Action<int[]> add)
    {
        var owned = ids.Distinct().Order().Where(id =>
            Units.TryGetValue(id, out var unit) && unit.PlayerId == playerId && unit.Behavior != UnitBehavior.Dead).ToArray();
        if (owned.Length > 0)
            add(owned);
    }

    public ulong ComputeStateHash()
    {
        ulong hash = 14695981039346656037UL;
        void Mix(int value) { unchecked { for (int i = 0; i < 4; i++) { hash ^= (byte)(value >> (i * 8)); hash *= 1099511628211UL; } } }
        void MixFloat(float value) => Mix(BitConverter.SingleToInt32Bits(value));
        Mix(CurrentTick);
        foreach (var u in Units.Values)
        {
            Mix(u.UnitId); Mix(u.PlayerId); MixFloat(u.Position.X); MixFloat(u.Position.Y); MixFloat(u.Position.Z);
            MixFloat(u.FacingY); Mix(u.WaypointIndex); Mix(u.Waypoints.Length); Mix(u.StuckTicks); Mix((int)u.Behavior); Mix(u.CurrentHp);
        }
        return hash;
    }
}

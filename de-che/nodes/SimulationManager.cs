using System;
using System.Collections.Generic;
using System.Linq;
using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Models;
using DeChe.Core.Simulation;
using DeChe.Core.Movement;
using DeChe.Core.Systems;
using Godot;
using GDict = Godot.Collections.Dictionary;

namespace DeChe.Nodes;

// Autoload. Thành viên GDScript gọi tới dùng snake_case theo ux-ui; overload C# cho AI/test giữ PascalCase.
#pragma warning disable IDE1006
public partial class SimulationManager : Node
{
    [Signal] public delegate void tick_completedEventHandler(SimulationDiffProxy diff);
    [Signal] public delegate void autosave_requestedEventHandler();
    // Phát sau mỗi initialize_game; renderer xóa unit của trận cũ khi nhận.
    [Signal] public delegate void game_initializedEventHandler();

    private const string DataRoot = "res://data";

    private WorldSimulation? _world;
    private TickSystem? _ticks;

    public int local_player_id { get; private set; } = 1;
    public bool is_running => _ticks is not null;
    public int current_tick => _ticks?.CurrentTick ?? 0;
    public float game_speed_multiplier => _ticks?.GameSpeedMultiplier ?? 1f;

    // Số đo cho spike hiệu năng M1. tick = WorldSimulation; emit = dựng proxy + mọi handler GDScript.
    public double last_tick_ms { get; private set; }
    public double max_tick_ms { get; private set; }
    public double max_emit_ms { get; private set; }
    public double avg_tick_ms => _tickSamples == 0 ? 0 : _totalTickMs / _tickSamples;
    public double avg_emit_ms => _tickSamples == 0 ? 0 : _totalEmitMs / _tickSamples;
    public int tick_samples => _tickSamples;
    private double _totalTickMs;
    private double _totalEmitMs;
    private int _tickSamples;

    public void reset_tick_stats()
    {
        max_tick_ms = max_emit_ms = _totalTickMs = _totalEmitMs = 0;
        _tickSamples = 0;
    }

    public DataRegistry Registry { get; private set; } = new();
    public WorldSimulation? World => _world;

    public void initialize_game(GDict startParams)
    {
        Registry = LoadRegistry();
        foreach (var error in Registry.Errors)
            GD.PrintErr($"[DataRegistry] {error}");

        local_player_id = startParams.TryGetValue("local_player_id", out var lp) ? lp.AsInt32() : 1;
        var paths = CreatePathService(startParams);
        _world = new WorldSimulation(new DefaultMovementAlgorithm(paths));
        _ticks = new TickSystem(_world);
        reset_tick_stats();

        int perPlayer = startParams.TryGetValue("debug_units_per_player", out var n) ? n.AsInt32() : 3;
        float spacing = startParams.TryGetValue("debug_unit_spacing", out var s) ? s.AsSingle() : 1.5f;
        SpawnDebugUnits(perPlayer, spacing);
        EmitSignal(SignalName.game_initialized);
    }

    // "path_service": "navigation" dùng navmesh của World3D mặc định; scene phải bake xong và chờ map_changed trước.
    private IPathService CreatePathService(GDict startParams)
    {
        string kind = startParams.TryGetValue("path_service", out var ps) ? ps.AsString() : "straight";
        if (kind == "navigation")
            return new GodotNavigationPathService(GetViewport().World3D.NavigationMap);
        if (kind != "straight")
            GD.PrintErr($"path_service '{kind}' không hợp lệ, dùng 'straight'");
        return new StraightLinePathService();
    }

    public int unit_count => _world?.Units.Count ?? 0;
    public int path_requests => _world?.PathRequests ?? 0;
    public ulong compute_state_hash() => _world?.ComputeStateHash() ?? 0UL;

    // Dành cho scene test/debug. Trả -1 nếu không spawn được.
    public int debug_spawn_unit(string unitType, int playerId, Vector3 position)
    {
        if (_world is null || !Registry.TryGetUnit(unitType, out _))
            return -1;
        return _world.SpawnUnit(Registry.CreateUnitState(unitType, playerId, new SimVec3(position.X, position.Y, position.Z)));
    }

    // Trạng thái di chuyển nội bộ cho debug overlay/test; rỗng nếu không có unit.
    public GDict debug_unit_state(int unitId)
    {
        if (_world is null || !_world.Units.TryGetValue(unitId, out var u))
            return new GDict();
        var waypoints = new Godot.Collections.Array<Vector3>(u.Waypoints.Select(w => new Vector3(w.X, w.Y, w.Z)));
        return new GDict
        {
            ["behavior"] = u.Behavior.ToString(),
            ["waypoints"] = waypoints,
            ["waypoint_index"] = u.WaypointIndex,
            ["stuck_ticks"] = u.StuckTicks,
            ["progress_mark"] = u.ProgressMark,
            ["target_position"] = new Vector3(u.TargetPosition.X, u.TargetPosition.Y, u.TargetPosition.Z),
        };
    }

    // Vị trí authoritative, dùng để đo độ lệch của hình nội suy. Vector3.Inf nếu không có unit.
    public Vector3 get_unit_position(int unitId) =>
        _world is not null && _world.Units.TryGetValue(unitId, out var u)
            ? new Vector3(u.Position.X, u.Position.Y, u.Position.Z)
            : Vector3.Inf;

    public void submit_command(string commandType, GDict args)
    {
        if (_ticks is null || _world is null)
        {
            GD.PrintErr($"submit_command('{commandType}') trước initialize_game");
            return;
        }

        IGameCommand? command;
        try
        {
            command = ParseCommand(commandType, args);
        }
        catch (Exception e) when (e is InvalidCastException or ArgumentException or InvalidOperationException or KeyNotFoundException)
        {
            command = null;
            GD.PrintErr($"submit_command('{commandType}'): {e.Message}");
        }

        if (command is null)
        {
            _world.ReportAlert(new AlertEvent { Type = AlertEventType.Error, Message = $"Lệnh không hợp lệ: {commandType}" });
            return;
        }
        _ticks.Enqueue(command);
    }

    public void SubmitCommand(IGameCommand command) => _ticks?.Enqueue(command);

    public bool set_game_speed(float multiplier) => _ticks?.SetGameSpeed(multiplier) ?? false;

    public override void _Process(double delta)
    {
        if (_ticks is null)
            return;

        double step = delta;
        while (true)
        {
            ulong start = Time.GetTicksUsec();
            if (!_ticks.TryAdvance(step, out var diff))
                break;
            ulong simulated = Time.GetTicksUsec();
            EmitSignal(SignalName.tick_completed, SimulationDiffProxy.FromDiff(diff));
            double emitMs = (Time.GetTicksUsec() - simulated) / 1000.0;

            last_tick_ms = (simulated - start) / 1000.0;
            max_tick_ms = Math.Max(max_tick_ms, last_tick_ms);
            max_emit_ms = Math.Max(max_emit_ms, emitMs);
            _totalTickMs += last_tick_ms;
            _totalEmitMs += emitMs;
            _tickSamples++;
            step = 0;
        }
    }

    private void SpawnDebugUnits(int perPlayer, float spacing)
    {
        if (_world is null || !Registry.TryGetUnit("villager", out _))
            return;
        int columns = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(perPlayer)));
        for (int player = 1; player <= 2; player++)
        {
            float originX = player == 1 ? -20f - (columns - 1) * spacing : 20f;
            for (int i = 0; i < perPlayer; i++)
            {
                var pos = new SimVec3(originX + (i % columns) * spacing, 0f, (i / columns) * spacing);
                _world.SpawnUnit(Registry.CreateUnitState("villager", player, pos));
            }
        }
    }

    private static DataRegistry LoadRegistry()
    {
        var registry = new DataRegistry();
        foreach (var (file, json) in ReadJsonFiles($"{DataRoot}/units"))
            registry.LoadUnit(file, json);
        foreach (var (file, json) in ReadJsonFiles($"{DataRoot}/buildings"))
            registry.LoadBuilding(file, json);
        return registry;
    }

    private static (string File, string Json)[] ReadJsonFiles(string dir) =>
        DirAccess.GetFilesAt(dir)
            .Where(f => f.EndsWith(".json", StringComparison.Ordinal))
            .Order()
            .Select(f => ($"{dir}/{f}", FileAccess.GetFileAsString($"{dir}/{f}")))
            .ToArray();

    private static IGameCommand? ParseCommand(string type, GDict a)
    {
        int player = a["player_id"].AsInt32();
        return type switch
        {
            "move" => new MoveCommand(player, Ids(a["unit_ids"]), Vec(a["destination"])),
            "attack" => new AttackCommand(player, Ids(a["unit_ids"]), a["target_id"].AsInt32()),
            "gather" => new GatherCommand(player, Ids(a["unit_ids"]), a["resource_id"].AsInt32()),
            "build" => new BuildCommand(player, a["villager_id"].AsInt32(), a["building_type"].AsString(), Vec(a["position"])),
            "repair" => new RepairCommand(player, a["villager_id"].AsInt32(), a["building_id"].AsInt32()),
            "patrol" => a["waypoints"].AsGodotArray() is { Count: >= 2 } wps
                ? new PatrolCommand(player, Ids(a["unit_ids"]), wps.Select(Vec).ToArray())
                : null,
            "stop" => new StopCommand(player, Ids(a["unit_ids"])),
            "hold_position" => new HoldPositionCommand(player, Ids(a["unit_ids"])),
            "produce_unit" => new ProduceUnitCommand(player, a["building_id"].AsInt32(), a["unit_type"].AsString()),
            "research" => new ResearchCommand(player, a["building_id"].AsInt32(), a["research_id"].AsString()),
            "advance_age" => new AdvanceAgeCommand(player),
            "cancel_production" => new CancelProductionCommand(player, a["building_id"].AsInt32(), a["queue_index"].AsInt32()),
            "set_formation" => Enum.TryParse<FormationType>(a["formation"].AsString(), true, out var f)
                ? new SetFormationCommand(player, Ids(a["unit_ids"]), f)
                : null,
            "set_game_speed" => new SetGameSpeedCommand(player, a["multiplier"].AsSingle()),
            _ => null,
        };
    }

    private static int[] Ids(Variant v) => v.VariantType switch
    {
        Variant.Type.PackedInt32Array => v.AsInt32Array(),
        Variant.Type.PackedInt64Array => v.AsInt64Array().Select(x => (int)x).ToArray(),
        Variant.Type.Array => v.AsGodotArray().Select(x => x.AsInt32()).ToArray(),
        _ => throw new ArgumentException($"unit_ids phải là mảng int, nhận {v.VariantType}"),
    };

    private static SimVec3 Vec(Variant v)
    {
        var p = v.AsVector3();
        return new SimVec3(p.X, p.Y, p.Z);
    }
}
#pragma warning restore IDE1006

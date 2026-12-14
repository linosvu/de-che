using System;
using System.Collections.Generic;
using System.Linq;
using DeChe.Core.Commands;
using DeChe.Core.Data;
using DeChe.Core.Map;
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
    public int player_age(int playerId) => _world is null ? 0 : (int)TechTreeSystem.Current(_world, playerId);

    public bool research_done(int playerId, string researchId) =>
        _world is not null && _world.TechTrees.TryGetValue(playerId, out var tree) && tree.CompletedResearch.Contains(researchId);

    public GDict unit_cost(string unitType)
    {
        if (!Registry.TryGetUnit(unitType, out var unit))
            return new GDict();
        return new GDict
        {
            ["food"] = unit.Cost.Food,
            ["wood"] = unit.Cost.Wood,
            ["gold"] = unit.Cost.Gold,
            ["stone"] = unit.Cost.Stone,
        };
    }

    public Godot.Collections.Array research_offers(int playerId, string buildingType)
    {
        var array = new Godot.Collections.Array();
        if (_world is null)
            return array;
        foreach (var node in TechTreeSystem.Offers(_world, playerId, buildingType))
        {
            array.Add(new GDict
            {
                ["id"] = node.Id,
                ["display_name"] = node.DisplayName,
                ["hotkey"] = node.Hotkey,
            });
        }
        return array;
    }
    public float game_speed_multiplier => _ticks?.GameSpeedMultiplier ?? 1f;
    public float resume_speed { get; private set; } = 1f;
    private float _autosaveTimer;
    private readonly double[] _profileTickStart = new double[8];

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
        _world?.ResetStageMs();
    }

    public GDict profile_stage_ms()
    {
        var result = new GDict();
        if (_world is null || _tickSamples == 0) return result;
        for (int i = 0; i < WorldSimulation.StageNames.Length; i++)
            result[WorldSimulation.StageNames[i]] = _world.StageMs[i] / _tickSamples;
        string[] names = ["plan", "follow", "separate", "recover"];
        for (int i = 0; i < _world.MovementStageMs.Count; i++)
            result["movement_" + names[i]] = _world.MovementStageMs[i] / _tickSamples;
        return result;
    }

    public DataRegistry Registry { get; private set; } = new();
    public WorldSimulation? World => _world;
    private readonly Dictionary<int, Vector3> _playerStarts = new();

    public Vector3 player_start(int playerId) =>
        _playerStarts.TryGetValue(playerId, out var start) ? start : Vector3.Zero;

    internal TerrainSurface? GroundSurface => _world?.Terrain is { } terrain ? TerrainSurface.For(terrain) : null;
    public float terrain_height(float x, float z) => GroundSurface?.Sample(x, z) ?? 0f;
    public bool terrain_buildable(float x, float z) => _world?.Terrain?.IsWater(x, z) != true;

    // Packed arrays cross the C#/GDScript boundary once per map, never per vertex/frame.
    public GDict terrain_surface_data(int resolution = 257)
    {
        if (_world?.Terrain is not { } terrain) return new GDict();
        return SurfaceData(terrain, resolution);
    }

    public GDict preview_map_surface(string json, int resolution = 257)
    {
        // Editor preview accepts incomplete maps; validation still runs on Save.
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("terrain", out var t) || t.ValueKind != System.Text.Json.JsonValueKind.Object) return new GDict();
            var size = root.GetProperty("size");
            var errors = new List<string>();
            var bases = root.GetProperty("buildings").EnumerateArray().Where(b => b.GetProperty("type").GetString() == "town_center")
                .Select(b => new SimVec3((float)b.GetProperty("x").GetDouble(), 0, (float)b.GetProperty("z").GetDouble())).ToArray();
            var terrain = MapLoader.ReadTerrain(t, (int)size.GetProperty("x").GetDouble(), (int)size.GetProperty("z").GetDouble(), bases, errors);
            if (terrain is null || terrain.SizeX <= 0 || terrain.SizeZ <= 0 || errors.Count > 0) return new GDict();
            return SurfaceData(terrain, resolution);
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException)
        {
            return new GDict();
        }
    }

    private static GDict SurfaceData(MapTerrain terrain, int resolution)
    {
        var ground = TerrainSurface.For(terrain);
        resolution = ground.Side;
        var heights = ground.Heights;
        var masks = new byte[resolution * resolution * 4];
        for (int z = 0; z < resolution; z++)
            for (int x = 0; x < resolution; x++)
            {
                float wx = ((float)x / (resolution - 1) - 0.5f) * terrain.SizeX;
                float wz = ((float)z / (resolution - 1) - 0.5f) * terrain.SizeZ;
                int index = z * resolution + x;
                var river = terrain.RiverAt(wx, wz);
                float height = heights[index];
                bool water = river.Distance < 0;
                float bank = terrain.HasRiver ? Math.Clamp((5f - river.Distance) / 5f, 0f, 1f) : 0f;
                masks[index * 4] = water ? (byte)255 : (byte)0;
                masks[index * 4 + 1] = (byte)(bank * 255);
                masks[index * 4 + 2] = (byte)(Math.Clamp(height / 5.5f, 0, 1) * 255);
                masks[index * 4 + 3] = water && river.Shallow ? (byte)255 : (byte)0;
            }
        return new GDict { ["resolution"] = resolution, ["size"] = new Vector2(terrain.SizeX, terrain.SizeZ),
            ["heights"] = heights, ["masks"] = masks, ["style"] = terrain.Style };
    }

    public string generate_map_json(int seed, int size, int players, string terrainStyle = "rivers")
    {
        var data = LoadRegistry();
        return MapGenerator.TryGenerate(seed, size, players, data, out var map, out _, terrainStyle) ? MapLoader.ToJson(map) : "";
    }

    public string generate_editor_rivers(int seed, int size, float width, float winding, string mapJson = "")
    {
        SimVec3[] bases = [];
        if (!string.IsNullOrEmpty(mapJson))
        {
            using var doc = System.Text.Json.JsonDocument.Parse(mapJson);
            var root = doc.RootElement;
            bases = root.GetProperty("buildings").EnumerateArray().Where(b => b.GetProperty("type").GetString() == "town_center")
                .Select(b => new SimVec3((float)b.GetProperty("x").GetDouble(), 0, (float)b.GetProperty("z").GetDouble()))
                .Concat(root.GetProperty("players").EnumerateArray().Select(p => p.GetProperty("start"))
                    .Select(p => new SimVec3((float)p.GetProperty("x").GetDouble(), 0, (float)p.GetProperty("z").GetDouble()))).ToArray();
        }
        var terrain = MapTerrain.Generate(seed, size, size, bases, width, winding);
        return System.Text.Json.JsonSerializer.Serialize(MapLoader.TerrainDto(terrain));
    }

    public string editable_legacy_rivers(int seed, int size)
    {
        var terrain = new MapTerrain { Seed = seed, SizeX = size, SizeZ = size };
        var points = Enumerable.Range(0, 65).Select(i =>
        {
            float z = (i / 64f - 0.5f) * size * 1.3f;
            return new RiverPoint(terrain.RiverCenter(z), z, terrain.RiverHalfWidth * 2f);
        }).ToArray();
        var rivers = new List<MapRiver> { new() { Points = points, ProtectBases = true } };
        foreach (float z in new[] { -size * 0.29f, 0, size * 0.29f })
        {
            float x = terrain.RiverCenter(z), reach = terrain.RiverHalfWidth + 10f;
            rivers.Add(new MapRiver { Shallow = true, Points = [new(x - reach, z, terrain.FordHalfWidth * 2), new(x + reach, z, terrain.FordHalfWidth * 2)] });
        }
        return System.Text.Json.JsonSerializer.Serialize(MapLoader.TerrainDto(terrain with { Rivers = rivers.ToArray() }));
    }

    // River painting clears flooded resource nodes as part of the same undoable
    // editor stroke. Starting buildings/villagers must remain on dry land.
    public GDict sanitize_editor_rivers(string json)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var root = doc.RootElement;
        var size = root.GetProperty("size");
        var buildings = root.GetProperty("buildings").EnumerateArray().Where(b => b.GetProperty("type").GetString() == "town_center")
            .Select(b => new SimVec3((float)b.GetProperty("x").GetDouble(), 0, (float)b.GetProperty("z").GetDouble())).ToArray();
        var errors = new List<string>();
        var terrain = MapLoader.ReadTerrain(root.GetProperty("terrain"), (int)size.GetProperty("x").GetDouble(), (int)size.GetProperty("z").GetDouble(), buildings, errors);
        if (terrain is null)
        {
            var original = new Godot.Collections.Array();
            foreach (var resource in root.GetProperty("resources").EnumerateArray()) original.Add(Json.ParseString(resource.GetRawText()));
            return new GDict { ["resources"] = original, ["removed"] = 0, ["error"] = errors.Count > 0 ? errors[0] : "" };
        }
        foreach (var p in buildings)
            for (int z = -4; z <= 4; z += 2)
                for (int x = -4; x <= 4; x += 2)
                    if (terrain.IsWater(p.X + x, p.Z + z)) errors.Add("Sông đi qua Nhà chính. Hãy vẽ cách Nhà chính ra xa.");
        foreach (var player in root.GetProperty("players").EnumerateArray())
        {
            var start = player.GetProperty("start");
            int slot = (int)player.GetProperty("slot").GetDouble();
            var playerInfo = new MapPlayer(slot, new SimVec3((float)start.GetProperty("x").GetDouble(), 0, (float)start.GetProperty("z").GetDouble()),
                (int)player.GetProperty("villagers").GetDouble(), 0, 0, 0, 0);
            var home = root.GetProperty("buildings").EnumerateArray().Where(b => b.GetProperty("type").GetString() == "town_center" && (int)b.GetProperty("player").GetDouble() == slot)
                .Select(b => new MapBuilding("town_center", slot, new SimVec3((float)b.GetProperty("x").GetDouble(), 0, (float)b.GetProperty("z").GetDouble()))).FirstOrDefault();
            foreach (var spot in MapSpawner.VillagerSpots(playerInfo, home))
                if (terrain.IsWater(spot.X, spot.Z)) errors.Add("Sông đi qua vị trí xuất phát của Dân.");
        }
        if (errors.Count > 0) return new GDict { ["error"] = errors[0] };
        var safe = new Godot.Collections.Array();
        int removed = 0;
        foreach (var resource in root.GetProperty("resources").EnumerateArray())
        {
            var p = new SimVec3((float)resource.GetProperty("x").GetDouble(), 0, (float)resource.GetProperty("z").GetDouble());
            var footprint = resource.GetProperty("footprint");
            if (terrain.ResourceSafe(p, (float)footprint[0].GetDouble(), (float)footprint[1].GetDouble())) safe.Add(Json.ParseString(resource.GetRawText()));
            else removed++;
        }
        return new GDict { ["resources"] = safe, ["removed"] = removed, ["error"] = "" };
    }

    public void initialize_game(GDict startParams)
    {
        Registry = LoadRegistry();
        foreach (var error in Registry.Errors)
            GD.PrintErr($"[DataRegistry] {error}");

        local_player_id = startParams.TryGetValue("local_player_id", out var lp) ? lp.AsInt32() : 1;
        var paths = CreatePathService(startParams);
        _world = new WorldSimulation(new DefaultMovementAlgorithm(paths), ReadWin(startParams)) { Data = Registry, Paths = paths };
        _world.ProfileStages = startParams.TryGetValue("profile_simulation", out var profile) && profile.AsBool();
        _ticks = new TickSystem(_world);
        resume_speed = 1f;
        _autosaveTimer = 0f;
        reset_tick_stats();
        _playerStarts.Clear();

        if (!TryApplyMap(startParams))
        {
            int perPlayer = startParams.TryGetValue("debug_units_per_player", out var n) ? n.AsInt32() : 3;
            float spacing = startParams.TryGetValue("debug_unit_spacing", out var s) ? s.AsSingle() : 1.5f;
            SpawnDebugUnits(perPlayer, spacing, startParams);
        }
        if (_world.WinConfig.Mode == WinMode.Relics)
            SpawnRelics(9);
        if (startParams.TryGetValue("ai_difficulty", out var ai)
            && Enum.TryParse<AiDifficulty>(ai.AsString(), true, out var difficulty))
        {
            // Mọi phe trên bản đồ ngoài người chơi đều là AI; không có bản đồ thì giữ 1v1 cũ.
            var slots = _playerStarts.Count > 0
                ? _playerStarts.Keys.Where(slot => slot != local_player_id).OrderBy(slot => slot).ToArray()
                : new[] { local_player_id == 2 ? 1 : 2 };
            foreach (int slot in slots)
                _world.AddOpponent(slot, difficulty);
        }
        EmitSignal(SignalName.game_initialized);
        // Đẩy toàn bộ state ngay để WorldRenderer / Benchmark có unit trước tick đầu.
        EmitSignal(SignalName.tick_completed, SimulationDiffProxy.FromDiff(_world.PresentState(game_speed_multiplier)));
    }

    // "path_service": "navigation" dùng navmesh của World3D mặc định; scene phải bake xong và chờ map_changed trước.
    private static WinConditionConfig ReadWin(GDict startParams)
    {
        WinMode mode = WinMode.Annihilation;
        if (startParams.TryGetValue("win_mode", out var raw)
            && Enum.TryParse<WinMode>(raw.AsString(), true, out var parsed))
            mode = parsed;
        int relics = startParams.TryGetValue("relic_count", out var rc) ? Math.Clamp(rc.AsInt32(), 1, 9) : 5;
        float hold = 600f;
        if (startParams.TryGetValue("wonder_hold_seconds", out var seconds))
            hold = Math.Max(1f, seconds.AsSingle());
        else if (startParams.TryGetValue("wonder_minutes", out var minutes))
            hold = Math.Max(1f, minutes.AsInt32() * 60f);
        return new WinConditionConfig(mode, relics, hold);
    }

    private void SpawnRelics(int count)
    {
        if (_world is null)
            return;
        float radius = 40f;
        for (int i = 0; i < count; i++)
        {
            float angle = MathF.Tau * i / count;
            var position = new SimVec3(MathF.Cos(angle) * radius, 0f, MathF.Sin(angle) * radius);
            if (_world.Terrain is { } terrain)
            {
                bool found = false;
                for (int attempt = 0; attempt < 48; attempt++)
                {
                    float a = angle + attempt * 0.13f;
                    float r = radius + attempt / 12 * 5f;
                    var candidate = new SimVec3(MathF.Cos(a) * r, 0f, MathF.Sin(a) * r);
                    if (!terrain.ResourceSafe(candidate, 1, 1) || _world.WalkGrid?.IsWalkable(candidate) == false) continue;
                    position = candidate with { Y = TerrainSurface.For(terrain).Sample(candidate.X, candidate.Z) };
                    found = true;
                    break;
                }
                if (!found) continue;
            }
            _world.SpawnResource(new ResourceNodeState
            {
                Type = ResourceType.Relic,
                Position = position,
                Amount = 1,
                FootprintX = 1f,
                FootprintZ = 1f,
            });
        }
    }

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
    public int resource_count => _world?.Resources.Count ?? 0;
    public int building_count => _world?.Buildings.Count ?? 0;
    public int path_requests => _world?.PathRequests ?? 0;
    public ulong compute_state_hash() => _world?.ComputeStateHash() ?? 0UL;

    // Toàn bộ unit_id hiện có — chọn / benchmark không cần Area3D.
    public int[] get_all_unit_ids()
    {
        if (_world is null || _world.Units.Count == 0)
            return Array.Empty<int>();
        var ids = new int[_world.Units.Count];
        int i = 0;
        foreach (var id in _world.Units.Keys)
            ids[i++] = id;
        return ids;
    }

    // [PackedInt32Array player1, PackedInt32Array player2] khi GDScript đọc.
    public Godot.Collections.Array get_unit_ids_by_player()
    {
        var p1 = new List<int>();
        var p2 = new List<int>();
        if (_world is not null)
        {
            foreach (var u in _world.Units.Values)
            {
                if (u.PlayerId == 1)
                    p1.Add(u.UnitId);
                else if (u.PlayerId == 2)
                    p2.Add(u.UnitId);
            }
        }
        return new Godot.Collections.Array { p1.ToArray(), p2.ToArray() };
    }

    // Dictionary { ids: int[], positions: Vector3[] } — song song theo index.
    public GDict unit_positions_packed()
    {
        if (_world is null || _world.Units.Count == 0)
            return new GDict { ["ids"] = Array.Empty<int>(), ["positions"] = Array.Empty<Vector3>() };
        var ids = new int[_world.Units.Count];
        var positions = new Vector3[_world.Units.Count];
        int i = 0;
        foreach (var kv in _world.Units)
        {
            ids[i] = kv.Key;
            var p = kv.Value.Position;
            positions[i] = new Vector3(p.X, p.Y, p.Z);
            i++;
        }
        return new GDict { ["ids"] = ids, ["positions"] = positions };
    }

    // Dành cho scene test/debug. Trả -1 nếu không spawn được.
    public int debug_spawn_unit(string unitType, int playerId, Vector3 position)
    {
        if (_world is null || !Registry.TryGetUnit(unitType, out _))
            return -1;
        var state = Registry.CreateUnitState(unitType, playerId, new SimVec3(position.X, position.Y, position.Z));
        if (_world.WalkGrid is { } grid)
        {
            int pad = Math.Max(0, (int)MathF.Ceiling(state.AgentRadius / grid.CellSize));
            if (!GridPathfinder.FindNearestClear(grid, state.Position, pad, 8, out int x, out int z)) return -1;
            state = state with { Position = grid.CellCenter(x, z) };
        }
        return _world.SpawnUnit(state);
    }

    // Dành cho scene test/debug. Trả -1 nếu loại không có trong data.
    public int debug_spawn_resource(string resourceType, Vector3 position, int amount, float footprintX = 1f, float footprintZ = 1f)
    {
        if (_world is null || !Enum.TryParse<ResourceType>(resourceType, true, out var type))
            return -1;
        return _world.SpawnResource(new ResourceNodeState
        {
            Type = type,
            Position = new SimVec3(position.X, position.Y, position.Z),
            Amount = amount,
            FootprintX = footprintX,
            FootprintZ = footprintZ,
        });
    }

    // Công trình hoàn chỉnh, dùng làm kho nộp. Trả -1 nếu không có định nghĩa.
    public int debug_spawn_building(string buildingType, int playerId, Vector3 position)
    {
        if (_world is null || !Registry.TryGetBuilding(buildingType, out var def))
            return -1;
        return _world.SpawnBuilding(new BuildingState
        {
            PlayerId = playerId,
            BuildingType = def.BuildingType,
            Position = new SimVec3(position.X, position.Y, position.Z),
            MaxHp = def.MaxHp,
            CurrentHp = def.MaxHp,
            Armor = def.Armor,
            LineOfSight = def.LineOfSight,
            Status = BuildingStatus.Complete,
            ExitOffset = def.ExitOffset,
        });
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

    public bool set_game_speed(float multiplier)
    {
        if (_ticks?.SetGameSpeed(multiplier) != true)
            return false;
        if (multiplier > 0f)
            resume_speed = multiplier;
        return true;
    }

    // Ghi JSON có checksum. Trả chuỗi rỗng khi xong, hoặc lý do từ chối. Không ném ra GDScript.
    public string save_to_file(string path, bool use_binary = false)
    {
        if (use_binary)
            return "Chưa ghi được dạng nhị phân.";
        if (_world is null)
            return "không có trận để lưu";
        try
        {
            SaveSystem.Save(_world.Capture(resume_speed), ResolvePath(path));
            _autosaveTimer = 0f;
            return "";
        }
        catch (SaveLoadException ex)
        {
            return ex.Message;
        }
    }

    public string load_from_file(string path)
    {
        if (_world is null || _ticks is null)
            return "không có trận để tải";
        try
        {
            var snapshot = SaveSystem.Load(ResolvePath(path));
            _world.Restore(snapshot);
            BindWalkGridPaths();
            resume_speed = snapshot.GameSpeedMultiplier > 0f ? snapshot.GameSpeedMultiplier : 1f;
            _ticks.ResetClock();
            if (game_speed_multiplier > 0f)
                set_game_speed(resume_speed);
            _autosaveTimer = 0f;
            EmitSignal(SignalName.game_initialized);
            EmitSignal(SignalName.tick_completed, SimulationDiffProxy.FromDiff(_world.PresentState(game_speed_multiplier)));
            return "";
        }
        catch (SaveLoadException ex)
        {
            return ex.Message;
        }
    }

    private static string ResolvePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new SaveLoadException("đường dẫn sai");
        return path.StartsWith("user://", StringComparison.Ordinal) ? ProjectSettings.GlobalizePath(path) : path;
    }

    public bool is_placement_valid(Vector3 position, string buildingType, int playerId)
    {
        if (_world is null)
            return false;
        return PlacementSystem.IsValid(_world, new SimVec3(position.X, position.Y, position.Z), buildingType, playerId);
    }

    public bool can_afford(int playerId, string buildingType)
    {
        if (_world is null || !_world.Data.TryGetBuilding(buildingType, out var def))
            return false;
        _world.Stockpiles.TryGetValue(playerId, out var pile);
        pile ??= new Stockpile { PlayerId = playerId };
        return ResourceSystem.TrySpend(pile, def.Cost, out _, out _);
    }

    public void debug_set_stockpile(int playerId, int food, int wood, int gold, int stone)
    {
        if (_world is null)
            return;
        _world.Stockpiles.TryGetValue(playerId, out var pile);
        pile ??= new Stockpile { PlayerId = playerId };
        _world.Stockpiles[playerId] = pile with { Food = food, Wood = wood, Gold = gold, Stone = stone };
    }

    public int debug_building_count() => _world?.Buildings.Count ?? 0;

    public int debug_building_count_for(int playerId) =>
        _world?.Buildings.Values.Count(b => b.PlayerId == playerId) ?? 0;

    public int debug_queue_count(int buildingId) =>
        _world is not null && _world.Buildings.TryGetValue(buildingId, out var queued) ? queued.ConstructionQueue.Count : -1;

    public Vector3[] wall_line_points(Vector3 from,Vector3 to) =>
        WallLine.Points(new(from.X,from.Y,from.Z),new(to.X,to.Y,to.Z))
            .Select(p=>new Vector3(p.X,p.Y,p.Z)).ToArray();

    public Godot.Collections.Array wall_line_preview(Vector3 from,Vector3 to,int player)
    {
        var result=new Godot.Collections.Array();if(_world is null)return result;
        foreach(var cell in WallPlacementPlan.Preview(_world,player,new(from.X,from.Y,from.Z),new(to.X,to.Y,to.Z)))
            result.Add(new GDict{["position"]=new Vector3(cell.Position.X,_world.WalkGrid?.SampleHeight(cell.Position)??cell.Position.Y,cell.Position.Z),["status"]=cell.Status,["stone_cost"]=_world.Data.Buildings["stone_wall"].Cost.Stone});
        return result;
    }

    public int debug_building_hp(int buildingId) =>
        _world is not null && _world.Buildings.TryGetValue(buildingId, out var building) ? building.CurrentHp : -1;

    public void debug_set_building_hp(int buildingId, int currentHp) => _world?.TrySetBuildingHp(buildingId, currentHp);

    public int debug_stockpile_amount(int playerId, string resource)
    {
        if (_world is null || !_world.Stockpiles.TryGetValue(playerId, out var pile))
            return 0;
        return resource switch
        {
            "food" => pile.Food,
            "wood" => pile.Wood,
            "gold" => pile.Gold,
            "stone" => pile.Stone,
            _ => 0,
        };
    }

    public override void _Process(double delta)
    {
        if (_ticks is null)
            return;

        if (_world is not null && !_world.IsFinished)
        {
            _autosaveTimer += (float)delta;
            if (_autosaveTimer >= 300f)
            {
                _autosaveTimer = 0f;
                EmitSignal(SignalName.autosave_requested);
            }
        }

        double step = delta;
        // Keep rendering/input responsive after a slow frame. TickSystem retains
        // the bounded backlog; simulation still advances in fixed, ordered ticks.
        int processed = 0;
        while (processed < 1)
        {
            if (_world is { ProfileStages: true }) _world.StageMs.CopyTo(_profileTickStart, 0);
            ulong start = Time.GetTicksUsec();
            if (!_ticks.TryAdvance(step, out var diff))
                break;
            ulong simulated = Time.GetTicksUsec();
            EmitSignal(SignalName.tick_completed, SimulationDiffProxy.FromDiff(diff));
            double emitMs = (Time.GetTicksUsec() - simulated) / 1000.0;

            last_tick_ms = (simulated - start) / 1000.0;
            if (last_tick_ms > 35.0 && _world is { ProfileStages: true })
            {
                var stages = string.Join(" ", WorldSimulation.StageNames.Select((name, i) =>
                    $"{name}={_world.StageMs[i] - _profileTickStart[i]:F3}"));
                GD.Print($"PROFILE_SLOW_TICK tick={current_tick} ms={last_tick_ms:F3} {stages} gc0={GC.CollectionCount(0)} gc1={GC.CollectionCount(1)} gc2={GC.CollectionCount(2)}");
            }
            max_tick_ms = Math.Max(max_tick_ms, last_tick_ms);
            max_emit_ms = Math.Max(max_emit_ms, emitMs);
            _totalTickMs += last_tick_ms;
            _totalEmitMs += emitMs;
            _tickSamples++;
            processed++;
            step = 0;
        }
    }

    // map_kind "random" sinh file rồi tải. map_id đọc res://maps/<id>.json. Không có thì giữ đường debug.
    private bool TryApplyMap(GDict startParams)
    {
        if (_world is null)
            return false;
        string kind = startParams.TryGetValue("map_kind", out var rawKind) ? rawKind.AsString() : "";
        string json;
        if (kind == "random")
        {
            int size = startParams.TryGetValue("map_size", out var ms) ? ms.AsInt32() : 512;
            int seed = startParams.TryGetValue("map_seed", out var sd) ? sd.AsInt32() : 1;
            int players = startParams.TryGetValue("players", out var pc)
                ? Math.Clamp(pc.AsInt32(), MapGenerator.MinPlayers, MapGenerator.MaxPlayers)
                : MapGenerator.MinPlayers;
            string terrainStyle = startParams.TryGetValue("map_terrain", out var ts) ? ts.AsString() : "rivers";
            if (!MapGenerator.TryGenerate(seed, size, players, Registry, out var generated, out var genErrors, terrainStyle))
            {
                foreach (var error in genErrors)
                    GD.PrintErr($"[Map] {error}");
                return false;
            }
            json = MapLoader.ToJson(generated);
            WriteGeneratedMap(json);
        }
        else if (startParams.TryGetValue("map_id", out var idValue))
        {
            string mapId = idValue.AsString();
            if (mapId.Length == 0 || mapId.Any(ch => !char.IsLetterOrDigit(ch) && ch != '_'))
            {
                GD.PrintErr($"[Map] map_id '{mapId}' không hợp lệ");
                return false;
            }
            string path = $"res://maps/{mapId}.json";
            if (!FileAccess.FileExists(path))
            {
                GD.PrintErr($"[Map] không thấy {path}");
                return false;
            }
            json = FileAccess.GetFileAsString(path);
        }
        else
            return false;

        if (!MapLoader.TryLoad(json, Registry, out var map, out var errors))
        {
            foreach (var error in errors)
                GD.PrintErr($"[Map] {error}");
            return false;
        }
        MapSpawner.Apply(_world, map);
        BindWalkGridPaths();
        foreach (var player in map.Players)
            _playerStarts[player.Slot] = new Vector3(player.Start.X, 0f, player.Start.Z);
        return true;
    }

    // WalkGrid carve cây/nhà lúc Apply — gắn vào path service + movement để IsWalkable không cần NavObstacle.
    private void BindWalkGridPaths()
    {
        if (_world?.WalkGrid is not { } grid)
            return;
        IPathService inner = _world.Paths is GridBackedPathService wrapped ? wrapped.Inner : _world.Paths;
        var service = new GridBackedPathService(inner, grid, heuristicWeight: 1.15f);
        _world.Paths = service;
        _world.ReplaceMovement(new DefaultMovementAlgorithm(service) { MaxPlansPerTick = 2, MaxPlanningGroupSize = DefaultMovementAlgorithm.MaxFormationGroup, EagerJoinPaths = false, ParallelProposals = true });
    }

    private static void WriteGeneratedMap(string json)
    {
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("user://maps"));
        using var file = FileAccess.Open("user://maps/last_random.json", FileAccess.ModeFlags.Write);
        file?.StoreString(json);
    }

    // Dùng bởi MapEditor: kiểm tra schema trước khi ghi file. Không chạy tick.
    public Godot.Collections.Array validate_map_json(string json)
    {
        Registry = LoadRegistry();
        var errors = new Godot.Collections.Array();
        if (!MapLoader.TryLoad(json, Registry, out _, out var found))
        {
            foreach (var error in found)
                errors.Add(error);
        }
        return errors;
    }

    private void SpawnDebugUnits(int perPlayer, float spacing, GDict startParams)
    {
        if (_world is null || !Registry.TryGetUnit("villager", out _) || perPlayer <= 0)
            return;
        int columns = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(perPlayer)));
        float Origin(int player, string axis, float fallback)
        {
            string key = $"debug_origin_{axis}_{player}";
            return startParams.TryGetValue(key, out var value) ? value.AsSingle() : fallback;
        }
        for (int player = 1; player <= 2; player++)
        {
            float originX = Origin(player, "x", player == 1 ? -20f - (columns - 1) * spacing : 20f);
            float originZ = Origin(player, "z", 0f);
            for (int i = 0; i < perPlayer; i++)
            {
                var pos = new SimVec3(originX + (i % columns) * spacing, 0f, originZ + (i / columns) * spacing);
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
        string tech = $"{DataRoot}/tech_tree.json";
        if (FileAccess.FileExists(tech))
            registry.LoadTechTree(tech, FileAccess.GetFileAsString(tech));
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
            "attack_move" => new AttackMoveCommand(player, Ids(a["unit_ids"]), Vec(a["destination"])),
            "attack" => new AttackCommand(player, Ids(a["unit_ids"]), a["target_id"].AsInt32()),
            "gather" => a.ContainsKey("building_id")
                ? new GatherCommand(player, Ids(a["unit_ids"]), 0, a["building_id"].AsInt32(),
                    a.ContainsKey("distribute") && a["distribute"].AsBool())
                : new GatherCommand(player, Ids(a["unit_ids"]), a["resource_id"].AsInt32()),
            "build" => new BuildCommand(player, Builders(a), a["building_type"].AsString(), Vec(a["position"]),
                a.ContainsKey("append") && a["append"].AsBool(),
                a.ContainsKey("rotation") ? a["rotation"].AsSingle() : 0f),
            "repair" => new RepairCommand(player, Builders(a), a["building_id"].AsInt32()),
            "delete_building" => new DeleteBuildingCommand(player, a["building_id"].AsInt32()),
            "build_wall_line" => new BuildWallLineCommand(player,Builders(a),Vec(a["from"]),Vec(a["to"]),a.ContainsKey("append") && a["append"].AsBool()),
            "patrol" => a["waypoints"].AsGodotArray() is { Count: >= 2 } wps
                ? new PatrolCommand(player, Ids(a["unit_ids"]), wps.Select(Vec).ToArray())
                : null,
            "stop" => new StopCommand(player, Ids(a["unit_ids"])),
            "hold_position" => new HoldPositionCommand(player, Ids(a["unit_ids"])),
            "stance" => Enum.TryParse<CombatStance>(a["stance"].AsString(), true, out var stance)
                ? new SetCombatStanceCommand(player, Ids(a["unit_ids"]), stance) : null,
            "produce_unit" => new ProduceUnitCommand(player, a["building_id"].AsInt32(), a["unit_type"].AsString()),
            "research" => new ResearchCommand(player, a["building_id"].AsInt32(), a["research_id"].AsString()),
            "trade" => Enum.TryParse<ResourceType>(a["resource"].AsString(), true, out var resource)
                ? new TradeCommand(player, a["building_id"].AsInt32(), a["sell"].AsBool(), resource,
                    a.ContainsKey("batches") ? Math.Max(1, a["batches"].AsInt32()) : 1)
                : null,
            "advance_age" => new AdvanceAgeCommand(player),
            "cancel_production" => new CancelProductionCommand(player, a["building_id"].AsInt32(), a["queue_index"].AsInt32()),
            "set_formation" => Enum.TryParse<FormationType>(a["formation"].AsString(), true, out var f)
                ? new SetFormationCommand(player, Ids(a["unit_ids"]), f,
                    a.ContainsKey("rank_width") ? a["rank_width"].AsInt32() : 0)
                : null,
            "set_game_speed" => new SetGameSpeedCommand(player, a["multiplier"].AsSingle()),
            _ => null,
        };
    }

    private static int[] Builders(GDict args) =>
        args.ContainsKey("unit_ids") ? Ids(args["unit_ids"]) : new[] { args["villager_id"].AsInt32() };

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

extends Node3D
## Spike hiệu năng. Tham số dòng lệnh (sau --):
##   --units=N          tổng unit (mặc định 500 → 250/phe); gate 3000: --units=3000
##   --map=debug|random debug = lưới spawn cũ; random = map_kind random + combat AI
##   --players=N        số phe cho map random (2..8, mặc định 2); map_size mặc định theo số phe (256..512)
##   --measure=S        giây đo (mặc định 60)
## In "BENCH key=value" rồi thoát. Gate: FPS≥30, tick avg<20 max<50, path frame<50.

const DEFAULT_UNITS := 500
const UNIT_SPACING := 3.0
const BUILDING_COUNT := 200
const DEFAULT_MAP_SIZE := 2048.0
const AREA := 120.0
const WARMUP_SECONDS := 3.0
const DEFAULT_MEASURE := 60.0
const MOVE_INTERVAL := 5.0
const MOVE_GROUP_SIZE := 25
const ZOOM_MIN := 10.0
const ZOOM_MAX := 80.0
const ZOOM_PERIOD := 20.0
const PATH_QUERIES := 100
const PATH_QUERIES_PER_FRAME := 10
const NAV_CELL_SIZE := 0.5
const NAV_CELL_HEIGHT := 0.25

@onready var _camera: Camera3D = $Camera3D

var _units_per_player := DEFAULT_UNITS / 2
var _map_mode := "debug"
var _map_size := DEFAULT_MAP_SIZE
var _map_size_given := false
var _players := 2
var _measure_seconds := DEFAULT_MEASURE
var _building_count := BUILDING_COUNT
var _resource_count := 0
var _with_hud := false
var _capture_path := ""
var _started_usec := 0
var _last_frame_usec := 0

var _rng := RandomNumberGenerator.new()
var _nav_region: NavigationRegion3D
var _elapsed := 0.0
var _since_move := MOVE_INTERVAL
var _frame_times := PackedFloat32Array()
var _draw_calls_max := 0.0
var _draw_calls_sum := 0.0
var _nodes_max := 0.0
var _mem_max := 0.0
var _stats_reset := false
var _scene_ready_s := -1.0
var _measurement_start_usec := 0
var _startup_max_frame_ms := 0.0
var _initial_positions: Dictionary = {}

var _bake_started_ms := 0
var _bake_ms := -1
var _path_queue: Array = []
var _frame_max_at := 0.0
var _frame_max_ms := 0.0
var _path_total_ms := 0.0
var _path_frame_max_ms := 0.0
var _path_found := 0
var _path_done := 0
var _unit_ids_by_player: Dictionary = {1: PackedInt32Array(), 2: PackedInt32Array()}


func _ready() -> void:
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_VIEWPORT
	get_window().content_scale_size=Vector2i(1920,1080)
	get_window().size=Vector2i(1600,900)
	Engine.max_fps=0
	$WorldRenderer.use_static_visuals = not "--placeholder-static" in OS.get_cmdline_user_args()
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	_parse_args()
	get_viewport().set_disable_input(true)
	DisplayServer.window_set_flag(DisplayServer.WINDOW_FLAG_NO_FOCUS, true)
	_started_usec = Time.get_ticks_usec()
	_last_frame_usec = _started_usec
	_rng.seed = 42
	get_tree().create_timer(180.0, true, false, true).timeout.connect(func():
		printerr("BENCH watchdog: incomplete run")
		get_tree().quit(2))
	var nav_map := get_world_3d().navigation_map
	NavigationServer3D.map_set_cell_size(nav_map, NAV_CELL_SIZE)
	NavigationServer3D.map_set_cell_height(nav_map, NAV_CELL_HEIGHT)

	_build_world()
	var params := {
		"civilization_id": "default",
		"opponent_civilization_id": "default",
		"win_mode": "annihilation",
		"profile_simulation": true,
	}
	if _map_mode == "random":
		params["map_kind"] = "random"
		params["map_size"] = int(_map_size)
		params["map_seed"] = 42
		params["players"] = _players
		params["ai_difficulty"] = "normal"
		params["debug_units_per_player"] = 0
	else:
		params["map_size"] = int(_map_size)
		params["map_seed"] = 42
		params["debug_units_per_player"] = _units_per_player
		params["debug_unit_spacing"] = UNIT_SPACING
	SimulationManager.initialize_game(params)
	if _resource_count > 0:
		for i in maxi(0, _resource_count - SimulationManager.resource_count):
			SimulationManager.debug_spawn_resource("wood", _random_point(_map_size * 0.45), 100, 1.0, 1.0)
	if _map_mode == "random":
		_spawn_armies()
	else:
		_cache_unit_ids()
	var initial: Dictionary = SimulationManager.unit_positions_packed()
	for i in initial.ids.size():
		_initial_positions[initial.ids[i]] = initial.positions[i]
	if _with_hud:
		var hud := preload("res://ui/hud/HUDLayer.gd").new()
		add_child(hud)
		hud.setup($WorldRenderer, null, _camera)
		hud.set_minimap_world_half(_map_size * 0.5)
	if _map_mode != "random":
		_bake_navigation()
	else:
		_bake_ms = 0 # Random maps use GridBackedPathService, not Godot navmesh queries.
	print("BENCH config units_per_player=%s map=%s map_size=%s players=%s measure=%s" % [
		_units_per_player, _map_mode, int(_map_size), _players, _measure_seconds,
	])


func _parse_args() -> void:
	var total := DEFAULT_UNITS
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--units="):
			total = maxi(2, int(arg.get_slice("=", 1)))
		elif arg.begins_with("--resources="):
			_resource_count = maxi(0, int(arg.get_slice("=", 1)))
		elif arg.begins_with("--capture="):
			_capture_path = arg.get_slice("=", 1)
		elif arg == "--hud":
			_with_hud = true
		elif arg.begins_with("--map="):
			_map_mode = arg.get_slice("=", 1).to_lower()
		elif arg.begins_with("--measure="):
			_measure_seconds = maxf(5.0, float(arg.get_slice("=", 1)))
		elif arg.begins_with("--map_size="):
			_map_size = maxf(256.0, float(arg.get_slice("=", 1)))
			_map_size_given = true
		elif arg.begins_with("--players="):
			_players = clampi(int(arg.get_slice("=", 1)), 2, 8)
	_units_per_player = total / 2
	if _map_mode == "random":
		_units_per_player = maxi(1, total / _players)
		if not _map_size_given:
			_map_size = _size_for_players(_players)
		_map_size = minf(_map_size, 1024.0)
		_building_count = 0


# Khớp MapGenerator.SizeForPlayers: 2→256, 3→320, 4→384, 5–6→448, 7–8→512.
func _size_for_players(players: int) -> float:
	if players <= 2:
		return 256.0
	if players == 3:
		return 320.0
	if players == 4:
		return 384.0
	if players <= 6:
		return 448.0
	return 512.0


func _cache_unit_ids() -> void:
	_unit_ids_by_player.clear()
	# Debug spawn gán id liên tục 1..N rồi N+1..2N.
	for player: int in [1, 2]:
		var first := 1 + (player - 1) * _units_per_player
		var ids := PackedInt32Array()
		for i in _units_per_player:
			ids.append(first + i)
		_unit_ids_by_player[player] = ids


# Map random: mỗi phe nhận _units_per_player lính hỗn hợp xếp lưới trước nhà chính (hướng vào tâm map).
func _spawn_armies() -> void:
	_unit_ids_by_player.clear()
	var roster := ["militiaman", "archer", "spearman", "scout_cavalry"]
	var columns := int(ceil(sqrt(_units_per_player)))
	for player in range(1, _players + 1):
		var start: Vector3 = SimulationManager.player_start(player)
		var toward := Vector3(-start.x, 0.0, -start.z).normalized()
		var side := Vector3(-toward.z, 0.0, toward.x)
		var origin := start + toward * 16.0 - side * (columns * UNIT_SPACING * 0.5)
		var ids := PackedInt32Array()
		for i in _units_per_player:
			var pos := origin + side * ((i % columns) * UNIT_SPACING) + toward * (int(i / columns) * UNIT_SPACING)
			var id: int = SimulationManager.debug_spawn_unit(roster[i % roster.size()], player, pos)
			if id >= 0:
				ids.append(id)
		_unit_ids_by_player[player] = ids


func _process(delta: float) -> void:
	var now := Time.get_ticks_usec()
	var wall_delta := float(now - _last_frame_usec) / 1000000.0
	_last_frame_usec = now
	_elapsed = float(now - _started_usec) / 1000000.0
	_update_camera()
	_issue_moves(wall_delta)
	_run_path_queries()

	if not _stats_reset:
		_startup_max_frame_ms = maxf(_startup_max_frame_ms, wall_delta * 1000.0)
		if _scene_ready_s < 0.0 and $WorldRenderer.pending_resource_count() == 0 \
				and $WorldRenderer.resource_render_count() == SimulationManager.resource_count \
				and $WorldRenderer.unit_count() == SimulationManager.unit_count:
			_scene_ready_s = _elapsed
		if _scene_ready_s < 0.0 or _elapsed < maxf(WARMUP_SECONDS, _scene_ready_s + 1.0):
			return
		SimulationManager.reset_tick_stats()
		_stats_reset = true
		_measurement_start_usec = now
		print("BENCH measurement_start_s=%s scene_ready_s=%s" % [_elapsed, _scene_ready_s])
		return

	var frame_ms := wall_delta * 1000.0
	if frame_ms > 100.0:
		print("BENCH long_frame_ms=%s at=%s tick=%s process_ms=%s" % [frame_ms, _elapsed, SimulationManager.current_tick, Performance.get_monitor(Performance.TIME_PROCESS) * 1000.0])
	_frame_times.append(frame_ms)
	if frame_ms > _frame_max_ms:
		_frame_max_ms = frame_ms
		_frame_max_at = _elapsed
	var draw_calls := Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)
	_draw_calls_sum += draw_calls
	_draw_calls_max = maxf(_draw_calls_max, draw_calls)
	_nodes_max = maxf(_nodes_max, Performance.get_monitor(Performance.OBJECT_NODE_COUNT))
	_mem_max = maxf(_mem_max, Performance.get_monitor(Performance.MEMORY_STATIC))

	if float(now - _measurement_start_usec) / 1000000.0 >= _measure_seconds and (_map_mode == "random" or _path_done >= PATH_QUERIES):
		_report_and_quit()


func _build_world() -> void:
	_nav_region = NavigationRegion3D.new()
	_nav_region.name = "NavRegion"
	add_child(_nav_region)

	var ground_mat := StandardMaterial3D.new()
	ground_mat.albedo_color = Color(0.42, 0.55, 0.32)
	var ground := _static_box("Ground", Vector3(_map_size, 1.0, _map_size), ground_mat, null)
	ground.position.y = -0.5
	_nav_region.add_child(ground)
	if not "--flat-terrain" in OS.get_cmdline_user_args():
		ground.get_child(0).hide()
		var terrain := preload("res://nodes/visuals/TerrainVisual.gd").new()
		terrain.land_size=Vector2(_map_size,_map_size)
		_nav_region.add_child(terrain)

	if _building_count <= 0:
		return

	var building_mat := StandardMaterial3D.new()
	building_mat.albedo_color = Color(0.6, 0.5, 0.38)
	var sizes: Array[float] = [4.0, 6.0, 8.0]
	var meshes: Array[BoxMesh] = []
	var shapes: Array[BoxShape3D] = []
	for s in sizes:
		var box := BoxMesh.new()
		box.size = Vector3(s, s * 0.75, s)
		meshes.append(box)
		var shape := BoxShape3D.new()
		shape.size = box.size
		shapes.append(shape)

	var columns := int(ceil(sqrt(_building_count)))
	var spacing := (AREA * 2.0) / columns
	for i: int in _building_count:
		var kind := _rng.randi_range(0, sizes.size() - 1)
		var b := _static_box("Building_%d" % i, meshes[kind].size, building_mat, meshes[kind], shapes[kind])
		var x := -AREA + (i % columns + 0.5) * spacing + _rng.randf_range(-2.0, 2.0)
		var z := -AREA + (int(i / columns) + 0.5) * spacing + _rng.randf_range(-2.0, 2.0)
		b.position = Vector3(x, sizes[kind] * 0.375, z)
		_nav_region.add_child(b)


func _static_box(node_name: String, size: Vector3, mat: Material, mesh: BoxMesh, shape: BoxShape3D = null) -> StaticBody3D:
	var body := StaticBody3D.new()
	body.name = node_name
	var visual := MeshInstance3D.new()
	if mesh == null:
		mesh = BoxMesh.new()
		mesh.size = size
	visual.mesh = mesh
	visual.material_override = mat
	body.add_child(visual)
	var col := CollisionShape3D.new()
	if shape == null:
		shape = BoxShape3D.new()
		shape.size = size
	col.shape = shape
	body.add_child(col)
	return body


func _bake_navigation() -> void:
	var nav_mesh := NavigationMesh.new()
	nav_mesh.cell_size = NAV_CELL_SIZE
	nav_mesh.cell_height = NAV_CELL_HEIGHT
	nav_mesh.agent_radius = 0.5
	nav_mesh.agent_height = 1.75
	nav_mesh.geometry_parsed_geometry_type = NavigationMesh.PARSED_GEOMETRY_STATIC_COLLIDERS
	var half := mini(256.0, _map_size * 0.25)
	nav_mesh.filter_baking_aabb = AABB(Vector3(-half, -5, -half), Vector3(half * 2.0, 20, half * 2.0))
	_nav_region.navigation_mesh = nav_mesh
	_nav_region.bake_finished.connect(_on_bake_finished)
	_bake_started_ms = Time.get_ticks_msec()
	_nav_region.bake_navigation_mesh(true)


func _on_bake_finished() -> void:
	_bake_ms = Time.get_ticks_msec() - _bake_started_ms
	NavigationServer3D.map_changed.connect(_on_map_changed, CONNECT_ONE_SHOT)


func _on_map_changed(_map: RID) -> void:
	for i in PATH_QUERIES:
		_path_queue.append([_random_point(200.0), _random_point(200.0)])


func _run_path_queries() -> void:
	if _path_queue.is_empty():
		return
	var map := get_world_3d().navigation_map
	var frame_ms := 0.0
	for i in mini(PATH_QUERIES_PER_FRAME, _path_queue.size()):
		var query: Array = _path_queue.pop_front()
		var start := Time.get_ticks_usec()
		var path := NavigationServer3D.map_get_path(map, query[0], query[1], true)
		frame_ms += (Time.get_ticks_usec() - start) / 1000.0
		_path_done += 1
		if path.size() >= 2:
			_path_found += 1
	_path_total_ms += frame_ms
	_path_frame_max_ms = maxf(_path_frame_max_ms, frame_ms)


func _issue_moves(delta: float) -> void:
	_since_move += delta
	if _since_move < MOVE_INTERVAL:
		return
	_since_move = 0.0
	for player: int in _unit_ids_by_player.keys():
		var ids: PackedInt32Array = _unit_ids_by_player.get(player, PackedInt32Array())
		if ids.is_empty():
			continue
		for group_start in range(0, ids.size(), MOVE_GROUP_SIZE):
			var group := PackedInt32Array()
			for k in mini(MOVE_GROUP_SIZE, ids.size() - group_start):
				group.append(ids[group_start + k])
			SimulationManager.submit_command("move", {
				"player_id": player,
				"unit_ids": group,
				"destination": _random_point(AREA),
			})


func _update_camera() -> void:
	var phase := 0.5 - 0.5 * cos(TAU * _elapsed / ZOOM_PERIOD)
	var height := lerpf(ZOOM_MIN, ZOOM_MAX, phase)
	_camera.position = Vector3(0, height, height)
	_camera.look_at(Vector3.ZERO)


func _random_point(half: float) -> Vector3:
	return Vector3(_rng.randf_range(-half, half), 0.0, _rng.randf_range(-half, half))


func _report_and_quit() -> void:
	set_process(false)
	var sorted := _frame_times.duplicate()
	sorted.sort()
	var frames := sorted.size()
	if frames == 0:
		print("BENCH gate fps=false tick=false path=false reason=no_frames")
		get_tree().quit(1)
		return
	var total_ms := 0.0
	for t in sorted:
		total_ms += t
	var p50 := sorted[int(frames * 0.5)]
	var p99 := sorted[int(frames * 0.99)]
	var over_33 := 0
	var over_50 := 0
	for t in sorted:
		if t > 33.3:
			over_33 += 1
		if t > 50.0:
			over_50 += 1

	var displaced := 0
	for id in _initial_positions:
		var p: Vector3 = SimulationManager.get_unit_position(id)
		if p.is_finite() and p.distance_to(_initial_positions[id]) >= 1.0:
			displaced += 1
	var result := {
		"units_displaced_over_1wu": displaced,
		"scene_ready_s": _scene_ready_s,
		"startup_max_frame_ms": _startup_max_frame_ms,
		"measurement_seconds": total_ms / 1000.0,
		"simulation_ticks_per_second": SimulationManager.tick_samples / (total_ms / 1000.0),
		"units": SimulationManager.unit_count,
		"units_requested": _units_per_player * (_players if _map_mode == "random" else 2),
		"map_mode": _map_mode,
		"players": _players if _map_mode == "random" else 2,
		"resources": SimulationManager.resource_count,
		"hud": _with_hud,
		"static_visuals": $WorldRenderer.use_static_visuals,
		"sim_buildings": SimulationManager.building_count,
		"rendered_units": $WorldRenderer.unit_count(),
		"rendered_resources": $WorldRenderer.resource_render_count(),
		"pending_resources": $WorldRenderer.pending_resource_count(),
		"frame_clock": "monotonic_wall_time",
		"buildings": _building_count,
		"frames": frames,
		"fps_avg": frames / (total_ms / 1000.0),
		"fps_1pct_low": 1000.0 / p99,
		"frame_ms_p50": p50,
		"frame_ms_p99": p99,
		"frame_ms_max": sorted[frames - 1],
		"frame_max_at_s": _frame_max_at,
		"frames_over_33ms": over_33,
		"frames_over_50ms": over_50,
		"tick_samples": SimulationManager.tick_samples,
		"tick_ms_avg": SimulationManager.avg_tick_ms,
		"tick_ms_max": SimulationManager.max_tick_ms,
		"emit_ms_avg": SimulationManager.avg_emit_ms,
		"emit_ms_max": SimulationManager.max_emit_ms,
		"nav_bake_ms": _bake_ms,
		"path_queries": _path_done,
		"paths_found": _path_found,
		"path_total_ms": _path_total_ms,
		"path_frame_max_ms": _path_frame_max_ms,
		"draw_calls_avg": _draw_calls_sum / frames,
		"draw_calls_max": _draw_calls_max,
		"nodes_max": _nodes_max,
		"static_mem_mb_max": _mem_max / 1048576.0,
		"viewport_size": str(get_viewport().get_texture().get_size()),
		"msaa":get_viewport().msaa_3d,
		"render_scale":get_viewport().scaling_3d_scale,
		"gpu": RenderingServer.get_video_adapter_name(),
		"cpu": OS.get_processor_name(),
	}
	var stages: Dictionary = SimulationManager.profile_stage_ms()
	for stage in stages:
		result["stage_%s_ms" % stage] = stages[stage]
	for key in result:
		print("BENCH %s=%s" % [key, str(result[key])])

	var pass_fps: bool = result.fps_avg >= 60.0
	var pass_frame: bool = result.frame_ms_p99 <= 1000.0 / 60.0
	var pass_realtime: bool = result.simulation_ticks_per_second >= 19.0
	print("BENCH strict_gate frame_p99=%s realtime=%s" % [pass_frame, pass_realtime])
	var pass_tick: bool = result.tick_ms_avg < 20.0 and result.tick_ms_max < 50.0
	var pass_path: bool = _map_mode == "random" or (result.path_frame_max_ms < 50.0 and _path_done == PATH_QUERIES and _path_found > 0)
	print("BENCH gate fps=%s tick=%s path=%s" % [pass_fps, pass_tick, pass_path])
	# A high average FPS must not conceal frame-time spikes or a slowing simulation.
	var exit_code := 0 if pass_fps and pass_frame and pass_realtime and pass_tick and pass_path else 1
	if _capture_path != "":
		await RenderingServer.frame_post_draw
		var image := get_viewport().get_texture().get_image()
		print("BENCH capture_error=%s" % image.save_png(_capture_path))
	# Release HUD/renderer resources before terminating the rendering device.
	for child in get_children():
		child.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	get_tree().quit(exit_code)

extends Node3D
## M1 spike: 500 unit + 200 building, plane 2048, camera zoom 10–80, 100 path query chia theo frame.
## In kết quả dạng "BENCH key=value" rồi tự thoát. Gate xem game-development-roadmap.md mục M1.

const UNITS_PER_PLAYER := 250
const UNIT_SPACING := 3.0
const BUILDING_COUNT := 200
const MAP_SIZE := 2048.0
const AREA := 120.0
const WARMUP_SECONDS := 3.0
const MEASURE_SECONDS := 60.0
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

var _bake_started_ms := 0
var _bake_ms := -1
var _path_queue: Array = []
var _frame_max_at := 0.0
var _frame_max_ms := 0.0
var _path_total_ms := 0.0
var _path_frame_max_ms := 0.0
var _path_found := 0
var _path_done := 0


func _ready() -> void:
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	_rng.seed = 42
	var nav_map := get_world_3d().navigation_map
	NavigationServer3D.map_set_cell_size(nav_map, NAV_CELL_SIZE)
	NavigationServer3D.map_set_cell_height(nav_map, NAV_CELL_HEIGHT)

	_build_world()
	SimulationManager.initialize_game({
		"map_size": int(MAP_SIZE),
		"map_seed": 42,
		"civilization_id": "default",
		"opponent_civilization_id": "default",
		"win_mode": "annihilation",
		"debug_units_per_player": UNITS_PER_PLAYER,
		"debug_unit_spacing": UNIT_SPACING,
	})
	_bake_navigation()


func _process(delta: float) -> void:
	_elapsed += delta
	_update_camera()
	_issue_moves(delta)
	_run_path_queries()

	if _elapsed < WARMUP_SECONDS:
		return
	if not _stats_reset:
		SimulationManager.reset_tick_stats()
		_stats_reset = true

	var frame_ms := delta * 1000.0
	_frame_times.append(frame_ms)
	if frame_ms > _frame_max_ms:
		_frame_max_ms = frame_ms
		_frame_max_at = _elapsed
	var draw_calls := Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)
	_draw_calls_sum += draw_calls
	_draw_calls_max = maxf(_draw_calls_max, draw_calls)
	_nodes_max = maxf(_nodes_max, Performance.get_monitor(Performance.OBJECT_NODE_COUNT))
	_mem_max = maxf(_mem_max, Performance.get_monitor(Performance.MEMORY_STATIC))

	if _elapsed >= WARMUP_SECONDS + MEASURE_SECONDS and _path_done >= PATH_QUERIES:
		_report_and_quit()


func _build_world() -> void:
	_nav_region = NavigationRegion3D.new()
	_nav_region.name = "NavRegion"
	add_child(_nav_region)

	var ground_mat := StandardMaterial3D.new()
	ground_mat.albedo_color = Color(0.42, 0.55, 0.32)
	var ground := _static_box("Ground", Vector3(MAP_SIZE, 1.0, MAP_SIZE), ground_mat, null)
	ground.position.y = -0.5
	_nav_region.add_child(ground)

	# Công trình giống cấu trúc thật: StaticBody3D + CollisionShape3D + MeshInstance3D.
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

	var columns := int(ceil(sqrt(BUILDING_COUNT)))
	var spacing := (AREA * 2.0) / columns
	for i: int in BUILDING_COUNT:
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
	nav_mesh.filter_baking_aabb = AABB(Vector3(-256, -5, -256), Vector3(512, 20, 512))
	_nav_region.navigation_mesh = nav_mesh
	_nav_region.bake_finished.connect(_on_bake_finished)
	_bake_started_ms = Time.get_ticks_msec()
	_nav_region.bake_navigation_mesh(true)


func _on_bake_finished() -> void:
	_bake_ms = Time.get_ticks_msec() - _bake_started_ms
	NavigationServer3D.map_changed.connect(_on_map_changed, CONNECT_ONE_SHOT)


# Map chỉ đồng bộ region mới ở physics frame kế tiếp; query trước đó luôn rỗng.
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
	for player: int in [1, 2]:
		var first_id := 1 + (player - 1) * UNITS_PER_PLAYER
		for group_start in range(0, UNITS_PER_PLAYER, MOVE_GROUP_SIZE):
			var ids := PackedInt32Array()
			for k in mini(MOVE_GROUP_SIZE, UNITS_PER_PLAYER - group_start):
				ids.append(first_id + group_start + k)
			SimulationManager.submit_command("move", {
				"player_id": player,
				"unit_ids": ids,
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
	var sorted := _frame_times.duplicate()
	sorted.sort()
	var frames := sorted.size()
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

	var result := {
		"units": SimulationManager.unit_count,
		"rendered_units": $WorldRenderer.unit_count(),
		"buildings": BUILDING_COUNT,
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
		"gpu": RenderingServer.get_video_adapter_name(),
		"cpu": OS.get_processor_name(),
	}
	for key in result:
		print("BENCH %s=%s" % [key, str(result[key])])

	var pass_fps: bool = result.fps_avg >= 30.0
	var pass_tick: bool = result.tick_ms_avg < 20.0 and result.tick_ms_max < 50.0
	var pass_path: bool = result.path_frame_max_ms < 50.0 and _path_done == PATH_QUERIES and _path_found > 0
	print("BENCH gate fps=%s tick=%s path=%s" % [pass_fps, pass_tick, pass_path])
	get_tree().quit(0 if pass_fps and pass_tick and pass_path else 1)

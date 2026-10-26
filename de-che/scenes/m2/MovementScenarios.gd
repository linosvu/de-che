extends Node3D
## Kịch bản nghiệm thu M2 (game-development-roadmap.md mục M2) trên navmesh thật.
## Chạy: godot --headless --path . res://scenes/m2/MovementScenarios.tscn
## In "SCENARIO <tên> PASS|FAIL" cho từng kịch bản, "GATE ..." cho gate M2, rồi thoát 0 nếu tất cả đạt.
##
## Bố cục map (mỗi kịch bản một dải z riêng):
##   z=-90  kịch bản 1, 5: đất trống
##   z=-50  kịch bản 2: tường x=0 dài 16 wu
##   z=0    kịch bản 3: tường x=0 dài 60 wu, khe 4 wu ở giữa
##   z=50   kịch bản 4: đất trống, hai nhóm đối đầu
##   z=90   kịch bản 6: chuồng kín 12×12 ở x=0, khối đặc 4×4 ở x=15

const TIME_SCALE := 4.0
const GAME_SPEED := 2.0
const WATCHDOG_REAL_SECONDS := 180.0
const MAP_HALF := 120.0
const NAV_CELL_SIZE := 0.25
const NAV_CELL_HEIGHT := 0.25
const NAV_AGENT_RADIUS := 0.5
const WALL_HEIGHT := 3.0
const MAX_VISUAL_DEVIATION := 2.0
const SLOT_RADIUS := 4.0
const S2_WALL := Rect2(-1.0, -58.0, 2.0, 16.0)        # x, z, rộng, sâu trên mặt XZ
const PEN_CENTER := Vector3(0, 0, 90)
const PEN_HALF := 6.0
const BLOCK_CENTER := Vector3(15, 0, 90)
const BLOCK_HALF := 2.0

@onready var _renderer = $WorldRenderer

var _nav_region: NavigationRegion3D
var _wall_mat := StandardMaterial3D.new()
var _results: Array[String] = []
var _failed := 0
var _alerts: Array = []
var _tracked := PackedInt32Array()
var _max_deviation := 0.0
var _path_budget_ok := true


func _ready() -> void:
	get_tree().create_timer(WATCHDOG_REAL_SECONDS, true, false, true).timeout.connect(func():
		print("SCENARIO watchdog: quá %d s thời gian thực" % WATCHDOG_REAL_SECONDS)
		get_tree().quit(2))
	var map := get_world_3d().navigation_map
	NavigationServer3D.map_set_cell_size(map, NAV_CELL_SIZE)
	NavigationServer3D.map_set_cell_height(map, NAV_CELL_HEIGHT)
	_build_world()
	SimulationManager.tick_completed.connect(_on_tick)
	_nav_region.bake_finished.connect(func():
		NavigationServer3D.map_changed.connect(func(_m): _run_all(), CONNECT_ONE_SHOT), CONNECT_ONE_SHOT)
	_nav_region.bake_navigation_mesh(true)


func _process(_delta: float) -> void:
	for id in _tracked:
		var visual: Vector3 = _renderer.get_visual_position(id)
		var actual: Vector3 = SimulationManager.get_unit_position(id)
		if visual.is_finite() and actual.is_finite():
			_max_deviation = maxf(_max_deviation, visual.distance_to(actual))


func _on_tick(diff) -> void:
	_alerts.append_array(diff.alerts)


# --- Kịch bản ---------------------------------------------------------------

func _run_all() -> void:
	Engine.time_scale = TIME_SCALE
	await _scenario_1_single_unit()
	await _scenario_2_around_wall()
	await _scenario_3_chokepoint()
	await _scenario_4_opposing_groups()
	await _scenario_5_retarget_same_tick()
	await _scenario_6_unreachable()
	await _scenario_7_open_space()
	await _scenario_8_acute_corner()
	Engine.time_scale = 1.0

	for line in _results:
		print(line)
	var deviation_ok := _max_deviation <= MAX_VISUAL_DEVIATION
	print("GATE max_visual_deviation=%.3f ok=%s" % [_max_deviation, deviation_ok])
	print("GATE path_requests_bounded=%s" % _path_budget_ok)
	var ok := _failed == 0 and deviation_ok and _path_budget_ok
	print("SCENARIO %s (%d kịch bản lỗi)" % ["ALL PASS" if ok else "FAIL", _failed])
	get_tree().quit(0 if ok else 1)


func _scenario_1_single_unit() -> void:
	var ids := await _start([[1, Vector3(-30, 0, -90)]])
	var target := Vector3(-20, 0, -90)
	_move(1, ids, target)
	var idle := await _wait_idle(ids, 200)
	var gap := _xz_distance(SimulationManager.get_unit_position(ids[0]), target)
	_report("1 một unit", idle and gap < 0.1, "idle=%s lệch=%.3f" % [idle, gap])
	_check_path_budget(ids)


func _scenario_2_around_wall() -> void:
	var ids := await _start(_grid(1, 10, Vector3(-10, 0, -50.6), 5, 1.2))
	var target := Vector3(10, 0, -50)
	_move(1, ids, target)
	var inside_wall := 0
	var idle := false
	for i in 900:
		await SimulationManager.tick_completed
		for id in ids:
			var p: Vector3 = SimulationManager.get_unit_position(id)
			if S2_WALL.grow(-0.1).has_point(Vector2(p.x, p.z)):
				inside_wall += 1
		if _all_idle(ids):
			idle = true
			break
	var far := _count_far(ids, target, SLOT_RADIUS + 0.5)
	_report("2 vòng qua vật cản", idle and inside_wall == 0 and far == 0,
		"idle=%s xuyên_tường=%d ngoài_4wu=%d" % [idle, inside_wall, far])
	_check_path_budget(ids)


func _scenario_3_chokepoint() -> void:
	var ids := await _start(_grid(1, 50, Vector3(-24, 0, -3), 10, 1.2))
	_move(1, ids, Vector3(14, 0, 0))
	var idle := await _wait_idle(ids, 5000)
	var not_through := 0
	for id in ids:
		if SimulationManager.get_unit_position(id).x < 2.0:
			not_through += 1
	var stuck := _count_alerts("path_blocked")
	_report("3 50 unit qua khe", idle and not_through == 0 and stuck == 0,
		"idle=%s chưa_qua=%d alert_kẹt=%d" % [idle, not_through, stuck])
	_check_path_budget(ids)


func _scenario_4_opposing_groups() -> void:
	var spawns := _grid(1, 50, Vector3(-26, 0, 44.6), 5, 1.2) + _grid(2, 50, Vector3(21, 0, 44.6), 5, 1.2)
	var ids := await _start(spawns)
	var left := ids.slice(0, 50)
	var right := ids.slice(50)
	_move(1, left, Vector3(20, 0, 50))
	_move(2, right, Vector3(-20, 0, 50))
	var idle := await _wait_idle(ids, 1200)
	var wrong := 0
	for id in left:
		if SimulationManager.get_unit_position(id).x < 10.0:
			wrong += 1
	for id in right:
		if SimulationManager.get_unit_position(id).x > -10.0:
			wrong += 1
	var stuck := _count_alerts("path_blocked")
	_report("4 hai nhóm 50 ngược chiều", idle and wrong == 0 and stuck == 0,
		"idle=%s chưa_tới=%d alert_kẹt=%d" % [idle, wrong, stuck])
	_check_path_budget(ids)


func _scenario_5_retarget_same_tick() -> void:
	var ids := await _start([[1, Vector3(0, 0, -90)]])
	_move(1, ids, Vector3(30, 0, -90))
	await _ticks(10)
	var second := Vector3(0, 0, -75)
	_move(1, ids, second)
	var diff = await SimulationManager.tick_completed
	var target := Vector3.INF
	for unit in diff.updated_units:
		if unit["unit_id"] == ids[0]:
			target = unit["target_position"]
	var gap := _xz_distance(target, second) if target.is_finite() else INF
	_report("5 lệnh mới thay path trong cùng tick", gap < 0.1, "lệch_đích_mới=%.3f" % gap)


# Nhóm đứng trước một tường dài, khoảng trống phía trên rộng. Họ phải tỏa ra và qua cùng lúc.
func _scenario_7_open_space() -> void:
	var ids := await _start(_grid(1, 10, Vector3(-16, 0, -114), 2, 1.2))
	var target := Vector3(16, 0, -112)
	_move(1, ids, target)
	var crossed := {}
	var zs: Array[float] = []
	var inside := 0
	for i in 700:
		await SimulationManager.tick_completed
		for id in ids:
			var p: Vector3 = SimulationManager.get_unit_position(id)
			if p.x > -0.7 and p.x < 0.7 and p.z > -118.2 and p.z < -101.8:
				inside += 1
			if p.x > 2.0 and not crossed.has(id):
				crossed[id] = SimulationManager.current_tick
				zs.append(p.z)
		if crossed.size() == ids.size() and _all_idle(ids):
			break
	var spread := 0.0
	if zs.size() >= 2:
		zs.sort()
		spread = zs[zs.size() - 1] - zs[0]
	var wait := 9999
	if crossed.size() == ids.size():
		var ticks: Array = crossed.values()
		ticks.sort()
		wait = int(ticks[ticks.size() - 1]) - int(ticks[0])
	var far := _count_far(ids, target, SLOT_RADIUS + 0.5)
	var ok := inside == 0 and crossed.size() == ids.size() and spread >= 2.4 and wait <= 130 \
		and _all_idle(ids) and far == 0 and _count_alerts("path_blocked") == 0
	_report("7 nhóm không xếp hàng khi còn khoảng trống", ok,
		"spread=%.2f wait=%d inside=%d qua=%d/%d far=%d" % [spread, wait, inside, crossed.size(), ids.size(), far])
	_check_path_budget(ids)


func _scenario_8_acute_corner() -> void:
	var spawns := _grid(1, 20, Vector3(58, 0, -2), 4, 1.2)
	var ids := await _start(spawns)
	_move(1, ids, Vector3(84, 0, 0))
	var crossed := {}
	var idle_early := 0
	var inside := 0
	for i in 900:
		await SimulationManager.tick_completed
		for id in ids:
			var p: Vector3 = SimulationManager.get_unit_position(id)
			var in_wall := p.x > 69.2 and p.x < 70.8 and p.z > -11.2 and p.z < 11.2
			var in_block := p.x > 74.2 and p.x < 77.8 and p.z > -9.8 and p.z < -6.2
			if in_wall or in_block:
				inside += 1
			if p.x > 80.0 and not crossed.has(id):
				crossed[id] = SimulationManager.current_tick
			elif not crossed.has(id) and _renderer.get_unit_info(id).get("behavior", "") == "idle":
				idle_early += 1
		if crossed.size() == ids.size() and _all_idle(ids):
			break
	var far := _count_far(ids, Vector3(84, 0, 0), SLOT_RADIUS + 0.5)
	var first_hash: int = SimulationManager.compute_state_hash()
	var first_order := _crossing_order(crossed)
	var repeat := await _repeat_crossing(spawns)
	var same_hash: bool = first_hash == int(repeat["hash"])
	var same_order: bool = first_order == repeat["order"]
	var ok: bool = inside == 0 and idle_early == 0 and crossed.size() == ids.size() and far == 0 \
		and _count_alerts("path_blocked") == 0 and same_hash and same_order
	_report("8 góc gấp wall + block", ok,
		"qua=%d/%d inside=%d idle_som=%d far=%d hash=%s order=%s" % [crossed.size(), ids.size(), inside, idle_early, far, first_hash == repeat["hash"], first_order == repeat["order"]])
	_check_path_budget(ids)


func _crossing_order(crossed: Dictionary) -> Array:
	var rows: Array = []
	for id in crossed:
		rows.append({"id": id, "tick": int(crossed[id])})
	rows.sort_custom(func(a, b): return a["tick"] < b["tick"] or (a["tick"] == b["tick"] and a["id"] < b["id"]))
	var order: Array = []
	for row in rows:
		order.append(row["id"])
	return order


func _repeat_crossing(spawns: Array) -> Dictionary:
	var repeat := await _start(spawns)
	_move(1, repeat, Vector3(84, 0, 0))
	var crossed := {}
	for i in 900:
		await SimulationManager.tick_completed
		for id in repeat:
			var p: Vector3 = SimulationManager.get_unit_position(id)
			if p.x > 80.0 and not crossed.has(id):
				crossed[id] = SimulationManager.current_tick
		if crossed.size() == repeat.size() and _all_idle(repeat):
			break
	var hash: int = SimulationManager.compute_state_hash()
	return {"hash": hash, "order": _crossing_order(crossed)}


func _scenario_6_unreachable() -> void:
	var ids := await _start([[1, Vector3(-15, 0, 90)], [1, Vector3(30, 0, 90)]])
	_move(1, PackedInt32Array([ids[0]]), PEN_CENTER)
	_move(1, PackedInt32Array([ids[1]]), BLOCK_CENTER)
	await _ticks(2)
	var alerts := _count_alerts("path_blocked")
	var idle := await _wait_idle(ids, 1400)
	var pen_pos: Vector3 = SimulationManager.get_unit_position(ids[0])
	var outside_pen := absf(pen_pos.x - PEN_CENTER.x) > PEN_HALF or absf(pen_pos.z - PEN_CENTER.z) > PEN_HALF
	var block_gap := _xz_distance(SimulationManager.get_unit_position(ids[1]), BLOCK_CENTER)
	var ok := alerts == 2 and idle and outside_pen and block_gap >= BLOCK_HALF and block_gap < BLOCK_HALF + 1.5
	_report("6 đích không tới được", ok,
		"alert=%d idle=%s ngoài_chuồng=%s cách_khối=%.2f" % [alerts, idle, outside_pen, block_gap])


# --- Tiện ích ---------------------------------------------------------------

func _start(spawns: Array) -> PackedInt32Array:
	SimulationManager.initialize_game({"path_service": "navigation", "debug_units_per_player": 0})
	SimulationManager.set_game_speed(GAME_SPEED)
	var ids := PackedInt32Array()
	for s in spawns:
		ids.append(SimulationManager.debug_spawn_unit("villager", s[0], s[1]))
	_tracked = ids
	await _ticks(1)
	_alerts.clear()
	return ids


func _grid(player: int, count: int, origin: Vector3, columns: int, spacing: float) -> Array:
	var spawns: Array = []
	for i in count:
		spawns.append([player, origin + Vector3((i % columns) * spacing, 0, (i / columns) * spacing)])
	return spawns


func _move(player: int, ids: PackedInt32Array, destination: Vector3) -> void:
	SimulationManager.submit_command("move", {"player_id": player, "unit_ids": ids, "destination": destination})


func _ticks(count: int) -> void:
	for i in count:
		await SimulationManager.tick_completed


func _wait_idle(ids: PackedInt32Array, max_ticks: int) -> bool:
	await _ticks(1)
	for i in max_ticks:
		if _all_idle(ids):
			return true
		await SimulationManager.tick_completed
	return _all_idle(ids)


func _all_idle(ids: PackedInt32Array) -> bool:
	for id in ids:
		if _renderer.get_unit_info(id).get("behavior", "") != "idle":
			return false
	return true


func _count_far(ids: PackedInt32Array, target: Vector3, radius: float) -> int:
	var far := 0
	for id in ids:
		if _xz_distance(SimulationManager.get_unit_position(id), target) > radius:
			far += 1
	return far


func _count_alerts(type: String) -> int:
	var n := 0
	for a in _alerts:
		if a["type"] == type:
			n += 1
	return n


# Gate "không gọi pathfinding mỗi tick": mỗi unit tối đa 1 path lúc nhận lệnh + repath khi kẹt (mỗi 2 s, bỏ cuộc ở 5 s).
func _check_path_budget(ids: PackedInt32Array) -> void:
	var requests: int = SimulationManager.path_requests
	if requests > ids.size() * 80:
		_path_budget_ok = false
	_results.append("  path_requests=%d units=%d ticks=%d" % [requests, ids.size(), SimulationManager.current_tick])


func _report(scenario: String, ok: bool, detail: String) -> void:
	if not ok:
		_failed += 1
	_results.append("SCENARIO %s %s (%s)" % [scenario, "PASS" if ok else "FAIL", detail])


static func _xz_distance(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()


# --- Map ---------------------------------------------------------------------

func _build_world() -> void:
	_nav_region = NavigationRegion3D.new()
	_nav_region.name = "NavRegion"
	add_child(_nav_region)
	_wall_mat.albedo_color = Color(0.55, 0.5, 0.45)

	var ground_mat := StandardMaterial3D.new()
	ground_mat.albedo_color = Color(0.42, 0.55, 0.32)
	var ground := _box("Ground", Vector3(MAP_HALF * 2, 1, MAP_HALF * 2), Vector3(0, -0.5, 0), ground_mat)
	ground.collision_layer = 4   # Terrain

	_wall("WallS2", Vector3(0, 0, -50), Vector3(2, WALL_HEIGHT, 16))
	_wall("WallS7", Vector3(0, 0, -110), Vector3(2, WALL_HEIGHT, 18))
	_wall("WallS8", Vector3(70, 0, 0), Vector3(2, WALL_HEIGHT, 24))
	_wall("BlockS8", Vector3(76, 0, -8), Vector3(4, WALL_HEIGHT, 4))
	_wall("WallS3North", Vector3(0, 0, -16), Vector3(2, WALL_HEIGHT, 28))
	_wall("WallS3South", Vector3(0, 0, 16), Vector3(2, WALL_HEIGHT, 28))
	var pen := PEN_HALF
	_wall("PenN", PEN_CENTER + Vector3(0, 0, -pen), Vector3(pen * 2 + 1, WALL_HEIGHT, 1))
	_wall("PenS", PEN_CENTER + Vector3(0, 0, pen), Vector3(pen * 2 + 1, WALL_HEIGHT, 1))
	_wall("PenW", PEN_CENTER + Vector3(-pen, 0, 0), Vector3(1, WALL_HEIGHT, pen * 2 + 1))
	_wall("PenE", PEN_CENTER + Vector3(pen, 0, 0), Vector3(1, WALL_HEIGHT, pen * 2 + 1))
	_wall("Block", BLOCK_CENTER, Vector3(BLOCK_HALF * 2, WALL_HEIGHT, BLOCK_HALF * 2))

	var nav_mesh := NavigationMesh.new()
	nav_mesh.cell_size = NAV_CELL_SIZE
	nav_mesh.cell_height = NAV_CELL_HEIGHT
	nav_mesh.agent_radius = NAV_AGENT_RADIUS
	nav_mesh.agent_height = 1.75
	nav_mesh.geometry_parsed_geometry_type = NavigationMesh.PARSED_GEOMETRY_STATIC_COLLIDERS
	nav_mesh.filter_baking_aabb = AABB(Vector3(-MAP_HALF, -5, -MAP_HALF), Vector3(MAP_HALF * 2, 20, MAP_HALF * 2))
	_nav_region.navigation_mesh = nav_mesh


func _wall(node_name: String, base_center: Vector3, size: Vector3) -> void:
	var body := _box(node_name, size, base_center + Vector3(0, size.y * 0.5, 0), _wall_mat)
	body.collision_layer = 2   # Buildings


func _box(node_name: String, size: Vector3, center: Vector3, mat: Material) -> StaticBody3D:
	var body := StaticBody3D.new()
	body.name = node_name
	body.collision_mask = 0
	body.position = center
	var mesh := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size = size
	mesh.mesh = box
	mesh.material_override = mat
	body.add_child(mesh)
	var shape := BoxShape3D.new()
	shape.size = size
	var col := CollisionShape3D.new()
	col.shape = shape
	body.add_child(col)
	_nav_region.add_child(body)
	return body

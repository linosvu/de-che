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
##   x=-70  kịch bản 10: bản sao đúng kích thước Playground
## Chỉ chạy kịch bản 10: thêm "-- --only-sweep" sau đường dẫn scene.

const TIME_SCALE := 4.0
const GAME_SPEED := 2.0
const WATCHDOG_REAL_SECONDS := 400.0
const MAP_HALF := 120.0
const NAV_CELL_SIZE := 0.25
const NAV_CELL_HEIGHT := 0.25
const NAV_AGENT_RADIUS := 0.5
const WALL_HEIGHT := 3.0
const MAX_VISUAL_DEVIATION := 2.0
# Một bước đi (0,175) cộng độ đẩy va chạm mềm tối đa (0,15); unit không được dịch tức thời vào ô.
const MAX_TICK_JUMP := 0.4
const SLOT_RADIUS := 4.0
const S2_WALL := Rect2(-1.0, -58.0, 2.0, 16.0)        # x, z, rộng, sâu trên mặt XZ
const PEN_CENTER := Vector3(0, 0, 90)
const PEN_HALF := 6.0
const BLOCK_CENTER := Vector3(15, 0, 90)
const BLOCK_HALF := 2.0
const S10_ORIGIN := Vector3(-70, 0, 0)

@onready var _renderer = $WorldRenderer

var _nav_region: NavigationRegion3D
var _wall_mat := StandardMaterial3D.new()
var _results: Array[String] = []
var _failed := 0
var _alerts: Array = []
var _tracked := PackedInt32Array()
var _max_deviation := 0.0
var _path_budget_ok := true
var _last_tick_pos := {}
var _max_jump := 0.0
var _max_jump_info := ""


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
	# initialize_game publishes tick 0 before _start replaces the previous IDs.
	# Missing old units return INF; they are not movement samples.
	if diff.tick == 0:
		_last_tick_pos.clear()
		return
	_alerts.append_array(diff.alerts)
	for id in _tracked:
		var p: Vector3 = SimulationManager.get_unit_position(id)
		if not p.is_finite():
			_max_jump = INF
			_max_jump_info = "non-finite position #%d tick=%d" % [id, diff.tick]
			continue
		if _last_tick_pos.has(id):
			var j := _xz_distance(p, _last_tick_pos[id])
			if j > _max_jump:
				_max_jump = j
				_max_jump_info = "#%d %s->%s tick=%d" % [id, _last_tick_pos[id], p, SimulationManager.current_tick]
		_last_tick_pos[id] = p


# --- Kịch bản ---------------------------------------------------------------

func _run_all() -> void:
	Engine.time_scale = TIME_SCALE
	if OS.get_cmdline_user_args().has("--only-sweep"):
		await _scenario_10_playground_sweep()
		for line in _results:
			print(line)
		print("GATE max_visual_deviation=%.3f max_tick_jump=%.3f %s" % [_max_deviation, _max_jump, _max_jump_info])
		get_tree().quit(0 if _failed == 0 else 1)
		return
	await _scenario_1_single_unit()
	await _scenario_2_around_wall()
	await _scenario_3_chokepoint()
	await _scenario_4_opposing_groups()
	await _scenario_5_retarget_same_tick()
	await _scenario_6_unreachable()
	await _scenario_7_open_space()
	await _scenario_8_acute_corner()
	await _scenario_9_playground_gap()
	await _scenario_10_playground_sweep()
	Engine.time_scale = 1.0

	for line in _results:
		print(line)
	var deviation_ok := _max_deviation <= MAX_VISUAL_DEVIATION
	print("GATE max_visual_deviation=%.3f ok=%s" % [_max_deviation, deviation_ok])
	print("GATE path_requests_bounded=%s" % _path_budget_ok)
	var jump_ok := _max_jump <= MAX_TICK_JUMP
	print("GATE max_tick_jump=%.3f ok=%s %s" % [_max_jump, jump_ok, _max_jump_info])
	var ok := _failed == 0 and deviation_ok and _path_budget_ok and jump_ok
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
	var ok := inside == 0 and crossed.size() == ids.size() and wait <= 80 \
		and _all_idle(ids) and far == 0 and _count_alerts("path_blocked") == 0
	_report("7 nhóm qua khoảng trống theo một tuyến", ok,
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


# Đúng bố cục Playground: hai tường x=0 chừa khe z[-2,4], khối (-9,12) và (9,-6).
# Cả nhóm phải theo một tuyến qua khe; không unit nào đi vòng đầu tường hay ra xa quá 5 wu.
func _scenario_9_playground_gap() -> void:
	var cases := [
		{"count": 20, "columns": 5, "offset": 0.0, "reverse": false},
		{"count": 20, "columns": 5, "offset": 10.0, "reverse": false},
		{"count": 20, "columns": 5, "offset": -10.0, "reverse": false},
		{"count": 20, "columns": 5, "offset": 0.0, "reverse": true},
		{"count": 40, "columns": 8, "offset": 0.0, "reverse": false},
	]
	var failures: Array[String] = []
	for c in cases:
		var count: int = c["count"]
		var columns: int = c["columns"]
		var offset: float = c["offset"]
		var reverse: bool = c["reverse"]
		var origin_x := 26.0 if reverse else -26.0
		var target_x := -26.0 if reverse else 26.0
		var spawns := _grid(1, count, Vector3(origin_x, 0, -2.0 + offset), columns, 1.2)
		var ids := await _start(spawns)
		var target := Vector3(target_x, 0, offset)
		_move(1, ids, target)
		var crossed := {}
		var crossed_z := {}
		var idle_early := 0
		var inside := 0
		var stray := 0
		var closest := 99.0
		var travelled := {}
		var previous := {}
		for id in ids:
			travelled[id] = 0.0
			previous[id] = SimulationManager.get_unit_position(id)
		for i in 1400:
			await SimulationManager.tick_completed
			for a in range(ids.size()):
				var pa: Vector3 = SimulationManager.get_unit_position(ids[a])
				travelled[ids[a]] = float(travelled[ids[a]]) + _xz_distance(previous[ids[a]], pa)
				previous[ids[a]] = pa
				if _inside_playground_obstacle(pa):
					inside += 1
				var past_gap: bool = pa.x > 2.0 if not reverse else pa.x < -2.0
				if past_gap and not crossed.has(ids[a]):
					crossed[ids[a]] = SimulationManager.current_tick
					crossed_z[ids[a]] = pa.z
					if pa.z < -2.5 or pa.z > 4.5:
						stray += 1
				elif not crossed.has(ids[a]) and _renderer.get_unit_info(ids[a]).get("behavior", "") == "idle":
					idle_early += 1
				for b in range(a + 1, ids.size()):
					var gap := _xz_distance(pa, SimulationManager.get_unit_position(ids[b]))
					closest = minf(closest, gap)
			if crossed.size() == ids.size() and _all_idle(ids):
				break
		var far := 0
		var far_pos := ""
		for id in ids:
			var fp: Vector3 = SimulationManager.get_unit_position(id)
			if _xz_distance(fp, target) > SLOT_RADIUS + 1.0:
				far += 1
				if far_pos == "":
					far_pos = "(%.1f,%.1f)" % [fp.x, fp.z]
		var longest := 0.0
		for id in ids:
			longest = maxf(longest, float(travelled[id]))
		var direct := _xz_distance(Vector3(origin_x, 0, offset), target)
		var label := "%d unit offset=%.0f %s" % [count, offset, "ngược" if reverse else "xuôi"]
		var ok := inside == 0 and idle_early == 0 and stray == 0 and crossed.size() == ids.size() \
			and far == 0 and _count_alerts("path_blocked") == 0 and closest >= 0.05 \
			and longest <= direct * 1.25 + 8.0
		if not ok:
			failures.append("%s inside=%d idle_som=%d lech_khe=%d qua=%d/%d far=%d%s gan_nhat=%.2f di=%.1f" % [
				label, inside, idle_early, stray, crossed.size(), ids.size(), far, far_pos, closest, longest])
	_report("9 nhóm theo một tuyến qua khe Playground", failures.is_empty(),
		"dat" if failures.is_empty() else "; ".join(failures))


# Bản sao Playground (tường kết thúc ở z=-22 và z=24, khe z[-2,4]) với quân xuất phát như Playground.
# Chuỗi lệnh nối tiếp nhau như người chơi bấm; mỗi lệnh mọi unit phải về gần đích, không kẹt, không alert,
# và xếp đội hình không giật. Thêm "--verbose" để in từng lệnh.
func _scenario_10_playground_sweep() -> void:
	var spawns := _grid(1, 20, S10_ORIGIN + Vector3(-28, 0, 0), 5, 2.0)
	var ids := await _start(spawns)
	var destinations := [
		Vector3(13, 0, -12), Vector3(-14, 0, 18), Vector3(14, 0, 18), Vector3(-12, 0, -18),
		Vector3(0, 0, 28), Vector3(13, 0, -12), Vector3(-24, 0, 3), Vector3(2, 0, 1),
		Vector3(20, 0, 0), Vector3(-5, 0, 22), Vector3(5, 0, -20), Vector3(-3, 0, -26),
		Vector3(16, 0, 10), Vector3(-16, 0, -6), Vector3(4, 0, 6), Vector3(13, 0, -12),
		# Sát tường rồi sang sát mặt bên kia.
		Vector3(3, 0, 12), Vector3(-3, 0, 12), Vector3(3, 0, 14), Vector3(-2.5, 0, -10),
		Vector3(2.5, 0, -10), Vector3(-3, 0, 18), Vector3(3, 0, 18),
	]
	var failures: Array[String] = []
	var worst_ticks := 0
	var max_step := 0.0
	var max_drift := 0.0
	var worst_settle := 0
	var reversals := 0
	var reversals_route := 0
	for d in destinations:
		var target: Vector3 = S10_ORIGIN + d
		_alerts.clear()
		var start_tick: int = SimulationManager.current_tick
		_move(1, ids, target)
		var idle := false
		var last := {}
		var drift := {}
		var prev_dir := {}
		var first_idle := -1
		await SimulationManager.tick_completed
		for id in ids:
			last[id] = SimulationManager.get_unit_position(id)
		for t in 900:
			await SimulationManager.tick_completed
			for id in ids:
				var p: Vector3 = SimulationManager.get_unit_position(id)
				var step := _xz_distance(p, last[id])
				var dir := Vector2(p.x - last[id].x, p.z - last[id].z)
				if step > 0.02 and prev_dir.has(id) and dir.dot(prev_dir[id]) < 0.0:
					if _xz_distance(p, target) < 6.0:
						reversals += 1
					else:
						reversals_route += 1
				if step > 0.02:
					prev_dir[id] = dir
				last[id] = p
				max_step = maxf(max_step, step)
				if _renderer.get_unit_info(id).get("behavior", "") == "idle":
					if first_idle < 0:
						first_idle = SimulationManager.current_tick
					drift[id] = float(drift.get(id, -step)) + step
			if _all_idle(ids):
				idle = true
				break
		for id in drift:
			max_drift = maxf(max_drift, float(drift[id]))
		if first_idle >= 0:
			worst_settle = maxi(worst_settle, SimulationManager.current_tick - first_idle)
		if OS.get_cmdline_user_args().has("--verbose"):
			print("SWEEP ->(%.0f,%.0f) ticks=%d settle=%d alerts=%s" % [d.x, d.z, SimulationManager.current_tick - start_tick,
				SimulationManager.current_tick - first_idle, str(_alerts.map(func(a): return "#%d %s %s" % [a["entity_id"], a.get("world_position", ""), a.get("message", "")]))])
		worst_ticks = maxi(worst_ticks, SimulationManager.current_tick - start_tick)
		var stuck: Array[String] = []
		for id in ids:
			var p: Vector3 = SimulationManager.get_unit_position(id)
			var moving: bool = _renderer.get_unit_info(id).get("behavior", "") != "idle"
			if moving or _xz_distance(p, target) > SLOT_RADIUS + 1.5:
				stuck.append("#%d(%.1f,%.1f)%s" % [id, p.x - S10_ORIGIN.x, p.z, "m" if moving else ""])
		var blocked := _count_alerts("path_blocked")
		if not idle or not stuck.is_empty() or blocked > 0:
			failures.append("->(%.0f,%.0f) alert=%d kẹt=%s" % [d.x, d.z, blocked, ",".join(stuck)])
	# Xếp đội hình mượt: unit đứng yên không bị đẩy trôi, gần đích hầu như không quay đầu.
	if max_drift > 0.05 or reversals > 20:
		failures.append("xếp hình giật")
	var smooth := "bước_max=%.3f trôi_khi_đứng=%.3f xếp_hình=%d tick đảo_hướng_đích=%d đảo_hướng_đường=%d" % [max_step, max_drift, worst_settle, reversals, reversals_route]
	_report("10 chuỗi lệnh trên bản sao Playground", failures.is_empty(),
		"lâu_nhất=%d tick %s" % [worst_ticks, smooth] if failures.is_empty() else "; ".join(failures) + " " + smooth)


func _inside_playground_obstacle(p: Vector3) -> bool:
	var in_wall := p.x > -0.8 and p.x < 0.8 and ((p.z > -21.2 and p.z < -2.2) or (p.z > 4.2 and p.z < 23.2))
	var in_west := p.x > -10.8 and p.x < -7.2 and p.z > 10.2 and p.z < 13.8
	var in_east := p.x > 7.2 and p.x < 10.8 and p.z > -7.8 and p.z < -4.2
	return in_wall or in_west or in_east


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
	_last_tick_pos.clear()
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


# Gate "không gọi pathfinding mỗi tick": một path cho cả nhóm lúc nhận lệnh, cộng leg gia nhập và repath khi kẹt.
func _check_path_budget(ids: PackedInt32Array) -> void:
	var requests: int = SimulationManager.path_requests
	if requests > ids.size() * 2:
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
	_wall("WallS9North", Vector3(0, 0, -12), Vector3(2, WALL_HEIGHT, 20))
	_wall("WallS9South", Vector3(0, 0, 14), Vector3(2, WALL_HEIGHT, 20))
	_wall("BlockS9West", Vector3(-9, 0, 12), Vector3(4, WALL_HEIGHT, 4))
	_wall("BlockS9East", Vector3(9, 0, -6), Vector3(4, WALL_HEIGHT, 4))
	_wall("WallS10North", S10_ORIGIN + Vector3(0, 0, -12), Vector3(2, WALL_HEIGHT, 20))
	_wall("WallS10South", S10_ORIGIN + Vector3(0, 0, 14), Vector3(2, WALL_HEIGHT, 20))
	_wall("BlockS10West", S10_ORIGIN + Vector3(-9, 0, 12), Vector3(4, WALL_HEIGHT, 4))
	_wall("BlockS10East", S10_ORIGIN + Vector3(9, 0, -6), Vector3(4, WALL_HEIGHT, 4))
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

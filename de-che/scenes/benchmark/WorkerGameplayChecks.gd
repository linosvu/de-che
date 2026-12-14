extends Node3D

var _hud
var _ids := PackedInt32Array()
var _wood := -1
var _food := -1
var _phase := 0
var _row_id := 0
var _rebuilds := 0
var _frames := PackedFloat32Array()
var _last_usec := 0
var _started_usec := 0
var _finished := false

func _ready() -> void:
	Engine.max_fps = 144
	Engine.time_scale = 4.0
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	get_viewport().set_disable_input(true)
	$Camera3D.position = Vector3(0, 35, 35)
	$Camera3D.look_at(Vector3.ZERO)
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(100, 100)
	ground.mesh = plane
	add_child(ground)
	SimulationManager.initialize_game({"debug_units_per_player": 0, "profile_simulation": true})
	preload("res://scenes/benchmark/WorkerGameplayFixture.cs").new().configure(SimulationManager)
	SimulationManager.debug_spawn_building("town_center", 1, Vector3(-10, 0, 0))
	SimulationManager.debug_set_stockpile(1, 1000, 1000, 1000, 1000)
	_wood = SimulationManager.debug_spawn_resource("wood", Vector3(10, 0, 0), 1000, 1.0, 1.0)
	_food = SimulationManager.debug_spawn_resource("food", Vector3(10, 0, 10), 1000, 1.0, 1.0)
	for i in 12:
		_ids.append(SimulationManager.debug_spawn_unit("villager", 1, Vector3(-3 + i % 4 * 1.5, 0, -5 + int(i / 4) * 1.5)))
	_hud = preload("res://ui/hud/HUDLayer.gd").new()
	add_child(_hud)
	_hud.setup($WorldRenderer, null, $Camera3D)
	_hud.set_minimap_world_half(64)
	await SimulationManager.tick_completed
	var candidates: Array = []
	for id in _ids:
		candidates.append($WorldRenderer.get_unit_info(id))
	SelectionManager.select_many(candidates, false)
	_order_gather(_wood)
	SimulationManager.reset_tick_stats()
	_started_usec = Time.get_ticks_usec()
	_last_usec = _started_usec

func _order_gather(source: int) -> void:
	SimulationManager.submit_command("gather", {"player_id": 1, "unit_ids": _ids, "resource_id": source})

func _process(_delta: float) -> void:
	if _started_usec == 0 or _finished:
		return
	var now := Time.get_ticks_usec()
	if float(now - _started_usec) / 1000000.0 > 45:
		printerr("WORKER_CHECK watchdog")
		get_tree().quit(2)
		return
	if SimulationManager.current_tick > 160:
		_frames.append(float(now - _last_usec) / 1000.0)
	_last_usec = now
	if _hud._selection._multi.get_child_count() > 0:
		var current: int = _hud._selection._multi.get_child(0).get_instance_id()
		if _row_id != 0 and current != _row_id:
			_rebuilds += 1
		_row_id = current
	if _phase == 0 and SimulationManager.current_tick >= 800:
		_phase = 1
		_order_gather(_food)
	elif _phase == 1 and SimulationManager.current_tick >= 1600:
		_phase = 2
		SimulationManager.submit_command("build", {"player_id": 1, "unit_ids": _ids, "building_type": "house", "position": Vector3(20, 0, -10)})
	elif _phase == 2 and SimulationManager.current_tick >= 2400:
		_finished = true
		_frames.sort()
		var wood: int = SimulationManager.debug_stockpile_amount(1, "wood")
		var food: int = SimulationManager.debug_stockpile_amount(1, "food")
		var house_done := false
		for building_id in $WorldRenderer._buildings:
			var info: Dictionary = $WorldRenderer.get_building_info(building_id)
			if info.get("building_type") == "house" and info.get("status") == "complete":
				house_done = true
		var p99: float = _frames[int(_frames.size() * 0.99)]
		var ok := wood > 1000 and food > 1000 and house_done and _rebuilds == 0
		print("WORKER_CHECK %s wood=%s food=%s house=%s ui_rebuilds=%s path_requests=%s frame_p99_ms=%s frame_max_ms=%s tick_avg_ms=%s emit_avg_ms=%s" % ["PASS" if ok else "FAIL", wood, food, house_done, _rebuilds, SimulationManager.path_requests, p99, _frames[-1], SimulationManager.avg_tick_ms, SimulationManager.avg_emit_ms])
		Engine.time_scale = 1.0
		get_tree().quit(0 if ok else 1)

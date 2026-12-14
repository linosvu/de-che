extends Node3D
## M2 playground: điều khiển placeholder bằng chuột/phím.
## Chạy với `-- --self-test` để tự kiểm tra chọn và ra lệnh rồi thoát (0 = đạt).

const UNITS_PER_PLAYER := 3
const MAP_SIZES := [256, 320, 384, 448, 512, 1024, 2048, 4096]
const _GameInputHandler := preload("res://nodes/input/GameInputHandler.gd")
const _CameraController := preload("res://nodes/camera/CameraController.gd")

@onready var _renderer = $WorldRenderer
@onready var _input: _GameInputHandler = $GameInputHandler
@onready var _rig: _CameraController = $CameraRig
@onready var _nav_region: NavigationRegion3D = $NavRegion

var _town_center_id := -1
var _hud: Node
var _map_size := 512


# Navmesh bake lúc chạy từ collider tĩnh (tường, khối); map chỉ đồng bộ ở map_changed kế tiếp.
func _ready() -> void:
	HubFlow.render_quality_changed.connect(_apply_scene_quality)
	_apply_scene_quality()
	if _is_self_test():
		get_tree().create_timer(60.0).timeout.connect(func():
			printerr("SELFTEST FAIL: quá 60 giây")
			get_tree().quit(2))
	if _wants_ui_perf():
		_arm_ui_perf_match()
		DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	_map_size = _resolve_map_size()
	if not _is_self_test():
		_drop_obstacles()
	_apply_map_extent(_map_size, not _is_self_test())
	var map := get_world_3d().navigation_map
	NavigationServer3D.map_set_cell_size(map, _nav_region.navigation_mesh.cell_size)
	NavigationServer3D.map_set_cell_height(map, _nav_region.navigation_mesh.cell_height)
	_nav_region.bake_finished.connect(func():
		NavigationServer3D.map_changed.connect(func(_m): _start_game(), CONNECT_ONE_SHOT), CONNECT_ONE_SHOT)
	_nav_region.bake_navigation_mesh(true)


func _resolve_map_size() -> int:
	if _is_self_test():
		return 512
	var chosen: Dictionary = HubFlow.armed_match()
	if str(chosen.get("map_kind", "sample")) != "random":
		return _sample_size()
	var size := int(chosen.get("map_size", 512))
	return size if size in MAP_SIZES else 512

func _apply_scene_quality() -> void:
	$Sun.shadow_enabled=HubFlow.quality>0
	$Sun.directional_shadow_max_distance=70.0 if HubFlow.quality==1 else 100.0


func _arm_ui_perf_match() -> void:
	if not HubFlow.armed_match().is_empty():
		return
	var size := 512
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--map_size="):
			size = int(arg.get_slice("=", 1))
	HubFlow.remember_match({
		"map_kind": "random",
		"map_size": size if size in MAP_SIZES else 512,
		"map_seed": 7,
		"players": 2,
		"civilization_id": "default",
		"opponent_civilization_id": "default",
		"win_mode": "annihilation",
		"ai_difficulty": "normal",
	})


func _sample_size() -> int:
	var map_id := "skirmish"
	var chosen: Dictionary = HubFlow.armed_match()
	if not chosen.is_empty():
		map_id = str(chosen.get("map_id", "skirmish"))
	var path := "res://maps/%s.json" % map_id
	if not FileAccess.file_exists(path):
		path = "res://maps/skirmish.json"
	var parsed: Variant = JSON.parse_string(FileAccess.get_file_as_string(path))
	if parsed is Dictionary:
		var size: Variant = (parsed as Dictionary).get("size", {})
		if size is Dictionary:
			return int((size as Dictionary).get("x", 512))
	return 512


func _drop_obstacles() -> void:
	for node_name in ["WallNorth", "WallSouth", "BlockWest", "BlockEast"]:
		var node := _nav_region.get_node_or_null(node_name)
		if node != null:
			node.free()


func _apply_map_extent(size: int, full_nav: bool) -> void:
	var half := float(size) * 0.5
	if size != 512:
		var ground := _nav_region.get_node("Ground")
		var mesh_inst: MeshInstance3D = ground.get_node("Mesh")
		var plane := mesh_inst.mesh as PlaneMesh
		if plane != null:
			plane = plane.duplicate() as PlaneMesh
			plane.size = Vector2(size, size)
			mesh_inst.mesh = plane
		var shape_node: CollisionShape3D = ground.get_node("CollisionShape3D")
		var box := shape_node.shape as BoxShape3D
		if box != null:
			box = box.duplicate() as BoxShape3D
			box.size = Vector3(size, 1.0, size)
			shape_node.shape = box
		_rig.bounds_min = Vector2(-half, -half)
		_rig.bounds_max = Vector2(half, half)
	var terrain = _nav_region.get_node("Ground/Mesh")
	terrain.configure(Vector2(size,size),int(HubFlow.armed_match().get("map_seed",7)))
	if not full_nav:
		return
	_rig.bounds_min = Vector2(-half, -half)
	_rig.bounds_max = Vector2(half, half)
	var nav_mesh: NavigationMesh = _nav_region.navigation_mesh.duplicate() as NavigationMesh
	var cell := maxf(0.5, float(size) / 1024.0)
	nav_mesh.cell_size = cell
	nav_mesh.cell_height = cell
	nav_mesh.filter_baking_aabb = AABB(Vector3(-half, -5, -half), Vector3(size, 20, size))
	_nav_region.navigation_mesh = nav_mesh


func _start_game() -> void:
	var params := {
		"path_service": "navigation",
		"map_size": _map_size,
		"map_seed": 7,
		"civilization_id": "default",
		"opponent_civilization_id": "default",
		"win_mode": "annihilation",
		"ai_difficulty": "normal",
		"debug_units_per_player": UNITS_PER_PLAYER,
		"debug_unit_spacing": 2.0,
		"debug_origin_x_1": -18.0,
		"debug_origin_z_1": -10.0,
		"debug_origin_x_2": 32.0,
		"debug_origin_z_2": -46.0,
	}
	if not _is_self_test():
		var chosen: Dictionary = HubFlow.armed_match()
		for key in chosen:
			params[key] = chosen[key]
		params["map_size"] = _map_size
		params["debug_units_per_player"] = 0
		if str(chosen.get("map_kind", "sample")) == "random":
			params["map_kind"] = "random"
			params.erase("map_id")
		else:
			params["map_kind"] = "sample"
			params["map_id"] = str(chosen.get("map_id", "skirmish"))
	SimulationManager.initialize_game(params)
	if _is_self_test():
		_spawn_economy()
	_build_hud()
	var pending := str(HubFlow.pending_save)
	var loading := pending != ""
	if pending != "":
		HubFlow.pending_save = ""
		var err: String = SimulationManager.load_from_file(pending)
		if err != "":
			push_warning(err)
		else:
			preload("res://ui/menus/SaveLoadPanel.gd").restore_groups(pending)
	if not _is_self_test() and not loading and _hud != null and _hud.has_method("start_coach"):
		_hud.start_coach()
	if not _is_self_test():
		_rig.teleport_to(SimulationManager.player_start(SimulationManager.local_player_id))
		if _hud != null and _hud.has_method("set_minimap_world_half"):
			_hud.set_minimap_world_half(float(_map_size) * 0.5)
	if _is_self_test():
		_self_test.call_deferred()
	elif _wants_ui_perf():
		add_child(preload("res://scenes/benchmark/UiPerfProbe.gd").new())
	else:
		add_child(preload("res://ui/menus/PauseMenu.gd").new())


func _wants_ui_perf() -> bool:
	return "--ui-perf" in OS.get_cmdline_user_args()


# Mỗi phe: nhà chính đủ máu, ba dân đứng cạnh, gỗ, hươu và vàng trong tầm đi bộ.
func _spawn_economy() -> void:
	_town_center_id = SimulationManager.debug_spawn_building("town_center", 1, Vector3(-10, 0, -8))
	_spawn_grove(1, Vector3(-24, 0, 2))
	SimulationManager.debug_set_stockpile(1, 200, 200, 100, 0)
	SimulationManager.debug_spawn_building("town_center", 2, Vector3(40, 0, -40))
	_spawn_grove(2, Vector3(56, 0, -38))
	SimulationManager.debug_set_stockpile(2, 200, 200, 100, 0)


func _spawn_grove(player_id: int, origin: Vector3) -> void:
	for i in 4:
		SimulationManager.debug_spawn_resource("wood", origin + Vector3(float(i) * 2.2, 0, 0), 400, 1.0, 1.0)
	SimulationManager.debug_spawn_resource("food", origin + Vector3(0, 0, 3), 140, 1.0, 1.0)
	SimulationManager.debug_spawn_resource("food", origin + Vector3(2.2, 0, 3), 140, 1.0, 1.0)
	SimulationManager.debug_spawn_resource("gold", origin + Vector3(1, 0, 6), 400, 2.0, 2.0)
	SimulationManager.debug_spawn_resource("stone", origin + Vector3(4, 0, 9), 400, 2.0, 2.0)


func _build_hud() -> void:
	_hud = preload("res://ui/hud/HUDLayer.gd").new()
	_hud.name = "HUDLayer"
	add_child(_hud)
	_hud.setup(_renderer, _input, _rig)
	_input.bind_hud(_hud)


func _is_self_test() -> bool:
	return "--self-test" in OS.get_cmdline_user_args()


func _self_test() -> void:
	var failures: Array[String] = []
	await _wait_ticks(3)
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Viewport headless là hình vuông nên khung nhìn hẹp; đưa camera về giữa nhóm phe 1.
	var center := Vector3.ZERO
	for id in range(1, UNITS_PER_PLAYER + 1):
		center += _renderer.get_visual_position(id)
	_rig.teleport_to(center / UNITS_PER_PLAYER)
	await get_tree().process_frame

	var screen := get_viewport().get_visible_rect()
	_input._box_select(screen, false)
	_check(failures, SelectionManager.selected_unit_ids.size() == UNITS_PER_PLAYER,
		"box select toàn màn hình chọn %d unit phe 1, nhận %d" % [UNITS_PER_PLAYER, SelectionManager.selected_unit_ids.size()])

	var unit_screen: Vector2 = _rig.camera.unproject_position(_renderer.get_visual_position(1) + Vector3.UP * 0.9)
	_input._click_select(unit_screen, false)
	_check(failures, SelectionManager.selected_unit_ids == PackedInt32Array([1]),
		"click qua PickArea chọn đúng unit 1, nhận %s" % SelectionManager.selected_unit_ids)

	var enemy_screen: Vector2 = _rig.camera.unproject_position(_renderer.get_visual_position(UNITS_PER_PLAYER + 1) + Vector3.UP * 0.9)
	_input._click_select(enemy_screen, true)
	_check(failures, SelectionManager.selected_unit_ids == PackedInt32Array([1]),
		"shift-click unit địch không thêm vào lựa chọn")

	var tree_pos: Vector3 = _renderer.get_visual_position(1) + Vector3(2.2, 0, 0)
	var tree_id: int = SimulationManager.debug_spawn_resource("wood", tree_pos, 80, 1.0, 1.0)
	await _wait_ticks(2)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var tree_screen: Vector2 = _rig.camera.unproject_position(_renderer.get_resource_position(tree_id) + Vector3.UP)
	_input._command_at(tree_screen)
	await _wait_ticks(20)
	var gathered: Dictionary = _renderer.get_unit_info(1)
	_check(failures, int(gathered.get("carried_amount", 0)) > 0,
		"chuột phải vào cây làm unit 1 thu thập, behavior=%s mang=%s" % [gathered.get("behavior", ""), gathered.get("carried_amount", 0)])

	var target_screen := screen.size * 0.5
	var target: Vector3 = _input._ground_point(target_screen)
	_input._command_move(target_screen)
	await _wait_ticks(2)
	_check(failures, _renderer.get_unit_info(1)["behavior"] == "moving", "chuột phải làm unit 1 di chuyển")

	_input._submit_for_selection("stop")
	await _wait_ticks(2)
	_check(failures, _renderer.get_unit_info(1)["behavior"] == "idle", "S dừng unit 1")

	target = _input._ground_point(target_screen)
	_input._command_move(target_screen)
	await _wait_ticks(200)
	var pos: Vector3 = _renderer.get_visual_position(1)
	var gap := Vector2(pos.x, pos.z).distance_to(Vector2(target.x, target.z))
	_check(failures, gap < 0.5, "unit 1 tới điểm click (lệch %.2f wu)" % gap)

	SimulationManager.debug_set_stockpile(1, 0, 25, 0, 0)
	var spot := Vector3(24, 0, 24)
	_check(failures, SimulationManager.is_placement_valid(spot, "house", 1), "chỗ trống đặt được nhà")
	_check(failures, not SimulationManager.is_placement_valid(Vector3(-10, 0, -8), "house", 1), "nhà chồng nhà chính thì không đặt được")
	_check(failures, SimulationManager.can_afford(1, "house"), "đủ 25 gỗ để xây nhà")
	var before: int = SimulationManager.debug_building_count_for(1)
	SimulationManager.submit_command("build", {
		"player_id": 1,
		"unit_ids": PackedInt32Array([1]),
		"building_type": "house",
		"position": spot,
	})
	await _wait_ticks(2)
	_check(failures, SimulationManager.debug_building_count_for(1) == before + 1, "lệnh build dựng móng nhà")
	_check(failures, SimulationManager.debug_stockpile_amount(1, "wood") == 0, "xây nhà trừ 25 gỗ ngay")

	SimulationManager.debug_set_building_hp(_town_center_id, int(SimulationManager.debug_building_hp(_town_center_id) / 2))
	var before_hp: int = SimulationManager.debug_building_hp(_town_center_id)
	var fixer: int = SimulationManager.debug_spawn_unit("villager", 1, Vector3(-5.5, 0, -8))
	SimulationManager.submit_command("repair", {
		"player_id": 1,
		"unit_ids": PackedInt32Array([fixer]),
		"building_id": _town_center_id,
	})
	await _wait_ticks(20)
	_check(failures, SimulationManager.debug_building_hp(_town_center_id) > before_hp,
		"dân làng đứng cạnh nhà chính làm máu tăng, trước=%d sau=%d" % [before_hp, SimulationManager.debug_building_hp(_town_center_id)])

	for i in 3:
		SimulationManager.debug_spawn_building("house", 1, Vector3(30.0 + i * 6.0, 0, 30))
	SimulationManager.debug_set_stockpile(1, 50, 0, 0, 0)
	await _wait_ticks(1)
	SimulationManager.submit_command("produce_unit", {
		"player_id": 1,
		"building_id": _town_center_id,
		"unit_type": "villager",
	})
	await _wait_ticks(1)
	_check(failures, SimulationManager.debug_queue_count(_town_center_id) == 1, "nhà chính nhận dân vào hàng đào tạo")
	_check(failures, SimulationManager.debug_stockpile_amount(1, "food") == 0, "đào tạo trừ 50 lương thực ngay")

	var ally: int = SimulationManager.debug_spawn_unit("villager", 1, Vector3(0, 0, -20))
	var foe: int = SimulationManager.debug_spawn_unit("villager", 2, Vector3(0.7, 0, -20))
	SimulationManager.submit_command("attack", {
		"player_id": 1,
		"unit_ids": PackedInt32Array([ally]),
		"target_id": foe,
	})
	await _wait_ticks(2)
	var foe_info: Dictionary = _renderer.get_unit_info(foe)
	_check(failures, int(foe_info.get("current_hp", 99)) < int(foe_info.get("max_hp", 0)),
		"đánh cận chiến làm địch mất máu, hp=%s" % foe_info.get("current_hp", "?"))

	SimulationManager.debug_set_stockpile(1, 60, 175, 0, 0)
	var camp := Vector3(48, 0, 8)
	_check(failures, SimulationManager.is_placement_valid(camp, "barracks", 1), "chỗ trống đặt được doanh trại")
	_check(failures, not SimulationManager.is_placement_valid(Vector3(-10, 0, -8), "barracks", 1), "doanh trại chồng nhà chính thì không đặt được")
	_check(failures, SimulationManager.can_afford(1, "barracks"), "đủ 175 gỗ để dựng doanh trại")
	var before_camp: int = SimulationManager.debug_building_count_for(1)
	SimulationManager.submit_command("build", {
		"player_id": 1,
		"unit_ids": PackedInt32Array([1]),
		"building_type": "barracks",
		"position": camp,
	})
	await _wait_ticks(2)
	_check(failures, SimulationManager.debug_building_count_for(1) == before_camp + 1, "lệnh build dựng móng doanh trại")
	_check(failures, SimulationManager.debug_stockpile_amount(1, "wood") == 0, "dựng doanh trại trừ 175 gỗ ngay")
	_check(failures, SimulationManager.debug_stockpile_amount(1, "food") == 60, "dựng doanh trại không trừ lương thực")

	var camp_id: int = SimulationManager.debug_spawn_building("barracks", 1, Vector3(48, 0, -24))
	SimulationManager.submit_command("produce_unit", {
		"player_id": 1,
		"building_id": camp_id,
		"unit_type": "militiaman",
	})
	await _wait_ticks(1)
	_check(failures, SimulationManager.debug_queue_count(camp_id) == 1, "doanh trại nhận dân quân vào hàng")
	_check(failures, SimulationManager.debug_stockpile_amount(1, "food") == 0, "dân quân trừ 60 lương thực ngay")
	SimulationManager.debug_set_stockpile(1, 35, 25, 0, 0)
	SimulationManager.submit_command("produce_unit", {
		"player_id": 1,
		"building_id": camp_id,
		"unit_type": "spearman",
	})
	await _wait_ticks(1)
	_check(failures, SimulationManager.debug_queue_count(camp_id) == 2, "doanh trại nhận lính giáo vào hàng")
	_check(failures, SimulationManager.debug_stockpile_amount(1, "food") == 0 and SimulationManager.debug_stockpile_amount(1, "wood") == 0, "lính giáo trừ 35 lương thực và 25 gỗ")
	SimulationManager.submit_command("produce_unit", {
		"player_id": 1,
		"building_id": camp_id,
		"unit_type": "villager",
	})
	await _wait_ticks(1)
	_check(failures, SimulationManager.debug_queue_count(camp_id) == 2, "doanh trại không đào tạo dân làng")

	var walker: int = SimulationManager.debug_spawn_unit("villager", 1, Vector3(60, 0, 0))
	SimulationManager.submit_command("patrol", {
		"player_id": 1,
		"unit_ids": PackedInt32Array([walker]),
		"waypoints": [Vector3(60, 0, 0), Vector3(68, 0, 0)],
	})
	await _wait_ticks(6)
	_check(failures, str(_renderer.get_unit_info(walker).get("behavior", "")) == "moving", "tuần tra làm unit đi tới điểm kế")

	var shot: int = SimulationManager.debug_spawn_unit("villager", 2, Vector3(-10, 0, -13))
	await _wait_ticks(2)
	var shot_info: Dictionary = _renderer.get_unit_info(shot)
	_check(failures, int(shot_info.get("current_hp", 99)) < int(shot_info.get("max_hp", 0)),
		"nhà chính bắn địch trong tầm, hp=%s" % shot_info.get("current_hp", "?"))

	var mine: int = SimulationManager.debug_spawn_resource("gold", Vector3(70, 0, 0), 400, 2.0, 2.0)
	var miner: int = SimulationManager.debug_spawn_unit("villager", 1, Vector3(71.6, 0, 0))
	SimulationManager.submit_command("gather", {
		"player_id": 1,
		"unit_ids": PackedInt32Array([miner]),
		"resource_id": mine,
	})
	await _wait_ticks(3)
	var ore: Dictionary = _renderer.get_unit_info(miner)
	_check(failures, int(ore.get("carried_amount", 0)) > 0 and str(ore.get("carried_resource_type", "")) == "gold",
		"dân đứng cạnh mỏ vàng thì mang vàng, loại=%s số=%s" % [ore.get("carried_resource_type", ""), ore.get("carried_amount", 0)])

	var plot: int = SimulationManager.debug_spawn_building("farm", 1, Vector3(70, 0, 12))
	var farmer: int = SimulationManager.debug_spawn_unit("villager", 1, Vector3(72, 0, 12))
	SimulationManager.debug_set_stockpile(1, 0, 0, 0, 0)
	SimulationManager.submit_command("gather", {
		"player_id": 1,
		"unit_ids": PackedInt32Array([farmer]),
		"building_id": plot,
	})
	await _wait_ticks(12)
	_check(failures, SimulationManager.debug_stockpile_amount(1, "food") == 10,
		"ruộng nộp 10 lương thực, nhận %d" % SimulationManager.debug_stockpile_amount(1, "food"))
	_check(failures, SimulationManager.debug_building_hp(plot) == 480, "thu hoạch không làm ruộng mất máu")

	preload("res://nodes/MatchResult.gd").present(self, {"winner_id": 1, "duration_ticks": 40})
	_check(failures, get_node_or_null("MatchResultLayer") != null, "màn kết quả hiện khi có GameResult")

	_input._toggle_pause()
	_check(failures, SimulationManager.game_speed_multiplier == 0.0, "P tạm dừng trận")
	_input._toggle_pause()
	_check(failures, SimulationManager.game_speed_multiplier == 1.0, "P chạy tiếp trận")

	for f in failures:
		printerr("SELFTEST FAIL: ", f)
	print("SELFTEST %s (%d lỗi)" % ["PASS" if failures.is_empty() else "FAIL", failures.size()])
	get_tree().quit(0 if failures.is_empty() else 1)


func _check(failures: Array[String], ok: bool, message: String) -> void:
	if not ok:
		failures.append(message)


func _wait_ticks(count: int) -> void:
	for i in count:
		await SimulationManager.tick_completed

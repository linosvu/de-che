extends Node3D
## M2 playground: điều khiển placeholder bằng chuột/phím.
## Chạy với `-- --self-test` để tự kiểm tra chọn và ra lệnh rồi thoát (0 = đạt).

const UNITS_PER_PLAYER := 20

@onready var _renderer = $WorldRenderer
@onready var _input: GameInputHandler = $GameInputHandler
@onready var _rig: CameraController = $CameraRig
@onready var _nav_region: NavigationRegion3D = $NavRegion


# Navmesh bake lúc chạy từ collider tĩnh (tường, khối); map chỉ đồng bộ ở map_changed kế tiếp.
func _ready() -> void:
	if _is_self_test():
		get_tree().create_timer(60.0).timeout.connect(func():
			printerr("SELFTEST FAIL: quá 60 giây")
			get_tree().quit(2))
	var map := get_world_3d().navigation_map
	NavigationServer3D.map_set_cell_size(map, _nav_region.navigation_mesh.cell_size)
	NavigationServer3D.map_set_cell_height(map, _nav_region.navigation_mesh.cell_height)
	_nav_region.bake_finished.connect(func():
		NavigationServer3D.map_changed.connect(func(_m): _start_game(), CONNECT_ONE_SHOT), CONNECT_ONE_SHOT)
	_nav_region.bake_navigation_mesh(true)


func _start_game() -> void:
	SimulationManager.initialize_game({
		"path_service": "navigation",
		"map_size": 512,
		"map_seed": 7,
		"civilization_id": "default",
		"opponent_civilization_id": "default",
		"win_mode": "annihilation",
		"debug_units_per_player": UNITS_PER_PLAYER,
		"debug_unit_spacing": 2.0,
	})
	if _is_self_test():
		_self_test.call_deferred()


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

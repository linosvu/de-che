class_name GameInputHandler
extends Node
## Chọn unit và ra lệnh (game-core requirement 13.5–13.8, interface-contract mục 4 và 7).
## Mọi lệnh đi qua SimulationManager.submit_command bằng dictionary.

const LAYER_UNITS := 1
const LAYER_BUILDINGS := 2
const LAYER_TERRAIN := 4
const DRAG_THRESHOLD_PX := 6.0
const RAY_LENGTH := 2000.0
const SELECT_ALL_TAP_MSEC := 500
const QUICK_SAVE_PATH := "user://saves/slot_quick.json"
const GHOST_YAW_STEP := 15.0
const CAMERA_YAW_STEP := 15.0

const _CameraController := preload("res://nodes/camera/CameraController.gd")

@export var renderer_path: NodePath
@export var camera_rig_path: NodePath

@onready var _renderer = get_node(renderer_path)
@onready var _rig: _CameraController = get_node(camera_rig_path)

var _drag_start := Vector2.ZERO
var _dragging := false
var _drag_box: Control
var _ping_mesh := TorusMesh.new()
var _placing := false
var _patrol_armed := false
var _attack_move_armed := false
var _place_type := ""
var _wall_start = null
var _wall_preview:MeshInstance3D
var _wall_tiles:MultiMeshInstance3D
var _wall_hint:Label
var _ghost_lift := 1.25
var _ghost_yaw := 0.0
var _ghost: MeshInstance3D
var _ghost_mesh: BoxMesh
var _hud: Node
var _select_all_taps := 0
var _select_all_msec := 0
var _rank_width := 0
var _range_rings: Dictionary = {}  # unit_id -> MeshInstance3D
var _alt_info_held := false


func _ready() -> void:
	var layer := CanvasLayer.new()
	layer.name = "SelectionOverlay"
	add_child(layer)
	_drag_box = _DragBox.new()
	_drag_box.set_anchors_preset(Control.PRESET_FULL_RECT)
	_drag_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	layer.add_child(_drag_box)
	_ping_mesh.inner_radius = 0.6
	_ping_mesh.outer_radius = 0.8
	SelectionManager.selection_changed.connect(_on_selection_changed_ranges)


func _process(_delta: float) -> void:
	if HubFlow.blocks_play_input:
		_clear_range_rings()
		_alt_info_held = false
		return
	var want_alt := Input.is_action_pressed(&"game_alt_info")
	if want_alt != _alt_info_held:
		_alt_info_held = want_alt
		if _alt_info_held:
			_refresh_range_rings()
		else:
			_clear_range_rings()
	elif _alt_info_held:
		_sync_range_ring_positions()


func _input(event: InputEvent) -> void:
	# Tab thường bị UI focus nuốt trước _unhandled_input — bắt sớm để mở/đóng bản đồ lớn.
	if HubFlow.blocks_play_input:
		return
	# Capture an active wall drag before GUI controls can consume its release.
	if _placing and _place_type=="stone_wall" and _wall_start!=null:
		if event is InputEventMouseMotion:
			_move_ghost(event.position)
			get_viewport().set_input_as_handled()
			return
		if event is InputEventMouseButton:
			if event.button_index==MOUSE_BUTTON_LEFT and not event.pressed:
				_finish_wall_drag(event)
				get_viewport().set_input_as_handled()
				return
			if event.button_index==MOUSE_BUTTON_RIGHT and event.pressed:
				_end_placement()
				get_viewport().set_input_as_handled()
				return
	if not (event is InputEventKey and event.pressed and not event.echo):
		return
	var key := event as InputEventKey
	if _placing and key.keycode==KEY_ESCAPE:
		_end_placement()
		get_viewport().set_input_as_handled()
		return
	if key.ctrl_pressed or key.meta_pressed or key.alt_pressed:
		return
	if not _matches(key, &"game_toggle_map"):
		return
	if _hud != null and _hud.has_method("toggle_large_map"):
		_hud.toggle_large_map()
		get_viewport().set_input_as_handled()


func _unhandled_input(event: InputEvent) -> void:
	if HubFlow.blocks_play_input:
		return
	if event is InputEventKey and event.pressed and not event.echo and not event.alt_pressed:
		var key := event as InputEventKey
		var slot := _digit_slot(key)
		if slot >= 0:
			if key.ctrl_pressed or key.meta_pressed:
				SelectionManager.assign_group(slot)
			else:
				recall_group(slot)
			get_viewport().set_input_as_handled()
			return
		if key.ctrl_pressed or key.meta_pressed:
			return
		if key.keycode == KEY_DELETE and _hud != null and _hud.has_method("selected_building_id"):
			var building_id: int = _hud.selected_building_id()
			if building_id >= 0:
				SimulationManager.submit_command("delete_building", {"player_id": SimulationManager.local_player_id, "building_id": building_id})
				get_viewport().set_input_as_handled()
				return
		if _matches(key, &"game_quick_save"):
			_quick_save()
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_quick_load"):
			_quick_load()
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_select_all"):
			_cycle_select_all()
			get_viewport().set_input_as_handled()
			return
		# Q/E ngữ cảnh trước formation (cùng phím Q/E).
		if _matches(key, &"game_q"):
			_context_q_e(1.0)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_e"):
			_context_q_e(-1.0)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_formation_line"):
			_set_formation("line")
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_formation_box"):
			_set_formation("box")
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_formation_scatter"):
			_set_formation("scatter")
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_attack_move"):
			_arm_attack_move()
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_train_villager"):
			_train_at("town_center", "villager", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_train_militia"):
			_train_at("barracks", "militiaman", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_train_spearman"):
			_train_at("barracks", "spearman", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_train_archer"):
			_train_at("archery_range", "archer", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_train_scout"):
			_train_at("stable", "scout_cavalry", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_train_knight") and _player_age() >= 2:
			_train_at("stable", "knight", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_train_sword"):
			_train_at("barracks", "man_at_arms", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_train_cavalry_archer") and _player_age() >= 2:
			_train_at("archery_range", "heavy_cavalry_archer", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_train_ram") and _player_age() >= 2:
			_train_at("siege_workshop", "battering_ram", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_train_trebuchet") and _player_age() >= 3:
			_train_at("siege_workshop", "trebuchet", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_event_jump"):
			if _hud != null and _hud.has_method("jump_next_event"):
				_hud.jump_next_event()
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_advance_age"):
			_advance_age()
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_research_wheelbarrow"):
			_research("town_center", "wheelbarrow", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_research_gold"):
			_research("mining_camp", "gold_mining", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_research_mine"):
			_research("mining_camp", "mining_upgrade", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_research_lumber"):
			_research("lumber_camp", "lumber_upgrade", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_research_sword"):
			_research("barracks", "man_at_arms", key.shift_pressed)
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_house"):
			_begin_placement("house", Vector3(4, 2.5, 4))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_barracks"):
			_begin_placement("barracks", Vector3(6, 3, 6))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_farm"):
			_begin_placement("farm", Vector3(6, 0.6, 6))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_mill"):
			_begin_placement("mill", Vector3(4, 3.0, 4))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_lumber"):
			_begin_placement("lumber_camp", Vector3(4, 2.5, 4))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_mine"):
			_begin_placement("mining_camp", Vector3(4, 2.5, 4))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_range"):
			_begin_placement("archery_range", Vector3(6, 3, 6))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_stable"):
			_begin_placement("stable", Vector3(6, 2.4, 6))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_tower") and _player_age() >= 1:
			_begin_placement("watch_tower", Vector3(2, 5.0, 2))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_blacksmith") and _player_age() >= 1:
			_begin_placement("blacksmith", Vector3(6, 3.5, 6))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_market") and _player_age() >= 1:
			_begin_placement("market", Vector3(6, 3.5, 6))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_workshop") and _player_age() >= 2:
			_begin_placement("siege_workshop", Vector3(6, 3.2, 6))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_castle") and _player_age() >= 2:
			_begin_placement("castle", Vector3(8, 8, 8))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_monastery") and _player_age() >= 2:
			_begin_placement("monastery", Vector3(6, 3.2, 6))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_university") and _player_age() >= 2:
			_begin_placement("university", Vector3(6, 3.8, 6))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_build_wonder") and _player_age() >= 3:
			_begin_placement("wonder", Vector3(10, 10, 10))
			get_viewport().set_input_as_handled()
			return
		if _matches(key, &"game_patrol"):
			_arm_patrol()
			get_viewport().set_input_as_handled()
			return
	if _placing and event is InputEventMouseMotion:
		_move_ghost()
	if _placing and event is InputEventMouseButton:
		var placed := event as InputEventMouseButton
		if _place_type=="stone_wall" and placed.button_index==MOUSE_BUTTON_LEFT:
			if placed.pressed:
				_wall_start=_ground_point(placed.position)
				if _wall_start!=null:_wall_start=Vector3(roundf(_wall_start.x/2)*2,_wall_start.y,roundf(_wall_start.z/2)*2)
				_move_ghost(placed.position)
			elif _wall_start!=null:
				_finish_wall_drag(placed)
			get_viewport().set_input_as_handled()
			return
		if placed.button_index == MOUSE_BUTTON_LEFT and placed.pressed:
			_confirm_placement(placed.ctrl_pressed)
			get_viewport().set_input_as_handled()
			return
		if placed.button_index == MOUSE_BUTTON_RIGHT and placed.pressed:
			_end_placement()
			get_viewport().set_input_as_handled()
			return
	if _attack_move_armed and event is InputEventMouseButton:
		var atk := event as InputEventMouseButton
		if atk.button_index == MOUSE_BUTTON_LEFT and atk.pressed:
			_confirm_attack_move()
			get_viewport().set_input_as_handled()
			return
		if atk.button_index == MOUSE_BUTTON_RIGHT and atk.pressed:
			_attack_move_armed = false
			get_viewport().set_input_as_handled()
			return
	if _patrol_armed and event is InputEventMouseButton:
		var armed := event as InputEventMouseButton
		if armed.button_index == MOUSE_BUTTON_LEFT and armed.pressed:
			_confirm_patrol()
			get_viewport().set_input_as_handled()
			return
		if armed.button_index == MOUSE_BUTTON_RIGHT and armed.pressed:
			_patrol_armed = false
			get_viewport().set_input_as_handled()
			return
	if event is InputEventMouseButton:
		_on_mouse_button(event as InputEventMouseButton)
	elif event is InputEventMouseMotion and _dragging:
		_drag_box.set_rect_points(_drag_start, (event as InputEventMouseMotion).position)
	elif event.is_action_pressed(&"game_stop"):
		_submit_for_selection("stop")
	elif event.is_action_pressed(&"game_hold"):
		_submit_for_selection("hold_position")
	elif event.is_action_pressed(&"game_pause"):
		_toggle_pause()
		get_viewport().set_input_as_handled()


func _matches(event: InputEventKey, action: StringName) -> bool:
	if event.physical_keycode == KEY_NONE:
		return false
	for bound in InputMap.action_get_events(action):
		if bound is InputEventKey and (bound as InputEventKey).physical_keycode == event.physical_keycode:
			return true
	return false


var _speed_before_pause := 1.0


func _toggle_pause() -> void:
	var hud := get_tree().get_first_node_in_group(&"hud_layer")
	if hud != null and hud.has_method("toggle_game_pause"):
		hud.toggle_game_pause()
		return
	var speed: float = SimulationManager.game_speed_multiplier
	if speed > 0.0:
		_speed_before_pause = speed
		SimulationManager.set_game_speed(0.0)
	else:
		SimulationManager.set_game_speed(_speed_before_pause if _speed_before_pause > 0.0 else 1.0)


func _production_building(building_type: String, building_id: int = -1) -> int:
	if building_id < 0 and _hud != null:
		var selected: int = _hud.selected_building_id()
		if selected >= 0:
			var info: Dictionary = _renderer.get_building_info(selected)
			if info.is_empty() or str(info.get("building_type", "")) == building_type:
				building_id = selected
	if building_id >= 0:
		var info: Dictionary = _renderer.get_building_info(building_id)
		if int(info.get("player_id", -1)) != SimulationManager.local_player_id \
			or str(info.get("building_type", "")) != building_type \
			or str(info.get("status", "")) != "complete":
			return -1
		return building_id
	# Keep global shortcuts available when no matching building is selected.
	return _renderer.find_complete_building(SimulationManager.local_player_id, building_type)


func _train_at(building_type: String, unit_type: String, cancel: bool, building_id: int = -1) -> void:
	var yard := _production_building(building_type, building_id)
	if yard < 0:
		return
	if cancel:
		var info: Dictionary = _renderer.get_building_info(yard)
		var count := int(info.get("queue_count", 0))
		if count <= 0:
			return
		SimulationManager.submit_command("cancel_production", {
			"player_id": SimulationManager.local_player_id,
			"building_id": yard,
			"queue_index": count - 1,
		})
		return
	SimulationManager.submit_command("produce_unit", {
		"player_id": SimulationManager.local_player_id,
		"building_id": yard,
		"unit_type": unit_type,
	})


func recall_group(slot: int) -> void:
	if SelectionManager.recall(slot):
		_focus_ids(SelectionManager.group_ids(slot))


func _focus_ids(ids: PackedInt32Array) -> void:
	var sum := Vector3.ZERO
	var count := 0
	for id in ids:
		var info: Dictionary = _renderer.get_unit_info(id)
		if info.is_empty():
			continue
		sum += info.get("position", Vector3.ZERO)
		count += 1
	if count > 0 and _rig != null:
		_rig.teleport_to(sum / float(count))


func _digit_slot(key: InputEventKey) -> int:
	var code := key.keycode
	if code >= KEY_1 and code <= KEY_9:
		return code - KEY_1
	if code >= KEY_KP_1 and code <= KEY_KP_9:
		return code - KEY_KP_1
	return -1


func _player_age() -> int:
	return int(SimulationManager.player_age(SimulationManager.local_player_id))


func _advance_age() -> void:
	SimulationManager.submit_command("advance_age", { "player_id": SimulationManager.local_player_id })


func _trade(building_id: int, sell: bool, resource: String, batches: int = 1) -> void:
	if building_id < 0:
		return
	SimulationManager.submit_command("trade", {
		"player_id": SimulationManager.local_player_id,
		"building_id": building_id,
		"sell": sell,
		"resource": resource,
		"batches": batches,
	})


func _research(building_type: String, research_id: String, cancel: bool, building_id: int = -1) -> void:
	var yard := _production_building(building_type, building_id)
	if yard < 0:
		return
	if cancel:
		var info: Dictionary = _renderer.get_building_info(yard)
		if str(info.get("active_research", "")) != research_id:
			return
		SimulationManager.submit_command("cancel_production", {
			"player_id": SimulationManager.local_player_id,
			"building_id": yard,
			"queue_index": -1,
		})
		return
	SimulationManager.submit_command("research", {
		"player_id": SimulationManager.local_player_id,
		"building_id": yard,
		"research_id": research_id,
	})


func _arm_patrol() -> void:
	if not SelectionManager.has_selection():
		return
	_end_placement()
	_attack_move_armed = false
	_patrol_armed = true


func _arm_attack_move() -> void:
	if not SelectionManager.has_selection():
		return
	_end_placement()
	_patrol_armed = false
	_attack_move_armed = true


func _confirm_patrol() -> void:
	_patrol_armed = false
	var point = _ground_point(get_viewport().get_mouse_position())
	if point == null or not SelectionManager.has_selection():
		return
	var ids: PackedInt32Array = SelectionManager.selected_unit_ids
	var origin := Vector3.ZERO
	var count := 0
	for id in ids:
		var pos: Vector3 = _renderer.get_visual_position(id)
		if pos == Vector3.INF:
			continue
		origin += pos
		count += 1
	if count == 0:
		return
	origin /= float(count)
	SimulationManager.submit_command("patrol", {
		"player_id": SimulationManager.local_player_id,
		"unit_ids": ids,
		"waypoints": [origin, point],
	})


func _confirm_attack_move() -> void:
	_attack_move_armed = false
	var point = _ground_point(get_viewport().get_mouse_position())
	if point == null or not SelectionManager.has_selection():
		return
	SimulationManager.submit_command("attack_move", {
		"player_id": SimulationManager.local_player_id,
		"unit_ids": SelectionManager.selected_unit_ids,
		"destination": point,
	})
	_spawn_move_ping(point)


## Q = +1 / E = -1: xoay ghost, chỉnh rank_width, hoặc xoay camera.
func _context_q_e(sign: float) -> void:
	if _placing:
		_ghost_yaw = fposmod(_ghost_yaw + sign * GHOST_YAW_STEP, 360.0)
		_move_ghost()
		return
	if SelectionManager.has_selection():
		_adjust_rank_width(int(sign))
		return
	if _rig != null:
		_rig.rotate_yaw(sign * CAMERA_YAW_STEP)


func _adjust_rank_width(delta: int) -> void:
	var n := SelectionManager.selected_unit_ids.size()
	if n <= 0:
		return
	if _rank_width <= 0:
		_rank_width = maxi(1, int(ceil(sqrt(float(n)))))
	_rank_width = clampi(_rank_width + delta, 1, n)
	SimulationManager.submit_command("set_formation", {
		"player_id": SimulationManager.local_player_id,
		"unit_ids": SelectionManager.selected_unit_ids,
		"formation": "custom",
		"rank_width": _rank_width,
	})


func _set_formation(kind: String) -> void:
	if not SelectionManager.has_selection():
		return
	var n := SelectionManager.selected_unit_ids.size()
	_rank_width = maxi(1, int(ceil(sqrt(float(n)))))
	SimulationManager.submit_command("set_formation", {
		"player_id": SimulationManager.local_player_id,
		"unit_ids": SelectionManager.selected_unit_ids,
		"formation": kind,
		"rank_width": _rank_width,
	})


## 1 = unit trong khung nhìn; 2 trong 0.5s = cả bản đồ; 3 = bỏ chọn. Cap 40 ở SelectionManager.
func _cycle_select_all() -> void:
	var now := Time.get_ticks_msec()
	if now - _select_all_msec > SELECT_ALL_TAP_MSEC:
		_select_all_taps = 0
	_select_all_msec = now
	_select_all_taps += 1
	if _select_all_taps >= 3:
		_select_all_taps = 0
		SelectionManager.clear()
		_renderer.clear_mark()
		if _hud != null and _hud.has_method("clear_building"):
			_hud.clear_building()
		return
	_renderer.clear_mark()
	if _hud != null and _hud.has_method("clear_building"):
		_hud.clear_building()
	var candidates: Array = []
	for id in _renderer.unit_ids():
		if not _is_own_unit(id):
			continue
		var world: Vector3 = _renderer.get_visual_position(id)
		if world == Vector3.INF:
			continue
		if _select_all_taps == 1 and _rig != null and not _rig.is_world_in_view(world):
			continue
		candidates.append(_renderer.get_unit_info(id))
	SelectionManager.select_many(candidates, false)


func _quick_save() -> void:
	DirAccess.make_dir_recursive_absolute("user://saves")
	var err: String = SimulationManager.save_to_file(QUICK_SAVE_PATH, false)
	if err != "" and _hud != null and _hud.has_method("set_alert"):
		_hud.set_alert(err)


func _quick_load() -> void:
	var err: String = SimulationManager.load_from_file(QUICK_SAVE_PATH)
	if err != "" and _hud != null and _hud.has_method("set_alert"):
		_hud.set_alert(err)


func _on_selection_changed_ranges(_ids: PackedInt32Array) -> void:
	_rank_width = 0
	if _alt_info_held:
		_refresh_range_rings()


func _refresh_range_rings() -> void:
	_clear_range_rings()
	if not _alt_info_held:
		return
	for id in SelectionManager.selected_unit_ids:
		var info: Dictionary = _renderer.get_unit_info(id)
		var range_wu := float(info.get("attack_range", 0.0))
		if range_wu <= 0.0:
			continue
		var world: Vector3 = _renderer.get_visual_position(id)
		if world == Vector3.INF:
			continue
		var ring := MeshInstance3D.new()
		var torus := TorusMesh.new()
		torus.inner_radius = maxf(0.05, range_wu - 0.08)
		torus.outer_radius = range_wu
		torus.rings = 12
		torus.ring_segments = 32
		ring.mesh = torus
		var mat := StandardMaterial3D.new()
		mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mat.albedo_color = Color(1.0, 0.35, 0.2, 0.55)
		ring.material_override = mat
		ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		ring.position = Vector3(world.x, 0.06, world.z)
		_renderer.add_child(ring)
		_range_rings[id] = ring


func _sync_range_ring_positions() -> void:
	for id in _range_rings.keys():
		var ring: MeshInstance3D = _range_rings[id]
		if ring == null or not is_instance_valid(ring):
			_range_rings.erase(id)
			continue
		var world: Vector3 = _renderer.get_visual_position(id)
		if world == Vector3.INF:
			continue
		ring.position = Vector3(world.x, 0.06, world.z)


func _clear_range_rings() -> void:
	for id in _range_rings.keys():
		var ring: MeshInstance3D = _range_rings[id]
		if ring != null and is_instance_valid(ring):
			ring.queue_free()
	_range_rings.clear()


func _begin_placement(building_type: String, size: Vector3) -> void:
	if not SelectionManager.has_selection():
		return
	_patrol_armed = false
	_attack_move_armed = false
	_placing = true
	_place_type = building_type
	_ghost_lift = size.y * 0.5
	_ghost_yaw = 0.0
	_dragging = false
	_drag_box.clear()
	if _ghost == null:
		_ghost = MeshInstance3D.new()
		_ghost.name = "PlacementGhost"
		_ghost_mesh = BoxMesh.new()
		_ghost.mesh = _ghost_mesh
		var mat := StandardMaterial3D.new()
		mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mat.albedo_color = Color(0.25, 0.85, 0.35, 0.45)
		_ghost.material_override = mat
		_ghost.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_renderer.add_child(_ghost)
	_ghost_mesh.size = size
	_ghost.visible = true
	_move_ghost()


func _move_ghost(screen:Vector2=Vector2.INF) -> void:
	if _ghost == null:
		return
	var point = _ground_point(get_viewport().get_mouse_position() if screen==Vector2.INF else screen)
	if point == null:
		_ghost.visible = false
		if _wall_tiles!=null:_wall_tiles.visible=false
		if _wall_hint!=null:_wall_hint.visible=false
		if _wall_preview!=null:_wall_preview.visible=false
		return
	_ghost.visible = true
	if _place_type=="stone_wall":
		point=Vector3(roundf(point.x/2)*2,point.y,roundf(point.z/2)*2)
		if _wall_preview==null:
			_wall_preview=MeshInstance3D.new();_renderer.add_child(_wall_preview)
			_wall_preview.material_override=_ghost.material_override
		var line:=ImmediateMesh.new();line.surface_begin(Mesh.PRIMITIVE_LINES)
		var points:PackedVector3Array=SimulationManager.wall_line_points(_wall_start if _wall_start!=null else point,point)
		for i in range(1,points.size()):
			line.surface_add_vertex(points[i-1]+Vector3.UP*.3)
			line.surface_add_vertex(points[i]+Vector3.UP*.3)
		if points.size()==1:
			line.surface_add_vertex(point+Vector3(-.8,.3,0));line.surface_add_vertex(point+Vector3(.8,.3,0))
		line.surface_end()
		_wall_preview.mesh=line;_wall_preview.visible=true
		_update_wall_tiles(_wall_start if _wall_start!=null else point,point)
		_ghost.visible=false
		return
	_ghost.position = point + Vector3.UP * _ghost_lift
	_ghost.rotation.y = deg_to_rad(_ghost_yaw)
	var valid: bool = SimulationManager.is_placement_valid(point, _place_type, SimulationManager.local_player_id)
	var afford: bool = SimulationManager.can_afford(SimulationManager.local_player_id, _place_type)
	var mat: StandardMaterial3D = _ghost.material_override
	mat.albedo_color = Color(0.25, 0.85, 0.35, 0.45) if valid and afford else Color(0.9, 0.2, 0.15, 0.45)


func _finish_wall_drag(event:InputEventMouseButton)->void:
	var point=_ground_point(event.position)
	var keep:=event.shift_pressed or event.ctrl_pressed
	if point!=null and SelectionManager.has_selection():
		SimulationManager.submit_command("build_wall_line",{
			"player_id":SimulationManager.local_player_id,
			"unit_ids":SelectionManager.selected_unit_ids,
			"from":_wall_start,"to":point,"append":keep})
	_wall_start=null
	if keep:_move_ghost(event.position)
	else:_end_placement()


func _update_wall_tiles(from:Vector3,to:Vector3)->void:
	var cells:Array=SimulationManager.wall_line_preview(from,to,SimulationManager.local_player_id)
	if _wall_tiles==null:
		_wall_tiles=MultiMeshInstance3D.new()
		_wall_tiles.name="WallLinePreviewV3"
		var mm:=MultiMesh.new()
		mm.transform_format=MultiMesh.TRANSFORM_3D
		mm.use_colors=true
		var tile:=BoxMesh.new();tile.size=Vector3(1.85,.12,1.85);mm.mesh=tile
		_wall_tiles.multimesh=mm
		var mat:=StandardMaterial3D.new()
		mat.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA
		mat.shading_mode=BaseMaterial3D.SHADING_MODE_UNSHADED
		mat.vertex_color_use_as_albedo=true
		_wall_tiles.material_override=mat
		_wall_tiles.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_renderer.add_child(_wall_tiles)
		_wall_hint=Label.new();_wall_hint.mouse_filter=Control.MOUSE_FILTER_IGNORE
		_wall_hint.add_theme_color_override("font_outline_color",Color.BLACK)
		_wall_hint.add_theme_constant_override("outline_size",6)
		_drag_box.add_child(_wall_hint)
	_wall_tiles.visible=true
	_wall_tiles.multimesh.instance_count=cells.size()
	var count:=0;var cost:=0;var reason:=""
	for i in cells.size():
		var cell:Dictionary=cells[i]
		var status:String=cell.status
		var color:=Color(.25,.85,.35,.6)
		match status:
			"valid":count+=1;cost+=int(cell.stone_cost)
			"existing":color=Color(.2,.7,1,.6)
			"skipped":color=Color(.5,.5,.5,.35)
			_:
				color=Color(.95,.2,.15,.7)
				if reason=="":
					reason={"blocked":"Dừng tại ô bị vướng","unaffordable":"Không đủ đá cho đoạn tiếp theo","age":"Cần lên đời Phong kiến"}.get(status,"Không thể xây")
		_wall_tiles.multimesh.set_instance_transform(i,Transform3D(Basis.IDENTITY,cell.position+Vector3.UP*.15))
		_wall_tiles.multimesh.set_instance_color(i,color)
	_wall_hint.text="Giữ chuột trái và kéo: %d đoạn mới • %d đá (tối đa 20 đoạn)\n%s" % [count,cost,reason if reason!="" else "Thả chuột để xây • Shift/Ctrl: đặt tiếp • Esc: hủy"]
	_wall_hint.position=Vector2(20,90)
	_wall_hint.visible=true


func _confirm_placement(queue: bool) -> void:
	var point = _ground_point(get_viewport().get_mouse_position())
	if point != null and SelectionManager.has_selection() and _place_type != "":
		var args := {
			"player_id": SimulationManager.local_player_id,
			"unit_ids": SelectionManager.selected_unit_ids,
			"building_type": _place_type,
			"position": point,
			"rotation": deg_to_rad(_ghost_yaw),
		}
		if queue:
			args["append"] = true
		SimulationManager.submit_command("build", args)
	if queue:
		_move_ghost()
	else:
		_end_placement()


func _end_placement() -> void:
	_wall_start=null
	if _wall_tiles!=null:_wall_tiles.visible=false
	if _wall_hint!=null:_wall_hint.visible=false
	if _wall_preview!=null:_wall_preview.visible=false
	_placing = false
	if _ghost != null:
		_ghost.visible = false


func _on_mouse_button(mb: InputEventMouseButton) -> void:
	if mb.button_index == MOUSE_BUTTON_LEFT:
		if mb.pressed:
			if mb.double_click:
				_select_same_type_on_screen(mb.position)
				_dragging = false
				return
			_drag_start = mb.position
			_dragging = true
		elif _dragging:
			_dragging = false
			_drag_box.clear()
			if _drag_start.distance_to(mb.position) < DRAG_THRESHOLD_PX:
				_click_select(mb.position, mb.shift_pressed,mb.alt_pressed)
			else:
				_box_select(Rect2(_drag_start, mb.position - _drag_start).abs(), mb.shift_pressed)
	elif mb.button_index == MOUSE_BUTTON_RIGHT and mb.pressed:
		_command_at(mb.position)


func bind_hud(hud: Node) -> void:
	_hud = hud


func _click_select(screen_pos: Vector2, additive: bool, through_obstacles: bool = false) -> void:
	var target: Dictionary = _renderer.pick_at_screen(_rig.camera,screen_pos,through_obstacles,through_obstacles)
	var id := int(target.id) if target.get("kind","") == "unit" else -1
	if id >= 0 and _is_own_unit(id):
		_renderer.clear_mark()
		if additive:
			SelectionManager.toggle(id)
		else:
			SelectionManager.select_single(id)
		if _hud != null and _hud.has_method("clear_building"):
			_hud.clear_building()
		return
	if id >= 0:
		if not additive:
			SelectionManager.clear()
		_renderer.mark_unit(id)
		if _hud != null and _hud.has_method("inspect_unit"):
			_hud.inspect_unit(id)
		return
	var building_id := int(target.id) if target.get("kind","") == "building" else -1
	if building_id >= 0:
		if not additive:
			SelectionManager.clear()
		_renderer.mark_building(building_id)
		if _is_own_building(building_id) and _hud != null and _hud.has_method("apply_own_building"):
			_hud.apply_own_building(building_id)
		elif _hud != null and _hud.has_method("inspect_building"):
			_hud.inspect_building(building_id)
		return
	var resource_id := int(target.id) if target.get("kind","") == "resource" else -1
	if resource_id >= 0:
		if not additive:
			SelectionManager.clear()
		_renderer.mark_resource(resource_id)
		if _hud != null and _hud.has_method("inspect_resource"):
			_hud.inspect_resource(resource_id)
		return
	if not additive:
		SelectionManager.clear()
		if _hud != null and _hud.has_method("clear_building"):
			_hud.clear_building()
		_renderer.clear_mark()


func _box_select(rect: Rect2, additive: bool) -> void:
	var camera := _rig.camera
	_renderer.clear_mark()
	if _hud != null and _hud.has_method("clear_building"):
		_hud.clear_building()
	var candidates: Array = []
	var ids: Array = _renderer.iter_unit_ids() if _renderer.has_method("iter_unit_ids") else _renderer.unit_ids()
	for id in ids:
		if not _is_own_unit(id):
			continue
		var world: Vector3 = _renderer.get_visual_position(id) + Vector3.UP * 0.9
		if world.x == INF or camera.is_position_behind(world):
			continue
		if rect.has_point(camera.unproject_position(world)):
			candidates.append(_renderer.get_unit_info(id))
	SelectionManager.select_many(candidates, additive)


func _select_same_type_on_screen(screen_pos: Vector2) -> void:
	var id := _pick_unit(screen_pos)
	if id < 0 or not _is_own_unit(id):
		return
	_renderer.clear_mark()
	if _hud != null and _hud.has_method("clear_building"):
		_hud.clear_building()
	var unit_type: String = _renderer.get_unit_info(id)["unit_type"]
	var camera := _rig.camera
	var screen := get_viewport().get_visible_rect()
	var candidates: Array = []
	var ids: Array = _renderer.iter_unit_ids() if _renderer.has_method("iter_unit_ids") else _renderer.unit_ids()
	for other in ids:
		var info: Dictionary = _renderer.get_unit_info(other)
		if not _is_own_unit(other) or info["unit_type"] != unit_type:
			continue
		var world: Vector3 = _renderer.get_visual_position(other)
		if world.x == INF:
			continue
		if not camera.is_position_behind(world) and screen.has_point(camera.unproject_position(world)):
			candidates.append(info)
	SelectionManager.select_many(candidates, false)


func _command_at(screen_pos: Vector2) -> void:
	if not SelectionManager.has_selection():
		return
	var target: Dictionary = _renderer.pick_at_screen(_rig.camera,screen_pos)
	var resource_id := int(target.id) if target.get("kind","") == "resource" else -1
	if resource_id >= 0:
		_renderer.mark_resource(resource_id)
		SimulationManager.submit_command("gather", {
			"player_id": SimulationManager.local_player_id,
			"unit_ids": SelectionManager.selected_unit_ids,
			"resource_id": resource_id,
		})
		return
	var foe := int(target.id) if target.get("kind","") == "unit" else -1
	if foe >= 0 and not _is_own_unit(foe):
		_renderer.mark_unit(foe)
		SimulationManager.submit_command("attack", {
			"player_id": SimulationManager.local_player_id,
			"unit_ids": SelectionManager.selected_unit_ids,
			"target_id": foe,
		})
		return
	var building_id := int(target.id) if target.get("kind","") == "building" else -1
	if building_id >= 0 and _is_enemy_building(building_id):
		_renderer.mark_building(building_id)
		SimulationManager.submit_command("attack", {
			"player_id": SimulationManager.local_player_id,
			"unit_ids": SelectionManager.selected_unit_ids,
			"target_id": building_id,
		})
		return
	if building_id >= 0 and _can_repair(building_id):
		_renderer.mark_building(building_id)
		SimulationManager.submit_command("repair", {
			"player_id": SimulationManager.local_player_id,
			"unit_ids": SelectionManager.selected_unit_ids,
			"building_id": building_id,
		})
		return
	if building_id >= 0 and _can_gather_farm(building_id):
		_renderer.mark_building(building_id)
		SimulationManager.submit_command("gather", {
			"player_id": SimulationManager.local_player_id,
			"unit_ids": SelectionManager.selected_unit_ids,
			"building_id": building_id,
			"distribute": true,
		})
		return
	_renderer.clear_mark()
	_command_move(screen_pos)


func _pick_building(screen_pos: Vector2) -> int:
	var hit: Dictionary = _renderer.pick_at_screen(_rig.camera,screen_pos)
	return int(hit.id) if hit.get("kind","") == "building" else -1


func _can_repair(building_id: int) -> bool:
	var info: Dictionary = _renderer.get_building_info(building_id)
	if info.is_empty() or int(info["player_id"]) != SimulationManager.local_player_id:
		return false
	var status := str(info["status"])
	var hp := int(info["current_hp"])
	var max_hp := int(info["max_hp"])
	if status == "under_construction":
		return hp > 0 and hp < max_hp
	return status == "complete" and hp < max_hp


func _is_own_building(building_id: int) -> bool:
	var info: Dictionary = _renderer.get_building_info(building_id)
	return not info.is_empty() and int(info["player_id"]) == SimulationManager.local_player_id


func _is_enemy_building(building_id: int) -> bool:
	var info: Dictionary = _renderer.get_building_info(building_id)
	if info.is_empty():
		return false
	return int(info["player_id"]) != SimulationManager.local_player_id and int(info["current_hp"]) > 0


func _can_gather_farm(building_id: int) -> bool:
	var info: Dictionary = _renderer.get_building_info(building_id)
	if info.is_empty() or int(info["player_id"]) != SimulationManager.local_player_id:
		return false
	return str(info["status"]) == "complete" and str(info.get("building_type", "")) == "farm" and int(info.get("food_remaining",0)) > 0 and int(info["current_hp"]) >= int(info["max_hp"])


func _pick_resource(screen_pos: Vector2) -> int:
	# MultiMesh resources are picked against their displayed geometry, without Areas.
	if _renderer.has_method("pick_nearest_resource"):
		return int(_renderer.pick_nearest_resource(_rig.camera, screen_pos))
	var hit := _raycast(screen_pos, LAYER_BUILDINGS, true)
	if hit.is_empty() or not hit.collider.has_meta(&"resource_id"):
		return -1
	return hit.collider.get_meta(&"resource_id")


func _command_move(screen_pos: Vector2) -> void:
	if not SelectionManager.has_selection():
		return
	var point = _ground_point(screen_pos)
	if point == null:
		return
	SimulationManager.submit_command("move", {
		"player_id": SimulationManager.local_player_id,
		"unit_ids": SelectionManager.selected_unit_ids,
		"destination": point,
	})
	_spawn_move_ping(point)


func _submit_for_selection(command_type: String) -> void:
	if not SelectionManager.has_selection():
		return
	SimulationManager.submit_command(command_type, {
		"player_id": SimulationManager.local_player_id,
		"unit_ids": SelectionManager.selected_unit_ids,
	})


func _is_own_unit(unit_id: int) -> bool:
	var info: Dictionary = _renderer.get_unit_info(unit_id)
	return not info.is_empty() and info["player_id"] == SimulationManager.local_player_id


func _pick_unit(screen_pos: Vector2) -> int:
	# Use the interpolated unit body and respect foreground static geometry.
	if _renderer.has_method("pick_nearest_unit"):
		return int(_renderer.pick_nearest_unit(_rig.camera, screen_pos))
	var hit := _raycast(screen_pos, LAYER_UNITS, true)
	if hit.is_empty() or not hit.collider.has_meta(&"unit_id"):
		return -1
	return hit.collider.get_meta(&"unit_id")


## Điểm trên terrain dưới con trỏ; nếu không có collider thì cắt mặt phẳng y = 0. Trả null nếu không cắt.
func _ground_point(screen_pos: Vector2):
	var hit := _raycast(screen_pos, LAYER_TERRAIN, false)
	if not hit.is_empty():
		return _playable_ground(hit.position)
	var camera := _rig.camera
	return _playable_ground(Plane(Vector3.UP, 0.0).intersects_ray(camera.project_ray_origin(screen_pos), camera.project_ray_normal(screen_pos)))

func _playable_ground(point):
	if point==null: return null
	var terrain:=get_tree().get_first_node_in_group("terrain_surface")
	if terrain!=null and not terrain.contains_ground(point): return null
	return point


func _raycast(screen_pos: Vector2, mask: int, areas: bool) -> Dictionary:
	var camera := _rig.camera
	var origin := camera.project_ray_origin(screen_pos)
	var query := PhysicsRayQueryParameters3D.create(origin, origin + camera.project_ray_normal(screen_pos) * RAY_LENGTH, mask)
	query.collide_with_areas = areas
	query.collide_with_bodies = not areas
	return camera.get_world_3d().direct_space_state.intersect_ray(query)


func _spawn_move_ping(point: Vector3) -> void:
	var ping := MeshInstance3D.new()
	ping.mesh = _ping_mesh
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.albedo_color = Color(0.4, 1.0, 0.4, 0.9)
	ping.material_override = mat
	ping.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	ping.position = point + Vector3.UP * 0.05
	_renderer.add_child(ping)
	var tween := ping.create_tween().set_parallel()
	tween.tween_property(ping, "scale", Vector3.ONE * 0.2, 0.5).from(Vector3.ONE * 1.5)
	tween.tween_property(mat, "albedo_color:a", 0.0, 0.5)
	tween.chain().tween_callback(ping.queue_free)


class _DragBox extends Control:
	var _rect := Rect2()
	var _active := false

	func set_rect_points(a: Vector2, b: Vector2) -> void:
		_rect = Rect2(a, b - a).abs()
		_active = true
		queue_redraw()

	func clear() -> void:
		_active = false
		queue_redraw()

	func _draw() -> void:
		if _active:
			draw_rect(_rect, Color(0.4, 1.0, 0.4, 0.15), true)
			draw_rect(_rect, Color(0.4, 1.0, 0.4, 0.9), false, 1.0)

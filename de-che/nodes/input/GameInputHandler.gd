class_name GameInputHandler
extends Node
## Chọn unit và ra lệnh (game-core requirement 13.5–13.8, interface-contract mục 4 và 7).
## Mọi lệnh đi qua SimulationManager.submit_command bằng dictionary.

const LAYER_UNITS := 1
const LAYER_TERRAIN := 4
const DRAG_THRESHOLD_PX := 6.0
const RAY_LENGTH := 2000.0

@export var renderer_path: NodePath
@export var camera_rig_path: NodePath

@onready var _renderer = get_node(renderer_path)
@onready var _rig: CameraController = get_node(camera_rig_path)

var _drag_start := Vector2.ZERO
var _dragging := false
var _drag_box: Control
var _ping_mesh := TorusMesh.new()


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


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		_on_mouse_button(event as InputEventMouseButton)
	elif event is InputEventMouseMotion and _dragging:
		_drag_box.set_rect_points(_drag_start, (event as InputEventMouseMotion).position)
	elif event.is_action_pressed(&"game_stop"):
		_submit_for_selection("stop")
	elif event.is_action_pressed(&"game_hold"):
		_submit_for_selection("hold_position")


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
				_click_select(mb.position, mb.shift_pressed)
			else:
				_box_select(Rect2(_drag_start, mb.position - _drag_start).abs(), mb.shift_pressed)
	elif mb.button_index == MOUSE_BUTTON_RIGHT and mb.pressed:
		_command_move(mb.position)


func _click_select(screen_pos: Vector2, additive: bool) -> void:
	var id := _pick_unit(screen_pos)
	if id < 0 or not _is_own_unit(id):
		if not additive:
			SelectionManager.clear()
		return
	if additive:
		SelectionManager.toggle(id)
	else:
		SelectionManager.select_single(id)


func _box_select(rect: Rect2, additive: bool) -> void:
	var camera := _rig.camera
	var candidates: Array = []
	for id in _renderer.unit_ids():
		if not _is_own_unit(id):
			continue
		var world: Vector3 = _renderer.get_visual_position(id) + Vector3.UP * 0.9
		if camera.is_position_behind(world):
			continue
		if rect.has_point(camera.unproject_position(world)):
			candidates.append(_renderer.get_unit_info(id))
	SelectionManager.select_many(candidates, additive)


func _select_same_type_on_screen(screen_pos: Vector2) -> void:
	var id := _pick_unit(screen_pos)
	if id < 0 or not _is_own_unit(id):
		return
	var unit_type: String = _renderer.get_unit_info(id)["unit_type"]
	var camera := _rig.camera
	var screen := get_viewport().get_visible_rect()
	var candidates: Array = []
	for other in _renderer.unit_ids():
		var info: Dictionary = _renderer.get_unit_info(other)
		if not _is_own_unit(other) or info["unit_type"] != unit_type:
			continue
		var world: Vector3 = _renderer.get_visual_position(other)
		if not camera.is_position_behind(world) and screen.has_point(camera.unproject_position(world)):
			candidates.append(info)
	SelectionManager.select_many(candidates, false)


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
	var hit := _raycast(screen_pos, LAYER_UNITS, true)
	if hit.is_empty() or not hit.collider.has_meta(&"unit_id"):
		return -1
	return hit.collider.get_meta(&"unit_id")


## Điểm trên terrain dưới con trỏ; nếu không có collider thì cắt mặt phẳng y = 0. Trả null nếu không cắt.
func _ground_point(screen_pos: Vector2):
	var hit := _raycast(screen_pos, LAYER_TERRAIN, false)
	if not hit.is_empty():
		return hit.position
	var camera := _rig.camera
	return Plane(Vector3.UP, 0.0).intersects_ray(camera.project_ray_origin(screen_pos), camera.project_ray_normal(screen_pos))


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

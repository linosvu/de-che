class_name CameraController
extends Node3D
## Camera RTS (game-core requirement 13.1–13.4, interface-contract mục 7).
## Node này là focal point trên mặt đất và giữ yaw; Camera3D con lùi theo khoảng cách zoom và pitch cố định.

@export var pitch_degrees := 55.0
@export var min_distance := 10.0
@export var max_distance := 80.0
@export var zoom_step := 5.0
@export var zoom_smoothing := 12.0
@export var pan_speed_at_max_zoom := 60.0   ## wu/s khi zoom xa nhất
@export var edge_scroll_enabled := true
@export var edge_margin_px := 8
@export var rotate_speed := 0.01            ## radian mỗi pixel
@export var bounds_min := Vector2(-256, -256)
@export var bounds_max := Vector2(256, 256)

@onready var camera: Camera3D = $Camera3D

var _distance := 40.0
var _target_distance := 40.0
var _middle_dragging := false
var _rotating := false


func _ready() -> void:
	if DisplayServer.get_name() == "headless":
		edge_scroll_enabled = false   # con trỏ headless nằm ở (0,0) nên luôn "chạm rìa"
	_apply_camera_transform()


func teleport_to(world_pos: Vector3) -> void:
	position = Vector3(world_pos.x, 0.0, world_pos.z)
	_clamp_focus()


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		match mb.button_index:
			MOUSE_BUTTON_WHEEL_UP:
				if mb.pressed:
					_target_distance = clampf(_target_distance - zoom_step, min_distance, max_distance)
			MOUSE_BUTTON_WHEEL_DOWN:
				if mb.pressed:
					_target_distance = clampf(_target_distance + zoom_step, min_distance, max_distance)
			MOUSE_BUTTON_MIDDLE:
				_middle_dragging = mb.pressed
				_rotating = mb.pressed and mb.alt_pressed
	elif event is InputEventMouseMotion and _middle_dragging:
		var motion := event as InputEventMouseMotion
		if _rotating:
			rotation.y -= motion.relative.x * rotate_speed
		else:
			_drag_pan(motion.relative)


func _process(delta: float) -> void:
	var input := Vector2(
		Input.get_axis(&"camera_pan_left", &"camera_pan_right"),
		Input.get_axis(&"camera_pan_up", &"camera_pan_down"))
	if not _middle_dragging:
		input += _edge_scroll_input()
	if input != Vector2.ZERO:
		var speed := pan_speed_at_max_zoom * (_distance / max_distance)
		var dir := input.limit_length(1.0)
		position += (basis.x * dir.x + basis.z * dir.y) * speed * delta
		_clamp_focus()

	if not is_equal_approx(_distance, _target_distance):
		_distance = lerpf(_distance, _target_distance, 1.0 - exp(-zoom_smoothing * delta))
		if absf(_distance - _target_distance) < 0.01:
			_distance = _target_distance
		_apply_camera_transform()


func _drag_pan(relative: Vector2) -> void:
	# Kéo đất theo con trỏ: đổi pixel sang wu theo chiều cao khung nhìn tại focal point.
	var view_height := 2.0 * _distance * tan(deg_to_rad(camera.fov) * 0.5)
	var wu_per_px := view_height / get_viewport().get_visible_rect().size.y
	position -= (basis.x * relative.x + basis.z * relative.y / sin(deg_to_rad(pitch_degrees))) * wu_per_px
	_clamp_focus()


func _edge_scroll_input() -> Vector2:
	var window := get_window()
	if not edge_scroll_enabled or not window.has_focus():
		return Vector2.ZERO
	var size := get_viewport().get_visible_rect().size
	var mouse := get_viewport().get_mouse_position()
	if mouse.x < 0 or mouse.y < 0 or mouse.x > size.x or mouse.y > size.y:
		return Vector2.ZERO
	var dir := Vector2.ZERO
	if mouse.x <= edge_margin_px:
		dir.x = -1
	elif mouse.x >= size.x - edge_margin_px:
		dir.x = 1
	if mouse.y <= edge_margin_px:
		dir.y = -1
	elif mouse.y >= size.y - edge_margin_px:
		dir.y = 1
	return dir


func _clamp_focus() -> void:
	position.x = clampf(position.x, bounds_min.x, bounds_max.x)
	position.z = clampf(position.z, bounds_min.y, bounds_max.y)
	position.y = 0.0


func _apply_camera_transform() -> void:
	var pitch := deg_to_rad(pitch_degrees)
	camera.position = Vector3(0.0, sin(pitch) * _distance, cos(pitch) * _distance)
	camera.rotation = Vector3(-pitch, 0.0, 0.0)

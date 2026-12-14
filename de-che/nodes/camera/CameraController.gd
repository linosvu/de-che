class_name CameraController
extends Node3D
## Camera RTS (game-core requirement 13.1–13.4, interface-contract mục 7).
## Node này là focal point trên mặt đất và giữ yaw; Camera3D con lùi theo khoảng cách zoom và pitch.
## Góc nhìn lấy từ CameraViewProfile (CameraSettings.profile hoặc override trên scene).

const ViewProfile := preload("res://nodes/camera/CameraViewProfile.gd")
const HOME_PITCH_DEGREES := 50.0
const TILT_STEP_DEGREES := 5.0

@export var profile_override: Resource
@export var bounds_min := Vector2(-256, -256)
@export var bounds_max := Vector2(256, 256)

@onready var camera: Camera3D = $Camera3D

var _profile: ViewProfile
var _distance := 70.0
var _target_distance := 70.0
var _middle_dragging := false
var _rotating := false
var _edge_scroll_runtime := true


func _ready() -> void:
	add_to_group("camera_rig")
	if profile_override is ViewProfile:
		_profile = profile_override as ViewProfile
	else:
		_profile = CameraSettings.profile as ViewProfile
	if _profile == null:
		_profile = ViewProfile.new()
	_profile.clamp_values()
	if DisplayServer.get_name() == "headless":
		_edge_scroll_runtime = false
	else:
		_edge_scroll_runtime = _profile.edge_scroll_enabled
	apply_profile(_profile)
	reset_view()


func apply_profile(next: Resource) -> void:
	if next == null or not (next is ViewProfile):
		return
	_profile = next as ViewProfile
	_profile.clamp_values()
	_edge_scroll_runtime = DisplayServer.get_name() != "headless" and _profile.edge_scroll_enabled
	camera.fov = _profile.fov_degrees
	_target_distance = clampf(_target_distance, _profile.min_distance, _profile.max_distance)
	_distance = clampf(_distance, _profile.min_distance, _profile.max_distance)
	_apply_camera_transform()


func teleport_to(world_pos: Vector3) -> void:
	position = Vector3(world_pos.x, 0.0, world_pos.z)
	_clamp_focus()


## Hình chữ nhật XZ mặt đất mà camera đang nhìn (cho khung trên bản đồ nhỏ).
func ground_view_rect() -> Rect2:
	var corners := ground_view_corners()
	if corners.is_empty():
		return Rect2()
	var lo := Vector2(corners[0].x, corners[0].z)
	var hi := lo
	for corner in corners:
		lo.x = minf(lo.x, corner.x)
		lo.y = minf(lo.y, corner.z)
		hi.x = maxf(hi.x, corner.x)
		hi.y = maxf(hi.y, corner.z)
	return Rect2(lo, hi - lo)


## Bốn góc mặt đất theo đúng hướng camera: gần-trái, gần-phải, xa-phải, xa-trái.
func ground_view_corners() -> PackedVector3Array:
	var view := get_viewport().get_visible_rect().size
	if view.y <= 0.0 or camera == null:
		return PackedVector3Array()
	var pitch := deg_to_rad(_profile.pitch_degrees)
	var view_height := 2.0 * _distance * tan(deg_to_rad(camera.fov) * 0.5)
	var view_width := view_height * (view.x / view.y)
	var ground_h := view_height / maxf(sin(pitch), 0.2)
	var ground_w := view_width
	var right := Vector3(basis.x.x, 0.0, basis.x.z)
	var ahead := Vector3(-basis.z.x, 0.0, -basis.z.z)
	if right.length_squared() < 0.0001 or ahead.length_squared() < 0.0001:
		return PackedVector3Array()
	right = right.normalized()
	ahead = ahead.normalized()
	var half_w := ground_w * 0.5
	var half_h := ground_h * 0.5
	var origin := Vector3(position.x, 0.0, position.z)
	return PackedVector3Array([
		origin - right * half_w - ahead * half_h,
		origin + right * half_w - ahead * half_h,
		origin + right * half_w + ahead * half_h,
		origin - right * half_w + ahead * half_h,
	])


## Trả về góc xoay và zoom mặc định của profile đang dùng, giữ nguyên tâm nhìn và pitch hiện tại.
func reset_view() -> void:
	rotation.y = deg_to_rad(_profile.default_yaw_degrees)
	_distance = _profile.default_distance
	_target_distance = _profile.default_distance
	camera.fov = _profile.fov_degrees
	_apply_camera_transform()


## Home: pitch 50° + yaw/zoom mặc định profile.
func reset_home() -> void:
	_profile.pitch_degrees = HOME_PITCH_DEGREES
	_profile.clamp_values()
	reset_view()


func adjust_pitch(delta_degrees: float) -> void:
	_profile.pitch_degrees = clampf(
		_profile.pitch_degrees + delta_degrees, ViewProfile.PITCH_MIN, ViewProfile.PITCH_MAX)
	_apply_camera_transform()


func rotate_yaw(degrees: float) -> void:
	rotation.y += deg_to_rad(degrees)


## Unit có vị trí hiển thị nằm trong khung nhìn camera (cho backtick chọn trên màn hình).
func is_world_in_view(world: Vector3) -> bool:
	if camera == null or world == Vector3.INF:
		return false
	if camera.is_position_behind(world):
		return false
	return get_viewport().get_visible_rect().has_point(camera.unproject_position(world))


func _unhandled_input(event: InputEvent) -> void:
	if HubFlow.blocks_play_input:
		_middle_dragging = false
		return
	if event.is_action_pressed(&"camera_reset"):
		reset_home()
		get_viewport().set_input_as_handled()
		return
	if event.is_action_pressed(&"camera_tilt_up"):
		adjust_pitch(TILT_STEP_DEGREES)
		get_viewport().set_input_as_handled()
		return
	if event.is_action_pressed(&"camera_tilt_down"):
		adjust_pitch(-TILT_STEP_DEGREES)
		get_viewport().set_input_as_handled()
		return
	if event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		match mb.button_index:
			MOUSE_BUTTON_WHEEL_UP:
				if mb.pressed:
					_target_distance = clampf(
						_target_distance - _profile.zoom_step, _profile.min_distance, _profile.max_distance)
			MOUSE_BUTTON_WHEEL_DOWN:
				if mb.pressed:
					_target_distance = clampf(
						_target_distance + _profile.zoom_step, _profile.min_distance, _profile.max_distance)
			MOUSE_BUTTON_MIDDLE:
				_middle_dragging = mb.pressed
				_rotating = mb.pressed and mb.alt_pressed
	elif event is InputEventMouseMotion and _middle_dragging:
		var motion := event as InputEventMouseMotion
		if _rotating:
			rotation.y -= motion.relative.x * _profile.rotate_speed
		else:
			_drag_pan(motion.relative)


func _process(delta: float) -> void:
	if HubFlow.blocks_play_input:
		_middle_dragging = false
		return
	var input := Vector2(
		Input.get_axis(&"camera_pan_left", &"camera_pan_right"),
		Input.get_axis(&"camera_pan_up", &"camera_pan_down"))
	if not _middle_dragging:
		input += _edge_scroll_input()
	if input != Vector2.ZERO:
		var speed: float = _profile.pan_speed_at_max_zoom * (_distance / _profile.max_distance)
		var dir := input.limit_length(1.0)
		position += (basis.x * dir.x + basis.z * dir.y) * speed * delta
		_clamp_focus()

	if not is_equal_approx(_distance, _target_distance):
		_distance = lerpf(_distance, _target_distance, 1.0 - exp(-_profile.zoom_smoothing * delta))
		if absf(_distance - _target_distance) < 0.01:
			_distance = _target_distance
		_apply_camera_transform()


func _drag_pan(relative: Vector2) -> void:
	# Kéo đất theo con trỏ: đổi pixel sang wu theo chiều cao khung nhìn tại focal point.
	var view_height := 2.0 * _distance * tan(deg_to_rad(camera.fov) * 0.5)
	var wu_per_px := view_height / get_viewport().get_visible_rect().size.y
	position -= (basis.x * relative.x + basis.z * relative.y / sin(deg_to_rad(_profile.pitch_degrees))) * wu_per_px
	_clamp_focus()


func _edge_scroll_input() -> Vector2:
	var window := get_window()
	if not _edge_scroll_runtime or not window.has_focus():
		return Vector2.ZERO
	var size := get_viewport().get_visible_rect().size
	var mouse := get_viewport().get_mouse_position()
	if mouse.x < 0 or mouse.y < 0 or mouse.x > size.x or mouse.y > size.y:
		return Vector2.ZERO
	var dir := Vector2.ZERO
	var margin: int = _profile.edge_margin_px
	if mouse.x <= margin:
		dir.x = -1
	elif mouse.x >= size.x - margin:
		dir.x = 1
	if mouse.y <= margin:
		dir.y = -1
	elif mouse.y >= size.y - margin:
		dir.y = 1
	return dir


func _clamp_focus() -> void:
	position.x = clampf(position.x, bounds_min.x, bounds_max.x)
	position.z = clampf(position.z, bounds_min.y, bounds_max.y)
	position.y = 0.0


func _apply_camera_transform() -> void:
	var pitch := deg_to_rad(_profile.pitch_degrees)
	camera.position = Vector3(0.0, sin(pitch) * _distance, cos(pitch) * _distance)
	camera.rotation = Vector3(-pitch, 0.0, 0.0)

class_name CameraViewProfile
extends Resource
## Góc nhìn và tốc độ camera. Controller chỉ đọc profile; người chơi chỉnh qua CameraSettings.

const PITCH_MIN := 25.0
const PITCH_MAX := 75.0
const FOV_MIN := 20.0
const FOV_MAX := 50.0

@export_range(25.0, 75.0, 0.5) var pitch_degrees := 50.0
@export_range(0.0, 360.0, 1.0) var default_yaw_degrees := 45.0
@export_range(20.0, 50.0, 1.0) var fov_degrees := 30.0
@export var min_distance := 18.0
@export var max_distance := 140.0
@export var default_distance := 70.0
@export var zoom_step := 9.0
@export var zoom_smoothing := 12.0
@export var pan_speed_at_max_zoom := 60.0
@export var edge_scroll_enabled := true
@export var edge_margin_px := 8
@export var rotate_speed := 0.01


func clamp_values() -> void:
	pitch_degrees = clampf(pitch_degrees, PITCH_MIN, PITCH_MAX)
	fov_degrees = clampf(fov_degrees, FOV_MIN, FOV_MAX)
	min_distance = maxf(1.0, min_distance)
	max_distance = maxf(min_distance + 1.0, max_distance)
	default_distance = clampf(default_distance, min_distance, max_distance)
	zoom_step = maxf(0.5, zoom_step)
	zoom_smoothing = maxf(0.1, zoom_smoothing)
	pan_speed_at_max_zoom = maxf(1.0, pan_speed_at_max_zoom)
	edge_margin_px = maxi(1, edge_margin_px)
	rotate_speed = maxf(0.001, rotate_speed)
	default_yaw_degrees = fposmod(default_yaw_degrees, 360.0)


func copy_from(other: CameraViewProfile) -> void:
	pitch_degrees = other.pitch_degrees
	default_yaw_degrees = other.default_yaw_degrees
	fov_degrees = other.fov_degrees
	min_distance = other.min_distance
	max_distance = other.max_distance
	default_distance = other.default_distance
	zoom_step = other.zoom_step
	zoom_smoothing = other.zoom_smoothing
	pan_speed_at_max_zoom = other.pan_speed_at_max_zoom
	edge_scroll_enabled = other.edge_scroll_enabled
	edge_margin_px = other.edge_margin_px
	rotate_speed = other.rotate_speed

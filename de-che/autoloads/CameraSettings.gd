extends Node
## Profile camera đang dùng. Preset game ở res://data/camera/; tùy chỉnh người chơi ở user://camera.cfg.
## CameraController đọc `profile`. Settings UI sau này gọi apply / save / reset.

const ViewProfile := preload("res://nodes/camera/CameraViewProfile.gd")
const PRESET_PATH := "res://data/camera/aoe_classic.tres"
const USER_PATH := "user://camera.cfg"
const SECTION := "camera"

var profile: ViewProfile
var _base: ViewProfile


func _enter_tree() -> void:
	_base = load(PRESET_PATH) as ViewProfile
	if _base == null:
		_base = ViewProfile.new()
	profile = ViewProfile.new()
	profile.copy_from(_base)
	load_user()


func load_user() -> void:
	var cfg := ConfigFile.new()
	if cfg.load(USER_PATH) != OK:
		profile.copy_from(_base)
		profile.clamp_values()
		return
	_read_section(cfg, profile)
	profile.clamp_values()


func save_user() -> Error:
	profile.clamp_values()
	var cfg := ConfigFile.new()
	_write_section(cfg, profile)
	return cfg.save(USER_PATH)


## Trả về preset game, bỏ qua file người chơi.
func reset_to_game_default() -> void:
	profile.copy_from(_base)
	profile.clamp_values()


## Áp preset rồi ghi đè bằng file người chơi (nếu có).
func reload() -> void:
	profile.copy_from(_base)
	load_user()


func apply_to(controller: Node) -> void:
	if controller == null or not controller.has_method("apply_profile"):
		return
	controller.call("apply_profile", profile)


func _read_section(cfg: ConfigFile, into: ViewProfile) -> void:
	into.pitch_degrees = float(cfg.get_value(SECTION, "pitch_degrees", into.pitch_degrees))
	into.default_yaw_degrees = float(cfg.get_value(SECTION, "default_yaw_degrees", into.default_yaw_degrees))
	into.fov_degrees = float(cfg.get_value(SECTION, "fov_degrees", into.fov_degrees))
	into.min_distance = float(cfg.get_value(SECTION, "min_distance", into.min_distance))
	into.max_distance = float(cfg.get_value(SECTION, "max_distance", into.max_distance))
	into.default_distance = float(cfg.get_value(SECTION, "default_distance", into.default_distance))
	into.zoom_step = float(cfg.get_value(SECTION, "zoom_step", into.zoom_step))
	into.zoom_smoothing = float(cfg.get_value(SECTION, "zoom_smoothing", into.zoom_smoothing))
	into.pan_speed_at_max_zoom = float(cfg.get_value(SECTION, "pan_speed_at_max_zoom", into.pan_speed_at_max_zoom))
	into.edge_scroll_enabled = bool(cfg.get_value(SECTION, "edge_scroll_enabled", into.edge_scroll_enabled))
	into.edge_margin_px = int(cfg.get_value(SECTION, "edge_margin_px", into.edge_margin_px))
	into.rotate_speed = float(cfg.get_value(SECTION, "rotate_speed", into.rotate_speed))


func _write_section(cfg: ConfigFile, from: ViewProfile) -> void:
	cfg.set_value(SECTION, "pitch_degrees", from.pitch_degrees)
	cfg.set_value(SECTION, "default_yaw_degrees", from.default_yaw_degrees)
	cfg.set_value(SECTION, "fov_degrees", from.fov_degrees)
	cfg.set_value(SECTION, "min_distance", from.min_distance)
	cfg.set_value(SECTION, "max_distance", from.max_distance)
	cfg.set_value(SECTION, "default_distance", from.default_distance)
	cfg.set_value(SECTION, "zoom_step", from.zoom_step)
	cfg.set_value(SECTION, "zoom_smoothing", from.zoom_smoothing)
	cfg.set_value(SECTION, "pan_speed_at_max_zoom", from.pan_speed_at_max_zoom)
	cfg.set_value(SECTION, "edge_scroll_enabled", from.edge_scroll_enabled)
	cfg.set_value(SECTION, "edge_margin_px", from.edge_margin_px)
	cfg.set_value(SECTION, "rotate_speed", from.rotate_speed)

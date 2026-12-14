extends Node
signal render_quality_changed
## Trạng thái màn điều khiển: ván sắp chơi, đồ họa, âm thanh, phím.
## Camera nằm ở CameraSettings. Thế giới trận chưa ghi ra file.

const SETUP_PATH := "user://game_setup.cfg"
const SETTINGS_PATH := "user://settings.cfg"
const BINDINGS_PATH := "user://keybindings.cfg"

const ACTIONS: Array[StringName] = [
	&"camera_pan_left", &"camera_pan_right", &"camera_pan_up", &"camera_pan_down",
	&"camera_tilt_up", &"camera_tilt_down", &"camera_reset",
	&"game_select", &"game_command",
	&"game_stop", &"game_hold", &"game_pause", &"game_event_jump", &"game_toggle_map",
	&"game_formation_line", &"game_formation_box", &"game_formation_scatter",
	&"game_q", &"game_e", &"game_select_all", &"game_attack_move", &"game_alt_info",
	&"game_quick_save", &"game_quick_load",
	&"game_train_villager", &"game_train_militia", &"game_train_spearman", &"game_train_archer", &"game_train_scout",
	&"game_train_sword", &"game_train_knight", &"game_train_cavalry_archer", &"game_train_ram", &"game_train_trebuchet",

	&"game_advance_age",
	&"game_research_wheelbarrow", &"game_research_gold", &"game_research_mine",
	&"game_research_lumber", &"game_research_sword",
	&"game_build_house", &"game_build_barracks", &"game_build_farm", &"game_build_mill",
	&"game_build_lumber", &"game_build_mine", &"game_build_range", &"game_build_stable", &"game_build_tower",

	&"game_build_blacksmith", &"game_build_market",
	&"game_build_workshop", &"game_build_castle", &"game_build_monastery", &"game_build_university",
	&"game_build_wonder",
	&"game_patrol",
]

var blocks_play_input := false
var armed := false
var launch: Dictionary = {}
var pending_save := ""

var resolution := Vector2i(1920, 1080)
var quality := 2
var fullscreen := false
var master_volume := 100
var music_volume := 100
var sfx_volume := 100
var language := "vi"


func _enter_tree() -> void:
	_load_settings()
	_load_bindings()


func action_label(action: StringName) -> String:
	return LocaleService.action_label(action)


func civilizations() -> Array[Dictionary]:
	var found: Array[Dictionary] = []
	var dir := DirAccess.open("res://data/civilizations")
	if dir == null:
		return found
	dir.list_dir_begin()
	var file_name := dir.get_next()
	while file_name != "":
		if not dir.current_is_dir() and file_name.ends_with(".json"):
			var parsed: Variant = JSON.parse_string(FileAccess.get_file_as_string("res://data/civilizations/%s" % file_name))
			if parsed is Dictionary:
				found.append(parsed)
		file_name = dir.get_next()
	dir.list_dir_end()
	return found


func saved_setup() -> Dictionary:
	var cfg := ConfigFile.new()
	if cfg.load(SETUP_PATH) != OK:
		return {}
	var out := {}
	if not cfg.has_section("setup"):
		return out
	for key in cfg.get_section_keys("setup"):
		out[key] = cfg.get_value("setup", key)
	return out


func persist_setup(params: Dictionary) -> void:
	var cfg := ConfigFile.new()
	for key in params:
		cfg.set_value("setup", str(key), params[key])
	cfg.save(SETUP_PATH)


func remember_match(params: Dictionary) -> void:
	launch = params.duplicate()
	armed = true
	persist_setup(params)


func armed_match() -> Dictionary:
	if not armed:
		return {}
	return launch.duplicate()


func save_settings() -> Error:
	apply_display()
	apply_audio()
	LocaleService.set_locale(language)
	var cfg := ConfigFile.new()
	cfg.set_value("display", "width", resolution.x)
	cfg.set_value("display", "height", resolution.y)
	cfg.set_value("display", "quality", quality)
	cfg.set_value("display", "fullscreen", fullscreen)
	cfg.set_value("audio", "master", master_volume)
	cfg.set_value("audio", "music", music_volume)
	cfg.set_value("audio", "sfx", sfx_volume)
	cfg.set_value("locale", "language", language)
	var settings_err := cfg.save(SETTINGS_PATH)
	var keys_err := _save_bindings()
	if settings_err != OK:
		return settings_err
	return keys_err


func apply_display() -> void:
	if DisplayServer.get_name() == "headless":
		return
	if fullscreen:
		DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_FULLSCREEN)
	else:
		DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
		DisplayServer.window_set_size(resolution)
	apply_render_quality()

func apply_render_quality() -> void:
	var vp := get_viewport()
	vp.scaling_3d_mode = Viewport.SCALING_3D_MODE_BILINEAR
	match quality:
		0:
			vp.msaa_3d = Viewport.MSAA_DISABLED
			vp.scaling_3d_scale = 0.7
		1:
			vp.msaa_3d = Viewport.MSAA_2X
			vp.scaling_3d_scale = 0.85
		3:
			vp.msaa_3d = Viewport.MSAA_8X
			vp.scaling_3d_scale = 1.0
		_:
			vp.msaa_3d = Viewport.MSAA_4X
			vp.scaling_3d_scale = 1.0
	render_quality_changed.emit()


func apply_audio() -> void:
	_set_bus("Master", master_volume)
	_set_bus("Music", music_volume)
	_set_bus("SFX", sfx_volume)


func reset_runtime_defaults() -> void:
	resolution = _fit_resolution(Vector2i(1920, 1080))
	quality = 2
	fullscreen = false
	master_volume = 100
	music_volume = 100
	sfx_volume = 100
	language = LocaleService.DEFAULT_LOCALE
	LocaleService.set_locale(language)
	InputDefaults.reset_to_defaults()
	CameraSettings.reset_to_game_default()


func binding_text(action: StringName) -> String:
	var events := InputMap.action_get_events(action)
	if events.is_empty():
		return LocaleService.t("settings.unbound", "Chưa gán")
	var ev: InputEvent = events[0]
	if ev is InputEventKey:
		return OS.get_keycode_string((ev as InputEventKey).physical_keycode)
	if ev is InputEventMouseButton:
		return LocaleService.tf("settings.mouse_button", [(ev as InputEventMouseButton).button_index], "Chuột %d")
	return "?"


func find_key_owner(keycode: Key, except: StringName) -> StringName:
	for action in ACTIONS:
		if action == except:
			continue
		for ev in InputMap.action_get_events(action):
			if ev is InputEventKey and (ev as InputEventKey).physical_keycode == keycode:
				return action
	return &""


func find_mouse_owner(button: int, except: StringName) -> StringName:
	for action in ACTIONS:
		if action == except:
			continue
		for ev in InputMap.action_get_events(action):
			if ev is InputEventMouseButton and (ev as InputEventMouseButton).button_index == button:
				return action
	return &""


func bind_key(action: StringName, keycode: Key) -> void:
	_clear_action(action)
	var ev := InputEventKey.new()
	ev.physical_keycode = keycode
	InputMap.action_add_event(action, ev)


func bind_mouse(action: StringName, button: int) -> void:
	_clear_action(action)
	var ev := InputEventMouseButton.new()
	ev.button_index = button
	InputMap.action_add_event(action, ev)


func clear_binding(action: StringName) -> void:
	_clear_action(action)


func snapshot_bindings() -> Dictionary:
	var snap := {}
	for action in ACTIONS:
		var tokens: PackedStringArray = []
		for ev in InputMap.action_get_events(action):
			if ev is InputEventKey:
				tokens.append("key:%d" % (ev as InputEventKey).physical_keycode)
			elif ev is InputEventMouseButton:
				tokens.append("mouse:%d" % (ev as InputEventMouseButton).button_index)
		snap[action] = ",".join(tokens)
	return snap


func restore_bindings(snap: Dictionary) -> void:
	for action in ACTIONS:
		_clear_action(action)
		var raw := str(snap.get(action, ""))
		if raw == "":
			continue
		for token in raw.split(","):
			_add_token(action, token)


func screen_resolutions() -> Array[Vector2i]:
	var screen := Vector2i(1920, 1080)
	if DisplayServer.get_name() != "headless":
		screen = DisplayServer.screen_get_size()
	var presets: Array[Vector2i] = [
		Vector2i(1280, 720), Vector2i(1600, 900), Vector2i(1920, 1080),
		Vector2i(2560, 1440), Vector2i(3840, 2160),
	]
	var listed: Array[Vector2i] = []
	for size in presets:
		if size.x <= screen.x and size.y <= screen.y and size.x >= 1280 and size.y >= 720:
			listed.append(size)
	if listed.is_empty():
		listed.append(screen)
	elif not listed.has(screen) and screen.x >= 1280 and screen.y >= 720:
		listed.append(screen)
	return listed


func _fit_resolution(wanted: Vector2i) -> Vector2i:
	var listed := screen_resolutions()
	if listed.has(wanted):
		return wanted
	return listed[listed.size() - 1]


func _load_settings() -> void:
	var cfg := ConfigFile.new()
	if cfg.load(SETTINGS_PATH) != OK:
		resolution = _fit_resolution(resolution)
		apply_render_quality()
		language = LocaleService.DEFAULT_LOCALE
		LocaleService.set_locale(language)
		apply_audio()
		return
	resolution = _fit_resolution(Vector2i(
		int(cfg.get_value("display", "width", resolution.x)),
		int(cfg.get_value("display", "height", resolution.y))))
	quality = clampi(int(cfg.get_value("display", "quality", quality)), 0, 3)
	fullscreen = bool(cfg.get_value("display", "fullscreen", fullscreen))
	master_volume = clampi(int(cfg.get_value("audio", "master", master_volume)), 0, 100)
	music_volume = clampi(int(cfg.get_value("audio", "music", music_volume)), 0, 100)
	sfx_volume = clampi(int(cfg.get_value("audio", "sfx", sfx_volume)), 0, 100)
	language = str(cfg.get_value("locale", "language", LocaleService.DEFAULT_LOCALE))
	LocaleService.set_locale(language)
	apply_display()
	apply_audio()


func _set_bus(bus_name: String, percent: int) -> void:
	var idx := AudioServer.get_bus_index(bus_name)
	if idx < 0:
		AudioServer.add_bus()
		idx = AudioServer.bus_count - 1
		AudioServer.set_bus_name(idx, bus_name)
		if bus_name != "Master":
			AudioServer.set_bus_send(idx, &"Master")
	var lin := clampf(float(percent) / 100.0, 0.0, 1.0)
	AudioServer.set_bus_volume_db(idx, -80.0 if lin <= 0.001 else linear_to_db(lin))


func _save_bindings() -> Error:
	var cfg := ConfigFile.new()
	for action in ACTIONS:
		cfg.set_value("bindings", String(action), snapshot_bindings()[action])
	return cfg.save(BINDINGS_PATH)


func _load_bindings() -> void:
	var cfg := ConfigFile.new()
	if cfg.load(BINDINGS_PATH) != OK or not cfg.has_section("bindings"):
		return
	for action in ACTIONS:
		if not cfg.has_section_key("bindings", String(action)):
			continue
		_clear_action(action)
		var raw := str(cfg.get_value("bindings", String(action), ""))
		if raw == "":
			continue
		for token in raw.split(","):
			_add_token(action, token)


func _add_token(action: StringName, token: String) -> void:
	var parts := token.split(":")
	if parts.size() != 2:
		return
	if parts[0] == "key":
		var ev := InputEventKey.new()
		ev.physical_keycode = int(parts[1]) as Key
		InputMap.action_add_event(action, ev)
	elif parts[0] == "mouse":
		var ev := InputEventMouseButton.new()
		ev.button_index = int(parts[1]) as MouseButton
		InputMap.action_add_event(action, ev)


func _clear_action(action: StringName) -> void:
	if not InputMap.has_action(action):
		InputMap.add_action(action)
	for ev in InputMap.action_get_events(action):
		InputMap.action_erase_event(action, ev)

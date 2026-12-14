extends Control
## 10 slot và 1 slot tự lưu. File trận là JSON cạnh file meta.

signal closed
signal loaded(speed: float)
signal boot_load(index: int)

var mode := "load"
var slot_count := 11
var _rows: Array[Button] = []
var _thumbs: Array[ColorRect] = []
var _status: Label
var _heading: Label
var _back: Button
var _confirm: ConfirmationDialog
var _pending := -1


func _ready() -> void:
	var layout := preload("res://ui/menus/MenuLayout.gd")
	layout.fill(self)
	mouse_filter = Control.MOUSE_FILTER_STOP
	var bg := ColorRect.new()
	bg.color = Color(0.09, 0.11, 0.09)
	add_child(bg)
	layout.fill(bg)

	var root := VBoxContainer.new()
	root.add_theme_constant_override("separation", 8)
	layout.mount_centered(self, root, Vector2(820, 620))

	_heading = Label.new()
	_heading.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_heading.add_theme_font_size_override("font_size", 40)
	_heading.add_theme_color_override("font_color", Color(0.93, 0.82, 0.45))
	root.add_child(_heading)

	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	root.add_child(scroll)
	var list := VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.add_child(list)
	for i in slot_count:
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 12)
		var thumb := ColorRect.new()
		thumb.custom_minimum_size = Vector2(128, 72)
		thumb.color = Color(0.16, 0.18, 0.16)
		thumb.mouse_filter = Control.MOUSE_FILTER_IGNORE
		row.add_child(thumb)
		var button := Button.new()
		button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		button.alignment = HORIZONTAL_ALIGNMENT_LEFT
		button.add_theme_font_size_override("font_size", 18)
		button.pressed.connect(_on_slot.bind(i))
		button.mouse_entered.connect(_zoom_slot.bind(i, true))
		button.mouse_exited.connect(_zoom_slot.bind(i, false))
		row.add_child(button)
		list.add_child(row)
		_rows.append(button)
		_thumbs.append(thumb)

	_status = Label.new()
	_status.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_status.add_theme_color_override("font_color", Color(0.95, 0.92, 0.84))
	root.add_child(_status)

	_back = Button.new()
	_back.custom_minimum_size = Vector2(0, 44)
	_back.add_theme_font_size_override("font_size", 20)
	_back.pressed.connect(func() -> void: closed.emit())
	root.add_child(_back)

	_confirm = ConfirmationDialog.new()
	_confirm.confirmed.connect(_confirm_overwrite)
	add_child(_confirm)
	apply_locale()
	refresh()


func apply_locale() -> void:
	_back.text = LocaleService.t("saves.back")
	_confirm.ok_button_text = LocaleService.t("hub.confirm")
	_confirm.cancel_button_text = LocaleService.t("hub.cancel")
	refresh()


func refresh() -> void:
	_heading.text = LocaleService.t("saves.load_title") if mode == "load" else LocaleService.t("saves.save_title")
	for i in slot_count:
		var meta := _read_slot(i)
		var empty: bool = meta.is_empty()
		var title := LocaleService.t("saves.autosave") if i == 10 else LocaleService.tf("saves.slot", [i + 1])
		if empty:
			_rows[i].text = LocaleService.tf("saves.empty", [title])
			_thumbs[i].color = Color(0.16, 0.18, 0.16)
		else:
			var seconds := int(meta.get("play", 0))
			_rows[i].text = "%s\n%s    %02d:%02d" % [str(meta.get("name", title)), str(meta.get("when", "")), int(seconds / 60.0), seconds % 60]
			_thumbs[i].color = Color(0.35, 0.32, 0.2)
		_rows[i].disabled = mode == "save" and i == 10
	_status.text = ""


func _read_slot(index: int) -> Dictionary:
	var path := meta_path(index)
	var cfg := ConfigFile.new()
	if cfg.load(path) != OK or not cfg.has_section("slot"):
		return {}
	return {
		"name": str(cfg.get_value("slot", "display_name", "Slot")),
		"when": str(cfg.get_value("slot", "saved_at", "")),
		"play": int(cfg.get_value("slot", "playtime_seconds", 0)),
	}


static func restore_groups(world: String) -> void:
	var cfg := ConfigFile.new()
	if cfg.load(world.trim_suffix(".json") + ".cfg") != OK:
		return
	SelectionManager.restore_groups(str(cfg.get_value("slot", "groups", "")))


static func world_path(index: int) -> String:
	return "user://saves/slot_auto.json" if index == 10 else "user://saves/slot_%d.json" % (index + 1)


static func meta_path(index: int) -> String:
	return "user://saves/slot_auto.cfg" if index == 10 else "user://saves/slot_%d.cfg" % (index + 1)


static func launch_params(index: int) -> Dictionary:
	var cfg := ConfigFile.new()
	if cfg.load(meta_path(index)) != OK:
		return {}
	return {
		"map_size": int(cfg.get_value("slot", "map_size", 512)),
		"map_kind": str(cfg.get_value("slot", "map_kind", "sample")),
		"map_seed": int(cfg.get_value("slot", "map_seed", 1)),
		"ai_difficulty": str(cfg.get_value("slot", "ai_difficulty", "normal")),
		"civilization_id": "default",
		"opponent_civilization_id": "default",
		"win_mode": "annihilation",
	}


static func write_world(index: int) -> String:
	var err: String = SimulationManager.save_to_file(world_path(index), false)
	if err != "":
		return err
	var cfg := ConfigFile.new()
	var title := LocaleService.t("saves.autosave") if index == 10 else LocaleService.tf("saves.slot", [index + 1])
	cfg.set_value("slot", "display_name", title)
	cfg.set_value("slot", "saved_at", Time.get_datetime_string_from_system(false, true))
	cfg.set_value("slot", "playtime_seconds", int(round(float(SimulationManager.current_tick) * 0.05)))
	var match: Dictionary = HubFlow.armed_match()
	cfg.set_value("slot", "map_size", int(match.get("map_size", 512)))
	cfg.set_value("slot", "map_kind", str(match.get("map_kind", "sample")))
	cfg.set_value("slot", "map_seed", int(match.get("map_seed", 1)))
	cfg.set_value("slot", "ai_difficulty", str(match.get("ai_difficulty", "normal")))
	cfg.set_value("slot", "groups", SelectionManager.export_groups())
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("user://saves"))
	var io := cfg.save(meta_path(index))
	return "" if io == OK else "không ghi được file meta"


func _on_slot(index: int) -> void:
	var title := LocaleService.t("saves.autosave") if index == 10 else LocaleService.tf("saves.slot", [index + 1])
	var meta := _read_slot(index)
	if mode == "load":
		if meta.is_empty():
			_status.text = LocaleService.tf("saves.slot_empty", [title])
			return
		if not SimulationManager.is_running:
			boot_load.emit(index)
			return
		var err: String = SimulationManager.load_from_file(world_path(index))
		if err != "":
			_status.text = err
			return
		restore_groups(world_path(index))
		loaded.emit(float(SimulationManager.resume_speed))
		closed.emit()
		return
	if not meta.is_empty():
		_pending = index
		_confirm.dialog_text = LocaleService.tf("saves.overwrite_confirm", [title])
		_confirm.popup_centered()
		return
	_store(index)


func _confirm_overwrite() -> void:
	if _pending < 0:
		return
	var index := _pending
	_pending = -1
	_store(index)


func _store(index: int) -> void:
	var err := write_world(index)
	if err != "":
		_status.text = err
		return
	refresh()
	_status.text = LocaleService.t("saves.saved")


func _zoom_slot(index: int, grow: bool) -> void:
	if _read_slot(index).is_empty():
		return
	_zoom(_thumbs[index], grow)


func _zoom(thumb: ColorRect, grow: bool) -> void:
	var tw := create_tween()
	var target := Vector2(2, 2) if grow else Vector2.ONE
	thumb.pivot_offset = thumb.size * 0.5
	tw.tween_property(thumb, "scale", target, 0.2)


func _unhandled_input(event: InputEvent) -> void:
	if not visible:
		return
	if event is InputEventKey and (event as InputEventKey).pressed and not (event as InputEventKey).echo and (event as InputEventKey).keycode == KEY_ESCAPE:
		closed.emit()
		get_viewport().set_input_as_handled()

extends Control
## Ba tab: đồ họa (kèm góc nhìn), âm thanh, phím. Lưu mới ghi file.

signal closed

var _resolution: OptionButton
var _quality: OptionButton
var _language: OptionButton
var _fullscreen: CheckButton
var _pitch: HSlider
var _yaw: HSlider
var _fov: HSlider
var _edge: CheckButton
var _master: HSlider
var _music: HSlider
var _sfx: HSlider
var _rows: Dictionary = {}
var _status: Label
var _title: Label
var _tabs: TabContainer
var _lang_hint: Label
var _save_btn: Button
var _reset_btn: Button
var _back_btn: Button
var _listen: StringName = &""
var _listen_label: Label
var _armed_listen := false
var _confirm: ConfirmationDialog
var _confirm_action: Callable
var _snapshot: Dictionary = {}
var tab_count := 3
var _label_caption: Dictionary = {}


func _ready() -> void:
	var layout := preload("res://ui/menus/MenuLayout.gd")
	layout.fill(self)
	mouse_filter = Control.MOUSE_FILTER_STOP
	var bg := ColorRect.new()
	bg.color = Color(0.09, 0.11, 0.09)
	add_child(bg)
	layout.fill(bg)

	var root := VBoxContainer.new()
	root.add_theme_constant_override("separation", 12)
	layout.mount_centered(self, root, Vector2(820, 640))

	_title = Label.new()
	_title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_title.add_theme_font_size_override("font_size", 40)
	_title.add_theme_color_override("font_color", Color(0.93, 0.82, 0.45))
	root.add_child(_title)

	_language = OptionButton.new()
	_fill_language_options()
	_language.item_selected.connect(_on_language_picked)
	_line(root, "settings.language", _language)
	_lang_hint = Label.new()
	_lang_hint.add_theme_font_size_override("font_size", 14)
	_lang_hint.add_theme_color_override("font_color", Color(0.75, 0.72, 0.62))
	root.add_child(_lang_hint)

	_tabs = TabContainer.new()
	_tabs.custom_minimum_size = Vector2(760, 430)
	_tabs.size_flags_vertical = Control.SIZE_EXPAND_FILL
	root.add_child(_tabs)
	_tabs.add_child(_graphics_tab())
	_tabs.add_child(_audio_tab())
	_tabs.add_child(_controls_tab())

	_status = Label.new()
	_status.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_status.add_theme_color_override("font_color", Color(0.95, 0.92, 0.84))
	root.add_child(_status)

	var buttons := HBoxContainer.new()
	buttons.add_theme_constant_override("separation", 12)
	root.add_child(buttons)
	_save_btn = _action(buttons, "settings.save", _save)
	_reset_btn = _action(buttons, "settings.reset", _ask_reset)
	_back_btn = _action(buttons, "settings.back", _ask_back)

	_confirm = ConfirmationDialog.new()
	_confirm.confirmed.connect(func() -> void: _confirm_action.call())
	add_child(_confirm)
	apply_locale()
	sync_from_live()


func sync_from_live() -> void:
	_fill()
	_snapshot = _capture()
	_status.text = ""
	_listen = &""
	_armed_listen = false
	if _listen_label != null:
		_listen_label.text = ""


func apply_locale() -> void:
	_title.text = LocaleService.t("settings.title")
	_lang_hint.text = LocaleService.t("settings.language_hint")
	_tabs.set_tab_title(0, LocaleService.t("settings.tab_graphics"))
	_tabs.set_tab_title(1, LocaleService.t("settings.tab_audio"))
	_tabs.set_tab_title(2, LocaleService.t("settings.tab_controls"))
	_fullscreen.text = LocaleService.t("settings.fullscreen")
	_edge.text = LocaleService.t("settings.edge_scroll")
	_save_btn.text = LocaleService.t("settings.save")
	_reset_btn.text = LocaleService.t("settings.reset")
	_back_btn.text = LocaleService.t("settings.back")
	_confirm.ok_button_text = LocaleService.t("hub.confirm")
	_confirm.cancel_button_text = LocaleService.t("hub.cancel")
	for label in _label_caption:
		(_label_caption[label] as Label).text = LocaleService.t(str(label))
	var selected := _quality.selected
	_quality.clear()
	_quality.add_item(LocaleService.t("settings.quality_low"), 0)
	_quality.add_item(LocaleService.t("settings.quality_medium"), 1)
	_quality.add_item(LocaleService.t("settings.quality_high"), 2)
	_quality.add_item(LocaleService.t("settings.quality_ultra"), 3)
	_quality.select(clampi(selected, 0, 3))
	_refresh_rows()


func _fill_language_options() -> void:
	_language.clear()
	for pack in LocaleService.available():
		_language.add_item(str(pack["display_name"]))
		_language.set_item_metadata(_language.item_count - 1, str(pack["id"]))


func _on_language_picked(index: int) -> void:
	var id := str(_language.get_item_metadata(index))
	HubFlow.language = id
	LocaleService.set_locale(id)
	apply_locale()


func _graphics_tab() -> Control:
	var box := VBoxContainer.new()
	box.name = "DoHoa"
	box.add_theme_constant_override("separation", 10)
	_resolution = OptionButton.new()
	for size in HubFlow.screen_resolutions():
		_resolution.add_item("%d×%d" % [size.x, size.y])
		_resolution.set_item_metadata(_resolution.item_count - 1, size)
	_line(box, "settings.resolution", _resolution)
	_quality = OptionButton.new()
	_quality.add_item(LocaleService.t("settings.quality_low"), 0)
	_quality.add_item(LocaleService.t("settings.quality_medium"), 1)
	_quality.add_item(LocaleService.t("settings.quality_high"), 2)
	_quality.add_item(LocaleService.t("settings.quality_ultra"), 3)
	_line(box, "settings.quality", _quality)
	_fullscreen = CheckButton.new()
	_fullscreen.add_theme_font_size_override("font_size", 20)
	box.add_child(_fullscreen)
	_pitch = _slider(box, "settings.pitch", 25, 75, 0.5)
	_yaw = _slider(box, "settings.yaw", 0, 360, 1)
	_fov = _slider(box, "settings.fov", 20, 50, 1)
	_edge = CheckButton.new()
	_edge.add_theme_font_size_override("font_size", 20)
	box.add_child(_edge)
	return box


func _audio_tab() -> Control:
	var box := VBoxContainer.new()
	box.name = "AmThanh"
	box.add_theme_constant_override("separation", 10)
	_master = _slider(box, "settings.master", 0, 100, 5)
	_music = _slider(box, "settings.music", 0, 100, 5)
	_sfx = _slider(box, "settings.sfx", 0, 100, 5)
	return box


func _controls_tab() -> Control:
	var box := VBoxContainer.new()
	box.name = "DieuKhien"
	var scroll := ScrollContainer.new()
	scroll.custom_minimum_size = Vector2(0, 380)
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	box.add_child(scroll)
	var list := VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.add_child(list)
	for action in HubFlow.ACTIONS:
		var row := Button.new()
		row.alignment = HORIZONTAL_ALIGNMENT_LEFT
		row.add_theme_font_size_override("font_size", 18)
		row.pressed.connect(_begin_listen.bind(action))
		list.add_child(row)
		_rows[action] = row
	_listen_label = Label.new()
	_listen_label.add_theme_color_override("font_color", Color(0.93, 0.82, 0.45))
	box.add_child(_listen_label)
	return box


func _line(parent: Node, caption_key: String, control: Control) -> void:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	var name_label := Label.new()
	name_label.text = LocaleService.t(caption_key)
	name_label.custom_minimum_size = Vector2(160, 0)
	name_label.add_theme_font_size_override("font_size", 20)
	_label_caption[caption_key] = name_label
	row.add_child(name_label)
	control.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(control)
	parent.add_child(row)


func _slider(parent: Node, caption_key: String, low: float, high: float, step: float) -> HSlider:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	var name_label := Label.new()
	name_label.text = LocaleService.t(caption_key)
	name_label.custom_minimum_size = Vector2(160, 0)
	name_label.add_theme_font_size_override("font_size", 20)
	_label_caption[caption_key] = name_label
	row.add_child(name_label)
	var value := Label.new()
	value.custom_minimum_size = Vector2(56, 0)
	value.add_theme_font_size_override("font_size", 20)
	row.add_child(value)
	var slider := HSlider.new()
	slider.min_value = low
	slider.max_value = high
	slider.step = step
	slider.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	slider.value_changed.connect(func(v: float) -> void: value.text = "%d%%" % int(round(v)) if high <= 100.0 and low == 0.0 else str(int(round(v))))
	row.add_child(slider)
	parent.add_child(row)
	return slider


func _action(parent: Node, caption_key: String, action: Callable) -> Button:
	var button := Button.new()
	button.text = LocaleService.t(caption_key)
	button.custom_minimum_size = Vector2(0, 44)
	button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	button.add_theme_font_size_override("font_size", 20)
	button.pressed.connect(action)
	parent.add_child(button)
	return button


func _fill() -> void:
	for i in _resolution.item_count:
		var size: Vector2i = _resolution.get_item_metadata(i)
		if size == HubFlow.resolution:
			_resolution.select(i)
			break
	if _resolution.selected < 0 and _resolution.item_count > 0:
		_resolution.select(0)
	_quality.select(clampi(HubFlow.quality, 0, 3))
	_fullscreen.button_pressed = HubFlow.fullscreen
	var view = CameraSettings.profile
	_pitch.value = view.pitch_degrees
	_yaw.value = view.default_yaw_degrees
	_fov.value = view.fov_degrees
	_edge.button_pressed = view.edge_scroll_enabled
	_master.value = HubFlow.master_volume
	_music.value = HubFlow.music_volume
	_sfx.value = HubFlow.sfx_volume
	for i in _language.item_count:
		if str(_language.get_item_metadata(i)) == HubFlow.language:
			_language.select(i)
			break
	_refresh_rows()


func _refresh_rows() -> void:
	for action in _rows:
		var button: Button = _rows[action]
		button.text = "%s    %s" % [HubFlow.action_label(action), HubFlow.binding_text(action)]


func _capture() -> Dictionary:
	return {
		"resolution": HubFlow.resolution,
		"quality": HubFlow.quality,
		"fullscreen": HubFlow.fullscreen,
		"master": HubFlow.master_volume,
		"music": HubFlow.music_volume,
		"sfx": HubFlow.sfx_volume,
		"language": HubFlow.language,
		"pitch": CameraSettings.profile.pitch_degrees,
		"yaw": CameraSettings.profile.default_yaw_degrees,
		"fov": CameraSettings.profile.fov_degrees,
		"edge": CameraSettings.profile.edge_scroll_enabled,
		"bindings": HubFlow.snapshot_bindings(),
	}


func _dirty() -> bool:
	var view = CameraSettings.profile
	if _selected_resolution() != _snapshot.get("resolution", HubFlow.resolution):
		return true
	if _quality.selected != int(_snapshot.get("quality", 2)):
		return true
	if _fullscreen.button_pressed != bool(_snapshot.get("fullscreen", false)):
		return true
	if _selected_language() != str(_snapshot.get("language", HubFlow.language)):
		return true
	if int(_master.value) != int(_snapshot.get("master", 100)):
		return true
	if int(_music.value) != int(_snapshot.get("music", 100)):
		return true
	if int(_sfx.value) != int(_snapshot.get("sfx", 100)):
		return true
	if not is_equal_approx(_pitch.value, float(_snapshot.get("pitch", view.pitch_degrees))):
		return true
	if not is_equal_approx(_yaw.value, float(_snapshot.get("yaw", view.default_yaw_degrees))):
		return true
	if not is_equal_approx(_fov.value, float(_snapshot.get("fov", view.fov_degrees))):
		return true
	if _edge.button_pressed != bool(_snapshot.get("edge", true)):
		return true
	return HubFlow.snapshot_bindings() != _snapshot.get("bindings", {})


func _selected_language() -> String:
	if _language.selected < 0:
		return HubFlow.language
	return str(_language.get_item_metadata(_language.selected))


func _selected_resolution() -> Vector2i:
	if _resolution.selected < 0:
		return HubFlow.resolution
	return _resolution.get_item_metadata(_resolution.selected)


func _save() -> void:
	_apply_draft()
	var err: Error = HubFlow.save_settings()
	var view = CameraSettings.profile
	view.clamp_values()
	var cam_err := CameraSettings.save_user()
	_apply_camera_rig()
	_snapshot = _capture()
	_status.text = LocaleService.t("settings.saved") if err == OK and cam_err == OK else LocaleService.t("settings.save_failed")


func _apply_draft() -> void:
	HubFlow.resolution = _selected_resolution()
	HubFlow.quality = _quality.selected
	HubFlow.fullscreen = _fullscreen.button_pressed
	HubFlow.master_volume = int(_master.value)
	HubFlow.music_volume = int(_music.value)
	HubFlow.sfx_volume = int(_sfx.value)
	HubFlow.language = _selected_language()
	LocaleService.set_locale(HubFlow.language)
	var view = CameraSettings.profile
	view.pitch_degrees = _pitch.value
	view.default_yaw_degrees = _yaw.value
	view.fov_degrees = _fov.value
	view.edge_scroll_enabled = _edge.button_pressed
	view.clamp_values()


func _apply_camera_rig() -> void:
	var rig := get_tree().get_first_node_in_group("camera_rig")
	CameraSettings.apply_to(rig)
	if rig != null and rig.has_method("reset_view"):
		rig.call("reset_view")


func _ask_reset() -> void:
	_ask(LocaleService.t("settings.reset_confirm"), _reset)


func _reset() -> void:
	HubFlow.reset_runtime_defaults()
	_fill()
	apply_locale()
	_status.text = LocaleService.t("settings.reset_done")


func _ask_back() -> void:
	if _dirty():
		_ask(LocaleService.t("settings.discard_confirm"), _discard)
		return
	_discard()


func _discard() -> void:
	HubFlow.resolution = _snapshot.get("resolution", HubFlow.resolution)
	HubFlow.quality = int(_snapshot.get("quality", HubFlow.quality))
	HubFlow.fullscreen = bool(_snapshot.get("fullscreen", HubFlow.fullscreen))
	HubFlow.master_volume = int(_snapshot.get("master", HubFlow.master_volume))
	HubFlow.music_volume = int(_snapshot.get("music", HubFlow.music_volume))
	HubFlow.sfx_volume = int(_snapshot.get("sfx", HubFlow.sfx_volume))
	HubFlow.language = str(_snapshot.get("language", HubFlow.language))
	LocaleService.set_locale(HubFlow.language)
	var view = CameraSettings.profile
	view.pitch_degrees = float(_snapshot.get("pitch", view.pitch_degrees))
	view.default_yaw_degrees = float(_snapshot.get("yaw", view.default_yaw_degrees))
	view.fov_degrees = float(_snapshot.get("fov", view.fov_degrees))
	view.edge_scroll_enabled = bool(_snapshot.get("edge", view.edge_scroll_enabled))
	view.clamp_values()
	HubFlow.restore_bindings(_snapshot.get("bindings", {}))
	_listen = &""
	closed.emit()


func _ask(text: String, action: Callable) -> void:
	_confirm_action = action
	_confirm.dialog_text = text
	_confirm.popup_centered()


func _begin_listen(action: StringName) -> void:
	_listen = action
	_armed_listen = false
	_listen_label.text = LocaleService.tf("settings.listen", [HubFlow.action_label(action)])


func _unhandled_input(event: InputEvent) -> void:
	if not visible:
		return
	if _listen != &"":
		_take_binding(event)
		return
	if event is InputEventKey and (event as InputEventKey).pressed and not (event as InputEventKey).echo and (event as InputEventKey).keycode == KEY_ESCAPE:
		_ask_back()
		get_viewport().set_input_as_handled()


func _take_binding(event: InputEvent) -> void:
	if _confirm.visible:
		return
	get_viewport().set_input_as_handled()
	if event is InputEventMouseButton and not (event as InputEventMouseButton).pressed:
		_armed_listen = true
		return
	if not _armed_listen:
		return
	if event is InputEventKey:
		var key := event as InputEventKey
		if not key.pressed or key.echo:
			return
		if key.keycode == KEY_ESCAPE:
			_listen = &""
			_listen_label.text = ""
			return
		var owner: StringName = HubFlow.find_key_owner(key.physical_keycode, _listen)
		if owner != &"":
			var target := _listen
			var code := key.physical_keycode
			_ask(LocaleService.tf("settings.overwrite", [HubFlow.action_label(owner)]), func() -> void:
				HubFlow.clear_binding(owner)
				HubFlow.bind_key(target, code)
				_finish_listen())
			return
		HubFlow.bind_key(_listen, key.physical_keycode)
		_finish_listen()
	elif event is InputEventMouseButton and (event as InputEventMouseButton).pressed:
		var button := (event as InputEventMouseButton).button_index
		var owner: StringName = HubFlow.find_mouse_owner(button, _listen)
		if owner != &"":
			var target := _listen
			_ask(LocaleService.tf("settings.overwrite", [HubFlow.action_label(owner)]), func() -> void:
				HubFlow.clear_binding(owner)
				HubFlow.bind_mouse(target, button)
				_finish_listen())
			return
		HubFlow.bind_mouse(_listen, button)
		_finish_listen()


func _finish_listen() -> void:
	_listen = &""
	_armed_listen = false
	_listen_label.text = ""
	_refresh_rows()

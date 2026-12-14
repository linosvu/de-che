extends Control
## Màn điều khiển: ván mới, tải game, cài đặt, thoát.
## Headless in HUB PASS rồi thoát. Smoke của Main.tscn không đi qua đây.

const PLAY_SCENE := "res://scenes/m2/Playground.tscn"
const EDITOR_SCENE := "res://scenes/tools/MapEditor.tscn"

var _menu: Control
var _setup
var _settings
var _saves
var _buttons: Array[Button] = []
var _confirm: Control
var _fade: ColorRect
var _fade_tween: Tween
var _title: Label
var _version: Label
var _quit_text: Label
var _quit_yes: Button
var _quit_no: Button


func _ready() -> void:
	var layout := preload("res://ui/menus/MenuLayout.gd")
	layout.fill(self)
	var bg := ColorRect.new()
	bg.color = Color(0.09, 0.11, 0.09)
	add_child(bg)
	layout.fill(bg)

	_menu = _build_menu()
	add_child(_menu)
	layout.fill(_menu)
	_setup = preload("res://ui/menus/GameSetupPanel.gd").new()
	_setup.visible = false
	_setup.back_pressed.connect(func() -> void: _show(_menu))
	_setup.start_pressed.connect(_start_match)
	add_child(_setup)
	_settings = preload("res://ui/menus/SettingsPanel.gd").new()
	_settings.visible = false
	_settings.closed.connect(func() -> void:
		_apply_locale()
		_show(_menu))
	add_child(_settings)
	_saves = preload("res://ui/menus/SaveLoadPanel.gd").new()
	_saves.mode = "load"
	_saves.visible = false
	_saves.closed.connect(func() -> void: _show(_menu))
	_saves.boot_load.connect(_boot_load)
	add_child(_saves)

	_confirm = _build_confirm()
	add_child(_confirm)
	layout.fill(_confirm)
	_fade = ColorRect.new()
	_fade.color = Color(0, 0, 0, 0)
	_fade.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_fade)
	layout.fill(_fade)

	LocaleService.locale_changed.connect(func(_id: String) -> void: _apply_locale())
	_apply_locale()
	_show_now(_menu)
	if DisplayServer.get_name() == "headless":
		print("HUB PASS menu=%d tabs=%d saves=%d locale=%s" % [
			_buttons.size(), _settings.tab_count, _saves.slot_count, LocaleService.locale_id])
		get_tree().quit(0)


func _build_menu() -> Control:
	var layout := preload("res://ui/menus/MenuLayout.gd")
	var screen := Control.new()
	layout.fill(screen)
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 14)
	layout.mount_centered(screen, box, Vector2(420, 0))

	var icon := load("res://icon.svg")
	if icon is Texture2D:
		var mark := TextureRect.new()
		mark.texture = icon
		mark.custom_minimum_size = Vector2(72, 72)
		mark.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		mark.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		mark.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
		box.add_child(mark)

	_title = Label.new()
	_title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_title.add_theme_font_size_override("font_size", 64)
	_title.add_theme_color_override("font_color", Color(0.93, 0.82, 0.45))
	box.add_child(_title)

	_add_button(box, func() -> void: _show(_setup))
	_add_button(box, func() -> void: _show(_saves))
	_add_button(box, _open_map_editor)
	_add_button(box, func() -> void:
		_settings.sync_from_live()
		_show(_settings))
	_add_button(box, _ask_quit)
	for i in _buttons.size():
		var button := _buttons[i]
		var prev := _buttons[(i - 1 + _buttons.size()) % _buttons.size()]
		var next := _buttons[(i + 1) % _buttons.size()]
		button.focus_neighbor_top = button.get_path_to(prev)
		button.focus_neighbor_bottom = button.get_path_to(next)
		button.focus_previous = button.get_path_to(prev)
		button.focus_next = button.get_path_to(next)

	_version = Label.new()
	_version.anchor_left = 1.0
	_version.anchor_top = 1.0
	_version.anchor_right = 1.0
	_version.anchor_bottom = 1.0
	_version.offset_left = -72
	_version.offset_top = -40
	_version.offset_right = -16
	_version.offset_bottom = -12
	_version.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_version.add_theme_color_override("font_color", Color(0.75, 0.72, 0.62))
	screen.add_child(_version)
	return screen


func _add_button(parent: Node, action: Callable) -> void:
	var button := Button.new()
	button.custom_minimum_size = Vector2(0, 48)
	button.add_theme_font_size_override("font_size", 22)
	button.pressed.connect(action)
	parent.add_child(button)
	_buttons.append(button)


func _build_confirm() -> Control:
	var layout := preload("res://ui/menus/MenuLayout.gd")
	var layer := Control.new()
	layer.visible = false
	layer.mouse_filter = Control.MOUSE_FILTER_STOP
	var dim := ColorRect.new()
	dim.color = Color(0, 0, 0, 0.6)
	layer.add_child(dim)
	layout.fill(dim)
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 16)
	layout.mount_centered(layer, box, Vector2(440, 0))
	_quit_text = Label.new()
	_quit_text.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_quit_text.add_theme_font_size_override("font_size", 22)
	box.add_child(_quit_text)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	box.add_child(row)
	_quit_yes = Button.new()
	_quit_yes.custom_minimum_size = Vector2(0, 44)
	_quit_yes.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_quit_yes.pressed.connect(func() -> void: get_tree().quit())
	row.add_child(_quit_yes)
	_quit_no = Button.new()
	_quit_no.custom_minimum_size = Vector2(0, 44)
	_quit_no.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_quit_no.pressed.connect(func() -> void:
		_confirm.visible = false
		_buttons[0].grab_focus())
	row.add_child(_quit_no)
	return layer


func _apply_locale() -> void:
	_title.text = LocaleService.t("hub.title")
	_buttons[0].text = LocaleService.t("hub.new_game")
	_buttons[1].text = LocaleService.t("hub.load_game")
	_buttons[2].text = LocaleService.t("hub.map_editor")
	_buttons[3].text = LocaleService.t("hub.settings")
	_buttons[4].text = LocaleService.t("hub.quit")
	_version.text = LocaleService.t("hub.version")
	_quit_text.text = LocaleService.t("hub.quit_confirm")
	_quit_yes.text = LocaleService.t("hub.confirm")
	_quit_no.text = LocaleService.t("hub.cancel")
	if _setup != null and _setup.has_method("apply_locale"):
		_setup.apply_locale()
	if _saves != null and _saves.has_method("apply_locale"):
		_saves.apply_locale()
	if _settings != null and _settings.has_method("apply_locale"):
		_settings.apply_locale()


func _open_map_editor() -> void:
	if _fade_tween != null and _fade_tween.is_valid():
		_fade_tween.kill()
	_fade.mouse_filter = Control.MOUSE_FILTER_STOP
	_fade_tween = create_tween()
	_fade_tween.tween_property(_fade, "color:a", 1.0, 0.25)
	_fade_tween.tween_callback(func() -> void: get_tree().change_scene_to_file(EDITOR_SCENE))


func _ask_quit() -> void:
	_confirm.visible = true


func _show(next: Control) -> void:
	if _fade_tween != null and _fade_tween.is_valid():
		_fade_tween.kill()
	_fade.mouse_filter = Control.MOUSE_FILTER_STOP
	_fade_tween = create_tween()
	_fade_tween.tween_property(_fade, "color:a", 1.0, 0.15)
	_fade_tween.tween_callback(func() -> void: _show_now(next))
	_fade_tween.tween_property(_fade, "color:a", 0.0, 0.15)
	_fade_tween.tween_callback(func() -> void: _fade.mouse_filter = Control.MOUSE_FILTER_IGNORE)


func _show_now(next: Control) -> void:
	_menu.visible = next == _menu
	_setup.visible = next == _setup
	_settings.visible = next == _settings
	_saves.visible = next == _saves
	if next == _menu:
		_buttons[0].grab_focus()
	elif next == _saves:
		_saves.refresh()
	elif next == _setup:
		if _setup.has_method("refresh_maps"):
			_setup.refresh_maps()
		if _setup.has_method("apply_locale"):
			_setup.apply_locale()


func _boot_load(index: int) -> void:
	var saves := preload("res://ui/menus/SaveLoadPanel.gd")
	HubFlow.pending_save = saves.world_path(index)
	HubFlow.remember_match(saves.launch_params(index))
	_start_match({})


func _start_match(_params: Dictionary) -> void:
	if _fade_tween != null and _fade_tween.is_valid():
		_fade_tween.kill()
	_fade.mouse_filter = Control.MOUSE_FILTER_STOP
	_fade_tween = create_tween()
	_fade_tween.tween_property(_fade, "color:a", 1.0, 0.5)
	_fade_tween.tween_callback(func() -> void: get_tree().change_scene_to_file(PLAY_SCENE))


func _unhandled_input(event: InputEvent) -> void:
	if not _confirm.visible or not (event is InputEventKey):
		return
	var key := event as InputEventKey
	if key.pressed and not key.echo and key.keycode == KEY_ESCAPE:
		_confirm.visible = false
		_buttons[0].grab_focus()
		get_viewport().set_input_as_handled()

extends CanvasLayer
## Escape mở menu tạm dừng trên trận đang chơi.

var _panel: Control
var _buttons: VBoxContainer
var _resume_speed := 1.0
var _sub: Control
var _confirm: ConfirmationDialog


func _ready() -> void:
	layer = 20
	_panel = Control.new()
	_panel.visible = false
	_panel.mouse_filter = Control.MOUSE_FILTER_STOP
	add_child(_panel)
	preload("res://ui/menus/MenuLayout.gd").fill(_panel)

	var dim := ColorRect.new()
	dim.color = Color(0, 0, 0, 0.55)
	_panel.add_child(dim)
	preload("res://ui/menus/MenuLayout.gd").fill(dim)

	_buttons = VBoxContainer.new()
	_buttons.add_theme_constant_override("separation", 12)
	preload("res://ui/menus/MenuLayout.gd").mount_centered(_panel, _buttons, Vector2(360, 0))
	_add("pause.continue", _resume)
	_add("pause.save", func() -> void: _open_sub("save"))
	_add("pause.load", func() -> void: _open_sub("load"))
	_add("pause.settings", _open_settings)
	_add("pause.to_hub", _ask_leave)

	_confirm = ConfirmationDialog.new()
	_confirm.confirmed.connect(_leave)
	_panel.add_child(_confirm)
	_apply_locale()
	LocaleService.locale_changed.connect(func(_id: String) -> void: _apply_locale())


func _apply_locale() -> void:
	var keys := ["pause.continue", "pause.save", "pause.load", "pause.settings", "pause.to_hub"]
	for i in mini(keys.size(), _buttons.get_child_count()):
		(_buttons.get_child(i) as Button).text = LocaleService.t(keys[i])
	_confirm.dialog_text = LocaleService.t("pause.leave_confirm")
	_confirm.ok_button_text = LocaleService.t("hub.confirm")
	_confirm.cancel_button_text = LocaleService.t("hub.cancel")


func _add(caption_key: String, action: Callable) -> void:
	var button := Button.new()
	button.text = LocaleService.t(caption_key)
	button.custom_minimum_size = Vector2(0, 44)
	button.add_theme_font_size_override("font_size", 20)
	button.pressed.connect(action)
	_buttons.add_child(button)


func _unhandled_input(event: InputEvent) -> void:
	if not (event is InputEventKey):
		if _panel.visible:
			get_viewport().set_input_as_handled()
		return
	var key := event as InputEventKey
	if not key.pressed or key.echo or key.keycode != KEY_ESCAPE:
		if _panel.visible and _sub == null:
			get_viewport().set_input_as_handled()
		return
	if _sub != null:
		return
	# Esc đóng bản đồ lớn trước, không mở pause.
	if not _panel.visible:
		var hud := get_tree().get_first_node_in_group(&"hud_layer")
		if hud != null and hud.has_method("is_large_map_open") and hud.is_large_map_open() \
				and hud.has_method("toggle_large_map"):
			hud.toggle_large_map()
			get_viewport().set_input_as_handled()
			return
	if _panel.visible:
		_resume()
	else:
		_open()
	get_viewport().set_input_as_handled()


func _open() -> void:
	var speed: float = SimulationManager.game_speed_multiplier
	_resume_speed = speed if speed > 0.0 else 1.0
	SimulationManager.set_game_speed(0.0)
	HubFlow.blocks_play_input = true
	_panel.visible = true
	_buttons.visible = true
	(_buttons.get_child(0) as Button).grab_focus()


func _resume() -> void:
	_close_sub()
	_panel.visible = false
	HubFlow.blocks_play_input = false
	SimulationManager.set_game_speed(_resume_speed)


func _open_settings() -> void:
	_buttons.visible = false
	var settings := preload("res://ui/menus/SettingsPanel.gd").new()
	settings.closed.connect(func() -> void:
		settings.queue_free()
		_sub = null
		_buttons.visible = true)
	_panel.add_child(settings)
	_sub = settings


func _open_sub(next_mode: String) -> void:
	_buttons.visible = false
	var saves := preload("res://ui/menus/SaveLoadPanel.gd").new()
	saves.mode = next_mode
	saves.loaded.connect(func(speed: float) -> void:
		if speed > 0.0:
			_resume_speed = speed)
	saves.closed.connect(func() -> void:
		saves.queue_free()
		_sub = null
		_buttons.visible = true)
	_panel.add_child(saves)
	saves.refresh()
	_sub = saves


func _ask_leave() -> void:
	_confirm.popup_centered()


func _leave() -> void:
	HubFlow.blocks_play_input = false
	SimulationManager.set_game_speed(0.0)
	get_tree().change_scene_to_file("res://scenes/Hub.tscn")


func _close_sub() -> void:
	if _sub != null:
		_sub.queue_free()
		_sub = null
	_buttons.visible = true

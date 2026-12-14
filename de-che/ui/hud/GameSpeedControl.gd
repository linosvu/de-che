extends HBoxContainer
## Góc phải trên: đồng hồ HH:MM:SS và 5 nút tốc độ trên một dòng; biểu tượng tạm dừng giữa màn hình.

const SPEEDS: Array[float] = [0.0, 0.5, 1.0, 1.5, 2.0]
const LABELS: Array[String] = ["❚❚", "0.5×", "1×", "1.5×", "2×"]

var _clock: Label
var _buttons: Array[Button] = []
var _pause_icon: Label
var _elapsed := 0.0
var _displayed_second := -1
var _speed_before_pause := 1.0
var _active := 1.0


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_STOP
	add_theme_constant_override("separation", 6)
	anchor_left = 1.0
	anchor_right = 1.0
	anchor_top = 0.0
	anchor_bottom = 0.0
	offset_left = -300
	offset_right = -8
	offset_top = 6
	offset_bottom = 36
	alignment = BoxContainer.ALIGNMENT_END

	_clock = Label.new()
	_clock.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_clock.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_clock.add_theme_font_size_override("font_size", 15)
	_clock.add_theme_color_override("font_color", Color(0.93, 0.9, 0.8))
	_clock.text = "00:00:00"
	_clock.custom_minimum_size = Vector2(72, 0)
	add_child(_clock)

	for i in SPEEDS.size():
		var button := Button.new()
		button.custom_minimum_size = Vector2(38, 24)
		button.text = LABELS[i]
		button.focus_mode = Control.FOCUS_NONE
		button.add_theme_font_size_override("font_size", 11)
		button.pressed.connect(_apply_speed.bind(SPEEDS[i]))
		add_child(button)
		_buttons.append(button)

	_pause_icon = Label.new()
	_pause_icon.visible = false
	_pause_icon.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_pause_icon.text = LocaleService.t("hud.paused_banner")
	_pause_icon.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_pause_icon.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_pause_icon.add_theme_font_size_override("font_size", 64)
	_pause_icon.add_theme_color_override("font_color", Color(1.0, 1.0, 1.0, 0.35))
	_pause_icon.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_pause_icon.z_index = 20
	# Parented later by HUDLayer onto the root canvas so it centers on the viewport.
	LocaleService.locale_changed.connect(_on_locale_changed)
	sync_state(1.0)


func _on_locale_changed(_id: String) -> void:
	_pause_icon.text = LocaleService.t("hud.paused_banner")


func pause_overlay() -> Label:
	return _pause_icon


func _process(delta: float) -> void:
	if _active > 0.0:
		_elapsed += delta
		var second := int(_elapsed)
		if second != _displayed_second:
			_displayed_second = second
			_clock.text = _format_clock(_elapsed)


func sync_state(multiplier: float) -> void:
	_active = multiplier
	if multiplier > 0.0:
		_speed_before_pause = multiplier
	_highlight(multiplier)
	if _pause_icon != null:
		_pause_icon.visible = multiplier <= 0.0


func toggle_pause() -> void:
	if _active > 0.0:
		_speed_before_pause = _active
		_apply_speed(0.0)
	else:
		_apply_speed(_speed_before_pause if _speed_before_pause > 0.0 else 1.0)


func _apply_speed(multiplier: float) -> void:
	if not SimulationManager.set_game_speed(multiplier):
		return
	sync_state(multiplier)


func _highlight(multiplier: float) -> void:
	for i in _buttons.size():
		var on := is_equal_approx(SPEEDS[i], multiplier)
		var style := StyleBoxFlat.new()
		style.bg_color = Color(0.55, 0.45, 0.18, 0.95) if on else Color(0.12, 0.13, 0.12, 0.88)
		style.content_margin_left = 6
		style.content_margin_right = 6
		style.content_margin_top = 4
		style.content_margin_bottom = 4
		_buttons[i].add_theme_stylebox_override("normal", style)
		_buttons[i].add_theme_stylebox_override("hover", style)
		_buttons[i].add_theme_stylebox_override("pressed", style)


func _format_clock(seconds: float) -> String:
	var total := int(floor(seconds))
	var h := total / 3600
	var m := (total % 3600) / 60
	var s := total % 60
	return "%02d:%02d:%02d" % [h, m, s]

extends ScrollContainer
## Hàng đợi sản xuất: tối đa 10 slot; slot 0 có thanh tiến trình; chuột phải hủy.

signal cancel_requested(building_id: int, queue_index: int)

const MAX_SLOTS := 10
const SLOT_SIZE := Vector2(40, 40)

var _building_id := -1
var _slots: Array[Button] = []
var _progress: ProgressBar
var _shown_queue: Array = []
var _queue_dirty := true


func _ready() -> void:
	# Ten slots must remain reachable without widening the selection panel.
	horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_RESERVE
	vertical_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	follow_focus = true
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 4)
	add_child(row)
	mouse_filter = Control.MOUSE_FILTER_STOP
	visible = false
	for i in MAX_SLOTS:
		var button := Button.new()
		button.custom_minimum_size = SLOT_SIZE
		button.clip_text = true
		button.focus_mode = Control.FOCUS_NONE
		button.add_theme_font_size_override("font_size", 11)
		button.visible = false
		button.gui_input.connect(_on_slot_input.bind(i))
		var style := StyleBoxFlat.new()
		style.bg_color = Color(0.16, 0.18, 0.14, 0.95) if i > 0 else Color(0.22, 0.28, 0.16, 0.95)
		style.content_margin_left = 2
		style.content_margin_right = 2
		style.content_margin_top = 2
		style.content_margin_bottom = 2
		button.add_theme_stylebox_override("normal", style)
		button.add_theme_stylebox_override("hover", style)
		button.add_theme_stylebox_override("pressed", style)
		row.add_child(button)
		_slots.append(button)
	_progress = ProgressBar.new()
	_progress.show_percentage = false
	_progress.custom_minimum_size = Vector2(SLOT_SIZE.x, 8)
	_progress.max_value = 1.0
	_progress.visible = false
	var fill := StyleBoxFlat.new()
	fill.bg_color = Color(0.35, 0.7, 0.35)
	_progress.add_theme_stylebox_override("fill", fill)
	_ensure_progress_under_first()
	LocaleService.locale_changed.connect(_on_locale_changed)


func _on_locale_changed(_id: String) -> void:
	_queue_dirty = true


func show_queue(building_id: int, queue: Array, progress: float) -> void:
	var changed := _queue_dirty or _building_id != building_id or _shown_queue != queue
	_building_id = building_id
	visible = not queue.is_empty()
	_progress.visible = visible
	if changed:
		_queue_dirty = false
		_shown_queue = queue.duplicate()
		for i in MAX_SLOTS:
			var button: Button = _slots[i]
			button.visible = i < queue.size()
			if not button.visible:
				button.tooltip_text = ""
				continue
			var unit_type := str(queue[i])
			button.text = _short_name(unit_type)
			button.tooltip_text = _tooltip_for(unit_type)
	if visible:
		_progress.value = clampf(progress, 0.0, 1.0)


func clear_queue() -> void:
	_queue_dirty = true
	_shown_queue.clear()
	_building_id = -1
	visible = false
	_progress.visible = false
	for button in _slots:
		button.visible = false
		button.tooltip_text = ""


func _ensure_progress_under_first() -> void:
	var first: Button = _slots[0]
	if _progress.get_parent() == first:
		return
	if _progress.get_parent() != null:
		_progress.get_parent().remove_child(_progress)
	# Overlay progress along the bottom edge of slot 0.
	_progress.set_anchors_preset(Control.PRESET_BOTTOM_WIDE)
	_progress.offset_top = -8
	_progress.offset_bottom = 0
	_progress.offset_left = 2
	_progress.offset_right = -2
	_progress.mouse_filter = Control.MOUSE_FILTER_IGNORE
	first.add_child(_progress)


func _on_slot_input(event: InputEvent, index: int) -> void:
	if _building_id < 0:
		return
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_RIGHT:
		if index < 0 or not _slots[index].visible:
			return
		cancel_requested.emit(_building_id, index)
		get_viewport().set_input_as_handled()


func _short_name(unit_type: String) -> String:
	var full := LocaleService.t("unit.%s" % unit_type, unit_type)
	if full.length() <= 6:
		return full
	return full.substr(0, 5) + "…"


func _tooltip_for(unit_type: String) -> String:
	var name := LocaleService.t("unit.%s" % unit_type, unit_type)
	var cost: Dictionary = SimulationManager.unit_cost(unit_type)
	if cost.is_empty():
		return "%s\n%s" % [name, LocaleService.t("hud.queue_cancel_hint")]
	var parts: PackedStringArray = []
	_add_cost(parts, "hud.food", int(cost.get("food", 0)))
	_add_cost(parts, "hud.wood", int(cost.get("wood", 0)))
	_add_cost(parts, "hud.gold", int(cost.get("gold", 0)))
	_add_cost(parts, "hud.stone", int(cost.get("stone", 0)))
	var cost_line := " · ".join(parts) if parts.size() > 0 else ""
	if cost_line == "":
		return "%s\n%s" % [name, LocaleService.t("hud.queue_cancel_hint")]
	return "%s\n%s\n%s" % [name, cost_line, LocaleService.t("hud.queue_cancel_hint")]


func _add_cost(parts: PackedStringArray, locale_key: String, amount: int) -> void:
	if amount > 0:
		parts.append("%s %d" % [LocaleService.t(locale_key), amount])

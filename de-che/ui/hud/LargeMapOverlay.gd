extends Control
## Bản đồ lớn toàn màn (AoE-style). Phím toggle / Esc đóng.
## Ánh xạ chi tiết hơn minimap góc: bake resource 768–1024px, chấm unit/nhà lớn hơn.

signal closed
signal move_ordered(world: Vector3)

var _map
var _hint: Label
var _world_half := 64.0


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP
	focus_mode = Control.FOCUS_NONE
	process_mode = Node.PROCESS_MODE_ALWAYS
	visible = false
	z_index = 80

	var dim := ColorRect.new()
	dim.color = Color(0.02, 0.03, 0.04, 0.72)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	dim.mouse_filter = Control.MOUSE_FILTER_STOP
	add_child(dim)

	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	center.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(center)

	var col := VBoxContainer.new()
	col.add_theme_constant_override("separation", 10)
	col.mouse_filter = Control.MOUSE_FILTER_IGNORE
	center.add_child(col)

	_map = preload("res://ui/hud/MinimapDisplay.gd").new()
	_map.name = "LargeMinimap"
	col.add_child(_map)

	_hint = Label.new()
	_hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_hint.add_theme_font_size_override("font_size", 14)
	_hint.add_theme_color_override("font_color", Color(0.9, 0.88, 0.8, 0.85))
	_hint.text = LocaleService.t("hud.large_map_hint")
	col.add_child(_hint)

	dim.gui_input.connect(_on_dim_input)


func setup(renderer: Node, rig: Node3D, world_half: float) -> void:
	_world_half = maxf(1.0, world_half)
	if _map == null:
		return
	_map.bind(renderer, rig)
	_map.set_world_half(_world_half)
	_map.set_detail_mode(true)
	_map.move_ordered.connect(func(world: Vector3) -> void: move_ordered.emit(world))
	_apply_map_size()


func set_world_half(half: float) -> void:
	_world_half = maxf(1.0, half)
	if _map != null and _map.has_method("set_world_half"):
		_map.set_world_half(_world_half)


func open_map() -> void:
	_apply_map_size()
	if _hint != null:
		_hint.text = LocaleService.t("hud.large_map_hint")
	visible = true
	if _map != null:
		_map.set_detail_mode(true)
		_map.refresh()


func close_map() -> void:
	visible = false
	closed.emit()


func is_open() -> bool:
	return visible


func refresh() -> void:
	if visible and _map != null:
		_map.refresh()


func _apply_map_size() -> void:
	if _map == null:
		return
	var vp := get_viewport().get_visible_rect().size
	var side := clampf(minf(vp.x, vp.y) * 0.78, 420.0, 900.0)
	_map.custom_minimum_size = Vector2(side, side)
	_map.size = Vector2(side, side)


func _on_dim_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		# Click nền tối = đóng (click vào map vẫn pan/lệnh).
		var map_rect: Rect2 = _map.get_global_rect() if _map != null else Rect2()
		if not map_rect.has_point((event as InputEventMouseButton).global_position):
			close_map()
			accept_event()


func _notification(what: int) -> void:
	if what == NOTIFICATION_RESIZED and visible:
		_apply_map_size()

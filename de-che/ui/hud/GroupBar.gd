extends VBoxContainer
## Chín ô nhóm sát mép trái. Bấm chọn lại. Ctrl+bấm ghi đè nhóm đang chọn.

var _handler: Node
var _was_flashing := false


func setup(handler: Node) -> void:
	_handler = handler
	add_theme_constant_override("separation", 3)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	for slot in SelectionManager.GROUP_COUNT:
		var button := Button.new()
		button.custom_minimum_size = Vector2(36, 30)
		button.focus_mode = Control.FOCUS_NONE
		button.add_theme_font_size_override("font_size", 11)
		var index := slot
		button.pressed.connect(func() -> void: _press(index))
		add_child(button)
	SelectionManager.groups_changed.connect(refresh)
	refresh()


func refresh() -> void:
	for slot in mini(get_child_count(), SelectionManager.GROUP_COUNT):
		var button := get_child(slot) as Button
		var count := SelectionManager.group_count(slot)
		button.text = "%d" % (slot + 1) if count == 0 else "%d\n%d" % [slot + 1, count]
		button.disabled = count == 0
		button.modulate = Color(1.0, 0.82, 0.35) if SelectionManager.flashing(slot) else Color.WHITE


func _process(_delta: float) -> void:
	var flashing := false
	for slot in SelectionManager.GROUP_COUNT:
		if SelectionManager.flashing(slot):
			flashing = true
			break
	if flashing or _was_flashing:
		refresh()
	_was_flashing = flashing


func _press(slot: int) -> void:
	if Input.is_key_pressed(KEY_CTRL) or Input.is_key_pressed(KEY_META):
		SelectionManager.assign_group(slot)
		return
	if _handler != null and _handler.has_method("recall_group"):
		_handler.recall_group(slot)

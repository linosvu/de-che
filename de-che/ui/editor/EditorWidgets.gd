extends RefCounted
## Small layout helpers reused by the shell and contextual property panels.
const Palette = preload("res://ui/editor/EditorTheme.gd")

static func column(parent: Node, gap: int = 10) -> VBoxContainer:
	var node := VBoxContainer.new()
	node.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	node.add_theme_constant_override("separation", gap)
	parent.add_child(node)
	return node

static func row(parent: Node, gap: int = 8) -> HBoxContainer:
	var node := HBoxContainer.new()
	node.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	node.add_theme_constant_override("separation", gap)
	parent.add_child(node)
	return node

static func label(parent: Node, text: String, muted: bool = false, font_size: int = 14) -> Label:
	var node := Label.new()
	node.text = text
	node.mouse_filter = Control.MOUSE_FILTER_IGNORE
	node.add_theme_font_size_override("font_size", font_size)
	node.add_theme_color_override("font_color", Palette.MUTED if muted else Palette.TEXT)
	parent.add_child(node)
	return node

static func action(parent: Node, caption: String, callback: Callable, kind: String = "default") -> Button:
	var node := Button.new()
	node.text = caption
	node.clip_text = true
	node.custom_minimum_size.y = 34
	node.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	if kind == "primary":
		node.add_theme_stylebox_override("normal", Palette.box(Color("35624b"), 8, Color("4f916d")))
	elif kind == "danger":
		node.add_theme_color_override("font_color", Color("e5a797"))
	node.pressed.connect(callback)
	parent.add_child(node)
	return node

static func section(parent: Node, title: String, hint: String = "") -> VBoxContainer:
	var node := column(parent, 8)
	var heading := label(node, title.to_upper(), true, 11)
	heading.add_theme_constant_override("outline_size", 0)
	if not hint.is_empty():
		var note := label(node, hint, true, 12)
		note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	return node

static func field(parent: Node, caption: String, control: Control) -> HBoxContainer:
	var node := row(parent)
	var title := label(node, caption, true, 13)
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	title.clip_text = true
	control.custom_minimum_size.x = 104
	control.size_flags_horizontal = Control.SIZE_FILL
	node.add_child(control)
	return node

static func scroll_column(parent: Node) -> VBoxContainer:
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_RESERVE
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.follow_focus = true
	parent.add_child(scroll)
	var margin := MarginContainer.new()
	margin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	for side in ["left", "top", "right", "bottom"]:
		margin.add_theme_constant_override("margin_" + side, 12)
	scroll.add_child(margin)
	return column(margin, 20)

static func divider(parent: Node) -> void:
	var node := HSeparator.new()
	parent.add_child(node)

static func number(minimum: float, maximum: float, value: float, step: float = 1) -> SpinBox:
	var node := SpinBox.new()
	node.min_value = minimum
	node.max_value = maximum
	node.step = step
	node.value = value
	node.custom_minimum_size = Vector2(104, 34)
	return node

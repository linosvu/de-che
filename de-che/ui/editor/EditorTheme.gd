extends RefCounted
## Shared native editor palette and control styles.

const BACKGROUND := Color("11181c")
const PANEL := Color("192328")
const INPUT := Color("111b20")
const BORDER := Color("304047")
const TEXT := Color("e5ede9")
const MUTED := Color("91a6a5")
const ACCENT := Color("80cba2")

static func box(color: Color, padding: int = 8, border: Color = Color.TRANSPARENT) -> StyleBoxFlat:
	var style := StyleBoxFlat.new()
	style.bg_color = color
	style.set_corner_radius_all(5)
	style.set_content_margin_all(padding)
	style.border_color = border
	style.set_border_width_all(1 if border.a > 0 else 0)
	return style

static func create() -> Theme:
	var result := Theme.new()
	result.default_font_size = 14
	result.set_color("font_color", "Label", TEXT)
	result.set_color("font_color", "Button", TEXT)
	result.set_color("font_hover_color", "Button", Color.WHITE)
	result.set_color("font_pressed_color", "Button", TEXT)
	result.set_color("font_disabled_color", "Button", MUTED.darkened(0.3))
	result.set_stylebox("normal", "Button", box(Color("253239"), 8))
	result.set_stylebox("hover", "Button", box(Color("31434a"), 8, BORDER.lightened(0.1)))
	result.set_stylebox("pressed", "Button", box(Color("284839"), 8, ACCENT))
	result.set_stylebox("disabled", "Button", box(Color("202a2f"), 8))
	result.set_stylebox("focus", "Button", box(Color.TRANSPARENT, 0, ACCENT))
	result.set_stylebox("normal", "LineEdit", box(INPUT, 8, BORDER))
	result.set_stylebox("focus", "LineEdit", box(INPUT, 8, ACCENT))
	result.set_color("font_color", "LineEdit", TEXT)
	result.set_color("font_placeholder_color", "LineEdit", MUTED)
	result.set_color("caret_color", "LineEdit", ACCENT)
	result.set_stylebox("panel", "PanelContainer", box(PANEL, 12))
	result.set_stylebox("panel", "PopupMenu", box(PANEL, 8, BORDER))
	result.set_color("font_color", "PopupMenu", TEXT)
	result.set_stylebox("hover", "PopupMenu", box(Color("31434a"), 6))
	result.set_constant("v_separation", "PopupMenu", 10)
	result.set_stylebox("panel", "TabContainer", box(PANEL, 0))
	result.set_stylebox("tab_selected", "TabContainer", box(Color("2b4138"), 10))
	result.set_stylebox("tab_unselected", "TabContainer", box(PANEL, 10))
	result.set_color("font_selected_color", "TabContainer", ACCENT)
	result.set_color("font_unselected_color", "TabContainer", MUTED)
	result.set_stylebox("slider", "HSlider", box(BORDER, 0))
	return result

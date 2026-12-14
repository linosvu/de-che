class_name CoachMark
extends PanelContainer
## Bốn dòng hướng dẫn ở ván mới. Bỏ qua hoặc làm xong thì ghi user://coach.cfg.

signal skipped

const PATH := "user://coach.cfg"
const STEPS: Array[String] = [
	"coach.step.select",
	"coach.step.order",
	"coach.step.house",
	"coach.step.age",
]

var _body: Label
var _skip: Button


static func finished() -> bool:
	var cfg := ConfigFile.new()
	return cfg.load(PATH) == OK and bool(cfg.get_value("coach", "done", false))


static func mark_done() -> void:
	var cfg := ConfigFile.new()
	cfg.set_value("coach", "done", true)
	cfg.save(PATH)


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_STOP
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.1, 0.11, 0.09, 0.92)
	style.border_color = Color(0.85, 0.62, 0.2)
	style.border_width_left = 2
	style.border_width_top = 2
	style.border_width_right = 2
	style.border_width_bottom = 2
	style.content_margin_left = 14
	style.content_margin_right = 14
	style.content_margin_top = 10
	style.content_margin_bottom = 10
	add_theme_stylebox_override("panel", style)

	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	add_child(row)
	_body = Label.new()
	_body.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_body.add_theme_font_size_override("font_size", 16)
	_body.add_theme_color_override("font_color", Color(0.95, 0.92, 0.84))
	row.add_child(_body)
	_skip = Button.new()
	_skip.custom_minimum_size = Vector2(88, 36)
	_skip.add_theme_font_size_override("font_size", 14)
	_skip.pressed.connect(func() -> void: skipped.emit())
	row.add_child(_skip)
	show_step(0)


func show_step(index: int) -> void:
	_skip.visible = true
	_skip.text = LocaleService.t("coach.skip")
	_body.text = "%d/%d  %s" % [index + 1, STEPS.size(), LocaleService.t(STEPS[index])]


func show_done() -> void:
	_skip.visible = false
	_body.text = LocaleService.t("coach.done")

extends PanelContainer
## Thanh trên: lương thực, gỗ, vàng, đá, dân. Chữ tạm dừng nằm cùng dòng.

var _food: Label
var _wood: Label
var _gold: Label
var _stone: Label
var _pop: Label
var _age: Label
var _age_bar: ProgressBar
var _age_detail: Label
var _pause: Label
var _alert: Label
var _victory_row: HBoxContainer
var _victory_bar: ProgressBar
var _victory_detail: Label


func _ready() -> void:
	custom_minimum_size = Vector2(0, 60)
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.08, 0.09, 0.08, 0.88)
	style.content_margin_left = 8
	style.content_margin_right = 8
	style.content_margin_top = 4
	style.content_margin_bottom = 4
	add_theme_stylebox_override("panel", style)

	var column := VBoxContainer.new()
	column.add_theme_constant_override("separation", 2)
	add_child(column)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	column.add_child(row)
	_food = _chip(row, LocaleService.t("hud.food"), Color(0.72, 0.55, 0.22))
	_wood = _chip(row, LocaleService.t("hud.wood"), Color(0.28, 0.55, 0.22))
	_gold = _chip(row, LocaleService.t("hud.gold"), Color(0.9, 0.78, 0.25))
	_stone = _chip(row, LocaleService.t("hud.stone"), Color(0.62, 0.62, 0.65))
	_pop = _chip(row, LocaleService.t("hud.pop"), Color(0.85, 0.85, 0.9))
	_age = Label.new()
	_age.add_theme_font_size_override("font_size", 14)
	_age.add_theme_color_override("font_color", Color(0.93, 0.82, 0.45))
	row.add_child(_age)
	var age_row := HBoxContainer.new()
	age_row.add_theme_constant_override("separation", 8)
	column.add_child(age_row)
	_age_bar = ProgressBar.new()
	_age_bar.custom_minimum_size = Vector2(140, 10)
	_age_bar.show_percentage = false
	_age_bar.max_value = 1.0
	var fill := StyleBoxFlat.new()
	fill.bg_color = Color(0.85, 0.62, 0.2)
	_age_bar.add_theme_stylebox_override("fill", fill)
	age_row.add_child(_age_bar)
	_age_detail = Label.new()
	_age_detail.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_age_detail.add_theme_font_size_override("font_size", 12)
	_age_detail.add_theme_color_override("font_color", Color(0.93, 0.82, 0.45))
	age_row.add_child(_age_detail)
	set_age({})
	_pause = Label.new()
	_pause.add_theme_font_size_override("font_size", 14)
	_pause.add_theme_color_override("font_color", Color(1.0, 0.82, 0.35))
	row.add_child(_pause)
	_alert = Label.new()
	_alert.visible = false
	_alert.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_alert.add_theme_font_size_override("font_size", 12)
	_alert.add_theme_color_override("font_color", Color(0.95, 0.55, 0.4))
	row.add_child(_alert)
	_victory_row = HBoxContainer.new()
	_victory_row.add_theme_constant_override("separation", 8)
	_victory_row.visible = false
	column.add_child(_victory_row)
	_victory_bar = ProgressBar.new()
	_victory_bar.custom_minimum_size = Vector2(160, 10)
	_victory_bar.show_percentage = false
	_victory_bar.max_value = 1.0
	var victory_fill := StyleBoxFlat.new()
	victory_fill.bg_color = Color(0.55, 0.75, 0.95)
	_victory_bar.add_theme_stylebox_override("fill", victory_fill)
	_victory_row.add_child(_victory_bar)
	_victory_detail = Label.new()
	_victory_detail.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_victory_detail.add_theme_font_size_override("font_size", 12)
	_victory_detail.add_theme_color_override("font_color", Color(0.75, 0.85, 0.95))
	_victory_row.add_child(_victory_detail)
	apply_stockpile(200, 200, 100, 0, 3, 10)
	set_paused(false)
	set_victory_hold({})


func _chip(parent: Node, caption: String, tint: Color) -> Label:
	var box := HBoxContainer.new()
	box.add_theme_constant_override("separation", 4)
	var swatch := ColorRect.new()
	swatch.custom_minimum_size = Vector2(12, 12)
	swatch.color = tint
	box.add_child(swatch)
	var name_label := Label.new()
	name_label.text = caption
	name_label.add_theme_font_size_override("font_size", 12)
	name_label.add_theme_color_override("font_color", Color(0.75, 0.72, 0.62))
	box.add_child(name_label)
	var value := Label.new()
	value.add_theme_font_size_override("font_size", 15)
	value.add_theme_color_override("font_color", Color(0.95, 0.92, 0.84))
	box.add_child(value)
	parent.add_child(box)
	return value


func apply_stockpile(food: int, wood: int, gold: int, stone: int, pop: int, cap: int) -> void:
	_food.text = str(food)
	_wood.text = str(wood)
	_gold.text = str(gold)
	_stone.text = str(stone)
	_pop.text = "%d/%d" % [pop, cap]
	_tint_resource(_food, food)
	_tint_resource(_wood, wood)
	_tint_resource(_gold, gold)
	_tint_resource(_stone, stone)
	if cap > 0 and pop >= cap:
		_pop.add_theme_color_override("font_color", Color(0.95, 0.3, 0.25))
	elif cap > 0 and float(pop) / float(cap) >= 0.8:
		_pop.add_theme_color_override("font_color", Color(0.95, 0.82, 0.3))
	else:
		_pop.add_theme_color_override("font_color", Color(0.95, 0.92, 0.84))


func set_age(update: Dictionary) -> void:
	var keys := ["age.bronze", "age.feudal", "age.castle", "age.imperial"]
	var age := int(update.get("current_age", 0))
	_age.text = LocaleService.t(keys[clampi(age, 0, keys.size() - 1)])
	if update.is_empty():
		_age_bar.visible = false
		_age_detail.text = LocaleService.t("age.wait")
		_age_detail.add_theme_color_override("font_color", Color(0.75, 0.72, 0.62))
		return
	var nxt := int(update.get("next_age", -1))
	var advancing := bool(update.get("advance_in_progress", false))
	var progress := float(update.get("advance_progress", 0.0))
	var available := bool(update.get("advance_available", false))
	_age_bar.visible = nxt >= 0
	_age_bar.value = progress if advancing else 0.0
	if nxt < 0:
		_age_detail.text = LocaleService.t("age.block.final")
		_age_detail.add_theme_color_override("font_color", Color(0.93, 0.82, 0.45))
		return
	var next_name := LocaleService.t(keys[clampi(nxt, 0, keys.size() - 1)])
	if advancing:
		var left := int(ceil((1.0 - progress) * float(update.get("seconds_total", 60.0))))
		_age_detail.text = LocaleService.tf("age.running", [next_name, left])
		_age_detail.add_theme_color_override("font_color", Color(0.55, 0.9, 0.45))
	elif available:
		_age_detail.text = LocaleService.tf("age.ready", [next_name, _cost_text(update)])
		_age_detail.add_theme_color_override("font_color", Color(0.93, 0.82, 0.45))
	else:
		var block := str(update.get("block", ""))
		_age_detail.text = LocaleService.t("age.block.%s" % block, block)
		_age_detail.add_theme_color_override("font_color", Color(0.95, 0.55, 0.4))


func _cost_text(update: Dictionary) -> String:
	var parts: PackedStringArray = []
	var food := int(update.get("food_cost", 0))
	var gold := int(update.get("gold_cost", 0))
	if food > 0:
		parts.append("%d %s" % [food, LocaleService.t("hud.food")])
	if gold > 0:
		parts.append("%d %s" % [gold, LocaleService.t("hud.gold")])
	return ", ".join(parts)


func set_paused(paused: bool) -> void:
	_pause.text = LocaleService.t("hud.paused") if paused else ""


func set_alert(text: String) -> void:
	_alert.text = text


func set_victory_hold(update: Dictionary) -> void:
	if update.is_empty() or str(update.get("mode", "")) == "annihilation":
		_victory_row.visible = false
		return
	_victory_row.visible = true
	var mode := str(update.get("mode", ""))
	var duration := maxf(1.0, float(update.get("duration_seconds", 600.0)))
	var hold := clampf(float(update.get("hold_seconds", 0.0)), 0.0, duration)
	var active := bool(update.get("active", false))
	_victory_bar.value = hold / duration if active else 0.0
	var left := int(ceil(duration - hold)) if active else int(ceil(duration))
	if mode == "wonder":
		if active:
			_victory_detail.text = LocaleService.tf("hud.wonder_holding", [left])
			_victory_detail.add_theme_color_override("font_color", Color(0.55, 0.9, 0.55))
		else:
			_victory_detail.text = LocaleService.t("hud.wonder_wait")
			_victory_detail.add_theme_color_override("font_color", Color(0.75, 0.85, 0.95))
		return
	var held := int(update.get("held_relics", 0))
	var need := int(update.get("relic_need", 1))
	if active:
		_victory_detail.text = LocaleService.tf("hud.relic_holding", [held, need, left])
		_victory_detail.add_theme_color_override("font_color", Color(0.55, 0.9, 0.55))
	else:
		_victory_detail.text = LocaleService.tf("hud.relic_progress", [held, need])
		_victory_detail.add_theme_color_override("font_color", Color(0.85, 0.75, 0.95))


func _tint_resource(label: Label, amount: int) -> void:
	if amount >= 99999:
		label.add_theme_color_override("font_color", Color(0.95, 0.82, 0.3))
	else:
		label.add_theme_color_override("font_color", Color(0.95, 0.92, 0.84))

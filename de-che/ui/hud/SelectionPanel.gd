extends PanelContainer
## Panel giữa dưới: lính, nhà, tài nguyên, hoặc đối tượng địch đang xem.

signal focus_unit(unit_id: int)


var _body: VBoxContainer
var _scroll: ScrollContainer
var _view_key := ""
var _title: Label
var _hp_bar: ProgressBar
var _hp_text: Label
var _detail: Label
var _occlusion_hint: Label
var _queue
var _multi: HFlowContainer
var _focus_id := -1
var _multi_signature := ""
var _multi_rows: Dictionary = {}


func _ready() -> void:
	custom_minimum_size = Vector2(280, 108)
	tooltip_text = LocaleService.t("hud.occluded_hint")
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.08, 0.09, 0.08, 0.9)
	style.content_margin_left = 8
	style.content_margin_right = 8
	style.content_margin_top = 6
	style.content_margin_bottom = 6
	add_theme_stylebox_override("panel", style)

	# Wrapped text and mixed selections scroll inside the fixed bottom strip.
	# Reserve scrollbar space so appearing/disappearing content cannot rewrap it.
	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_RESERVE
	_scroll.follow_focus = true
	add_child(_scroll)
	_body = VBoxContainer.new()
	_body.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_body.add_theme_constant_override("separation", 4)
	_scroll.add_child(_body)
	_title = Label.new()
	_title.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_title.clip_text = true
	_title.add_theme_font_size_override("font_size", 16)
	_title.add_theme_color_override("font_color", Color(0.93, 0.82, 0.45))
	_body.add_child(_title)
	_hp_bar = ProgressBar.new()
	_hp_bar.show_percentage = false
	_hp_bar.custom_minimum_size = Vector2(0, 12)
	_body.add_child(_hp_bar)
	_hp_text = Label.new()
	_hp_text.clip_text = true
	_hp_text.add_theme_font_size_override("font_size", 12)
	_body.add_child(_hp_text)
	_detail = Label.new()
	_detail.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_detail.add_theme_font_size_override("font_size", 12)
	_detail.add_theme_color_override("font_color", Color(0.9, 0.88, 0.8))
	_body.add_child(_detail)
	_occlusion_hint = Label.new()
	_occlusion_hint.text = LocaleService.t("hud.occluded_hint")
	_occlusion_hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_occlusion_hint.add_theme_font_size_override("font_size",11)
	_occlusion_hint.add_theme_color_override("font_color",Color(0.65,0.74,0.68))
	_occlusion_hint.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_body.add_child(_occlusion_hint)
	_queue = preload("res://ui/hud/ConstructionQueueUI.gd").new()
	_queue.cancel_requested.connect(_on_cancel_queue)
	_body.add_child(_queue)
	_multi = HFlowContainer.new()
	_multi.add_theme_constant_override("h_separation", 4)
	_multi.add_theme_constant_override("v_separation", 4)
	_body.add_child(_multi)
	clear_view()


func clear_view() -> void:
	_begin_view("none")
	_occlusion_hint.hide()
	_focus_id = -1
	_title.text = LocaleService.t("hud.none")
	_hp_bar.visible = false
	_hp_text.visible = false
	_detail.text = ""
	if _queue != null:
		_queue.clear_queue()
	_clear_multi()
	_multi.hide()


func show_unit(info: Dictionary) -> void:
	_begin_view("unit:%s" % info.get("unit_id", -1))
	_occlusion_hint.visible = int(info.get("player_id",0))==SimulationManager.local_player_id
	_focus_id = int(info.get("unit_id", -1))
	_clear_multi()
	_multi.visible = false
	if _queue != null:
		_queue.clear_queue()
	_hp_bar.visible = true
	_hp_text.visible = true
	var kind := str(info.get("unit_type", ""))
	_title.text = LocaleService.t("unit.%s" % kind, kind)
	_set_hp(int(info.get("current_hp", 0)), int(info.get("max_hp", 1)))
	var lines: PackedStringArray = []
	_add_line(lines, _owner_line(int(info.get("player_id", 0))))
	var behavior := str(info.get("behavior", ""))
	if bool(info.get("work_pending", false)): behavior = "waiting_work"
	_add_line(lines, LocaleService.t("behavior.%s" % behavior, behavior))
	if float(info.get("attack_range", 0)) > 0.0 or int(info.get("damage", 0)) > 0 or float(info.get("speed", 0)) > 0.0:
		_add_line(lines, LocaleService.tf("hud.stats", [
			int(info.get("damage", 0)), int(info.get("armor", 0)), float(info.get("attack_range", 0)), float(info.get("speed", 0))]))
	var carried := int(info.get("carried_amount", 0))
	if carried > 0:
		var resource := str(info.get("carried_resource_type", ""))
		_add_line(lines, LocaleService.tf("hud.carry", [LocaleService.t("hud.%s" % resource, resource), carried]))
	elif kind == "villager":
		_add_line(lines, LocaleService.t("hud.carry_empty"))
	_detail.text = "\n".join(lines)


func show_units(infos: Array) -> void:
	_begin_view("units")
	_occlusion_hint.visible = not infos.is_empty()
	_focus_id = -1
	_hp_bar.visible = false
	_hp_text.visible = false
	_detail.text = ""
	if _queue != null:
		_queue.clear_queue()
	_multi.visible = true
	var groups: Dictionary = {}
	var signature := ""
	for info in infos:
		var kind := str(info.get("unit_type", "?"))
		signature += "%s:%s;" % [info.get("unit_id", -1), kind]
		if not groups.has(kind):
			groups[kind] = []
		groups[kind].append(info)
	if signature != _multi_signature:
		_clear_multi()
		_multi_signature = signature
	_title.text = LocaleService.tf("hud.units_count", [infos.size()])
	for kind in groups:
		var members: Array = groups[kind]
		if not _multi_rows.has(kind):
			var button := Button.new()
			button.custom_minimum_size = Vector2(56, 42)
			button.clip_text = true
			button.add_theme_font_size_override("font_size", 11)
			button.pressed.connect(_on_group_focus.bind(int(members[0].get("unit_id", -1))))
			var bar := ProgressBar.new()
			bar.show_percentage = false
			bar.custom_minimum_size = Vector2(52, 6)
			bar.max_value = 1.0
			var wrap := VBoxContainer.new()
			wrap.add_child(button)
			wrap.add_child(bar)
			_multi.add_child(wrap)
			_multi_rows[kind] = {"button": button, "bar": bar}
		var row: Dictionary = _multi_rows[kind]
		row.button.text = "%s\n×%d" % [LocaleService.t("unit.%s" % kind, kind), members.size()]
		row.button.tooltip_text = row.button.text
		var total_hp := 0.0
		var total_max := 0.0
		for member in members:
			total_hp += float(member.get("current_hp", 0))
			total_max += float(member.get("max_hp", 1))
		row.bar.value = total_hp / maxf(total_max, 1.0)
		_tint_bar(row.bar, row.bar.value)


func _on_group_focus(unit_id: int) -> void:
	focus_unit.emit(unit_id)


func show_building(info: Dictionary) -> void:
	_begin_view("building:%s" % info.get("building_id", -1))
	_occlusion_hint.hide()
	_focus_id = -1
	_clear_multi()
	_multi.visible = false
	_hp_bar.visible = true
	_hp_text.visible = true
	var kind := str(info.get("building_type", ""))
	_title.text = LocaleService.t("building.%s" % kind, kind)
	_set_hp(int(info.get("current_hp", 0)), int(info.get("max_hp", 1)))
	var lines: PackedStringArray = []
	_add_line(lines, _owner_line(int(info.get("player_id", 0))))
	var status := str(info.get("status", ""))
	if status == "under_construction":
		_add_line(lines, LocaleService.t("hud.status_building"))
		var builders := int(info.get("builder_count", 0))
		if builders > 0:
			_add_line(lines, LocaleService.tf("hud.builders", [builders]))
	elif status == "complete":
		_add_line(lines, LocaleService.t("hud.status_complete"))
		if bool(info.get("production_population_blocked",false)):
			_add_line(lines, LocaleService.t("hud.production_population_blocked"))
	else:
		_add_line(lines, status)
	var research := str(info.get("active_research", ""))
	if int(info.get("food_capacity",0)) > 0:
		_add_line(lines, LocaleService.tf("hud.farm_food", [int(info.get("food_remaining",0)),int(info["food_capacity"])]))
		if int(info.get("food_remaining",0)) <= 0:
			_add_line(lines, LocaleService.t("hud.farm_depleted"))
	if research != "" and int(info.get("player_id", 0)) == SimulationManager.local_player_id:
		var label := LocaleService.t("research.%s" % research, research)
		lines.append(LocaleService.tf("hud.research", [label, int(float(info.get("research_progress", 0.0)) * 100.0)]))
	_detail.text = "\n".join(lines)
	var queue: Array = info.get("construction_queue", [])
	var own: bool = int(info.get("player_id", 0)) == int(SimulationManager.local_player_id)
	if _queue != null:
		if own and status == "complete" and queue.size() > 0:
			_queue.show_queue(int(info.get("building_id", -1)), queue, float(info.get("production_progress", 0.0)))
		else:
			_queue.clear_queue()


func show_resource(info: Dictionary) -> void:
	_begin_view("resource:%s" % info.get("resource_id", -1))
	_occlusion_hint.hide()
	_focus_id = -1
	_clear_multi()
	_multi.visible = false
	if _queue != null:
		_queue.clear_queue()
	_hp_bar.visible = false
	_hp_text.visible = false
	var kind := str(info.get("type", ""))
	_title.text = LocaleService.t("resource.%s" % kind, kind)
	var amount := int(info.get("amount", 0))
	if amount < 0:
		_detail.text = LocaleService.t("hud.resource_endless")
	else:
		_detail.text = LocaleService.tf("hud.resource_left", [amount])


func focused_unit_id() -> int:
	return _focus_id


func _begin_view(key: String) -> void:
	if _view_key != key:
		_view_key = key
		_scroll.scroll_vertical = 0


func _on_cancel_queue(building_id: int, queue_index: int) -> void:
	if building_id < 0 or queue_index < 0:
		return
	SimulationManager.submit_command("cancel_production", {
		"player_id": SimulationManager.local_player_id,
		"building_id": building_id,
		"queue_index": queue_index,
	})


func _set_hp(current: int, maximum: int) -> void:
	_hp_bar.max_value = maxi(maximum, 1)
	_hp_bar.value = current
	_hp_text.text = LocaleService.tf("hud.hp", [current, maximum])
	var ratio := float(current) / float(maxi(maximum, 1))
	_tint_bar(_hp_bar, ratio)


func _tint_bar(bar: ProgressBar, ratio: float) -> void:
	var fill: StyleBoxFlat = bar.get_meta(&"health_fill") if bar.has_meta(&"health_fill") else null
	if fill == null:
		fill = StyleBoxFlat.new()
		bar.set_meta(&"health_fill", fill)
		bar.add_theme_stylebox_override("fill", fill)
	if ratio > 0.5:
		fill.bg_color = Color(0.25, 0.75, 0.3)
	elif ratio > 0.25:
		fill.bg_color = Color(0.9, 0.75, 0.2)
	else:
		fill.bg_color = Color(0.85, 0.25, 0.2)


func _owner_line(player_id: int) -> String:
	if player_id == SimulationManager.local_player_id:
		return LocaleService.t("hud.owner_self")
	if player_id > 0:
		return LocaleService.t("hud.owner_enemy")
	return ""


func _add_line(lines: PackedStringArray, text: String) -> void:
	if text != "":
		lines.append(text)


func _clear_multi() -> void:
	_multi_signature = ""
	_multi_rows.clear()
	for child in _multi.get_children():
		_multi.remove_child(child)
		child.queue_free()

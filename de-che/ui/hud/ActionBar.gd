extends PanelContainer
## Lưới lệnh dưới trái. Gọi đúng hàm đặt / train / dừng của GameInputHandler.

var _grid: GridContainer
var _scroll: ScrollContainer
var _handler: Node
var _renderer: Node
var _selected_building_id := -1
var _stamp := ""


func _ready() -> void:
	custom_minimum_size = Vector2(228, 108)
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.08, 0.09, 0.08, 0.9)
	style.content_margin_left = 6
	style.content_margin_right = 6
	style.content_margin_top = 6
	style.content_margin_bottom = 6
	add_theme_stylebox_override("panel", style)
	# Keep command count and translated captions from resizing the bottom HUD.
	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_RESERVE
	_scroll.follow_focus = true
	add_child(_scroll)
	_grid = GridContainer.new()
	_grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_grid.columns = 5
	_grid.add_theme_constant_override("h_separation", 4)
	_grid.add_theme_constant_override("v_separation", 4)
	_scroll.add_child(_grid)
	LocaleService.locale_changed.connect(_on_locale_changed)


func _on_locale_changed(_id: String) -> void:
	_stamp = ""
	refresh()


func bind(handler: Node, renderer: Node) -> void:
	_handler = handler
	_renderer = renderer


func set_selected_building(building_id: int) -> void:
	_selected_building_id = building_id


func refresh() -> void:
	if _handler == null:
		return
	var stamp := _current_stamp()
	if stamp == _stamp:
		return
	_stamp = stamp
	for child in _grid.get_children():
		_grid.remove_child(child)
		child.queue_free()
	_scroll.scroll_vertical = 0
	if _selected_building_id >= 0:
		_fill_building()
		return
	if not SelectionManager.has_selection():
		return
	var infos: Array = []
	for id in SelectionManager.selected_unit_ids:
		infos.append(_renderer.get_unit_info(id))
	if infos.is_empty():
		return
	var all_villager := true
	for info in infos:
		if str(info.get("unit_type", "")) != "villager":
			all_villager = false
			break
	if all_villager:
		_add(LocaleService.t("cmd.house"), "B", func() -> void: _handler._begin_placement("house", Vector3(4, 2.5, 4)))
		_add(LocaleService.t("cmd.barracks"), "N", func() -> void: _handler._begin_placement("barracks", Vector3(6, 3, 6)))
		_add(LocaleService.t("cmd.farm"), "", func() -> void: _handler._begin_placement("farm", Vector3(6, 0.6, 6)))
		_add(LocaleService.t("cmd.mill"), "8", func() -> void: _handler._begin_placement("mill", Vector3(4, 3.0, 4)))
		_add(LocaleService.t("cmd.lumber"), "L", func() -> void: _handler._begin_placement("lumber_camp", Vector3(4, 2.5, 4)))
		_add(LocaleService.t("cmd.mine"), "M", func() -> void: _handler._begin_placement("mining_camp", Vector3(4, 2.5, 4)))
		if _player_age() >= 1:
			_add("Tường đá", "", func() -> void: _handler._begin_placement("stone_wall",Vector3(2,3.5,2)))

			_add(LocaleService.t("cmd.range"), "C", func() -> void: _handler._begin_placement("archery_range", Vector3(6, 3, 6)))
			_add(LocaleService.t("cmd.stable"), "Z", func() -> void: _handler._begin_placement("stable", Vector3(6, 2.4, 6)))
			_add(LocaleService.t("cmd.blacksmith"), "=", func() -> void: _handler._begin_placement("blacksmith", Vector3(6, 3.5, 6)))
			_add(LocaleService.t("cmd.tower"), "-", func() -> void: _handler._begin_placement("watch_tower", Vector3(2, 5.0, 2)))
			_add(LocaleService.t("cmd.market"), "9", func() -> void: _handler._begin_placement("market", Vector3(6, 3.5, 6)))
		if _player_age() >= 2:
			_add(LocaleService.t("cmd.workshop"), ",", func() -> void: _handler._begin_placement("siege_workshop", Vector3(6, 3.2, 6)))
			_add(LocaleService.t("cmd.castle"), ";", func() -> void: _handler._begin_placement("castle", Vector3(8, 8, 8)))
			_add(LocaleService.t("cmd.monastery"), "'", func() -> void: _handler._begin_placement("monastery", Vector3(6, 3.2, 6)))
			_add(LocaleService.t("cmd.university"), "[", func() -> void: _handler._begin_placement("university", Vector3(6, 3.8, 6)))
		if _player_age() >= 3:
			_add(LocaleService.t("cmd.wonder"), "0", func() -> void: _handler._begin_placement("wonder", Vector3(10, 10, 10)))
		_add(LocaleService.t("cmd.stop"), "S", func() -> void: _handler._submit_for_selection("stop"))
		_add(LocaleService.t("cmd.hold"), "H", func() -> void: _handler._submit_for_selection("hold_position"))
	else:
		_add(LocaleService.t("cmd.stop"), "S", func() -> void: _handler._submit_for_selection("stop"))
		_add(LocaleService.t("cmd.hold"), "H", func() -> void: _handler._submit_for_selection("hold_position"))
		_add(LocaleService.t("cmd.patrol"), "R", func() -> void: _handler._arm_patrol())
		_add(LocaleService.t("cmd.attack_move"), "F", func() -> void: _handler._arm_attack_move())
		_add_stances()


func _add_stances() -> void:
	var button := MenuButton.new()
	button.text = LocaleService.t("cmd.stance")
	button.clip_text = true
	button.tooltip_text = button.text
	button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	button.custom_minimum_size = Vector2(36, 36)
	button.add_theme_font_size_override("font_size", 10)
	var popup := button.get_popup()
	for key in ["aggressive", "defensive", "stand_ground", "no_attack"]:
		popup.add_radio_check_item(LocaleService.t("stance." + key))
	popup.about_to_popup.connect(func() -> void:
		var common := ""
		var mixed := false
		for unit_id in SelectionManager.selected_unit_ids:
			var stance := str(_renderer.get_unit_info(unit_id).get("combat_stance", "aggressive"))
			if common != "" and common != stance:
				mixed = true
			common = stance
		var keys := ["aggressive", "defensive", "stand_ground", "no_attack"]
		for index in keys.size():
			popup.set_item_checked(index, not mixed and common == keys[index])
	)
	popup.id_pressed.connect(func(index: int) -> void:
		SimulationManager.submit_command("stance", {
			"player_id": SimulationManager.local_player_id,
			"unit_ids": SelectionManager.selected_unit_ids,
			"stance": ["Aggressive", "Defensive", "StandGround", "NoAttack"][index],
		}))
	_grid.add_child(button)


func _fill_building() -> void:
	var target_id := _selected_building_id
	var info: Dictionary = _renderer.get_building_info(_selected_building_id)
	if info.is_empty() or str(info.get("status", "")) != "complete":
		return
	var kind := str(info.get("building_type", ""))
	match kind:
		"town_center":
			_add(LocaleService.t("cmd.villager"), "T", func() -> void: _handler._train_at("town_center", "villager", false, target_id), true)
			if _player_age() < 3:
				_add(LocaleService.t("cmd.age"), "A", func() -> void: _handler._advance_age())
			_add_researches(kind)
		"barracks":
			if not SimulationManager.research_done(SimulationManager.local_player_id, "man_at_arms"):
				_add(LocaleService.t("cmd.militia"), "Y", func() -> void: _handler._train_at("barracks", "militiaman", false, target_id), true)
			_add(LocaleService.t("cmd.spearman"), "G", func() -> void: _handler._train_at("barracks", "spearman", false, target_id), true)
			if _player_age() >= 1:
				var sword_key := "" if _player_age() >= 2 else "K"
				if SimulationManager.research_done(SimulationManager.local_player_id, "champion"):
					_add(LocaleService.t("cmd.champion"), sword_key, func() -> void: _handler._train_at("barracks", "man_at_arms", false, target_id), true)
				elif SimulationManager.research_done(SimulationManager.local_player_id, "long_sword"):
					_add(LocaleService.t("cmd.long_sword"), sword_key, func() -> void: _handler._train_at("barracks", "man_at_arms", false, target_id), true)
				else:
					_add(LocaleService.t("cmd.sword"), sword_key, func() -> void: _handler._train_at("barracks", "man_at_arms", false, target_id), true)
			_add_researches(kind)
		"archery_range":
			if SimulationManager.research_done(SimulationManager.local_player_id, "crossbow"):
				_add(LocaleService.t("cmd.crossbow"), "U", func() -> void: _handler._train_at("archery_range", "archer", false, target_id), true)
			else:
				_add(LocaleService.t("cmd.archer"), "U", func() -> void: _handler._train_at("archery_range", "archer", false, target_id), true)
			if _player_age() >= 2:
				_add(LocaleService.t("cmd.cavalry_archer"), "/", func() -> void: _handler._train_at("archery_range", "heavy_cavalry_archer", false, target_id), true)
			_add_researches(kind)
		"stable":
			_add(LocaleService.t("cmd.scout"), "D", func() -> void: _handler._train_at("stable", "scout_cavalry", false, target_id), true)
			if _player_age() >= 2:
				if SimulationManager.research_done(SimulationManager.local_player_id, "paladin"):
					_add(LocaleService.t("cmd.paladin"), ".", func() -> void: _handler._train_at("stable", "knight", false, target_id), true)
				else:
					_add(LocaleService.t("cmd.knight"), ".", func() -> void: _handler._train_at("stable", "knight", false, target_id), true)
			_add_researches(kind)
		"siege_workshop":
			_add(LocaleService.t("cmd.ram"), "\\", func() -> void: _handler._train_at("siege_workshop", "battering_ram", false, target_id), true)
			if _player_age() >= 3:
				_add(LocaleService.t("cmd.trebuchet"), "]", func() -> void: _handler._train_at("siege_workshop", "trebuchet", false, target_id), true)
		"university":
			_add_researches(kind)
		"blacksmith":
			_add_researches(kind)
		"mill":
			_add_researches(kind)
		"market":
			var yard := _selected_building_id
			_add(LocaleService.t("cmd.sell_food"), "", func() -> void: _handler._trade(yard, true, "food"))
			_add(LocaleService.t("cmd.sell_wood"), "", func() -> void: _handler._trade(yard, true, "wood"))
			_add(LocaleService.t("cmd.sell_stone"), "", func() -> void: _handler._trade(yard, true, "stone"))
			_add(LocaleService.t("cmd.buy_food"), "", func() -> void: _handler._trade(yard, false, "food"))
			_add(LocaleService.t("cmd.buy_wood"), "", func() -> void: _handler._trade(yard, false, "wood"))
			_add(LocaleService.t("cmd.buy_stone"), "", func() -> void: _handler._trade(yard, false, "stone"))
		"lumber_camp", "mining_camp":
			_add_researches(kind)





func _add_researches(kind: String) -> void:
	for offer in SimulationManager.research_offers(SimulationManager.local_player_id, kind):
		_add_research_button(kind, offer)


func _add_research_button(kind: String, offer: Dictionary) -> void:
	var target_id := _selected_building_id
	var research_id := str(offer.get("id", ""))
	var caption := LocaleService.t("research.short.%s" % research_id, str(offer.get("display_name", research_id)))
	_add(caption, str(offer.get("hotkey", "")), func() -> void: _handler._research(kind, research_id, false, target_id))


func _player_age() -> int:
	return int(SimulationManager.player_age(SimulationManager.local_player_id))


func _current_stamp() -> String:
	var age := _player_age()
	if _selected_building_id >= 0:
		var info: Dictionary = _renderer.get_building_info(_selected_building_id)
		var kind := str(info.get("building_type", ""))
		var offers := ""
		for offer in SimulationManager.research_offers(SimulationManager.local_player_id, kind):
			offers += str(offer.get("id", "")) + ","
		var sword := 1 if SimulationManager.research_done(SimulationManager.local_player_id, "man_at_arms") else 0
		var bow := 1 if SimulationManager.research_done(SimulationManager.local_player_id, "crossbow") else 0
		var blade := 1 if SimulationManager.research_done(SimulationManager.local_player_id, "long_sword") else 0
		var champ := 1 if SimulationManager.research_done(SimulationManager.local_player_id, "champion") else 0
		var horse := 1 if SimulationManager.research_done(SimulationManager.local_player_id, "paladin") else 0
		return "b:%d:%s:%d:%s:%d:%d:%d:%d:%d" % [_selected_building_id, str(info.get("status", "")), age, offers, sword, bow, blade, champ, horse]

	var ids := ""
	for id in SelectionManager.selected_unit_ids:
		ids += ",%d" % int(id)
	return "u:%d:%s" % [age, ids]


func _add(caption: String, hotkey: String, action: Callable, _need_building: bool = false) -> void:
	var button := Button.new()
	button.custom_minimum_size = Vector2(36, 36)
	button.text = caption if hotkey == "" else "%s\n%s" % [caption, hotkey]
	button.clip_text = true
	button.tooltip_text = button.text
	button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	button.add_theme_font_size_override("font_size", 10)
	button.pressed.connect(action)
	_grid.add_child(button)

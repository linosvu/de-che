extends CanvasLayer
## HUD trong trận: tài nguyên, bảng chọn, bảng lệnh, bản đồ nhỏ.

var _root: Control
var _resources
var _selection
var _actions
var _minimap
var _large_map
var _map_half := 64.0
var _alerts
var _speed
var _renderer: Node
var _handler: Node
var _rig: Node3D
var _selected_building_id := -1
var _inspect_kind := ""
var _inspect_id := -1
var _focus_unit_id := -1
var _hud_food := 200
var _hud_wood := 200
var _hud_gold := 100
var _hud_stone := 0
var _hud_pop := 0
var _hud_cap := 0
var _coach: CoachMark
var _coach_step := -1
var _coach_done_left := 0.0
var _last_speed := -1.0
var _minimap_elapsed := 0.1
const MINIMAP_INTERVAL := 0.1


func setup(renderer: Node, handler: Node, rig: Node3D) -> void:
	_renderer = renderer
	_handler = handler
	_rig = rig
	layer = 1
	_root = Control.new()
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_root)
	preload("res://ui/menus/MenuLayout.gd").fill(_root)

	_resources = preload("res://ui/hud/ResourceBar.gd").new()
	_resources.anchor_left = 0.0
	_resources.anchor_right = 1.0
	_resources.offset_left = 6
	_resources.offset_right = -6
	_resources.offset_top = 6
	_resources.offset_bottom = 72
	_root.add_child(_resources)

	_speed = preload("res://ui/hud/GameSpeedControl.gd").new()
	_root.add_child(_speed)
	var pause_icon: Label = _speed.pause_overlay()
	_root.add_child(pause_icon)

	var perf = preload("res://ui/hud/PerfMeter.gd").new()
	_root.add_child(perf)

	_alerts = preload("res://ui/hud/AlertSystem.gd").new()
	_alerts.bind(_rig)
	_alerts.jump_requested.connect(_on_alert_jump)
	_root.add_child(_alerts)

	add_to_group(&"hud_layer")

	var groups := preload("res://ui/hud/GroupBar.gd").new()
	groups.anchor_top = 0.0
	groups.anchor_bottom = 1.0
	groups.offset_left = 6
	groups.offset_top = 80
	groups.offset_bottom = -168
	groups.setup(_handler)
	_root.add_child(groups)

	var bottom := HBoxContainer.new()
	bottom.anchor_top = 1.0
	bottom.anchor_bottom = 1.0
	bottom.anchor_right = 1.0
	bottom.offset_left = 6
	bottom.offset_right = -6
	bottom.offset_top = -160
	bottom.offset_bottom = -6
	bottom.add_theme_constant_override("separation", 6)
	bottom.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(bottom)

	_actions = preload("res://ui/hud/ActionBar.gd").new()
	_actions.bind(_handler, _renderer)
	bottom.add_child(_actions)

	_selection = preload("res://ui/hud/SelectionPanel.gd").new()
	_selection.focus_unit.connect(_on_focus_unit)
	bottom.add_child(_selection)

	_minimap = preload("res://ui/hud/MinimapDisplay.gd").new()
	_minimap.bind(_renderer, _rig)
	_minimap.move_ordered.connect(_on_minimap_move)
	bottom.add_child(_minimap)

	_large_map = preload("res://ui/hud/LargeMapOverlay.gd").new()
	_root.add_child(_large_map)
	_large_map.setup(_renderer, _rig, _map_half)
	_large_map.move_ordered.connect(_on_minimap_move)

	SelectionManager.selection_changed.connect(_on_selection_changed)
	SimulationManager.tick_completed.connect(_on_tick)
	SimulationManager.autosave_requested.connect(_on_autosave)
	_refresh_selection()


func set_minimap_world_half(half: float) -> void:
	_map_half = maxf(1.0, half)
	if _minimap != null and _minimap.has_method("set_world_half"):
		_minimap.set_world_half(_map_half)
	if _large_map != null and _large_map.has_method("set_world_half"):
		_large_map.set_world_half(_map_half)


func toggle_large_map() -> void:
	if _large_map == null:
		return
	if _large_map.is_open():
		_large_map.close_map()
	else:
		_large_map.open_map()


func is_large_map_open() -> bool:
	return _large_map != null and _large_map.is_open()


func _on_autosave() -> void:
	var err: String = preload("res://ui/menus/SaveLoadPanel.gd").write_world(10)
	if err != "":
		push_warning(err)


func _process(_delta: float) -> void:
	if _resources == null:
		return
	var multiplier: float = SimulationManager.game_speed_multiplier
	_resources.set_paused(multiplier == 0.0)
	if _speed != null and not is_equal_approx(_last_speed, multiplier):
		_last_speed = multiplier
		_speed.sync_state(multiplier)
	if _coach_done_left > 0.0:
		_coach_done_left = maxf(0.0, _coach_done_left - _delta)
		if _coach_done_left == 0.0:
			_dismiss_coach()
	_minimap_elapsed += _delta
	if _minimap_elapsed >= MINIMAP_INTERVAL:
		_minimap_elapsed = fmod(_minimap_elapsed, MINIMAP_INTERVAL)
		if _minimap != null:
			_minimap.refresh()
		if _large_map != null and _large_map.is_open():
			_large_map.refresh()


func toggle_game_pause() -> void:
	if _speed != null:
		_speed.toggle_pause()
		return
	var current: float = SimulationManager.game_speed_multiplier
	SimulationManager.set_game_speed(0.0 if current > 0.0 else 1.0)


func apply_own_building(building_id: int) -> void:
	_selected_building_id = building_id
	_inspect_kind = ""
	_inspect_id = -1
	_focus_unit_id = -1
	_refresh_selection()


func inspect_unit(unit_id: int) -> void:
	_selected_building_id = -1
	_inspect_kind = "unit"
	_inspect_id = unit_id
	_focus_unit_id = -1
	_refresh_selection()


func inspect_building(building_id: int) -> void:
	_selected_building_id = -1
	_inspect_kind = "building"
	_inspect_id = building_id
	_focus_unit_id = -1
	_refresh_selection()


func inspect_resource(resource_id: int) -> void:
	_selected_building_id = -1
	_inspect_kind = "resource"
	_inspect_id = resource_id
	_focus_unit_id = -1
	_refresh_selection()


func clear_building() -> void:
	var changed := _selected_building_id >= 0 or _inspect_kind != ""
	_selected_building_id = -1
	_inspect_kind = ""
	_inspect_id = -1
	if changed:
		_refresh_selection()


func selected_building_id() -> int:
	return _selected_building_id


func _on_tick(diff) -> void:
	if diff.updated_stockpiles.has(SimulationManager.local_player_id):
		var pile: Dictionary = diff.updated_stockpiles[SimulationManager.local_player_id]
		_hud_food = int(pile["food"])
		_hud_wood = int(pile["wood"])
		_hud_gold = int(pile["gold"])
		_hud_stone = int(pile.get("stone", 0))
		_hud_pop = int(pile["current_population"])
		_hud_cap = int(pile["population_cap"])
		_resources.apply_stockpile(_hud_food, _hud_wood, _hud_gold, _hud_stone, _hud_pop, _hud_cap)
		if _alerts != null:
			_alerts.check_stockpile(_hud_food, _hud_wood, _hud_gold, _hud_stone)
	if _alerts != null:
		_alerts.process_alerts(diff.alerts)
	for update in diff.player_age_updates:
		if int(update["player_id"]) == SimulationManager.local_player_id:
			_resources.set_age(update)
	var hold_seen := false
	for hold in diff.victory_hold_updates:
		if int(hold.get("player_id", -1)) != SimulationManager.local_player_id:
			continue
		_resources.set_victory_hold(hold)
		hold_seen = true
		break
	if not hold_seen:
		_resources.set_victory_hold({})
	if diff.game_result is Dictionary:
		preload("res://nodes/MatchResult.gd").present(get_parent(), diff.game_result)
	_watch_coach(diff)
	_refresh_selection()


func jump_next_event() -> void:
	if _alerts != null and _alerts.jump_next():
		return


func _on_alert_jump(world: Vector3, entity_id: int) -> void:
	if _rig != null and world != Vector3.ZERO:
		_rig.teleport_to(world)
	if entity_id > 0 and _renderer != null and not _renderer.get_unit_info(entity_id).is_empty():
		SelectionManager.select_single(entity_id)


func start_coach() -> void:
	if _coach_step >= 0 or CoachMark.finished():
		return
	_coach = CoachMark.new()
	_coach.anchor_left = 0.5
	_coach.anchor_right = 0.5
	_coach.offset_left = -300
	_coach.offset_right = 300
	_coach.offset_top = 96
	_coach.offset_bottom = 196
	_coach.skipped.connect(_finish_coach)
	_root.add_child(_coach)
	_coach_step = 0
	_coach.show_step(0)
	if not LocaleService.locale_changed.is_connected(_refresh_coach_text):
		LocaleService.locale_changed.connect(_refresh_coach_text)


func _on_selection_changed(_ids: PackedInt32Array) -> void:
	_selected_building_id = -1
	_inspect_kind = ""
	_inspect_id = -1
	_focus_unit_id = -1
	if _coach_step == 0:
		for id in SelectionManager.selected_unit_ids:
			var info: Dictionary = _renderer.get_unit_info(int(id)) if _renderer != null else {}
			if str(info.get("unit_type", "")) == "villager":
				_advance_coach()
				break
	_refresh_selection()


func _on_focus_unit(unit_id: int) -> void:
	_focus_unit_id = unit_id
	_refresh_selection()


func _on_minimap_move(world: Vector3) -> void:
	if not SelectionManager.has_selection():
		return
	SimulationManager.submit_command("move", {
		"player_id": SimulationManager.local_player_id,
		"unit_ids": SelectionManager.selected_unit_ids,
		"destination": world,
	})


func _refresh_selection() -> void:
	if _selection == null:
		return
	_actions.set_selected_building(_selected_building_id)
	if _selected_building_id >= 0:
		var info: Dictionary = _renderer.get_building_info(_selected_building_id)
		if info.is_empty():
			_selected_building_id = -1
		else:
			_selection.show_building(info)
			_actions.refresh()
			return
	if SelectionManager.has_selection():
		var infos: Array = []
		for id in SelectionManager.selected_unit_ids:
			var info: Dictionary = _renderer.get_unit_info(id)
			if not info.is_empty():
				infos.append(info)
		if infos.is_empty():
			_selection.clear_view()
		elif _focus_unit_id >= 0:
			var focused: Dictionary = _renderer.get_unit_info(_focus_unit_id)
			if focused.is_empty():
				_focus_unit_id = -1
				if infos.size() == 1:
					_selection.show_unit(infos[0])
				else:
					_selection.show_units(infos)
			else:
				_selection.show_unit(focused)
		elif infos.size() == 1:
			_selection.show_unit(infos[0])
		else:
			_selection.show_units(infos)
		_actions.refresh()
		return
	if _show_inspect():
		_actions.refresh()
		return
	_selection.clear_view()
	_actions.refresh()


func _show_inspect() -> bool:
	if _inspect_kind == "" or _inspect_id < 0 or _renderer == null:
		return false
	match _inspect_kind:
		"unit":
			var unit: Dictionary = _renderer.get_unit_info(_inspect_id)
			if unit.is_empty():
				_inspect_kind = ""
				_inspect_id = -1
				return false
			_selection.show_unit(unit)
			return true
		"building":
			var building: Dictionary = _renderer.get_building_info(_inspect_id)
			if building.is_empty():
				_inspect_kind = ""
				_inspect_id = -1
				return false
			_selection.show_building(building)
			return true
		"resource":
			var resource: Dictionary = _renderer.get_resource_info(_inspect_id)
			if resource.is_empty():
				_inspect_kind = ""
				_inspect_id = -1
				return false
			_selection.show_resource(resource)
			return true
		_:
			return false


func _watch_coach(diff) -> void:
	var guard := 0
	while _coach_step >= 1 and _coach_step <= 3 and guard < 4 and _coach_seen(diff, _coach_step):
		guard += 1
		_advance_coach()


func _coach_seen(diff, step: int) -> bool:
	var local: int = SimulationManager.local_player_id
	if step == 1:
		for unit in diff.updated_units:
			if int(unit.get("player_id", -1)) != local or str(unit.get("unit_type", "")) != "villager":
				continue
			var behavior := str(unit.get("behavior", ""))
			if behavior == "moving" or behavior == "gathering":
				return true
		return false
	if step == 2:
		for building in diff.updated_buildings:
			if int(building.get("player_id", -1)) == local and str(building.get("building_type", "")) == "house":
				return true
		return false
	if step == 3:
		for update in diff.player_age_updates:
			if int(update.get("player_id", -1)) != local:
				continue
			if bool(update.get("advance_in_progress", false)) or int(update.get("current_age", 0)) >= 1:
				return true
	return false


func _advance_coach() -> void:
	if _coach == null:
		return
	_coach_step += 1
	if _coach_step >= CoachMark.STEPS.size():
		CoachMark.mark_done()
		_coach.show_done()
		_coach_step = -1
		_coach_done_left = 3.0
		return
	_coach.show_step(_coach_step)


func _finish_coach() -> void:
	CoachMark.mark_done()
	_coach_step = -1
	_coach_done_left = 0.0
	_dismiss_coach()


func _dismiss_coach() -> void:
	if LocaleService.locale_changed.is_connected(_refresh_coach_text):
		LocaleService.locale_changed.disconnect(_refresh_coach_text)
	if _coach != null:
		_coach.queue_free()
		_coach = null


func _refresh_coach_text(_locale_id: String = "") -> void:
	if _coach != null and _coach_step >= 0:
		_coach.show_step(_coach_step)

extends Node3D

var _failed := false
@onready var renderer = $WorldRenderer

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error("PRESENTATION_CHECK FAIL: " + message)
		_failed = true

func _ticks(count: int) -> void:
	for i in count:
		await SimulationManager.tick_completed

func _ready() -> void:
	SimulationManager.initialize_game({"debug_units_per_player": 0})
	var id: int = SimulationManager.debug_spawn_unit("militiaman", 1, Vector3.ZERO)
	await _ticks(2)
	_check(renderer.unit_count() == 1, "new unit registration")
	_check(renderer.get_unit_info(id).get("unit_type") == "militiaman", "on-demand metadata")
	SimulationManager.submit_command("move", {"player_id": 1, "unit_ids": [id], "destination": Vector3(10, 0, 0)})
	await _ticks(3)
	_check(renderer.get_unit_info(id).get("behavior") == "moving", "metadata invalidation after command")
	_check(renderer.get_visual_position(id).x > 0, "packed movement positions")
	_check(renderer.get_unit_info(id).position.is_equal_approx(SimulationManager.get_unit_position(id)), "motion-only metadata has current authoritative position")
	SimulationManager.submit_command("hold_position", {"player_id": 1, "unit_ids": [id]})
	await _ticks(2)
	_check(renderer.get_unit_info(id).get("behavior") == "hold_position", "hold state projection")
	var position: Vector3 = SimulationManager.get_unit_position(id)
	SimulationManager.debug_spawn_unit("villager", 2, position + Vector3(0.5, 0, 0))
	SelectionManager.select_single(id)
	SimulationManager.submit_command("stop", {"player_id": 1, "unit_ids": [id]})
	await _ticks(5)
	var info: Dictionary = renderer.get_unit_info(id)
	_check(int(info["current_hp"]) < int(info["max_hp"]), "updated health metadata")
	_check(renderer._overlays[id].get_node("HpBar").visible, "selected health overlay updates")
	var markers: Dictionary = renderer.minimap_units()
	_check(markers["positions"].size() == 2 and markers["players"].size() == 2, "packed minimap snapshot")
	var projection := Transform2D(Vector2(2, 1), Vector2(-1, 2), Vector2(100, 100))
	var lines: Dictionary = renderer.minimap_lines(projection, 64, 1.6)
	var line_counts: Dictionary = {}
	for index in markers.positions.size():
		var player: int = markers.players[index]
		var slot: int = line_counts.get(player, 0)
		var pos: Vector3 = markers.positions[index]
		var points: PackedVector2Array = lines[player]
		_check(((points[slot] + points[slot + 1]) * 0.5).is_equal_approx(projection * Vector2(pos.x, pos.z)), "batched minimap matches interpolated world position")
		_check(is_equal_approx(points[slot].distance_to(points[slot + 1]), 3.2), "minimap dot size")
		line_counts[player] = slot + 2
	_check(renderer.minimap_lines(projection, 0.01, 1.6).is_empty(), "minimap clips units outside map")
	var actions = preload("res://ui/hud/ActionBar.gd").new()
	add_child(actions)
	actions.bind(self, renderer)
	actions.refresh()
	var stances: MenuButton
	for child in actions._grid.get_children():
		if child is MenuButton:
			stances = child
	_check(stances != null and stances.get_popup().item_count == 4, "four localized combat stances are available")
	if stances != null:
		stances.get_popup().id_pressed.emit(1)
		await _ticks(2)
		_check(renderer.get_unit_info(id).get("combat_stance") == "defensive", "stance menu reaches simulation and metadata")
	actions.queue_free()
	SimulationManager.initialize_game({"debug_units_per_player": 0})
	_check(renderer.unit_count() == 0 and renderer.get_unit_info(id).is_empty(), "new match clears presentation cache")
	var queue = preload("res://ui/hud/ConstructionQueueUI.gd").new()
	add_child(queue)
	var progress_ref: WeakRef = weakref(queue._progress)
	queue.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	_check(progress_ref.get_ref() == null, "unused production progress bar is freed with HUD")
	var panel = preload("res://ui/hud/SelectionPanel.gd").new()
	add_child(panel)
	var selected: Array = [{"unit_id": 1, "unit_type": "villager", "current_hp": 25, "max_hp": 25},
		{"unit_id": 2, "unit_type": "villager", "current_hp": 25, "max_hp": 25}]
	panel.show_units(selected)
	var row_id: int = panel._multi.get_child(0).get_instance_id()
	for i in 20:
		selected[0].current_hp = 24 - i
		panel.show_units(selected)
	_check(panel._multi.get_child(0).get_instance_id() == row_id, "selected worker UI retains controls while state changes")
	_check(panel._multi_rows.villager.bar.value < 1.0, "retained selection UI updates health")
	selected.remove_at(0)
	panel.show_units(selected)
	_check(panel._multi.get_child_count() == 1 and panel._multi.get_child(0).get_instance_id() != row_id, "selection membership change rebuilds correct focus target")
	panel.queue_free()
	print("PRESENTATION_CHECK " + ("FAIL" if _failed else "PASS"))
	get_tree().quit(1 if _failed else 0)

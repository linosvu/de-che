extends Node

var _failed := false
var _checked := 0


func _check(ok: bool, message: String) -> void:
	if not ok:
		_failed = true
		push_error("SPAWN_GROUNDING_CHECK FAIL: " + message)


func _check_ground(renderer: Node, label: String) -> void:
	for id in SimulationManager.get_all_unit_ids():
		var position: Vector3 = SimulationManager.get_unit_position(id)
		_check(is_zero_approx(position.y), label + " authoritative spawn height id=%s y=%s" % [id, position.y])
		_check(is_zero_approx(renderer.get_visual_position(id).y), label + " interpolated height id=%s" % id)
		var slot: Dictionary = renderer._slots[id]
		var batch: Dictionary = renderer._batches[slot.key]
		var transform: Transform3D = batch.mm.get_instance_transform(slot.index)
		var unit_scale: Vector3 = renderer._scale_of[id]
		var feet_y := transform.origin.y - 0.875 * unit_scale.y
		_check(is_zero_approx(feet_y), label + " rendered feet height id=%s y=%s" % [id, feet_y])
		_checked += 1


func _ready() -> void:
	Engine.max_fps = 120
	get_viewport().set_disable_input(true)
	get_tree().create_timer(60.0).timeout.connect(func() -> void:
		printerr("SPAWN_GROUNDING_CHECK watchdog")
		get_tree().quit(2))
	for settings in [
		{"map_kind": "sample", "map_id": "skirmish"},
		{"map_kind": "random", "map_size": 256, "map_seed": 7, "players": 2},
		{"map_kind": "random", "map_size": 512, "map_seed": 11, "players": 2},
	]:
		# Configure only this process; do not overwrite the user's saved setup.
		HubFlow.launch = settings.duplicate()
		HubFlow.launch["ai_difficulty"] = ""
		HubFlow.armed = true
		SimulationManager.set_game_speed(0)
		var playground = preload("res://scenes/m2/Playground.tscn").instantiate()
		add_child(playground)
		await SimulationManager.game_initialized
		await SimulationManager.tick_completed
		SimulationManager.set_game_speed(0)
		await RenderingServer.frame_post_draw
		var renderer: Node = playground.get_node("WorldRenderer")
		_check(renderer.unit_count() > 0, "new match has units")
		_check_ground(renderer, "first frame " + str(settings))
		await get_tree().process_frame
		await RenderingServer.frame_post_draw
		_check_ground(renderer, "paused without commands")
		var id: int = SimulationManager.get_all_unit_ids()[0]
		var initial: Vector3 = SimulationManager.get_unit_position(id)
		var player: int = renderer.get_unit_info(id).player_id
		SimulationManager.set_game_speed(1)
		SimulationManager.submit_command("move", {"player_id": player, "unit_ids": [id], "destination": initial + Vector3(4, 0, 0)})
		for tick in 3:
			await SimulationManager.tick_completed
		await RenderingServer.frame_post_draw
		_check_ground(renderer, "after first command")
		SimulationManager.set_game_speed(0)
		playground.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame
	print("SPAWN_GROUNDING_CHECK " + ("FAIL" if _failed else "PASS") + " checks=%s maps=3" % _checked)
	get_tree().quit(1 if _failed else 0)

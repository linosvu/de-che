extends Node3D


func _ready() -> void:
	Engine.max_fps = 120
	SimulationManager.initialize_game({"debug_units_per_player": 0})
	var scenario: Dictionary = preload("res://scenes/benchmark/SiegeInterruptionFixture.cs").new().configure(SimulationManager)
	var town: int = scenario.town
	var army: PackedInt32Array = scenario.army
	var villagers: PackedInt32Array = scenario.villagers
	SimulationManager.submit_command("attack_move", {"player_id": 2, "unit_ids": army, "destination": Vector3.ZERO})
	var cleared_at := -1
	var hp_at_clear := 2400
	var hp := 2400
	for tick in 500:
		await SimulationManager.tick_completed
		var villagers_alive := false
		for id in villagers:
			if not $WorldRenderer.get_unit_info(id).is_empty():
				villagers_alive = true
		hp = int($WorldRenderer.get_building_info(town).get("current_hp", 0))
		if not villagers_alive and cleared_at < 0:
			cleared_at = SimulationManager.current_tick
			hp_at_clear = hp
		if cleared_at >= 0 and hp < hp_at_clear:
			var survivors := 0
			for id in army:
				if not $WorldRenderer.get_unit_info(id).is_empty():
					survivors += 1
			print("SIEGE_INTERRUPTION_CHECK PASS cleared_at=%s resumed_at=%s town_hp=%s survivors=%s" % [cleared_at, SimulationManager.current_tick, hp, survivors])
			get_tree().quit(0)
			return
	printerr("SIEGE_INTERRUPTION_CHECK FAIL cleared_at=%s town_hp=%s" % [cleared_at, hp])
	get_tree().quit(1)

extends Node3D

var failed := false
var checks := 0
var handler
var hud
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $InputRig/Camera3D

func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("PRODUCTION_SELECTION FAIL: " + message)

func ticks(count: int = 2) -> void:
	for i in count:
		await SimulationManager.tick_completed
	await get_tree().process_frame

func press(caption: String) -> void:
	for button in hud._actions._grid.get_children():
		if button is Button and button.text.get_slice("\n", 0) == caption:
			button.pressed.emit()
			return
	check(false, "missing action: " + caption)

func hotkey(action: StringName, cancel := false) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = InputMap.action_get_events(action)[0].physical_keycode
	event.pressed = true
	event.shift_pressed = cancel
	handler._unhandled_input(event)

func _ready() -> void:
	get_tree().create_timer(50.0, true, false, true).timeout.connect(func(): get_tree().quit(2))
	Engine.max_fps = 144
	get_viewport().set_disable_input(true)
	$InputRig.set_process(false)
	SimulationManager.initialize_game({"debug_units_per_player": 0})
	preload("res://scenes/benchmark/WorkerGameplayFixture.cs").new().configure(SimulationManager)
	var fixture = preload("res://scenes/benchmark/ProductionSelectionFixture.cs").new()
	fixture.configure(SimulationManager)
	SimulationManager.debug_set_stockpile(1, 90000, 90000, 90000, 90000)
	handler = preload("res://nodes/input/GameInputHandler.gd").new()
	handler.renderer_path = NodePath("../WorldRenderer")
	handler.camera_rig_path = NodePath("../InputRig")
	add_child(handler)
	hud = preload("res://ui/hud/HUDLayer.gd").new()
	add_child(hud)
	hud.setup(renderer, handler, $InputRig)
	handler.bind_hud(hud)
	var cases := [
		["town_center", "villager", "cmd.villager", &"game_train_villager"],
		["barracks", "militiaman", "cmd.militia", &"game_train_militia"],
		["archery_range", "archer", "cmd.archer", &"game_train_archer"],
		["stable", "scout_cavalry", "cmd.scout", &"game_train_scout"],
		["siege_workshop", "battering_ram", "cmd.ram", &"game_train_ram"],
	]
	var rows: Array = []
	for row in cases.size():
		var ids: Array[int] = []
		for column in 3:
			ids.append(SimulationManager.debug_spawn_building(cases[row][0], 1, Vector3((column - 1) * 20, 0, (row - 2) * 22)))
		rows.append(ids)
	var unfinished: int = fixture.unfinished(SimulationManager)
	var enemy: int = SimulationManager.debug_spawn_building("town_center", 2, Vector3(60, 0, 25))
	await ticks(3)
	for row in cases.size():
		var ids: Array = rows[row]
		for column in 3:
			var id: int = ids[column]
			var at: Vector3 = renderer.get_building_info(id).position
			camera.global_position = at + Vector3(5, 20, 24)
			camera.look_at(at)
			await get_tree().physics_frame
			# Open-sided models have empty space at their footprint center.
			# Find a visible roof/wall point and use the actual selection ray.
			var screen := Vector2.ZERO
			var picked := false
			for height in [1.5, 3.0, 4.5]:
				for x in [-2.0, 0.0, 2.0]:
					for z in [-2.0, 0.0, 2.0]:
						var candidate := camera.unproject_position(at + Vector3(x, height, z))
						var hit: Dictionary = renderer.pick_at_screen(camera, candidate)
						if hit.get("kind") == "building" and int(hit.get("id", -1)) == id:
							screen = candidate
							picked = true
							break
					if picked: break
				if picked: break
			check(picked, "visible selection point for %s" % id)
			handler._click_select(screen, false)
			check(hud.selected_building_id() == id, "mouse selects building %s" % id)
			press(LocaleService.t(cases[row][2]))
			await ticks()
			for index in 3:
				check(SimulationManager.debug_queue_count(ids[index]) == (1 if index <= column else 0), "button enqueues only selected building %s, inspecting %s" % [id, ids[index]])
			hotkey(cases[row][3])
			await ticks()
			check(SimulationManager.debug_queue_count(id) == 2, "hotkey uses selected building")
			hotkey(cases[row][3], true)
			await ticks()
			check(SimulationManager.debug_queue_count(id) == 1, "shift hotkey cancels selected queue")
	# Stale/foreign/unfinished targets must never redirect a UI click to a peer.
	for invalid in [999999, enemy, unfinished]:
		handler._train_at("town_center", "villager", false, invalid)
	await ticks()
	for id in rows[0]:
		check(SimulationManager.debug_queue_count(id) == 1, "invalid explicit target does not fall back")
	# Verify actual units spawn at the selected buildings, not just queue counters.
	fixture.finish_fronts(SimulationManager)
	await ticks(3)
	for row in cases.size():
		for id in rows[row]:
			var at: Vector3 = renderer.get_building_info(id).position
			var near := 0
			for unit_id in renderer.iter_unit_ids():
				var unit: Dictionary = renderer.get_unit_info(unit_id)
				if unit.get("unit_type") == cases[row][1] and unit.position.distance_to(at) < 10:
					near += 1
			check(near == 1, "one unit spawned at building %s" % id)
	# Research has the same building identity and cancellation requirement.
	var selected: int = rows[0][1]
	hud.apply_own_building(selected)
	press(LocaleService.t("research.short.wheelbarrow"))
	await ticks(3)
	for id in rows[0]:
		check(renderer.get_building_info(id).active_research == ("wheelbarrow" if id == selected else ""), "research starts only at selected building")
	handler._research("town_center", "wheelbarrow", true)
	await ticks(3)
	check(renderer.get_building_info(selected).active_research == "", "research cancellation uses selected building")
	# Global shortcut still works with no building selected.
	hud.clear_building()
	var fallback: int = renderer.find_complete_building(1, "town_center")
	hotkey(&"game_train_villager")
	await ticks()
	check(SimulationManager.debug_queue_count(fallback) == 1, "global shortcut keeps previous fallback")
	print("PRODUCTION_SELECTION_CHECK %s checks=%s types=5 buildings_per_type=3" % ["FAIL" if failed else "PASS", checks])
	get_tree().quit(1 if failed else 0)

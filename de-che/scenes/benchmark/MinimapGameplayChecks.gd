extends Node

var failed := false
var checks := 0

func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("MINIMAP_GAMEPLAY_CHECK FAIL: " + message)

func red_at(image: Image, point: Vector2) -> bool:
	for y in range(-2, 3):
		for x in range(-2, 3):
			var pixel := Vector2i(point) + Vector2i(x, y)
			if pixel.x < 0 or pixel.y < 0 or pixel.x >= image.get_width() or pixel.y >= image.get_height(): continue
			var col := image.get_pixelv(pixel)
			if col.r > 0.7 and col.g < 0.4 and col.b < 0.4: return true
	return false

func _ready() -> void:
	get_tree().create_timer(50).timeout.connect(func() -> void: get_tree().quit(2))
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1600, 1000)
	Engine.max_fps = 120
	HubFlow.armed = true
	HubFlow.launch = {"map_kind": "sample", "map_id": "skirmish", "map_size": 448, "map_seed": 7, "players": 2}
	var scene = preload("res://scenes/m2/Playground.tscn").instantiate()
	add_child(scene)
	await SimulationManager.game_initialized
	SimulationManager.set_game_speed(0)
	for i in 4: await get_tree().process_frame
	var base := Vector3(-60, 0, -60)
	for z in [-16, -8, 0, 8]:
		for x in [-16, -8, 8, 16]: SimulationManager.debug_spawn_building("house", 1, base + Vector3(x, 0, z))
	var intrusion := base + Vector3(0, 0, -8)
	for i in 100: SimulationManager.debug_spawn_unit("villager", 1, intrusion + Vector3(float(i % 5) * 0.2, 0, float(i / 5) * 0.1))
	var enemies: Array[int] = []
	for offset in [Vector3.ZERO, Vector3(3, 0, 1), Vector3(-2, 0, -3)]:
		var id: int = SimulationManager.debug_spawn_unit("militiaman", 2, intrusion + offset)
		if id > 0: enemies.append(id)
	check(enemies.size() == 3, "invaders spawn inside a dense friendly base")
	SimulationManager.set_game_speed(1)
	await SimulationManager.tick_completed
	SimulationManager.set_game_speed(0)
	var rig = scene.get_node("CameraRig")
	rig.teleport_to(intrusion)
	for i in 80: await get_tree().process_frame
	scene._hud._speed.pause_overlay().hide()
	var map = scene._hud._minimap
	map.refresh()
	await RenderingServer.frame_post_draw
	var image := get_viewport().get_texture().get_image()
	var renderer = scene.get_node("WorldRenderer")
	check(map._unit_lines.has(2), "live HUD includes enemy batch")
	check(map._building_lines.has(1), "live HUD includes friendly buildings")
	for id in enemies:
		var pos: Vector3 = renderer.get_visual_position(id)
		check(red_at(image, map.global_position + map._world_to_map(pos)), "live invader remains visible at its actual position on the small map")
	image.save_png(ProjectSettings.globalize_path("res://../docs/minimap-gameplay-redesign.png"))
	scene._hud.toggle_large_map()
	for i in 4: await get_tree().process_frame
	var large = scene._hud._large_map._map
	large.refresh()
	await RenderingServer.frame_post_draw
	var expanded := get_viewport().get_texture().get_image()
	for id in enemies:
		var pos: Vector3 = renderer.get_visual_position(id)
		check(red_at(expanded, large.global_position + large._world_to_map(pos)), "live invader remains visible on expanded map")
	expanded.save_png(ProjectSettings.globalize_path("res://../docs/minimap-expanded-redesign.png"))
	print("MINIMAP_GAMEPLAY_RESOURCE_BAKE small_usec=%d expanded_usec=%d" % [map.resource_bake_usec, large.resource_bake_usec])
	print("MINIMAP_GAMEPLAY_CHECK %s checks=%d" % ["FAIL" if failed else "PASS", checks])
	get_tree().quit(1 if failed else 0)

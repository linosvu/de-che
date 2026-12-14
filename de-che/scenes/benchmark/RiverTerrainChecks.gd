extends Node3D

var failed := false
var checks := 0
var terrain
@onready var camera: Camera3D = $Camera3D

func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("RIVER_TERRAIN_CHECK FAIL: " + message)

func capture(tag: String, focus: Vector3, distance: float) -> void:
	camera.position = focus + Vector3(0, 0.78 * distance, 0.63 * distance)
	camera.look_at(focus)
	for i in 5: await get_tree().process_frame
	await RenderingServer.frame_post_draw
	var path := ProjectSettings.globalize_path("res://../docs/river-terrain-%s.png" % tag)
	check(get_viewport().get_texture().get_image().save_png(path) == OK, "capture " + tag)

func _ready() -> void:
	get_tree().create_timer(45.0).timeout.connect(func() -> void: get_tree().quit(2))
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1600, 1000)
	Engine.max_fps = 120
	var body := StaticBody3D.new()
	body.collision_layer = 4
	add_child(body)
	var collider := CollisionShape3D.new()
	collider.name = "CollisionShape3D"
	body.add_child(collider)
	terrain = preload("res://nodes/visuals/TerrainVisual.gd").new()
	terrain.land_size = Vector2(256, 256)
	body.add_child(terrain)
	SimulationManager.initialize_game({"map_kind": "random", "map_size": 256, "players": 2, "map_seed": 7, "map_terrain": "rivers", "win_mode": "relics"})
	SimulationManager.set_game_speed(0)
	check(not terrain._surface_data.is_empty(), "surface received from simulation")
	check(collider.shape is HeightMapShape3D, "terrain collider uses actual elevations")
	check(terrain.minimap_image != null, "minimap receives terrain colors")
	var generated: Dictionary = JSON.parse_string(SimulationManager.generate_map_json(7, 256, 2, "rivers"))
	var water_point := Vector2.ZERO
	for river: Dictionary in generated.terrain.rivers:
		if bool(river.shallow):
			continue
		for p: Dictionary in river.points:
			if absf(float(p.x)) < 128 and absf(float(p.z)) < 128 and not SimulationManager.terrain_buildable(float(p.x), float(p.z)):
				water_point = Vector2(float(p.x), float(p.z))
	check(not SimulationManager.terrain_buildable(water_point.x, water_point.y), "wide river is not buildable")
	var save_path := ProjectSettings.globalize_path("res://../docs/river-terrain-test-save.json")
	check(SimulationManager.save_to_file(save_path, false) == "", "save river terrain")
	var packed: Dictionary = terrain._surface_data
	check((packed.heights as PackedFloat32Array).to_byte_array().size() > 0, "surface retains height data")
	check((packed.heights as PackedFloat32Array).size() == int(packed.resolution) * int(packed.resolution), "height field shape")
	if "--write-sample" in OS.get_cmdline_user_args():
		var draft: Dictionary = JSON.parse_string(SimulationManager.generate_map_json(7, 448, 2, "rivers"))
		draft.id = "riverlands"
		var file := FileAccess.open("res://maps/riverlands.json", FileAccess.WRITE)
		file.store_string(JSON.stringify(draft, "\t"))
		file.close()
	for i in 80: await get_tree().process_frame
	var relic_count := 0
	for marker: Dictionary in $WorldRenderer.resource_markers():
		if str(marker.get("type", "")) == "relic":
			relic_count += 1
			var pos: Vector3 = marker.pos
			check(SimulationManager.terrain_buildable(pos.x, pos.z), "relic stays on dry land")
	check(relic_count >= 9, "relic victory retains enough reachable relics")
	await capture("overview", Vector3(0, 0, 0), 355)
	await capture("ford", Vector3(0, 0, 0), 100)
	await capture("hills", Vector3(-58, 3, 20), 78)
	check(terrain.mask_rebuilds <= 3, "terrain remains cached between frames")
	SimulationManager.initialize_game({"debug_units_per_player": 0})
	check(terrain._surface_data.is_empty(), "flat/debug match clears the old river")
	check(SimulationManager.load_from_file(save_path) == "", "load river save into flat match")
	check(not terrain._surface_data.is_empty() and collider.shape is HeightMapShape3D, "load restores surface and collision")
	check(not SimulationManager.terrain_buildable(water_point.x, water_point.y), "load restores river placement restrictions")
	var setup = preload("res://ui/menus/GameSetupPanel.gd").new()
	add_child(setup)
	check(setup._terrain.item_count == 3, "setup offers rivers, hills and plains")
	setup.queue_free()
	print("RIVER_TERRAIN_CHECK %s checks=%d" % ["FAIL" if failed else "PASS", checks])
	get_tree().quit(1 if failed else 0)

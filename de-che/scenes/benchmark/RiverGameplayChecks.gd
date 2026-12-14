extends Node

var failed := false
var checks := 0

func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("RIVER_GAMEPLAY_CHECK FAIL: " + message)

func _ready() -> void:
	get_tree().create_timer(50).timeout.connect(func() -> void: get_tree().quit(2))
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1600, 900)
	Engine.max_fps = 120
	HubFlow.armed = true
	HubFlow.launch = {"map_kind": "sample", "map_id": "riverlands", "map_size": 448, "map_seed": 7, "players": 2}
	var scene = preload("res://scenes/m2/Playground.tscn").instantiate()
	add_child(scene)
	await SimulationManager.game_initialized
	SimulationManager.set_game_speed(0)
	for i in 80: await get_tree().process_frame
	var terrain = scene.get_node("NavRegion/Ground/Mesh")
	check(not terrain._surface_data.is_empty(), "sample map applies its river surface")
	var collider = scene.get_node("NavRegion/Ground/CollisionShape3D")
	check(collider.shape is HeightMapShape3D, "live game uses terrain collider")
	var point := Vector3(-0.23 * 448, 0, 0.08 * 448)
	var query := PhysicsRayQueryParameters3D.create(point + Vector3.UP * 20, point - Vector3.UP * 5, 4)
	var hit: Dictionary = scene.get_world_3d().direct_space_state.intersect_ray(query)
	check(not hit.is_empty(), "mouse ray hits the hill")
	if not hit.is_empty():
		check(absf(hit.position.y - SimulationManager.terrain_height(point.x, point.z)) < 0.15, "render picking and simulation height agree")
	var rig = scene.get_node("CameraRig")
	rig.set_process(false)
	rig.set_process_input(false)
	var camera: Camera3D = rig.camera
	camera.global_position = Vector3(0, 150, 125)
	camera.look_at(Vector3.ZERO)
	for i in 10: await get_tree().process_frame
	await RenderingServer.frame_post_draw
	var actual_point: Vector3 = point + Vector3.UP * float(SimulationManager.terrain_height(point.x, point.z))
	var screen := camera.unproject_position(actual_point)
	var picked: Vector3 = scene.get_node("GameInputHandler")._ground_point(screen)
	check(picked.distance_to(actual_point) < 0.2, "ground input follows hill collider")
	check(scene._hud._minimap._res_img != null, "minimap bakes terrain alongside resources")
	scene._hud._speed.pause_overlay().hide()
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(ProjectSettings.globalize_path("res://../docs/riverlands-gameplay.png"))
	scene.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	var editor = preload("res://scenes/tools/MapEditor.tscn").instantiate()
	add_child(editor)
	editor._load_path("res://maps/riverlands.json")
	check(editor._terrain_spec.get("style") == "rivers", "editor reads river metadata")
	check(not editor._ground._surface_data.is_empty(), "editor renders the loaded river")
	check(not editor._can_place_resource(Vector3.ZERO, "wood"), "editor cannot put a tree in the central ford")
	var draft: Dictionary = JSON.parse_string(editor._draft_json())
	check(draft.terrain.style == "rivers", "editor export preserves terrain")
	check(SimulationManager.validate_map_json(editor._draft_json()).is_empty(), "editor round trip remains a valid river map")
	for i in 10: await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(ProjectSettings.globalize_path("res://../docs/riverlands-editor.png"))
	print("RIVER_GAMEPLAY_CHECK %s checks=%d" % ["FAIL" if failed else "PASS", checks])
	get_tree().quit(1 if failed else 0)

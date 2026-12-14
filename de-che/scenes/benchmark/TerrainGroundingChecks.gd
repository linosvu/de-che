extends Node3D

var failed := false
var checks := 0

func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("TERRAIN_GROUNDING_CHECK FAIL: " + message)

func _ready() -> void:
	get_tree().create_timer(55).timeout.connect(func() -> void: get_tree().quit(2))
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1280, 800)
	Engine.max_fps = 120
	for map_size in [256, 512, 1024]:
		await _check_map(map_size)
	print("TERRAIN_GROUNDING_CHECK %s checks=%d maps=3" % ["FAIL" if failed else "PASS", checks])
	get_tree().quit(1 if failed else 0)

func _check_map(map_size: int) -> void:
	HubFlow.armed = true
	HubFlow.launch = {"map_kind": "random", "map_size": map_size, "map_seed": 7, "players": 2, "map_terrain": "rivers"}
	var scene = preload("res://scenes/m2/Playground.tscn").instantiate()
	add_child(scene)
	await SimulationManager.game_initialized
	SimulationManager.set_game_speed(0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var terrain = scene.get_node("NavRegion/Ground/Mesh")
	var renderer = scene.get_node("WorldRenderer")
	var packed: Dictionary = terrain._surface_data
	var side: int = packed.resolution
	var masks: PackedByteArray = packed.masks
	var candidates: Array[Vector3] = []
	var interval := maxi(2, side / 45)
	for z in range(1, side - 2, interval):
		for x in range(1, side - 2, interval):
			var i := (z * side + x) * 4
			if masks[i] == 0 and masks[i + 1] > 35:
				var point := Vector3(((float(x) + 0.37) / (side - 1) - 0.5) * map_size, 0,
					((float(z) + 0.61) / (side - 1) - 0.5) * map_size)
				candidates.append(point)
	check(candidates.size() >= 10, "bank coverage for map %d" % map_size)
	var workers: Array[int] = []
	for i in mini(candidates.size(), 20):
		var point: Vector3 = candidates[i * candidates.size() / mini(candidates.size(), 20)]
		var height: float = terrain.sample_height(point)
		var hit: Dictionary = scene.get_world_3d().direct_space_state.intersect_ray(
			PhysicsRayQueryParameters3D.create(point + Vector3.UP * 15, point - Vector3.UP * 5, 4))
		check(not hit.is_empty(), "bank collider exists")
		if not hit.is_empty():
			check(absf(hit.position.y - height) < 0.01, "bank collider and rendered triangles agree")
		check(absf(float(SimulationManager.terrain_height(point.x, point.z)) - height) < 0.001, "bank simulation matches visible surface")
		var kind: String = ["villager", "militiaman", "monk", "scout_cavalry"][i % 4]
		var id: int = SimulationManager.debug_spawn_unit(kind, 1, point)
		check(id >= 0, "worker spawns on bank")
		workers.append(id)
	SimulationManager.set_game_speed(1)
	for i in 3: await SimulationManager.tick_completed
	SimulationManager.set_game_speed(0)
	await RenderingServer.frame_post_draw
	for id in workers:
		var position: Vector3 = SimulationManager.get_unit_position(id)
		var visual: Vector3 = renderer.get_visual_position(id)
		check(absf(position.y - float(terrain.sample_height(position))) < 0.001, "authoritative worker stands on bank")
		check(absf(visual.y - float(terrain.sample_height(visual))) < 0.001, "interpolated worker stands on bank")
		var slot: Dictionary = renderer._slots[id]
		var batch: Dictionary = renderer._batches[slot.key]
		var transform: Transform3D = batch.mm.get_instance_transform(slot.index)
		var offset := 0.0 if bool(batch.farmer) or bool(batch.militia) else 0.875 * float(renderer._scale_of[id].y)
		check(absf(transform.origin.y - offset - float(terrain.sample_height(transform.origin))) < 0.001, "actual multimesh feet stay on terrain")
	# Interpolating endpoints directly would cut through the top of this hill.
	var buffer = preload("res://nodes/UnitRenderBuffer.cs").new()
	buffer.configure(0.0, false)
	buffer.bind_ground(SimulationManager)
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = CapsuleMesh.new()
	mm.instance_count = 1
	var radius := clampf(float(map_size) * 0.115, 22, 110) * 1.1
	var a := Vector3(-0.23 * map_size - radius, 0, 0.08 * map_size)
	var b := Vector3(-0.23 * map_size + radius, 0, 0.08 * map_size)
	a.y = terrain.sample_height(a)
	b.y = terrain.sample_height(b)
	buffer.set_target(0, a, 0, Vector3.ONE, true)
	buffer.begin_tick(1)
	buffer.set_target(0, b, 0, Vector3.ONE, false)
	for fraction in [0.0, 0.25, 0.5, 0.75, 1.0]:
		var p: Vector3 = buffer.sample_position(0, fraction)
		check(absf(p.y - float(terrain.sample_height(p))) < 0.001, "render interpolation follows hill instead of cutting through it")
		buffer.render(mm, 1, fraction)
		var pose := mm.get_instance_transform(0)
		check(absf(pose.origin.y - float(terrain.sample_height(pose.origin))) < 0.001, "hill multimesh transform matches sampling")
	if map_size == 256 and not workers.is_empty():
		var rig = scene.get_node("CameraRig")
		rig.set_process(false)
		var focus: Vector3 = renderer.get_visual_position(workers[mini(8, workers.size() - 1)])
		rig.camera.global_position = focus + Vector3(0, 15, 12)
		rig.camera.look_at(focus)
		scene._hud._speed.pause_overlay().hide()
		for i in 10: await get_tree().process_frame
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_png(ProjectSettings.globalize_path("res://../docs/terrain-grounding-fixed.png"))
	scene.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

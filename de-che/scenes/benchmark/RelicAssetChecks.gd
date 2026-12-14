extends Node3D

var failed := false
var checks := 0
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $Camera3D

func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("RELIC_CHECK FAIL: " + message)

func ticks(count: int = 2) -> void:
	for i in count:
		await SimulationManager.tick_completed
	await get_tree().process_frame
	await get_tree().process_frame

func batch_for(id: int) -> Dictionary:
	return renderer._res_batches[renderer._res_slots[id].key]

func _ready() -> void:
	get_tree().create_timer(45.0, true, false, true).timeout.connect(func(): get_tree().quit(2))
	Engine.max_fps = 144
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1400, 1000)
	get_viewport().set_disable_input(true)
	var ground := preload("res://nodes/visuals/TerrainVisual.gd").new()
	ground.land_size = Vector2(96, 96)
	add_child(ground)
	SimulationManager.initialize_game({"debug_units_per_player": 0})
	preload("res://scenes/benchmark/WorkerGameplayFixture.cs").new().configure(SimulationManager)
	var fixture = preload("res://scenes/benchmark/RelicAssetFixture.cs").new()
	var ids: Array[int] = []
	for pos in [Vector3(0,0,0), Vector3(2.4,0,.4), Vector3(-2.4,0,.4)]:
		ids.append(SimulationManager.debug_spawn_resource("relic", pos, 1, 1, 1))
	await ticks(3)
	var catalog = renderer._static_catalog
	for lod in 3:
		var mesh: Mesh = catalog.relic_meshes[lod]
		check(mesh.get_surface_count() == 1, "one surface per LOD")
		var arrays := mesh.surface_get_arrays(0)
		check(arrays[Mesh.ARRAY_INDEX].size()/3 == [360,192,96][lod], "triangle budget")
		check(arrays[Mesh.ARRAY_VERTEX].size() <= [756,408,216][lod], "render vertex budget")
		check(not arrays[Mesh.ARRAY_COLOR].is_empty(), "vertex palette imported")
		for color in arrays[Mesh.ARRAY_COLOR]:
			if color.a < .999:
				check(false, "palette is fully opaque")
				break
		var bounds := mesh.get_aabb()
		check(absf(bounds.position.y) < .001 and is_equal_approx(bounds.size.y,1.46), "ground pivot and height")
		check(bounds.size.x <= 1 and bounds.size.z <= 1, "compact footprint")
	var material: StandardMaterial3D = catalog.relic_material
	check(material.albedo_texture == null and material.normal_texture == null, "no textures")
	check(material.transparency == BaseMaterial3D.TRANSPARENCY_DISABLED, "opaque material")
	for id in ids:
		var batch := batch_for(id)
		var slot: Dictionary = renderer._res_slots[id]
		var transform: Transform3D = batch.crown_mm.get_instance_transform(slot.index)
		check(batch.relic and batch.trunk_mm == null, "single MultiMesh part")
		check(batch.crown_mmi.material_override == material, "shared relic material")
		check(transform.origin == renderer.get_resource_position(id), "no floating sphere offset")
		check(is_equal_approx(transform.basis.determinant(),1), "amount=1 retains full size")
	var lods: Array[int] = []
	for distance in [8.0, 24.0, 150.0]:
		camera.position = Vector3(0,sin(deg_to_rad(50))*distance,cos(deg_to_rad(50))*distance)
		camera.look_at(Vector3(0,.5,0))
		await get_tree().process_frame
		renderer._update_static_lods()
		lods.append(batch_for(ids[0]).lod)
	check(lods == [0,1,2], "near/mid/far LODs: %s" % [lods])
	camera.position = Vector3(3.5,4.5,6)
	camera.look_at(Vector3(0,.6,0))
	renderer._update_static_lods()
	await get_tree().process_frame
	var hit: Dictionary = renderer.pick_at_screen(camera,camera.unproject_position(Vector3(0,.55,0)))
	check(hit.get("kind") == "resource" and int(hit.get("id",-1)) == ids[0], "triangle picking matches relic")
	renderer.mark_resource(ids[0])
	check(renderer._res_mark_ring.visible, "relic selection ring")
	renderer.clear_mark()
	# Capture the actual renderer before adding the isolated gameplay fixture.
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="):
			get_viewport().get_texture().get_image().save_png(arg.substr(10))
	var target: int = SimulationManager.debug_spawn_resource("relic",Vector3(12,0,0),1,1,1)
	var monk: int = SimulationManager.debug_spawn_unit("monk",1,Vector3(12,0,3))
	SimulationManager.debug_spawn_building("monastery",1,Vector3(22,0,0))
	await ticks(3)
	renderer.mark_resource(target)
	SimulationManager.submit_command("gather", {"player_id":1,"unit_ids":[monk],"resource_id":target})
	Engine.time_scale = 4.0
	for i in 400:
		await ticks(1)
		if fixture.held(SimulationManager) >= 1:
			break
	check(fixture.held(SimulationManager) == 1, "pickup and monastery deposit")
	check(not renderer._res_slots.has(target) and renderer.get_resource_info(target).is_empty(), "picked relic removed")
	check(renderer._marked_id != target and not renderer._res_mark_ring.visible, "pickup clears selection")
	check(renderer.stump_render_count() == 0 and renderer.depleted_berry_render_count() == 0, "no decorative residue after pickup")
	var carrier: int = fixture.drop_on_death(SimulationManager)
	await ticks(12)
	check(renderer.get_unit_info(carrier).is_empty(), "carrier killed through combat")
	var dropped := -1
	for id in renderer._res_slots:
		if id not in ids and id != target and renderer.get_resource_info(id).get("type") == "relic":
			dropped = id
	check(dropped > 0, "death spawns relic on ground")
	if dropped > 0:
		check(batch_for(dropped).relic, "dropped relic uses new model")
		var slot: Dictionary = renderer._res_slots[dropped]
		var transform: Transform3D = batch_for(dropped).crown_mm.get_instance_transform(slot.index)
		check(transform.origin == renderer.get_resource_position(dropped), "dropped relic grounded")
	Engine.time_scale = 1.0
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	check(renderer._res_slots.is_empty() and renderer._res_batches.is_empty(), "reset clears relic batches")
	print("RELIC_CHECK %s checks=%s lods=%s held=1 death_drop=%s" % ["FAIL" if failed else "PASS",checks,lods,dropped>0])
	get_tree().quit(1 if failed else 0)

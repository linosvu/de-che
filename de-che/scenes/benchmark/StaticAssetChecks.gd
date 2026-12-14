extends Node3D
## Real renderer checks: ownership, LOD, picking, batching, exhaustion and reset.
var _failed := false
@onready var renderer = $WorldRenderer

func _check(ok: bool, message: String) -> void:
	if not ok:
		_failed = true
		push_error("STATIC_ASSET_CHECK FAIL: "+message)

func _ticks(count: int) -> void:
	for tick in count: await SimulationManager.tick_completed

func _lod_camera(distance: float) -> void:
	$Camera3D.position = Vector3(0,sin(deg_to_rad(50))*distance,cos(deg_to_rad(50))*distance)
	$Camera3D.look_at(Vector3.ZERO)
	await get_tree().process_frame
	renderer._update_static_lods()

func _ready() -> void:
	if DisplayServer.get_name() == "headless":
		get_tree().quit(2)
		return
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1920,1080)
	Engine.max_fps = 144
	get_viewport().set_disable_input(true)
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(100,100)
	ground.mesh = plane
	var ground_mat := StandardMaterial3D.new()
	ground_mat.albedo_color = Color(.29,.34,.25)
	ground.material_override = ground_mat
	add_child(ground)
	await _lod_camera(45)
	SimulationManager.initialize_game({"debug_units_per_player":0})
	var blue: int = SimulationManager.debug_spawn_building("town_center",1,Vector3(-8,0,0))
	var red: int = SimulationManager.debug_spawn_building("town_center",2,Vector3(8,0,0))
	var trees: Array[int] = []
	for i in 12: trees.append(SimulationManager.debug_spawn_resource("wood",Vector3((i%4-1.5)*3.2,0,-10-int(i/4)*3.0),125,1,1))
	var gold: int = SimulationManager.debug_spawn_resource("gold",Vector3(16,0,-8),500,4,4)
	await _ticks(3)
	await get_tree().process_frame
	await get_tree().process_frame
	renderer._update_static_lods()
	var catalog = renderer._static_catalog
	for lod in 3:
		_check(catalog.town_meshes[lod].get_surface_count()==1 and catalog.pine_meshes[lod].get_surface_count()==1,"one surface per mesh")
		var town_triangles: int = catalog.town_meshes[lod].surface_get_arrays(0)[Mesh.ARRAY_INDEX].size()/3
		var tree_triangles: int = catalog.pine_meshes[lod].surface_get_arrays(0)[Mesh.ARRAY_INDEX].size()/3
		_check(town_triangles == [7996,1996,596][lod] and tree_triangles == [998,300,80][lod],"authored LOD budgets")
		for player in renderer.TEAM_COLORS:
			var mat: ShaderMaterial = catalog.town_material(player,renderer.TEAM_COLORS[player],lod)
			_check(mat.get_shader_parameter("team_color")==renderer.TEAM_COLORS[player],"owner colors through all LODs")
			_check(mat.get_shader_parameter("team_mask_texture")==catalog.TEAM_MASKS[lod],"matching mask per LOD")
		_check(catalog.pine_materials[lod].albedo_texture!=null and catalog.pine_materials[lod].normal_texture!=null,"tree albedo+normal retained")
	_check(catalog.stump_material.vertex_color_use_as_albedo,"stump uses its baked vertex palette")
	var root: Node3D = renderer._buildings[blue]
	var body: MeshInstance3D = root.get_node("Body")
	_check(root.get_meta("static_town") and body.material_override is ShaderMaterial,"town replaces placeholder")
	_check(body.position.is_zero_approx() and is_equal_approx(root.get_node("PickArea").get_child(0).shape.size.y,8.0),"grounded visual and primitive pick shape")
	_check(root.get_node("NavBody").get_child(0).shape is BoxShape3D,"navigation stays a primitive")
	_check(body.material_override != renderer._buildings[red].get_node("Body").material_override,"independent owner materials")
	_check(renderer.resource_render_count()==13,"all resources uploaded")
	var slot: Dictionary = renderer._res_slots[trees[0]]
	var batch: Dictionary = renderer._res_batches[slot.key]
	_check(batch.tree and batch.trunk_mm==null,"one MultiMesh per tree sector; no separate trunk")
	_check(not renderer._res_batches[renderer._res_slots[gold].key].tree,"gold fallback retained")
	var transform: Transform3D = batch.crown_mm.get_instance_transform(slot.index)
	_check(transform.origin.is_equal_approx(renderer._resources[trees[0]].position),"tree base grounded")
	_check(renderer.pick_nearest_resource($Camera3D,$Camera3D.unproject_position(transform.origin+Vector3.UP*2.5))>0,"canopy picking")
	# Build and damage appearance should not lift the base or shrink a completed building.
	var info: Dictionary = renderer.get_building_info(blue)
	var building: Dictionary = info.duplicate(true)
	building.current_hp = 1200
	building.status = "under_construction"
	renderer._apply_building(root,building)
	_check(body.position.is_zero_approx() and is_equal_approx(body.scale.y,.5),"construction grows from ground")
	building.status = "complete"
	renderer._apply_building(root,building)
	_check(body.scale.is_equal_approx(Vector3.ONE) and float(body.get_instance_shader_parameter("damage_amount"))>.4,"damaged town remains full height")
	building.current_hp = 2400
	renderer._apply_building(root,building)
	# Live physics ray selection of the taller town center.
	await get_tree().physics_frame
	var query := PhysicsRayQueryParameters3D.create(Vector3(-8,16,0),Vector3(-8,0,0),2)
	query.collide_with_areas = true
	query.collide_with_bodies = false
	var hit := get_world_3d().direct_space_state.intersect_ray(query)
	_check(not hit.is_empty() and int(hit.collider.get_meta("building_id"))==blue,"building selection ray")
	for distance in [22.,85.,250.]:
		await _lod_camera(distance)
		print("STATIC_LOD distance=%s town=%s tree=%s" % [distance,root.get_meta("visual_lod"),batch.lod])
	_check(int(root.get_meta("visual_lod"))==2 and int(batch.lod)==2,"far camera selects lowest LODs")
	# Exhaust via the actual worker simulation, retaining a non-selectable stump.
	await _lod_camera(45)
	var cut: int = SimulationManager.debug_spawn_resource("wood",Vector3(0,0,8),1,1,1)
	var worker: int = SimulationManager.debug_spawn_unit("villager",1,Vector3(0,0,7))
	SimulationManager.submit_command("gather",{"player_id":1,"unit_ids":[worker],"resource_id":cut})
	# A base villager now gathers one wood per second (20 ticks).
	for tick in 40:
		await _ticks(1)
		if not renderer._resources.has(cut) and renderer.stump_render_count()==1: break
	_check(not renderer._resources.has(cut) and renderer.stump_render_count()==1,"exhausted tree becomes one stump")
	_check(renderer.resource_render_count()==13,"swap removal retains other resource slots")
	for id in trees:
		var live_slot: Dictionary = renderer._res_slots[id]
		var live_batch: Dictionary = renderer._res_batches[live_slot.key]
		_check(int(live_slot.index)<int(live_batch.count) and int(live_batch.ids[live_slot.index])==id,"resource swap indexes")
	# Capture the actual renderer and selected unit, not standalone GLB nodes.
	SelectionManager.select_single(worker)
	await _ticks(1)
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="): get_viewport().get_texture().get_image().save_png(arg.substr(10))
	# The visual replacement must keep the existing production exit navigable.
	SimulationManager.debug_set_stockpile(1,1000,1000,1000,1000)
	Engine.time_scale = 4.0
	SimulationManager.submit_command("produce_unit",{"player_id":1,"building_id":blue,"unit_type":"villager"})
	await _ticks(510)
	var trained := false
	for id in renderer.unit_ids():
		if id == worker: continue
		var unit: Dictionary = renderer.get_unit_info(id)
		if unit.get("unit_type") == "villager" and unit.get("player_id") == 1:
			trained = true
			var p: Vector3 = SimulationManager.get_unit_position(id)
			_check(p.z >= 4.4,"trained villager spawns outside town collision footprint")
	_check(trained,"town center can still train a villager")
	Engine.time_scale = 1.0
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	_check(renderer.stump_render_count()==0 and renderer.resource_render_count()==0 and renderer._buildings.is_empty(),"match reset clears static batches and stumps")
	print("STATIC_ASSET_CHECK "+("FAIL" if _failed else "PASS"))
	get_tree().quit(1 if _failed else 0)

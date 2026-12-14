extends Node3D
## Validate imported ore masks, real renderer LOD/picking and mining/deposit.
var failed := false
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $Camera3D

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error("MINERAL_CHECK FAIL: " + message)

func ticks(count: int) -> void:
	for i in count: await SimulationManager.tick_completed
	await get_tree().process_frame
	await get_tree().process_frame

func batch_for(id: int) -> Dictionary:
	return renderer._res_batches[renderer._res_slots[id].key]

func _ready() -> void:
	get_tree().create_timer(45).timeout.connect(func(): get_tree().quit(2))
	Engine.max_fps = 144
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1920,1080)
	get_viewport().set_disable_input(true)
	SimulationManager.initialize_game({"debug_units_per_player":0})
	preload("res://scenes/benchmark/FarmerPacingFixture.cs").new().configure(SimulationManager)
	SimulationManager.debug_set_stockpile(1,0,0,0,0)
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(80,80)
	ground.mesh = plane
	var material := StandardMaterial3D.new()
	material.albedo_color = Color(.29,.34,.25)
	ground.material_override = material
	add_child(ground)
	var ids: Array[int] = []
	for i in 8:
		ids.append(SimulationManager.debug_spawn_resource("stone" if i%2==0 else "gold",Vector3((i%4-1.5)*6,0,-6-int(i/4)*6),125,4,4))
	await ticks(3)
	var catalog = renderer._static_catalog
	for lod in 3:
		var mesh: Mesh = catalog.mineral_meshes[lod]
		var arrays := mesh.surface_get_arrays(0)
		check(mesh.get_surface_count()==1,"single shared surface")
		check(arrays[Mesh.ARRAY_INDEX].size()/3==[194,86,44][lod],"manual triangle budget")
		var colors: PackedColorArray = arrays[Mesh.ARRAY_COLOR]
		var has_ore := false
		var has_rock := false
		for color in colors:
			has_ore = has_ore or color.a>.9
			has_rock = has_rock or color.a<.1
		check(has_ore and has_rock,"ore mask preserved")
		check(absf(mesh.get_aabb().position.y)<.01,"ground pivot")
	for kind in ["stone","gold"]:
		check(catalog.mineral_materials[kind].next_pass==catalog.OCCLUDER_PASS,"unit occlusion pass retained")
		check(float(catalog.mineral_materials[kind].get_shader_parameter("gold_amount"))==(1.0 if kind=="gold" else 0.0),"ore palette")
	for id in ids:
		var batch := batch_for(id)
		var transform: Transform3D = batch.crown_mm.get_instance_transform(renderer._res_slots[id].index)
		check(batch.mineral and batch.trunk_mm==null,"sector batch uses one mesh")
		check(transform.origin.is_equal_approx(renderer.get_resource_position(id)),"no prototype height offset")
		check(transform.basis.get_scale().is_equal_approx(Vector3.ONE),"full authored size at 125 resource amount")
	var states: Array[int] = []
	for distance in [25.0,90.0,300.0]:
		camera.position = Vector3(0,sin(deg_to_rad(50))*distance,cos(deg_to_rad(50))*distance)
		camera.look_at(Vector3(0,0,-8))
		await get_tree().process_frame
		renderer._update_static_lods()
		states.append(int(batch_for(ids[0]).lod))
	check(states==[0,1,2],"near/mid/far mineral LODs: %s" % [states])
	# Issue real mouse-ray orders for both mine types, then verify exact yield.
	var rig := preload("res://nodes/camera/CameraController.gd").new()
	rig.name = "MineralInputRig"
	var input_camera := Camera3D.new()
	input_camera.name = "Camera3D"
	rig.add_child(input_camera)
	add_child(rig)
	rig.set_process(false)
	input_camera.current = true
	var handler := preload("res://nodes/input/GameInputHandler.gd").new()
	handler.renderer_path = NodePath("../WorldRenderer")
	handler.camera_rig_path = NodePath("../MineralInputRig")
	add_child(handler)
	SimulationManager.debug_spawn_building("mining_camp",1,Vector3(15,0,5))
	for kind in ["stone","gold"]:
		var pos := Vector3(4,0,5) if kind=="stone" else Vector3(-4,0,5)
		var target: int = SimulationManager.debug_spawn_resource(kind,pos,6,4,4)
		var worker: int = SimulationManager.debug_spawn_unit("villager",1,pos+Vector3(0,0,5))
		await ticks(3)
		input_camera.position = pos+Vector3(1,12,18)
		input_camera.look_at(pos+Vector3.UP)
		renderer._update_static_lods()
		await get_tree().process_frame
		var screen := input_camera.unproject_position(pos+Vector3(0,1.5,0))
		var hit: Dictionary = renderer.pick_at_screen(input_camera,screen)
		check(hit.get("kind","")=="resource" and int(hit.get("id",-1))==target,"mine mesh ray picking " + kind)
		SelectionManager.select_single(worker)
		handler._command_at(screen)
		await ticks(2)
		check(renderer._marked_id==target,"right click mine " + kind)
		for i in 300:
			await ticks(1)
			if SimulationManager.debug_stockpile_amount(1,kind)>=6: break
		check(SimulationManager.debug_stockpile_amount(1,kind)==6,"exact mined/deposited yield " + kind)
		check(not renderer._res_slots.has(target),"exhausted mine removed " + kind)
	for id in ids:
		check(batch_for(id).ids[renderer._res_slots[id].index]==id,"slot swap integrity")
	SimulationManager.set_game_speed(0)
	input_camera.position = Vector3(20,25,30)
	input_camera.look_at(Vector3(0,0,-5))
	renderer._update_static_lods()
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="): get_viewport().get_texture().get_image().save_png(arg.substr(10))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	check(renderer.resource_render_count()==0,"match reset clears mineral batches")
	print("MINERAL_CHECK %s lods=%s stone_deposited=6 gold_deposited=6" % ["FAIL" if failed else "PASS",states])
	get_tree().quit(1 if failed else 0)

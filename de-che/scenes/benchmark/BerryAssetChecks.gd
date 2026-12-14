extends Node3D
## Actual renderer + command input + gathering/depletion, without per-bush Nodes.
var failed := false
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $Camera3D

func check(ok: bool, message: String) -> void:
	if not ok:
		failed=true
		push_error("BERRY_CHECK FAIL: "+message)

func ticks(count: int) -> void:
	for i in count: await SimulationManager.tick_completed
	await get_tree().process_frame
	await get_tree().process_frame

func batch_for(id: int) -> Dictionary:
	return renderer._res_batches[renderer._res_slots[id].key]

func _ready() -> void:
	if DisplayServer.get_name()=="headless":
		get_tree().quit(2)
		return
	Engine.max_fps=144
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size=Vector2i(1920,1080)
	get_viewport().set_disable_input(true)
	get_tree().create_timer(40).timeout.connect(func(): get_tree().quit(2))
	LocaleService.set_locale("vi")
	check(LocaleService.t("resource.food")=="Bụi dâu","Vietnamese food resource name")
	check(not LocaleService.t("coach.step.order").contains("hươu"),"tutorial no longer points to deer")
	SimulationManager.initialize_game({"debug_units_per_player":0})
	preload("res://scenes/benchmark/FarmerPacingFixture.cs").new().configure(SimulationManager)
	SimulationManager.debug_set_stockpile(1,0,0,0,0)
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size=Vector2(50,50)
	ground.mesh=plane
	var material := StandardMaterial3D.new()
	material.albedo_color=Color(.29,.34,.25)
	ground.material_override=material
	add_child(ground)
	var ids: Array[int]=[]
	for i in 8: ids.append(SimulationManager.debug_spawn_resource("food",Vector3((i%4-1.5)*2,0,-2-int(i/4)*2),125,1,1))
	SimulationManager.debug_spawn_resource("food",Vector3(5,0,-2),0,1,1)
	await ticks(3)
	var catalog=renderer._static_catalog
	for lod in 3:
		for pair in [[catalog.berry_meshes[lod],[320,148,78][lod]],[catalog.berry_depleted_meshes[lod],[100,60,30][lod]]]:
			var mesh: Mesh=pair[0]
			check(mesh.get_surface_count()==1,"one surface per berry LOD")
			var arrays:=mesh.surface_get_arrays(0)
			check(arrays[Mesh.ARRAY_INDEX].size()/3==pair[1],"authored triangle budget")
			check(arrays[Mesh.ARRAY_COLOR].size()==arrays[Mesh.ARRAY_VERTEX].size(),"vertex colors imported")
			check(absf(mesh.get_aabb().position.y)<.01 and mesh.get_aabb().size.y<.8,"foot origin and bush scale")
	check(catalog.berry_material.vertex_color_use_as_albedo,"green leaves and red berries use vertex color")
	for id in ids:
		var batch:=batch_for(id)
		var slot: Dictionary=renderer._res_slots[id]
		check(batch.berry and batch.trunk_mm==null,"sector MultiMesh, one draw part")
		check(batch.crown_mm.get_instance_transform(slot.index).origin.is_equal_approx(renderer.get_resource_position(id)),"no sphere offset")
		check(batch.crown_mmi.material_override==catalog.berry_material,"shared palette material")
	var states: Array[int]=[]
	for distance in [14.0,32.0,130.0]:
		camera.position=Vector3(0,sin(deg_to_rad(50))*distance,cos(deg_to_rad(50))*distance)
		camera.look_at(Vector3(0,0,-3))
		await get_tree().process_frame
		renderer._update_static_lods()
		states.append(int(batch_for(ids[0]).lod))
	check(states==[0,1,2],"berry near/mid/far LOD selection")
	# True mouse-ray input on an isolated berry, then collect/deposit real food.
	# Current gathering continues within 48wu after depletion; keep the yield
	# fixture outside that radius so the worker cannot fill cargo from art props.
	var gather_origin := Vector3(60,0,0)
	var target: int=SimulationManager.debug_spawn_resource("food",gather_origin+Vector3(5,0,3),6,1,1)
	var worker: int=SimulationManager.debug_spawn_unit("villager",1,gather_origin+Vector3(5,0,8))
	var mill: int=SimulationManager.debug_spawn_building("mill",1,gather_origin+Vector3(10,0,3))
	await ticks(3)
	var rig:=preload("res://nodes/camera/CameraController.gd").new()
	rig.name="BerryInputRig"
	var input_camera:=Camera3D.new()
	input_camera.name="Camera3D"
	rig.add_child(input_camera)
	add_child(rig)
	rig.set_process(false)
	input_camera.current=true
	input_camera.global_position=gather_origin+Vector3(4,9,14)
	input_camera.look_at(gather_origin+Vector3(4,0,1))
	var handler:=preload("res://nodes/input/GameInputHandler.gd").new()
	handler.renderer_path=NodePath("../WorldRenderer")
	handler.camera_rig_path=NodePath("../BerryInputRig")
	add_child(handler)
	await get_tree().process_frame
	var screen:=input_camera.unproject_position(gather_origin+Vector3(5,.34,3))
	var hit: Dictionary=renderer.pick_at_screen(input_camera,screen)
	check(hit.get("kind","")=="resource" and int(hit.get("id",-1))==target,"berry mesh ray picking")
	SelectionManager.select_single(worker)
	handler._command_at(screen)
	await ticks(2)
	check(renderer._marked_kind=="resource" and renderer._marked_id==target,"right click targets berry")
	var panel=preload("res://ui/hud/SelectionPanel.gd").new()
	add_child(panel)
	panel.show_resource(renderer.get_resource_info(target))
	check(panel._title.text=="Bụi dâu","selection panel uses Vietnamese name")
	panel.queue_free()
	for i in 220:
		await ticks(1)
		if SimulationManager.debug_stockpile_amount(1,"food")>=6:break
	check(SimulationManager.debug_stockpile_amount(1,"food")==6,"gather/deposit preserves food yield (deposited=%d, worker=%s)" % [SimulationManager.debug_stockpile_amount(1,"food"),SimulationManager.debug_unit_state(worker)])
	check(not renderer._resources.has(target) and renderer.depleted_berry_render_count()==1,"exhaustion leaves one berry-free bush")
	check(renderer.pick_at_screen(input_camera,screen).get("kind","")!="resource","depleted bush is not a gather target")
	for id in ids:
		var slot: Dictionary=renderer._res_slots[id]
		var batch:=batch_for(id)
		check(int(batch.ids[slot.index])==id,"resource swap indexes survive depletion")
	# Capture in the real renderer, including a farmer and depleted bush.
	var comparison: int=SimulationManager.debug_spawn_unit("villager",1,Vector3(-4,0,2))
	await ticks(2)
	# The mill's placeholder cube is only a deposit fixture, not part of this art review.
	renderer._buildings[mill].visible=false
	SimulationManager.set_game_speed(0)
	SelectionManager.select_single(comparison)
	input_camera.position=Vector3(4,9,14)
	input_camera.look_at(Vector3(1,0,-2))
	renderer._update_static_lods()
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="):get_viewport().get_texture().get_image().save_png(arg.substr(10))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	check(renderer.depleted_berry_render_count()==0 and renderer.resource_render_count()==0,"match reset frees berry batches")
	print("BERRY_CHECK %s lods=%s food_deposited=6" % ["FAIL" if failed else "PASS",states])
	get_tree().quit(1 if failed else 0)

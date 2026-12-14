extends Node3D
## Real farm renderer, input, construction, food generation and dense placement.
var failed := false
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $Camera3D

func check(ok: bool, message: String) -> void:
	if not ok:
		failed=true
		push_error("FARM_CHECK FAIL: "+message)

func ticks(count: int) -> void:
	for i in count: await SimulationManager.tick_completed
	await get_tree().process_frame
	await get_tree().process_frame

func _ready() -> void:
	get_tree().create_timer(60.0,true,false,true).timeout.connect(func():
		printerr("FARM_CHECK watchdog timeout")
		get_tree().quit(2))
	Engine.max_fps=144
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size=Vector2i(1920,1080)
	get_viewport().set_disable_input(true)
	var ground:=preload("res://nodes/visuals/TerrainVisual.gd").new()
	ground.land_size=Vector2(128,128)
	add_child(ground)
	camera.position=Vector3(12,18,24)
	camera.look_at(Vector3.ZERO)
	SimulationManager.initialize_game({"debug_units_per_player":0})
	preload("res://scenes/benchmark/WorkerGameplayFixture.cs").new().configure(SimulationManager)
	var ids: Array[int]=[]
	for i in 6: ids.append(SimulationManager.debug_spawn_building("farm",1,Vector3((i%3-1)*7,0,-int(i/3)*7)))
	SimulationManager.debug_spawn_building("mill",1,Vector3(10,0,12))
	await ticks(3)
	var catalog=renderer._static_catalog
	for lod in 3:
		var mesh: Mesh=catalog.farm_meshes[lod]
		var arrays:=mesh.surface_get_arrays(0)
		check(mesh.get_surface_count()==1,"one surface per LOD")
		check(arrays[Mesh.ARRAY_INDEX].size()/3==[392,256,48][lod],"triangle budgets")
		check(arrays[Mesh.ARRAY_VERTEX].size()<=[580,432,56][lod],"render vertex budgets")
		check(arrays[Mesh.ARRAY_COLOR].size()==arrays[Mesh.ARRAY_VERTEX].size(),"vertex palette imported")
		var soil_mask:=false
		var crop_mask:=false
		var fence_mask:=false
		for color in arrays[Mesh.ARRAY_COLOR]:
			soil_mask=soil_mask or color.a<.1
			crop_mask=crop_mask or color.a>.9
			fence_mask=fence_mask or (color.a>.4 and color.a<.6)
		check(soil_mask and crop_mask,"soil/crop construction masks preserved")
		check(fence_mask==(lod<2),"fence present near/mid and omitted far")
		var aabb:=mesh.get_aabb()
		check(aabb.position.y>=-.001 and aabb.position.y<=.03 and aabb.size.x<6 and aabb.size.z<6,"grounded inside footprint")
	check(catalog.farm_material.next_pass==null,"one-pass crop material")
	var root: Node3D=renderer._buildings[ids[0]]
	var body: MeshInstance3D=root.get_node("Body")
	check(root.get_meta("static_farm") and body.position.is_zero_approx(),"farm replaces raised placeholder")
	check(body.material_override==renderer._buildings[ids[1]].get_node("Body").material_override,"all farms share material")
	check(root.get_node("NavBody").get_child(0).shape is BoxShape3D,"one primitive gameplay collider")
	var states: Array[int]=[]
	for distance in [20.0,90.0,300.0]:
		camera.position=Vector3(0,sin(deg_to_rad(50))*distance,cos(deg_to_rad(50))*distance)
		camera.look_at(Vector3(0,0,-3))
		await get_tree().process_frame
		renderer._update_static_lods()
		states.append(int(root.get_meta("visual_lod")))
	check(states==[0,1,2],"ground-span LOD selection: %s" % [states])
	check(body.cast_shadow==GeometryInstance3D.SHADOW_CASTING_SETTING_OFF,"far shadows disabled")
	var building: Dictionary=renderer.get_building_info(ids[0]).duplicate(true)
	building.current_hp=240
	building.status="under_construction"
	building.rotation_y=PI*.5
	renderer._apply_building(root,building)
	check(body.scale.is_equal_approx(Vector3.ONE) and body.position.is_zero_approx(),"soil remains grounded during construction")
	check(is_equal_approx(float(body.get_instance_shader_parameter("building_progress")),.5),"construction drives row reveal and crop growth")
	check(is_equal_approx(root.rotation.y,PI*.5),"field rotation")
	building.status="complete"
	renderer._apply_building(root,building)
	check(body.scale.is_equal_approx(Vector3.ONE) and float(body.get_instance_shader_parameter("damage_amount"))>.4,"damage keeps crop height")
	building.current_hp=480
	building.rotation_y=0.0
	renderer._apply_building(root,building)
	# Construct through the actual command, then issue a mouse-ray harvest order.
	SimulationManager.debug_set_stockpile(1,0,1000,1000,1000)
	var worker: int=SimulationManager.debug_spawn_unit("villager",1,Vector3(0,0,7.8))
	SimulationManager.submit_command("build",{"player_id":1,"unit_ids":[worker],"building_type":"farm","position":Vector3(0,0,12)})
	Engine.time_scale=4.0
	var target: int=-1
	for i in 450:
		await ticks(1)
		for id in renderer._buildings:
			if id in ids: continue
			var info: Dictionary=renderer.get_building_info(id)
			if info.get("building_type")=="farm" and info.get("status")=="complete":target=id
		if target>0:break
	check(target>0,"villager finishes constructing farm")
	if target>0:
		for i in 80:
			await ticks(1)
			if int(renderer.get_building_info(target).get("food_remaining",250))<250:break
		check(int(renderer.get_building_info(target).get("food_remaining",250))<250,"builder starts harvesting without a gather command")
		var rig:=preload("res://nodes/camera/CameraController.gd").new()
		rig.name="FarmInputRig"
		var input_camera:=Camera3D.new()
		input_camera.name="Camera3D"
		rig.add_child(input_camera)
		add_child(rig)
		rig.set_process(false)
		input_camera.current=true
		input_camera.position=Vector3(4,12,25)
		input_camera.look_at(Vector3(0,0,12))
		var handler:=preload("res://nodes/input/GameInputHandler.gd").new()
		handler.renderer_path=NodePath("../WorldRenderer")
		handler.camera_rig_path=NodePath("../FarmInputRig")
		add_child(handler)
		await get_tree().process_frame
		var screen:=input_camera.unproject_position(Vector3(.90,.20,12))
		var hit: Dictionary=renderer.pick_at_screen(input_camera,screen)
		check(hit.get("kind","")=="building" and int(hit.get("id",-1))==target,"crop mesh picking")
		var path_hit: Dictionary=renderer.pick_at_screen(input_camera,input_camera.unproject_position(Vector3(0,.02,12)))
		check(path_hit.get("kind","")=="building" and int(path_hit.get("id",-1))==target,"path between beds remains selectable")
		SelectionManager.select_single(worker)
		handler._command_at(screen)
		await ticks(2)
		check(renderer._marked_id==target,"right click harvest targets farm")
		for i in 240:
			await ticks(1)
			if SimulationManager.debug_stockpile_amount(1,"food")>0:break
		check(SimulationManager.debug_stockpile_amount(1,"food")>0,"harvesting generates and deposits food")
		check(renderer._buildings.has(target),"harvesting keeps the field entity")
		var first_food: int=int(renderer.get_building_info(target).get("food_remaining",-1))
		check(first_food>0 and first_food<250,"harvesting reduces finite food through simulation diffs")
		for i in 1400:
			await ticks(1)
			if int(renderer.get_building_info(target).get("food_remaining",-1))==0 and int(renderer.get_unit_info(worker).get("carried_amount",-1))==0:break
		check(int(renderer.get_building_info(target).get("food_remaining",-1))==0,"field runs out")
		check(SimulationManager.debug_stockpile_amount(1,"food")==250,"last partial harvest is deposited without creating extra food")
		check(not renderer._buildings[target].get_node("Body").visible,"depleted field hides crops and fence")
		check(renderer._buildings[target].get_node("NavBody").get_child(0).disabled,"depleted field disables its navigation collider")
		check(SimulationManager.is_placement_valid(Vector3(0,0,12),"farm",1),"depleted plot accepts a new field")
		check(SimulationManager.is_placement_valid(Vector3(0,0,12),"house",1),"depleted plot accepts another building")
		check(not handler._can_gather_farm(target),"depleted field rejects right-click harvesting")
		var panel:=preload("res://ui/hud/SelectionPanel.gd").new()
		add_child(panel)
		panel.show_building(renderer.get_building_info(target))
		check(panel._detail.text.contains("0 / 250") and panel._detail.text.contains(LocaleService.t("hud.farm_depleted")),"selection panel shows remaining food and depletion")
		panel.queue_free()
		SimulationManager.submit_command("build",{"player_id":1,"unit_ids":[worker],"building_type":"farm","position":Vector3(0,0,12)})
		await ticks(2)
		check(not renderer._buildings.has(target),"new foundation removes the depleted field from the renderer")
		for i in 450:
			await ticks(1)
			if SimulationManager.debug_stockpile_amount(1,"food")>250:break
		check(SimulationManager.debug_stockpile_amount(1,"food")>250,"replacement field is built and harvested automatically")
		camera.current=true
	Engine.time_scale=1.0
	SimulationManager.set_game_speed(0)
	renderer.clear_mark()
	camera.position=Vector3(14,20,26)
	camera.look_at(Vector3(0,0,-1))
	renderer._update_static_lods()
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="):get_viewport().get_texture().get_image().save_png(arg.substr(10))
	# Show distinct construction stages using the same real shader/material and terrain.
	for i in 4:
		var stage: Dictionary=renderer.get_building_info(ids[i]).duplicate(true)
		stage.current_hp=int([.14,.38,.68,1.0][i]*480)
		stage.status="complete" if i==3 else "under_construction"
		renderer._apply_building(renderer._buildings[ids[i]],stage)
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--construction-capture="):get_viewport().get_texture().get_image().save_png(arg.get_slice("=",1))
	# Show the full food range with the actual shared material and each LOD.
	for i in 6:
		var stage: Dictionary=renderer.get_building_info(ids[i]).duplicate(true)
		stage.current_hp=480
		stage.status="complete"
		stage.food_capacity=250
		stage.food_remaining=[250,188,125,63,13,0][i]
		var field: Node3D=renderer._buildings[ids[i]]
		renderer._apply_building(field,stage)
		var crop_body: MeshInstance3D=field.get_node("Body")
		check(is_equal_approx(float(crop_body.get_instance_shader_parameter("food_ratio")),float(stage.food_remaining)/250.0),"food ratio reaches shader independently for each field")
		check(crop_body.visible==(i<5),"only empty fields hide their mesh")
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--depletion-capture="):get_viewport().get_texture().get_image().save_png(arg.get_slice("=",1))
	var deposited: int=SimulationManager.debug_stockpile_amount(1,"food")
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	check(renderer._buildings.is_empty(),"reset frees farm nodes")
	print("FARM_CHECK %s lods=%s constructed=%s food_deposited=%s" % ["FAIL" if failed else "PASS",states,target>0,deposited])
	get_tree().quit(1 if failed else 0)

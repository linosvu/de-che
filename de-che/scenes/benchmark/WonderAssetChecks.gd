extends Node3D
var failed := false
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $Camera3D

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error("WONDER_GAME_CHECK FAIL: "+message)

func ticks(count: int) -> void:
	for i in range(count): await SimulationManager.tick_completed
	await get_tree().process_frame

func _ready() -> void:
	get_tree().create_timer(60.0,true,false,true).timeout.connect(func():get_tree().quit(2))
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1600,1000)
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(90,90)
	ground.mesh = plane
	ground.position.y = -.02
	var ground_mat := StandardMaterial3D.new()
	ground_mat.albedo_color = Color(.27,.31,.20)
	ground.material_override = ground_mat
	add_child(ground)
	camera.position = Vector3(20,24,34)
	camera.look_at(Vector3(0,3,0))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	preload("res://scenes/benchmark/FarmerPacingFixture.cs").new().configure(SimulationManager)
	preload("res://scenes/benchmark/ImperialAssetFixture.cs").new().configure(SimulationManager)
	var blue: int = SimulationManager.debug_spawn_building("wonder",1,Vector3(-8,0,-5))
	var red: int = SimulationManager.debug_spawn_building("wonder",2,Vector3(8,0,-5))
	var blue2: int = SimulationManager.debug_spawn_building("wonder",1,Vector3(-8,0,-21))
	await ticks(2)
	var catalog = renderer._static_catalog
	for lod in range(3):
		var mesh: Mesh = catalog.extra_meshes.wonder[lod]
		var arrays := mesh.surface_get_arrays(0)
		check(mesh.get_surface_count()==1,"one surface per LOD")
		check(arrays[Mesh.ARRAY_INDEX].size()/3==[2664,2152,812][lod],"authored triangle budgets")
		var aabb := mesh.get_aabb()
		check(absf(aabb.position.y)<.03 and aabb.size.x<=10 and aabb.size.z<=10,"ground pivot/footprint")
		var team := false
		var fixed_color := false
		for color in arrays[Mesh.ARRAY_COLOR]:
			team = team or color.a>.99
			fixed_color = fixed_color or color.a<.01
		check(team and fixed_color,"ownership mask preserved")
	var root: Node3D = renderer._buildings[blue]
	var body: MeshInstance3D = root.get_node("Body")
	check(root.get_meta("static_extra")=="wonder" and body.material_override is ShaderMaterial,"Wonder cube replaced")
	check(body.position.is_zero_approx(),"grounded Wonder")
	check(body.material_override==renderer._buildings[blue2].get_node("Body").material_override,"same-owner material shared")
	check(body.material_override!=renderer._buildings[red].get_node("Body").material_override,"different team palettes")
	check(body.material_override.next_pass==catalog.OCCLUDER_PASS,"occlusion pass preserved")
	check(root.get_node("NavBody").get_child(0).shape is BoxShape3D,"simple collision/navigation proxy")
	var states: Array[int] = []
	for distance in [48.0,240.0,1000.0]:
		camera.position = root.position+Vector3(0,sin(deg_to_rad(50))*distance,cos(deg_to_rad(50))*distance)
		camera.look_at(root.position)
		await get_tree().process_frame
		renderer._update_static_lods()
		states.append(int(root.get_meta("visual_lod")))
	check(states==[0,1,2],"near/middle/far Wonder LODs: %s" % [states])
	var state: Dictionary = renderer.get_building_info(blue).duplicate(true)
	state.current_hp = 2400
	state.status = "under_construction"
	state.rotation_y = PI*.5
	renderer._apply_building(root,state)
	check(is_equal_approx(body.scale.y,.5) and body.position.is_zero_approx(),"construction grows from foot")
	check(is_equal_approx(root.rotation.y,PI*.5),"rotation preserved")
	state.status = "complete"
	renderer._apply_building(root,state)
	check(body.scale.is_equal_approx(Vector3.ONE) and float(body.get_instance_shader_parameter("damage_amount"))>.4,"damage shader preserved")
	state.current_hp = 4800
	state.rotation_y = 0.0
	state.player_id = 2
	renderer._apply_building(root,state)
	check(body.material_override==catalog.house_material(2,renderer.TEAM_COLORS[2]),"owner refresh at same LOD")
	state.player_id = 1
	renderer._apply_building(root,state)
	# Real command placement on cleared land. One nearby worker completes the
	# final construction stage; age/cost/footprint rules remain the normal rules.
	var worker: int = SimulationManager.debug_spawn_unit("villager",1,Vector3(0,0,14))
	SimulationManager.debug_set_stockpile(1,1000,9000,6000,9000)
	renderer._add_stump(900001,Vector3(-1,0,7))
	renderer._add_depleted_berry(900002,Vector3(1,0,7))
	var stumps_before: int = renderer.stump_render_count()
	var berries_before: int = renderer.depleted_berry_render_count()
	SimulationManager.submit_command("build",{"player_id":1,"unit_ids":[worker],"building_type":"wonder","position":Vector3(0,0,7),"rotation":0.0})
	var placed := -1
	for i in range(15):
		await ticks(1)
		for id in renderer._buildings:
			if id not in [blue,red,blue2]: placed = id
		if placed>0: break
	check(placed>0,"Imperial villager places Wonder")
	check(SimulationManager.debug_stockpile_amount(1,"wood")==1000 and SimulationManager.debug_stockpile_amount(1,"gold")==1000 and SimulationManager.debug_stockpile_amount(1,"stone")==1000,"normal Wonder costs charged")
	check(renderer.stump_render_count()==stumps_before-1 and renderer.depleted_berry_render_count()==berries_before-1,"real construction clears old remains")
	if placed>0:
		check(renderer.get_building_info(placed).status=="under_construction","foundation shown before completion")
		preload("res://scenes/benchmark/WonderAssetFixture.cs").new().near_completion(SimulationManager,placed)
		for i in range(120):
			await ticks(1)
			if renderer.get_building_info(placed).status=="complete": break
		check(renderer.get_building_info(placed).status=="complete","builder completes Wonder")
		SimulationManager.debug_set_building_hp(placed,1)
		var attacker: int = SimulationManager.debug_spawn_unit("archer",2,Vector3(7,0,7))
		SimulationManager.submit_command("attack",{"player_id":2,"unit_ids":[attacker],"target_id":placed})
		for i in range(80):
			await ticks(1)
			if not renderer._buildings.has(placed): break
		check(not renderer._buildings.has(placed),"destroyed Wonder removed")
	SimulationManager.set_game_speed(0)
	camera.position = Vector3(21,23,34)
	camera.look_at(Vector3(0,3,-5))
	renderer._update_static_lods()
	await get_tree().process_frame
	for id in [blue,red]:
		var pos: Vector3 = renderer._buildings[id].global_position
		var hit: Dictionary = renderer.pick_at_screen(camera,camera.unproject_position(pos+Vector3.UP*4))
		check(hit.get("kind","")=="building" and int(hit.get("id",-1))==id,"real Wonder mesh picking")
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="): get_viewport().get_texture().get_image().save_png(arg.trim_prefix("--capture="))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	check(renderer._buildings.is_empty(),"reset clears Wonder instances")
	print("WONDER_GAME_CHECK %s lods=%s" % ["FAIL" if failed else "PASS",states])
	get_tree().quit(1 if failed else 0)

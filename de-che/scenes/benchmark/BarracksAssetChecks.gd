extends Node3D
## Authored assets + real renderer, owner/LOD changes and actual construction.
var failed := false
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $Camera3D

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error("BARRACKS_CHECK FAIL: " + message)

func ticks(count: int) -> void:
	for i in count: await SimulationManager.tick_completed
	await get_tree().process_frame
	await get_tree().process_frame

func _ready() -> void:
	get_tree().create_timer(60.0,true,false,true).timeout.connect(func():
		printerr("BARRACKS_CHECK watchdog timeout")
		get_tree().quit(2))
	Engine.max_fps = 144
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1920,1080)
	get_viewport().set_disable_input(true)
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(120,120)
	ground.mesh = plane
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(.29,.34,.25)
	ground.material_override = mat
	add_child(ground)
	camera.position = Vector3(12,18,24)
	camera.look_at(Vector3.ZERO)
	SimulationManager.initialize_game({"debug_units_per_player":0})
	preload("res://scenes/benchmark/WorkerGameplayFixture.cs").new().configure(SimulationManager)
	var ids: Array[int] = []
	for i in 6:
		ids.append(SimulationManager.debug_spawn_building("barracks",1+i%2,Vector3((i%3-1)*9,0,-int(i/3)*9)))
	await ticks(3)
	var catalog = renderer._static_catalog
	for lod in 3:
		var mesh: Mesh = catalog.barracks_meshes[lod]
		var arrays := mesh.surface_get_arrays(0)
		check(mesh.get_surface_count()==1,"one surface per barracks LOD")
		check(arrays[Mesh.ARRAY_INDEX].size()/3==[752,628,520][lod],"authored triangle budgets")
		check(arrays[Mesh.ARRAY_VERTEX].size()<=[1470,1242,1026][lod],"render vertex budgets")
		var aabb := mesh.get_aabb()
		check(absf(aabb.position.y)<.03 and aabb.size.x<=6 and aabb.size.z<=6,"ground pivot inside footprint")
		check(absf(aabb.end.y-3.64)<.01,"simple roof ridge height without chimney")
		var has_roof := false
		var has_wall := false
		for color in arrays[Mesh.ARRAY_COLOR]:
			has_roof = has_roof or color.a>.9
			has_wall = has_wall or color.a<.1
		check(has_roof and has_wall,"roof team mask imported")
		for player in renderer.TEAM_COLORS:
			var material: ShaderMaterial = catalog.house_material(player,renderer.TEAM_COLORS[player])
			check(material.get_shader_parameter("team_color")==renderer.TEAM_COLORS[player],"owner palette")
			check(material.next_pass==catalog.OCCLUDER_PASS,"unit occlusion pass")
	var root: Node3D = renderer._buildings[ids[0]]
	var body: MeshInstance3D = root.get_node("Body")
	check(root.get_meta("static_barracks") and body.material_override is ShaderMaterial,"real renderer replaces house cube")
	check(body.position.is_zero_approx(),"house grounded")
	check(body.material_override==renderer._buildings[ids[2]].get_node("Body").material_override,"same-owner houses share material")
	check(body.material_override!=renderer._buildings[ids[1]].get_node("Body").material_override,"different owners use distinct palettes")
	check(root.get_node("NavBody").get_child(0).shape is BoxShape3D,"primitive navigation collider")
	var states: Array[int] = []
	for distance in [25.0,100.0,300.0]:
		camera.position = Vector3(0,sin(deg_to_rad(50))*distance,cos(deg_to_rad(50))*distance)
		camera.look_at(Vector3(0,0,-3))
		await get_tree().process_frame
		renderer._update_static_lods()
		states.append(int(root.get_meta("visual_lod")))
	check(states==[0,1,2],"near/mid/far LODs: %s" % [states])
	# Check instance state survives mesh/owner/rotation changes.
	var building: Dictionary = renderer.get_building_info(ids[0]).duplicate(true)
	building.current_hp = 600
	building.status = "under_construction"
	building.rotation_y = PI*.5
	renderer._apply_building(root,building)
	check(is_equal_approx(body.scale.y,.5) and body.position.is_zero_approx(),"construction grows from ground")
	check(is_equal_approx(root.rotation.y,PI*.5),"placement rotation applied")
	building.status = "complete"
	renderer._apply_building(root,building)
	check(body.scale.is_equal_approx(Vector3.ONE) and float(body.get_instance_shader_parameter("damage_amount"))>.4,"damage darkens full-size house")
	building.current_hp = 1200
	building.player_id = 2
	renderer._apply_building(root,building)
	check(body.material_override==catalog.house_material(2,renderer.TEAM_COLORS[2]),"ownership refresh at same LOD")
	building.player_id = 1
	building.rotation_y = 0.0
	renderer._apply_building(root,building)
	# Real building command and simulation completion.
	SimulationManager.debug_set_stockpile(1,1000,1000,1000,1000)
	var worker: int = SimulationManager.debug_spawn_unit("villager",1,Vector3(0,0,9))
	SimulationManager.submit_command("build",{"player_id":1,"unit_ids":[worker],"building_type":"barracks","position":Vector3(0,0,15),"rotation_y":PI*.5})
	Engine.time_scale = 4.0
	var constructed := -1
	for i in 1200:
		await ticks(1)
		for id in renderer._buildings:
			if id in ids: continue
			var info: Dictionary = renderer.get_building_info(id)
			if info.get("building_type")=="barracks" and info.get("status")=="complete": constructed = id
		if constructed>0: break
	check(constructed>0,"villager can complete barracks through build command")
	# Production must retain gameplay population/exit behavior after visual replacement.
	SimulationManager.debug_spawn_building("house",1,Vector3(18,0,-8))
	await ticks(2)
	SimulationManager.submit_command("produce_unit",{"player_id":1,"building_id":ids[0],"unit_type":"spearman"})
	var trained := false
	for i in 650:
		await ticks(1)
		for id in renderer.unit_ids():
			var info: Dictionary = renderer.get_unit_info(id)
			if info.get("unit_type")=="spearman" and info.get("player_id")==1:
				trained = true
				var spawn: Vector3 = SimulationManager.get_unit_position(id)
				check(spawn.z>=3.0,"trained unit exits outside barracks footprint")
		if trained: break
	check(trained,"barracks trains spearman")
	Engine.time_scale = 1.0
	SimulationManager.set_game_speed(0)
	camera.position = Vector3(18,21,30)
	camera.look_at(Vector3(0,0,-2))
	renderer._update_static_lods()
	await get_tree().process_frame
	for id in ids:
		var p: Vector3 = renderer._buildings[id].global_position
		var hit: Dictionary = renderer.pick_at_screen(camera,camera.unproject_position(p+Vector3.UP*1.5))
		check(hit.get("kind","")=="building" and int(hit.get("id",-1))==id,"house mesh ray picking")
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="): get_viewport().get_texture().get_image().save_png(arg.substr(10))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	check(renderer._buildings.is_empty(),"match reset clears houses")
	print("BARRACKS_CHECK %s lods=%s constructed=%s trained=%s" % ["FAIL" if failed else "PASS",states,constructed>0,trained])
	get_tree().quit(1 if failed else 0)



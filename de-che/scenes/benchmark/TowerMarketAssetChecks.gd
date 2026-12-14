extends Node3D
var failed := false
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $Camera3D

func check(ok: bool,message: String) -> void:
	if not ok:
		failed=true
		push_error("TOWER_MARKET_CHECK FAIL: "+message)

func ticks(count: int) -> void:
	for i in count:await SimulationManager.tick_completed
	await get_tree().process_frame
	await get_tree().process_frame

func _ready() -> void:
	get_tree().create_timer(70.0,true,false,true).timeout.connect(func():get_tree().quit(2))
	Engine.max_fps=144
	get_window().size=Vector2i(1920,1080)
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_DISABLED
	get_viewport().set_disable_input(true)
	var ground:=preload("res://nodes/visuals/TerrainVisual.gd").new()
	ground.land_size=Vector2(128,128)
	add_child(ground)
	camera.position=Vector3(18,22,32)
	camera.look_at(Vector3.ZERO)
	SimulationManager.initialize_game({"debug_units_per_player":0})
	preload("res://scenes/benchmark/WorkerGameplayFixture.cs").new().configure(SimulationManager)
	preload("res://scenes/benchmark/BlacksmithAssetFixture.cs").new().configure(SimulationManager)
	var ids: Dictionary={}
	for kind in ["watch_tower","market"]:
		ids[kind]=SimulationManager.debug_spawn_building(kind,1,Vector3(-6,0,0) if kind=="watch_tower" else Vector3(5,0,0))
	await ticks(3)
	var catalog=renderer._static_catalog
	for kind: String in ids:
		var budgets: Array=[258,234,186] if kind=="watch_tower" else [812,672,436]
		var footprint:=2.0 if kind=="watch_tower" else 6.0
		for lod in 3:
			var mesh: Mesh=catalog.extra_meshes[kind][lod]
			var arrays:=mesh.surface_get_arrays(0)
			check(mesh.get_surface_count()==1,"one surface "+kind)
			check(arrays[Mesh.ARRAY_INDEX].size()/3==budgets[lod],"authored LOD budget "+kind)
			check(mesh.get_aabb().size.x<=footprint and mesh.get_aabb().size.z<=footprint,"inside footprint "+kind)
			check(absf(mesh.get_aabb().position.y)<.001,"ground pivot "+kind)
			var mask:=false
			for color in arrays[Mesh.ARRAY_COLOR]:mask=mask or color.a>.9
			check(mask,"team mask "+kind)
		var root: Node3D=renderer._buildings[ids[kind]]
		var body: MeshInstance3D=root.get_node("Body")
		check(root.get_meta("static_extra")==kind and body.material_override is ShaderMaterial,"placeholder replaced "+kind)
		var lods: Array[int]=[]
		for distance in ([38.0,140.0,430.0] if kind=="watch_tower" else [20.0,85.0,270.0]):
			camera.position=root.position+Vector3(0,sin(deg_to_rad(50))*distance,cos(deg_to_rad(50))*distance)
			camera.look_at(root.position)
			await get_tree().process_frame
			renderer._update_static_lods()
			lods.append(int(root.get_meta("visual_lod")))
		check(lods==[0,1,2],"LOD near/mid/far "+kind+str(lods))
		var payload: Dictionary=renderer.get_building_info(ids[kind]).duplicate(true)
		payload.current_hp=int(payload.max_hp)/2
		payload.status="under_construction"
		payload.rotation_y=PI*.5
		renderer._apply_building(root,payload)
		check(is_equal_approx(body.scale.y,.5) and body.position.is_zero_approx(),"construction grounded "+kind)
		payload.status="complete"
		renderer._apply_building(root,payload)
		check(body.scale.is_equal_approx(Vector3.ONE) and float(body.get_instance_shader_parameter("damage_amount"))>.4,"damage full size "+kind)
		payload.current_hp=payload.max_hp
		payload.player_id=2
		renderer._apply_building(root,payload)
		check(body.material_override==catalog.house_material(2,renderer.TEAM_COLORS[2]),"owner material refresh "+kind)
		payload.player_id=1
		payload.rotation_y=0.0
		renderer._apply_building(root,payload)
	# Construct both from real villager commands at independent locations.
	Engine.time_scale=4.0
	SimulationManager.debug_set_stockpile(1,1000,1000,1000,1000)
	var constructed: Dictionary={}
	for kind in ["watch_tower","market"]:
		var pos:=Vector3(-8,0,13) if kind=="watch_tower" else Vector3(6,0,13)
		var worker: int=SimulationManager.debug_spawn_unit("villager",1,pos+Vector3(0,0,5))
		SimulationManager.submit_command("build",{"player_id":1,"unit_ids":[worker],"building_type":kind,"position":pos})
	for i in 1800:
		await ticks(1)
		for id in renderer._buildings:
			if id in ids.values():continue
			var info: Dictionary=renderer.get_building_info(id)
			if info.status=="complete":constructed[info.building_type]=id
		if constructed.size()==2:break
	check(constructed.size()==2,"villagers complete tower and market")
	# Trade tests exercise the active market, not a replacement simulation rule.
	SimulationManager.debug_set_stockpile(1,0,200,0,0)
	SimulationManager.submit_command("trade",{"player_id":1,"building_id":ids.market,"resource":"wood","sell":true,"batches":1})
	await ticks(2)
	check(SimulationManager.debug_stockpile_amount(1,"wood")==100 and SimulationManager.debug_stockpile_amount(1,"gold")==20,"market sells 100 wood for 20 gold")
	SimulationManager.debug_set_stockpile(1,0,0,100,0)
	SimulationManager.submit_command("trade",{"player_id":1,"building_id":ids.market,"resource":"food","sell":false,"batches":1})
	await ticks(2)
	check(SimulationManager.debug_stockpile_amount(1,"food")==100 and SimulationManager.debug_stockpile_amount(1,"gold")==20,"market buys 100 food for 80 gold")
	# Towers auto-target enemy units in the existing combat rules.
	var guard: int=SimulationManager.debug_spawn_building("watch_tower",1,Vector3(22,0,-12))
	# Keep an enemy base alive so destroying the target does not finish the match
	# and suspend the tick signal while this check is still awaiting ticks.
	SimulationManager.debug_spawn_building("house",2,Vector3(52,0,-52))
	var enemy: int=SimulationManager.debug_spawn_unit("villager",2,Vector3(30,0,-12))
	await ticks(65)
	check(not enemy in renderer.unit_ids(),"tower defeats enemy villager in range")
	SimulationManager.set_game_speed(0)
	Engine.time_scale=1.0
	camera.position=Vector3(22,25,35)
	camera.look_at(Vector3(0,0,3))
	renderer._update_static_lods()
	await get_tree().process_frame
	for kind: String in ids:
		var root: Node3D=renderer._buildings[ids[kind]]
		var hit: Dictionary=renderer.pick_at_screen(camera,camera.unproject_position(root.position+Vector3(-1.6,1.0,0) if kind=="market" else root.position+Vector3.UP*2.5))
		check(hit.get("kind")=="building" and hit.get("id")==ids[kind],"mesh selection "+kind)
	# Cosmetic second-owner examples after stopping simulation, to avoid tower combat.
	for kind: String in constructed:
		var payload: Dictionary=renderer.get_building_info(constructed[kind]).duplicate(true)
		payload.player_id=2
		renderer._apply_building(renderer._buildings[constructed[kind]],payload)
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="):get_viewport().get_texture().get_image().save_png(arg.substr(10))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	check(renderer._buildings.is_empty(),"reset clears tower and market")
	print("TOWER_MARKET_CHECK "+("FAIL" if failed else "PASS"))
	get_tree().quit(1 if failed else 0)

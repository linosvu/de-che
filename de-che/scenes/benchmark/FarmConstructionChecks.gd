extends Node3D
## Real renderer and queued commands: finish the batch, farm every plot, rebuild.
var failed := false
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $Camera3D

func check(ok: bool, message: String) -> void:
	if not ok:
		failed=true
		push_error("FARM_CONSTRUCTION_CHECK FAIL: "+message)

func ticks(count: int) -> void:
	for i in count: await SimulationManager.tick_completed
	await get_tree().process_frame
	await get_tree().process_frame

func _ready() -> void:
	get_tree().create_timer(60.0,true,false,true).timeout.connect(func():
		printerr("FARM_CONSTRUCTION_CHECK watchdog timeout")
		get_tree().quit(2))
	Engine.max_fps=144
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size=Vector2i(1600,900)
	get_viewport().set_disable_input(true)
	var ground:=preload("res://nodes/visuals/TerrainVisual.gd").new()
	ground.land_size=Vector2(128,128)
	add_child(ground)
	camera.position=Vector3(20,26,34)
	camera.look_at(Vector3(8,0,0))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	preload("res://scenes/benchmark/WorkerGameplayFixture.cs").new().configure(SimulationManager)
	SimulationManager.debug_set_stockpile(1,0,1000,1000,1000)
	SimulationManager.debug_spawn_building("mill",1,Vector3(8,0,-8))
	var workers: Array[int]=[]
	for i in 3: workers.append(SimulationManager.debug_spawn_unit("villager",1,Vector3(-7,0,i*1.2)))
	for i in 3:
		SimulationManager.submit_command("build",{"player_id":1,"unit_ids":workers,"building_type":"farm","position":Vector3(i*8,0,0),"append":true})
	Engine.time_scale=4.0
	await ticks(2)
	var farms: Array=[]
	for id in renderer._buildings:
		if renderer.get_building_info(id).get("building_type")=="farm":farms.append(id)
	check(farms.size()==3,"queued commands place three foundations")
	var all_worked:=false
	for i in 950:
		await ticks(1)
		var complete:=true
		var every_field_worked:=true
		for id in farms:
			var info: Dictionary=renderer.get_building_info(id)
			complete=complete and info.get("status")=="complete"
			every_field_worked=every_field_worked and int(info.get("food_remaining",250))<250
		if not complete:
			for id in farms:
				check(int(renderer.get_building_info(id).get("food_remaining",0))==250,"no field is harvested before the batch is complete")
		elif every_field_worked:
			all_worked=true
			break
	check(all_worked,"builders automatically spread out and harvest all three fields")
	for i in 2000:
		await ticks(1)
		if SimulationManager.debug_stockpile_amount(1,"food")==750:break
	check(SimulationManager.debug_stockpile_amount(1,"food")==750,"all fields finish without gather commands")
	for id in farms:
		check(not renderer._buildings[id].get_node("Body").visible,"empty field has no crops or fence")
		check(renderer._buildings[id].get_node("NavBody").get_child(0).disabled,"empty field releases its navigation collider")
	SimulationManager.submit_command("move",{"player_id":1,"unit_ids":workers,"destination":Vector3(-10,0,12)})
	for i in 200:
		await ticks(1)
		if SimulationManager.is_placement_valid(Vector3.ZERO,"farm",1) and SimulationManager.is_placement_valid(Vector3(8,0,0),"house",1):break
	check(SimulationManager.is_placement_valid(Vector3.ZERO,"farm",1),"ghost preview permits a replacement farm")
	check(SimulationManager.is_placement_valid(Vector3(8,0,0),"house",1),"ghost preview permits a different building")
	var first: int=-1
	var second: int=-1
	for id in farms:
		var pos: Vector3=renderer.get_building_info(id).position
		if pos.is_zero_approx():first=id
		if pos.is_equal_approx(Vector3(8,0,0)):second=id
	SimulationManager.submit_command("build",{"player_id":1,"unit_ids":[workers[0]],"building_type":"farm","position":Vector3.ZERO})
	SimulationManager.submit_command("build",{"player_id":1,"unit_ids":[workers[1]],"building_type":"house","position":Vector3(8,0,0)})
	await ticks(2)
	check(not renderer._buildings.has(first) and not renderer._buildings.has(second),"replacement removes old field visuals and pick areas")
	check(renderer._buildings.size()==4,"replacement does not accumulate invisible fields")
	for i in 500:
		await ticks(1)
		if SimulationManager.debug_stockpile_amount(1,"food")>750:break
	check(SimulationManager.debug_stockpile_amount(1,"food")>750,"new field automatically yields food again")
	Engine.time_scale=1.0
	SimulationManager.set_game_speed(0)
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="):get_viewport().get_texture().get_image().save_png(arg.get_slice("=",1))
	print("FARM_CONSTRUCTION_CHECK %s fields=3 workers=3 harvested=750 rebuilt=true" % ["FAIL" if failed else "PASS"])
	get_tree().quit(1 if failed else 0)

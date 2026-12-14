extends Node3D
var failed:=false
var checks:=0
func check(ok:bool,message:String)->void:
	checks+=1
	if not ok:failed=true;push_error("WALL_V2 "+message)
func ticks(n:int=2)->void:
	for i in n:await SimulationManager.tick_completed
	await get_tree().process_frame
func _ready()->void:
	get_tree().create_timer(35,true,false,true).timeout.connect(func():get_tree().quit(2))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	var fixture=preload("res://scenes/benchmark/StoneWallV2Fixture.cs").new();fixture.configure(SimulationManager)
	var ids:Array[int]=[]
	for pos in [Vector3(-6,0,0),Vector3(-4,0,0),Vector3(-2,0,0),Vector3(0,0,0),Vector3(0,0,2),Vector3(0,0,4),Vector3(2,0,6),Vector3(4,0,8)]:
		ids.append(SimulationManager.debug_spawn_building("stone_wall",1,pos))
	var plane:=MeshInstance3D.new();var mesh:=PlaneMesh.new();mesh.size=Vector2(45,45);plane.mesh=mesh;add_child(plane)
	$Camera3D.projection=Camera3D.PROJECTION_ORTHOGONAL
	$Camera3D.size=16
	$Camera3D.position=Vector3(12,15,20);$Camera3D.look_at(Vector3(-1,1,3))
	await ticks(3)
	var renderer=$WorldRenderer
	check(renderer._buildings[ids[0]].get_meta("wall_mask_v2")==1,"finished end has one link")
	check(renderer._buildings[ids[1]].get_meta("wall_mask_v2") & 1 !=0,"straight joins")
	check(renderer._buildings[ids[3]].get_meta("wall_mask_v2") & 4 !=0,"corner joins")
	check(renderer._buildings[ids[6]].get_meta("wall_mask_v2") & 2 !=0,"diagonal joins")
	for lod in 3:
		var model:Mesh=renderer._walls_v2.combined(17,"intact",lod)
		check(model.get_surface_count()==1,"one surface per combined model")
		check(model.get_faces().size()>0,"three LODs available")
	SimulationManager.debug_set_building_hp(ids[1],300)
	await ticks(3)
	check(renderer._buildings[ids[1]].get_meta("wall_state_v2")=="damaged","damaged mesh")
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="):get_viewport().get_texture().get_image().save_png(arg.substr(10).replace("in-game.png","intact-and-damaged.png"))
	fixture.attack(SimulationManager,ids[2])
	await ticks(15)
	check(not renderer._buildings.has(ids[2]),"siege destroys wall")
	check(renderer._walls_v2.rubble.size()==1,"rubble appears")
	check(renderer._buildings[ids[1]].get_meta("wall_mask_v2") & 1 ==0,"new exposed end after breach")
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="):get_viewport().get_texture().get_image().save_png(arg.substr(10))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	check(renderer._walls_v2.entries.is_empty() and renderer._walls_v2.rubble.is_empty(),"reset clears walls and debris")
	fixture.configure(SimulationManager)
	SimulationManager.debug_set_stockpile(1,1000,1000,1000,1000)
	var worker:int=SimulationManager.debug_spawn_unit("villager",1,Vector3(-8,0,-5))
	await ticks(3)
	var rig:=preload("res://nodes/camera/CameraController.gd").new()
	rig.name="WallInputRig"
	var input_camera:=Camera3D.new();input_camera.name="Camera3D";rig.add_child(input_camera);add_child(rig);rig.set_process(false)
	input_camera.current=true;input_camera.global_position=Vector3(0,20,10);input_camera.look_at(Vector3(0,0,-8))
	var handler:=preload("res://nodes/input/GameInputHandler.gd").new()
	handler.renderer_path=NodePath("../WorldRenderer");handler.camera_rig_path=NodePath("../WallInputRig");add_child(handler)
	SelectionManager.select_single(worker)
	handler._begin_placement("stone_wall",Vector3(2,3.5,2))
	var event:=InputEventMouseButton.new();event.button_index=MOUSE_BUTTON_LEFT;event.pressed=true
	event.position=input_camera.unproject_position(Vector3(-6,0,-8));handler._unhandled_input(event)
	check(handler._wall_start!=null,"drag starts through real input handler")
	event=InputEventMouseButton.new();event.button_index=MOUSE_BUTTON_LEFT;event.pressed=false
	event.position=input_camera.unproject_position(Vector3(2,0,-8));handler._unhandled_input(event)
	await ticks(4)
	check(renderer._buildings.size()==5,"drag creates five queued foundations")
	check(SimulationManager.debug_stockpile_amount(1,"stone")==975,"drag pays exact segment cost")
	check(not handler._placing,"release finishes wall placement")
	print("STONE_WALL_V2_CHECK %s checks=%s" % ["FAIL" if failed else "PASS",checks])
	get_tree().quit(1 if failed else 0)

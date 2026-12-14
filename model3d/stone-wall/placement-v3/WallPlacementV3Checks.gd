extends Node3D
var failed:=false
var checks:=0
func check(ok:bool,message:String)->void:
	checks+=1
	if not ok:failed=true;push_error("WALL_PLACEMENT_V3 "+message)
func ticks(n:int=2)->void:
	for i in n:await SimulationManager.tick_completed
	await get_tree().process_frame
func mouse(pos:Vector2,pressed:bool)->void:
	var event:=InputEventMouseButton.new()
	event.button_index=MOUSE_BUTTON_LEFT;event.pressed=pressed;event.position=pos
	get_viewport().push_input(event,true)
func _ready()->void:
	get_tree().create_timer(35,true,false,true).timeout.connect(func():get_tree().quit(2))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	var fixture=preload("res://scenes/benchmark/StoneWallV2Fixture.cs").new();fixture.configure(SimulationManager)
	SimulationManager.debug_set_stockpile(1,1000,1000,1000,1000)
	var worker:int=SimulationManager.debug_spawn_unit("villager",1,Vector3(-8,0,-5))
	await ticks(3)
	var rig:=preload("res://nodes/camera/CameraController.gd").new()
	rig.name="WallInputRig"
	var camera:=Camera3D.new();camera.name="Camera3D";rig.add_child(camera);add_child(rig);rig.set_process(false)
	camera.current=true;camera.global_position=Vector3(0,20,10);camera.look_at(Vector3(0,0,-8))
	var handler:=preload("res://nodes/input/GameInputHandler.gd").new()
	handler.renderer_path=NodePath("../WorldRenderer");handler.camera_rig_path=NodePath("../WallInputRig");add_child(handler)
	SelectionManager.select_single(worker)
	handler._begin_placement("stone_wall",Vector3(2,3.5,2))
	var start:Vector2=camera.unproject_position(Vector3(-6,0,-8))
	var finish:Vector2=camera.unproject_position(Vector3(2,0,-8))
	mouse(start,true)
	check(handler._wall_start!=null,"viewport press starts drag")
	var motion:=InputEventMouseMotion.new();motion.position=finish
	get_viewport().push_input(motion,true)
	check(handler._wall_tiles.multimesh.instance_count==5,"five individual preview cells")
	check("25" in handler._wall_hint.text,"preview shows total stone cost")
	check(not handler._ghost.visible,"no oversized end box obscures tiles")
	# A control now covers the release location: _input must finish before GUI consumes it.
	var layer:=CanvasLayer.new();add_child(layer)
	var blocker:=ColorRect.new();blocker.position=finish-Vector2(30,30);blocker.size=Vector2(60,60)
	blocker.mouse_filter=Control.MOUSE_FILTER_STOP;layer.add_child(blocker)
	mouse(finish,false)
	await ticks(4)
	check($WorldRenderer._buildings.size()==5,"release over GUI places five foundations")
	check(SimulationManager.debug_stockpile_amount(1,"stone")==975,"exact segment cost charged")
	check(not handler._placing and handler._wall_start==null,"release clears drag")
	check(not handler._wall_tiles.visible and not handler._wall_hint.visible,"preview hidden after release")
	print("WALL_PLACEMENT_V3_CHECK %s checks=%s" % ["FAIL" if failed else "PASS",checks])
	get_tree().quit(1 if failed else 0)

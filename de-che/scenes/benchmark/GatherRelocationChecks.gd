extends Node3D

var fixture
var finished := false
var failed := false
var started := false
var max_searches := 0
var max_visits := 0

func _ready() -> void:
	Engine.max_fps = 144
	Engine.time_scale = 4.0
	get_viewport().set_disable_input(true)
	SimulationManager.initialize_game({"debug_units_per_player":0})
	fixture = preload("res://scenes/benchmark/GatherRelocationFixture.cs").new()
	var cases: Array = fixture.configure(SimulationManager)
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(150,150)
	ground.mesh = plane
	add_child(ground)
	$InputRig.set_process(false)
	var handler := preload("res://nodes/input/GameInputHandler.gd").new()
	handler.renderer_path = NodePath("../WorldRenderer")
	handler.camera_rig_path = NodePath("../InputRig")
	add_child(handler)
	SimulationManager.tick_completed.connect(_tick)
	get_tree().create_timer(40.0,true,false,true).timeout.connect(func(): get_tree().quit(2))
	for i in 3: await SimulationManager.tick_completed
	await get_tree().process_frame
	SimulationManager.set_game_speed(0)
	for item in cases:
		var camera: Camera3D = $InputRig/Camera3D
		var pos := Vector3(30,0,item.z)
		camera.position = pos + Vector3(5,9,12)
		camera.look_at(pos+Vector3.UP)
		SelectionManager.select_single(item.worker)
		var screen := camera.unproject_position(pos+Vector3.UP*2)
		var hit: Dictionary = $WorldRenderer.pick_at_screen(camera,screen)
		if hit.get("kind") != "resource" or int(hit.get("id",-1)) != item.target:
			failed = true
			push_error("GATHER_RELOCATION_CHECK could not pick B tree")
		handler._command_at(screen)
	started = true
	SimulationManager.set_game_speed(1)

func _tick(_diff = null) -> void:
	if finished or not started:
		return
	var result: Dictionary = fixture.poll(SimulationManager)
	max_searches = maxi(max_searches,result.searches)
	max_visits = maxi(max_visits,result.visits)
	if result.complete or result.failed or SimulationManager.current_tick>1200:
		finished = true
		var ok: bool = result.complete and not failed and max_searches<=12 and max_visits<=80000
		print("GATHER_RELOCATION_CHECK %s tick=%s arrived=%s deposited_at_B=%s wood=%s max_searches=%s max_visits=%s" % ["PASS" if ok else "FAIL",SimulationManager.current_tick,result.arrived,result.deposited,result.wood,max_searches,max_visits])
		Engine.time_scale=1.0
		get_tree().quit(0 if ok else 1)

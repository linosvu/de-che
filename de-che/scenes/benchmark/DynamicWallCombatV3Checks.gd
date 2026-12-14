extends Node3D
var fixture
var finished:=false
var ordered:=false
func _ready()->void:
	get_tree().create_timer(35,true,false,true).timeout.connect(func():get_tree().quit(2))
	Engine.max_fps=144
	Engine.time_scale=4
	get_viewport().set_disable_input(true)
	SimulationManager.initialize_game({"debug_units_per_player":0})
	ordered="--ordered" in OS.get_cmdline_user_args()
	fixture=preload("res://scenes/benchmark/DynamicWallCombatV3Fixture.cs").new()
	fixture.configure(SimulationManager,ordered)
	$Camera3D.position=Vector3(0,28,25)
	$Camera3D.look_at(Vector3.ZERO)
	var ground:=MeshInstance3D.new();var mesh:=PlaneMesh.new();mesh.size=Vector2(100,100);ground.mesh=mesh;add_child(ground)
	SimulationManager.tick_completed.connect(_tick)
func _tick(_diff=null)->void:
	if finished:return
	var result:Dictionary=fixture.poll(SimulationManager)
	if SimulationManager.current_tick>=500:
		finished=true
		print("DYNAMIC_WALL_COMBAT_V3 %s ordered=%s orders=%s overrides=%s behavior_changes=%s rendered=%s" % ["PASS" if result.passed else "FAIL",ordered,result.orders,result.overrides,result.flips,$WorldRenderer.unit_ids().size()])
		Engine.time_scale=1
		get_tree().quit(0 if result.passed else 1)

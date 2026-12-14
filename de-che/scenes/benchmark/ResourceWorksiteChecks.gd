extends Node3D

var fixture
var finished := false
var max_searches := 0
var max_visits := 0

func _ready() -> void:
	Engine.max_fps = 144
	Engine.time_scale = 8.0
	get_viewport().set_disable_input(true)
	$Camera3D.position = Vector3(0, 85, 75)
	$Camera3D.look_at(Vector3.ZERO)
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(130, 150)
	ground.mesh = plane
	add_child(ground)
	SimulationManager.initialize_game({"debug_units_per_player": 0})
	fixture = preload("res://scenes/benchmark/ResourceWorksiteFixture.cs").new()
	fixture.configure(SimulationManager)
	SimulationManager.tick_completed.connect(_tick)
	get_tree().create_timer(45.0, true, false, true).timeout.connect(func(): get_tree().quit(2))

func _tick(_diff = null) -> void:
	if finished:
		return
	var result: Dictionary = fixture.poll(SimulationManager)
	max_searches = maxi(max_searches, result.searches)
	max_visits = maxi(max_visits, result.visits)
	if result.complete or result.failed or SimulationManager.current_tick > 1000:
		finished = true
		var ok: bool = result.complete and max_searches <= 12 and max_visits <= 80000
		print("RESOURCE_WORKSITE_CHECK %s tick=%s resumed=%s wood=%s food=%s gold=%s stone=%s max_searches=%s max_visits=%s rendered_sources=%s" % ["PASS" if ok else "FAIL", SimulationManager.current_tick, result.resumed, result.wood, result.food, result.gold, result.stone, max_searches, max_visits, $WorldRenderer._res_slots.size()])
		Engine.time_scale = 1.0
		get_tree().quit(0 if ok else 1)

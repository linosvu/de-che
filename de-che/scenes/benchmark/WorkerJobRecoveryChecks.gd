extends Node3D

var fixture
var finished := false
var max_searches := 0
var max_visits := 0

func _ready() -> void:
	Engine.max_fps = 144
	Engine.time_scale = 8.0
	SimulationManager.initialize_game({"debug_units_per_player": 0})
	fixture = preload("res://scenes/benchmark/WorkerJobRecoveryFixture.cs").new()
	fixture.configure(SimulationManager)
	SimulationManager.tick_completed.connect(_tick)
	get_tree().create_timer(45.0, true, false, true).timeout.connect(func() -> void: get_tree().quit(2))

func _tick(_diff = null) -> void:
	if finished: return
	var result: Dictionary = fixture.poll(SimulationManager)
	max_searches = maxi(max_searches, result.searches)
	max_visits = maxi(max_visits, result.visits)
	if result.complete or result.failed or SimulationManager.current_tick > 1500:
		finished = true
		var ok: bool = result.complete and max_searches <= 12 and max_visits <= 80000
		print("WORKER_JOB_RECOVERY_CHECK %s tick=%s resumed=%s builder_finished=%s max_searches=%s max_visits=%s" % ["PASS" if ok else "FAIL", SimulationManager.current_tick, result.resumed, result.builder_finished, max_searches, max_visits])
		Engine.time_scale = 1.0
		get_tree().quit(0 if ok else 1)

extends Node3D

var failed := false
var checks := 0
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $InputRig/Camera3D

func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("FARM_MULTI_GATHER FAIL: " + message)

func ticks(count: int = 2) -> void:
	for i in count:
		await SimulationManager.tick_completed
	await get_tree().process_frame

func _ready() -> void:
	get_tree().create_timer(40.0, true, false, true).timeout.connect(func(): get_tree().quit(2))
	get_viewport().set_disable_input(true)
	$InputRig.set_process(false)
	camera.position = Vector3(0, 25, 28)
	camera.look_at(Vector3.ZERO)
	SimulationManager.initialize_game({"debug_units_per_player": 0})
	preload("res://scenes/benchmark/WorkerGameplayFixture.cs").new().configure(SimulationManager)
	var farms: Array[int] = []
	for x in [-8, 0, 8]:
		farms.append(SimulationManager.debug_spawn_building("farm", 1, Vector3(x, 0, 0)))
	var workers := PackedInt32Array()
	for x in [-2, 0, 2, 4]:
		workers.append(SimulationManager.debug_spawn_unit("villager", 1, Vector3(x, 0, 7)))
	var handler = preload("res://nodes/input/GameInputHandler.gd").new()
	handler.renderer_path = NodePath("../WorldRenderer")
	handler.camera_rig_path = NodePath("../InputRig")
	add_child(handler)
	await ticks(3)
	SelectionManager._apply(workers)
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_RIGHT
	event.pressed = true
	event.position = camera.unproject_position(Vector3(.9, .2, 0))
	var hit: Dictionary = renderer.pick_at_screen(camera, event.position)
	check(hit.get("kind") == "building" and int(hit.get("id", -1)) == farms[1], "mouse ray hits clicked farm")
	handler._on_mouse_button(event)
	await ticks()
	var targets := {}
	var assigned := 0
	for worker in workers:
		var id := int(renderer.get_unit_info(worker).get("gathering_building_id", -1))
		if id >= 0:
			assigned += 1
			targets[id] = true
	check(assigned == 3 and targets.size() == 3, "ordinary right-click distributes one villager per field")
	check(targets.has(farms[0]) and targets.has(farms[1]) and targets.has(farms[2]), "all nearby free farms receive a worker")
	check(SelectionManager.selected_unit_ids == workers, "command preserves selected villagers")
	check(renderer._marked_id == farms[1], "clicked field remains marked")
	handler._on_mouse_button(event)
	await ticks()
	var after := 0
	for worker in workers:
		if int(renderer.get_unit_info(worker).get("gathering_building_id", -1)) >= 0:
			after += 1
	check(after == 3, "repeating command does not pile surplus villagers onto occupied fields")
	print("FARM_MULTI_GATHER %s checks=%d" % ["FAIL" if failed else "PASS", checks])
	get_tree().quit(1 if failed else 0)

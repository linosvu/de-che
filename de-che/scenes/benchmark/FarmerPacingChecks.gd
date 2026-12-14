extends Node3D

var _failed := false
@onready var renderer = $WorldRenderer

func _check(ok: bool, message: String) -> void:
	if not ok:
		_failed = true
		push_error("FARMER_PACING FAIL: "+message)

func _ticks(count: int) -> void:
	for tick in count:
		await SimulationManager.tick_completed

func _motion(id: int) -> float:
	var slot: Dictionary = renderer._slots[id]
	return renderer._batches[slot.key].mm.get_instance_custom_data(slot.index).r

func _ready() -> void:
	if DisplayServer.get_name() == "headless":
		get_tree().quit(2)
		return
	Engine.max_fps = 144
	SimulationManager.initialize_game({"debug_units_per_player":0})
	var fixture = preload("res://scenes/benchmark/FarmerPacingFixture.cs").new()
	fixture.configure(SimulationManager)
	SimulationManager.debug_set_stockpile(1,0,0,0,0)
	var empty: int = SimulationManager.debug_spawn_unit("villager",1,Vector3(-10,0,-3))
	var loaded: int = SimulationManager.debug_spawn_unit("villager",1,Vector3(-10,0,3))
	fixture.set_cargo(SimulationManager,loaded,1)
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(70,40)
	ground.mesh = plane
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(.29,.34,.25)
	ground.material_override = mat
	add_child(ground)
	$Camera3D.position = Vector3(-3,10,16)
	$Camera3D.look_at(Vector3(-3,.5,0))
	await _ticks(2)
	var start_empty: Vector3 = SimulationManager.get_unit_position(empty)
	var start_loaded: Vector3 = SimulationManager.get_unit_position(loaded)
	SimulationManager.submit_command("move",{"player_id":1,"unit_ids":[empty],"destination":Vector3(25,0,-3)})
	SimulationManager.submit_command("move",{"player_id":1,"unit_ids":[loaded],"destination":Vector3(25,0,3)})
	await _ticks(20)
	var run_distance: float = SimulationManager.get_unit_position(empty).distance_to(start_empty)
	var walk_distance: float = SimulationManager.get_unit_position(loaded).distance_to(start_loaded)
	_check(absf(run_distance-3.2)<.02,"empty farmer travels 3.2 units in one second")
	_check(absf(walk_distance-1.6)<.02,"loaded farmer travels 1.6 units in one second")
	_check(_motion(empty)<0 and _motion(loaded)>0,"registry chooses run vs walk from cargo")
	# Changing cargo while already moving must switch the render gait as well.
	fixture.set_cargo(SimulationManager,loaded,0)
	# The fixture mutates the world outside a tick; a stance command publishes
	# that metadata without replacing its route. Real pickup/deposit marks dirty itself.
	SimulationManager.submit_command("stance",{"player_id":1,"unit_ids":[loaded],"stance":"defensive"})
	await _ticks(2)
	_check(_motion(loaded)<0,"deposit/empty cargo switches to run on the existing route")
	fixture.set_cargo(SimulationManager,loaded,1)
	SimulationManager.submit_command("stance",{"player_id":1,"unit_ids":[loaded],"stance":"aggressive"})
	await _ticks(2)
	_check(_motion(loaded)>0,"pickup switches back to walk on the existing route")
	var wood: int = SimulationManager.debug_spawn_resource("wood",Vector3(2,0,5),40,1,1)
	var chopper: int = SimulationManager.debug_spawn_unit("villager",1,Vector3(0,0,5))
	await _ticks(1)
	SimulationManager.submit_command("gather",{"player_id":1,"unit_ids":[chopper],"resource_id":wood})
	var progression: Array[int] = []
	for tick in range(1,201):
		await _ticks(1)
		var info: Dictionary = renderer.get_unit_info(chopper)
		_check(int(info.get("carried_amount",-1)) == tick/20,"wood accrues gradually at tick %d" % tick)
		if tick % 20 == 0: progression.append(int(info.carried_amount))
		if tick == 30:
			for arg in OS.get_cmdline_user_args():
				if arg.begins_with("--capture="):
					await RenderingServer.frame_post_draw
					get_viewport().get_texture().get_image().save_png(arg.substr(10))
	_check(SimulationManager.debug_stockpile_amount(1,"wood") == 0,"carried wood is deposited only at a drop-off")
	print("FARMER_PACING %s run_distance=%.3f walk_distance=%.3f wood_progression=%s" % ["FAIL" if _failed else "PASS",run_distance,walk_distance,progression])
	get_tree().quit(1 if _failed else 0)

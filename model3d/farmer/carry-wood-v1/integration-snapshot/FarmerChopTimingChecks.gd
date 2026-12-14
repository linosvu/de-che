extends Node3D
var _failed := false
@onready var renderer = $WorldRenderer
func check(ok: bool, message: String) -> void:
	if not ok:
		_failed=true
		push_error("CHOP_TIMING FAIL: "+message)
func visual(id: int) -> Color:
	var slot: Dictionary=renderer._slots[id]
	return renderer._batches[slot.key].mm.get_instance_custom_data(slot.index)
func tick() -> void:
	await SimulationManager.tick_completed
	await get_tree().process_frame
	await get_tree().process_frame
func _ready() -> void:
	Engine.max_fps=144
	get_tree().create_timer(35).timeout.connect(func(): get_tree().quit(2))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	preload("res://scenes/benchmark/FarmerPacingFixture.cs").new().configure(SimulationManager)
	var wood: int=SimulationManager.debug_spawn_resource("wood",Vector3(12,0,0),200,1,1)
	var id: int=SimulationManager.debug_spawn_unit("villager",1,Vector3.ZERO)
	await tick()
	check(is_equal_approx(float(renderer._visual_catalog.FARMER_DATA.clips.chop.duration),10.0),"source clip lasts exactly 10s")
	SimulationManager.submit_command("gather",{"player_id":1,"unit_ids":[id],"resource_id":wood})
	var moving_ticks:=0
	for i in 200:
		await tick()
		var info: Dictionary=renderer.get_unit_info(id)
		if info.behavior=="gathering":break
		moving_ticks+=1
		check(int(info.carried_amount)==0,"no wood before arrival")
		check(visual(id).g>=0,"no chop clock while travelling")
	check(moving_ticks>20,"command includes real travel")
	var first: Color=visual(id)
	check(first.b==1 and first.a==2 and first.g<0,"arrival selects wood chop with local start")
	var start: float=-first.g-1.0
	check(absf(renderer._crowd_time-start)<0.10,"arrival begins at frame zero, not random phase")
	var arrival_tick: int=SimulationManager.current_tick
	var saw_mid:=false
	for i in 180:
		await tick()
		if renderer.get_unit_info(id).behavior!="gathering":break
		check(is_equal_approx(visual(id).g,first.g),"work updates retain initial clock")
		var elapsed: float=renderer._crowd_time-start
		if elapsed>5.0 and elapsed<9.8:saw_mid=true
	check(saw_mid,"chop continues past five seconds into the ten-second timeline")
	SimulationManager.set_game_speed(0)
	await get_tree().process_frame
	var frozen: float=renderer._crowd_time
	await get_tree().create_timer(0.2).timeout
	check(is_equal_approx(frozen,renderer._crowd_time),"pause freezes work phase")
	SimulationManager.set_game_speed(1)
	SimulationManager.submit_command("move",{"player_id":1,"unit_ids":[id],"destination":Vector3(0,0,5)})
	await tick();await tick()
	check(visual(id).b==4 and visual(id).a==3 and renderer.get_unit_info(id).behavior=="moving","move with collected wood interrupts chop and selects carry")
	SimulationManager.submit_command("gather",{"player_id":1,"unit_ids":[id],"resource_id":wood})
	for i in 150:
		await tick()
		if renderer.get_unit_info(id).behavior=="gathering":break
	check(visual(id).g<0 and -visual(id).g-1.0>start,"return restarts chop, not old phase")
	SimulationManager.set_game_speed(2)
	await get_tree().process_frame
	var fast_start: float=renderer._crowd_time
	await get_tree().create_timer(0.2).timeout
	check(absf(renderer._crowd_time-fast_start-0.4)<0.08,"2x speed advances animation in game seconds")
	SimulationManager.set_game_speed(1)
	print("CHOP_TIMING %s travel_ticks=%d arrival_tick=%d cycle_seconds=10" % ["FAIL" if _failed else "PASS",moving_ticks,arrival_tick])
	get_tree().quit(1 if _failed else 0)

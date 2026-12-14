extends Node3D
var failed:=false
var checks:=0
@onready var renderer=$WorldRenderer
func check(ok:bool,message:String)->void:
	checks+=1
	if not ok:failed=true;push_error("BUILDING_V1 "+message)
func tick()->void:
	await SimulationManager.tick_completed
	await get_tree().process_frame
func visual(id:int)->Color:
	var slot:Dictionary=renderer._slots[id]
	return renderer._batches[slot.key].mm.get_instance_custom_data(slot.index)
func _ready()->void:
	get_tree().create_timer(55,true,false,true).timeout.connect(func():get_tree().quit(2))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	preload("res://scenes/benchmark/FarmerPacingFixture.cs").new().configure(SimulationManager)
	SimulationManager.set_game_speed(2)
	var fixture=preload("res://scenes/benchmark/BuildingV1Fixture.cs").new()
	var sites:PackedInt32Array=fixture.sites(SimulationManager)
	var worker:int=SimulationManager.debug_spawn_unit("villager",1,Vector3(-7,0,0))
	$Camera3D.position=Vector3(3,8,14);$Camera3D.look_at(Vector3(2,.5,0))
	await tick();await tick()
	SimulationManager.submit_command("repair",{"player_id":1,"unit_ids":[worker],"building_id":sites[0]})
	var saw_travel:=false;var saw_work:=false;var clock:=0.0
	for i in 160:
		await tick()
		var info:Dictionary=renderer.get_unit_info(worker);var v:=visual(worker)
		if info.behavior=="moving":
			saw_travel=true;check(v.a!=12,"no hammer strike during approach")
		if info.behavior=="building":
			saw_work=true;clock=v.g
			check(v.a==12 and v.b==2 and v.g<0,"construction selects timed hammer clip")
			check(absf(float(renderer._render_registry.unit_info(worker).facing_y)-PI/2)<.02,"faces foundation on arrival")
			break
	check(saw_travel and saw_work,"travels before starting work")
	for i in 4:await tick()
	check(is_equal_approx(visual(worker).g,clock),"HP updates retain strike phase")
	SimulationManager.set_game_speed(0);await get_tree().process_frame
	var frozen:float=renderer._crowd_time
	await get_tree().create_timer(.15).timeout
	check(is_equal_approx(frozen,renderer._crowd_time),"pause freezes hammer")
	SimulationManager.set_game_speed(2)
	SimulationManager.submit_command("stop",{"player_id":1,"unit_ids":[worker]})
	await tick();await tick();check(visual(worker).a!=12,"stop removes hammer")
	SimulationManager.submit_command("repair",{"player_id":1,"unit_ids":[worker],"building_id":sites[0]})
	await tick();await tick();check(visual(worker).a==12 and visual(worker).g<clock,"resume starts a fresh work clock")
	fixture.queue(SimulationManager,worker,sites[1])
	var first_clock:float=visual(worker).g
	var saw_next:=false
	for i in 1100:
		await tick()
		if SimulationManager.debug_building_hp(sites[0])>=550 and renderer.get_unit_info(worker).behavior=="building":
			saw_next=true;check(visual(worker).a==12 and visual(worker).g<first_clock,"next queued building starts new hammer phase");break
	check(saw_next,"builder continues queued construction")
	for i in 1100:
		await tick()
		if SimulationManager.debug_building_hp(sites[1])>=550:break
	await tick();check(visual(worker).a!=12,"completion removes hammer")
	SimulationManager.debug_set_building_hp(sites[1],500)
	SimulationManager.submit_command("repair",{"player_id":1,"unit_ids":[worker],"building_id":sites[1]})
	var saw_repair:=false
	for i in 120:
		await tick()
		if renderer.get_unit_info(worker).behavior=="building":
			saw_repair=true;check(visual(worker).a==12,"repair uses construction hammer");break
	check(saw_repair,"damaged completed building accepts repair")
	for i in 300:
		await tick()
		if SimulationManager.debug_building_hp(sites[1])>=550:break
	await tick();check(visual(worker).a!=12,"repair completion clears hammer")
	print("BUILDING_V1_CHECK %s checks=%d" % ["FAIL" if failed else "PASS",checks])
	get_tree().quit(1 if failed else 0)

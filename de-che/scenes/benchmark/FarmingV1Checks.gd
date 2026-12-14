extends Node3D
var failed:=false
var checks:=0
@onready var renderer=$WorldRenderer
func check(ok:bool,message:String)->void:
	checks+=1
	if not ok:failed=true;push_error("FARMING_V1 "+message)
func tick()->void:
	await SimulationManager.tick_completed
	await get_tree().process_frame
func visual(id:int)->Color:
	var slot:Dictionary=renderer._slots[id]
	return renderer._batches[slot.key].mm.get_instance_custom_data(slot.index)
func _ready()->void:
	get_tree().create_timer(50,true,false,true).timeout.connect(func():get_tree().quit(2))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	preload("res://scenes/benchmark/FarmerPacingFixture.cs").new().configure(SimulationManager)
	SimulationManager.set_game_speed(2);SimulationManager.debug_set_stockpile(1,0,0,0,0)
	var fixture=preload("res://scenes/benchmark/FarmingV1Fixture.cs").new()
	var farm:int=fixture.farm(SimulationManager,12)
	SimulationManager.debug_spawn_building("mill",1,Vector3(12,0,0))
	var worker:int=SimulationManager.debug_spawn_unit("villager",1,Vector3(3.6,0,0))
	$Camera3D.position=Vector3(5,8,12);$Camera3D.look_at(Vector3(3,.6,0))
	await tick();await tick()
	SimulationManager.submit_command("gather",{"player_id":1,"unit_ids":[worker],"building_id":farm,"resource_id":0})
	var saw_work:=false;var saw_full:=false;var saw_partial:=false;var saw_deposit:=false
	for i in 900:
		await tick()
		var info:Dictionary=renderer.get_unit_info(worker);var v:=visual(worker)
		if info.behavior=="gathering" and not saw_work:
			saw_work=true;check(v.b==1 and v.a==10 and v.g<0,"dedicated timed farming hoe")
			check(bool(info.carried_from_farm),"farm cargo provenance published")
			SimulationManager.set_game_speed(0);await get_tree().process_frame
			var frozen:float=renderer._crowd_time
			await get_tree().create_timer(.12).timeout
			check(is_equal_approx(frozen,renderer._crowd_time),"pause freezes hoe")
			SimulationManager.set_game_speed(2)
		if info.behavior=="moving" and int(info.carried_amount)>0:
			if int(info.carried_amount)==10 and not saw_full:
				saw_full=true;check(v.b==4 and v.a==11 and v.r>=0,"full load carries grain sack")
			if int(info.carried_amount)==2 and not saw_partial:
				saw_partial=true;check(v.b==4 and v.a==11,"last partial harvest carries grain")
		if SimulationManager.debug_stockpile_amount(1,"food")==12:
			saw_deposit=true;check(int(info.carried_amount)==0 and v.a!=11 and v.a!=10,"exhausted farm deposits last crop and clears props")
			check(not bool(info.carried_from_farm),"deposit clears grain provenance");break
	check(saw_work and saw_full and saw_partial and saw_deposit,"complete farm two-trip cycle")
	fixture.grain(SimulationManager,worker);await tick();await tick()
	check(visual(worker).a==11 and is_zero_approx(visual(worker).r),"idle crop keeps grain instead of berries")
	SimulationManager.submit_command("move",{"player_id":1,"unit_ids":[worker],"destination":Vector3(0,0,8)})
	await tick();await tick();check(visual(worker).a==11,"manual move retains grain cargo")
	SimulationManager.debug_set_stockpile(1,1000,1000,1000,1000)
	SimulationManager.submit_command("build",{"player_id":1,"unit_ids":[worker],"building_type":"house","position":Vector3(-5,0,8)})
	await tick();await tick();check(visual(worker).a!=11 and visual(worker).a!=10,"building clears crop props")
	print("FARMING_V1_CHECK %s checks=%d" % ["FAIL" if failed else "PASS",checks])
	get_tree().quit(1 if failed else 0)

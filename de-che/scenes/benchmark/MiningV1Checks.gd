extends Node3D
var failed:=false
var checks:=0
@onready var renderer=$WorldRenderer
func check(ok:bool,message:String)->void:
	checks+=1
	if not ok:failed=true;push_error("MINING_V1 "+message)
func tick()->void:
	await SimulationManager.tick_completed
	await get_tree().process_frame
func visual(id:int)->Color:
	var slot:Dictionary=renderer._slots[id]
	return renderer._batches[slot.key].mm.get_instance_custom_data(slot.index)
func cycle(kind:String,tag:int)->void:
	SimulationManager.initialize_game({"debug_units_per_player":0})
	preload("res://scenes/benchmark/FarmerPacingFixture.cs").new().configure(SimulationManager)
	SimulationManager.set_game_speed(2)
	SimulationManager.debug_set_stockpile(1,0,0,0,0)
	SimulationManager.debug_spawn_building("mining_camp",1,Vector3(10,0,0))
	var mine:int=SimulationManager.debug_spawn_resource(kind,Vector3.ZERO,12,1,1)
	var worker:int=SimulationManager.debug_spawn_unit("villager",1,Vector3(-1.2,0,0))
	await tick();await tick()
	SimulationManager.submit_command("gather",{"player_id":1,"unit_ids":[worker],"resource_id":mine})
	var saw_work:=false;var saw_full:=false;var saw_partial:=false;var saw_deposit:=false
	var work_clock:=0.0
	for i in 800:
		await tick()
		var info:Dictionary=renderer.get_unit_info(worker);var v:=visual(worker)
		if info.behavior=="gathering" and not saw_full:
			if not saw_work:
				saw_work=true;work_clock=v.g
				check(v.b==1 and v.a==7 and v.g<0,kind+" selects timed pickaxe work")
				check(absf(float(renderer._render_registry.unit_info(worker).facing_y)-PI/2)<.02,kind+" faces mine without requiring a move")
				SimulationManager.set_game_speed(0)
				await get_tree().process_frame
				var frozen:float=renderer._crowd_time
				await get_tree().create_timer(.12).timeout
				check(is_equal_approx(frozen,renderer._crowd_time),kind+" pause freezes strike")
				SimulationManager.set_game_speed(2)
			else:check(is_equal_approx(v.g,work_clock),kind+" cargo update does not restart mining strike")
		if info.behavior=="moving" and int(info.carried_amount)>0:
			if int(info.carried_amount)==10 and not saw_full:
				saw_full=true;check(v.b==4 and v.a==tag and v.r>=0,kind+" full load selects correct ore sack")
			if int(info.carried_amount)==2 and not saw_partial:
				saw_partial=true;check(v.b==4 and v.a==tag,kind+" partial last load keeps ore sack")
		if SimulationManager.debug_stockpile_amount(1,kind)==12:
			saw_deposit=true
			check(int(info.carried_amount)==0 and v.a!=tag and v.a!=7,kind+" deposit removes sack and pickaxe")
			break
	check(saw_work and saw_full and saw_partial and saw_deposit,kind+" complete two-trip cycle")
	var fixture=preload("res://scenes/benchmark/CarryWoodV1Fixture.cs").new()
	fixture.cargo(SimulationManager,worker,kind,3)
	await tick();await tick()
	check(visual(worker).b==4 and visual(worker).a==tag and is_zero_approx(visual(worker).r),kind+" idle keeps correct ore sack")
	SimulationManager.debug_set_stockpile(1,1000,1000,1000,1000)
	SimulationManager.submit_command("build",{"player_id":1,"unit_ids":[worker],"building_type":"house","position":Vector3(0,0,8)})
	await tick();await tick()
	check(visual(worker).a!=tag and visual(worker).a!=7,kind+" construction clears mining props")
func _ready()->void:
	get_tree().create_timer(55,true,false,true).timeout.connect(func():get_tree().quit(2))
	$Camera3D.position=Vector3(4,7,12);$Camera3D.look_at(Vector3(3,.5,0))
	await cycle("gold",8)
	await cycle("stone",9)
	var data:Dictionary=renderer._visual_catalog.FARMER_DATA
	check(data.clips.has("mine") and data.clips.mine.frames==24,"single shared mining VAT clip")
	check(data.clips.has("carry_wood_walk") and data.clips.has("berry_pick"),"approved wood and berry clips retained")
	print("MINING_V1_CHECK %s checks=%d" % ["FAIL" if failed else "PASS",checks])
	get_tree().quit(1 if failed else 0)

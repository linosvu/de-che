extends Node3D
var failed:=false
var checks:=0
@onready var renderer=$WorldRenderer
func check(ok:bool,message:String)->void:
	checks+=1
	if not ok:failed=true;push_error("BERRY_V1 "+message)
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
	SimulationManager.set_game_speed(2)
	SimulationManager.debug_set_stockpile(1,0,0,0,0)
	SimulationManager.debug_spawn_building("mill",1,Vector3(10,0,0))
	var tree:int=SimulationManager.debug_spawn_resource("food",Vector3.ZERO,12,1,1)
	var worker:int=SimulationManager.debug_spawn_unit("villager",1,Vector3(-1.2,0,0))
	$Camera3D.position=Vector3(5,8,12);$Camera3D.look_at(Vector3(4,.6,0))
	await tick();await tick()
	SimulationManager.submit_command("gather",{"player_id":1,"unit_ids":[worker],"resource_id":tree})
	var saw_chop:=false;var saw_full:=false;var saw_partial:=false;var saw_deposit:=false
	for i in 1000:
		await tick()
		var info:Dictionary=renderer.get_unit_info(worker)
		var v:=visual(worker)
		if info.behavior=="gathering" and not saw_chop:
			saw_chop=true;check(v.b==1 and v.a==6,"picking uses berry basket, not hoe")
			check(absf(renderer._render_registry.unit_info(worker).facing_y-PI/2)<.02,"already-in-range villager faces bush")
		if info.behavior=="moving" and int(info.carried_amount)>0:
			if not saw_full and int(info.carried_amount)==10:
				saw_full=true;check(v.b==4 and v.a==5 and v.r>=0,"full load selects berry carry")
				var batch:Dictionary=renderer._batches[renderer._slots[worker].key]
				check(batch.mm.use_colors,"explicit instance colors preserve bark palette")
				check(batch.mm.buffer.size()==batch.mm.instance_count*20,"white color and custom data have correct buffer stride")
			if int(info.carried_amount)==2 and not saw_partial:
				saw_partial=true;check(v.b==4 and v.a==5,"last partial load also carries basket")
		if SimulationManager.debug_stockpile_amount(1,"food")==12:
			saw_deposit=true
			check(int(info.carried_amount)==0 and v.a!=5 and v.b!=4,"deposit removes filled basket and carry pose")
			break
	check(saw_chop and saw_full and saw_partial and saw_deposit,"complete gather-return-deposit cycle with partial last load")
	# Stop with cargo, change resource, then interrupt with construction: no stale bundle.
	var fixture=preload("res://scenes/benchmark/CarryWoodV1Fixture.cs").new()
	fixture.cargo(SimulationManager,worker,"food",3)
	await tick();await tick()
	check(visual(worker).b==4 and visual(worker).a==5 and is_zero_approx(visual(worker).r),"idle villager keeps basket support pose")
	SimulationManager.set_game_speed(0)
	await get_tree().process_frame
	var frozen:float=renderer._crowd_time
	await get_tree().create_timer(.15).timeout
	check(is_equal_approx(frozen,renderer._crowd_time),"pause freezes basket animation")
	SimulationManager.set_game_speed(2)
	for resource in ["wood","gold","stone"]:
		fixture.cargo(SimulationManager,worker,resource,3)
		await tick();await tick()
		check(visual(worker).a!=5,"other resources do not use berry basket: "+resource)
	fixture.cargo(SimulationManager,worker,"food",3)
	SimulationManager.debug_set_stockpile(1,1000,1000,1000,1000)
	SimulationManager.submit_command("build",{"player_id":1,"unit_ids":[worker],"building_type":"house","position":Vector3(0,0,8)})
	await tick();await tick()
	check(visual(worker).a!=5 and visual(worker).b!=4,"construction order hides basket even with carried food")
	preload("res://scenes/benchmark/BerryV1Fixture.cs").new().farm_pose(SimulationManager,worker)
	await tick();await tick()
	check(visual(worker).a==10 and visual(worker).b==1,"farming uses dedicated hoe, not berry picking")
	print("BERRY_V1_CHECK %s checks=%d" % ["FAIL" if failed else "PASS",checks])
	get_tree().quit(1 if failed else 0)

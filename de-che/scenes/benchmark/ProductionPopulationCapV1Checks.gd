extends Node3D
var failed := false
var checks := 0
@onready var renderer = $WorldRenderer
func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("PRODUCTION_POPULATION_CAP_V1 " + message)
func ticks(n: int = 3) -> void:
	for i in n: await SimulationManager.tick_completed
	await get_tree().process_frame
func _ready() -> void:
	get_tree().create_timer(30,true,false,true).timeout.connect(func(): get_tree().quit(2))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	var fixture = preload("res://scenes/benchmark/ProductionPopulationCapV1Fixture.cs").new()
	var a: int = SimulationManager.debug_spawn_building("town_center",1,Vector3.ZERO)
	var b: int = SimulationManager.debug_spawn_building("town_center",1,Vector3(18,0,0))
	fixture.fill(SimulationManager)
	SimulationManager.debug_set_stockpile(1,10000,10000,10000,10000)
	await ticks()
	for id in [a,b]:
		SimulationManager.submit_command("produce_unit",{"player_id":1,"building_id":id,"unit_type":"villager"})
	await ticks()
	fixture.finish(SimulationManager)
	await ticks()
	var info: Dictionary = renderer.get_building_info(b)
	check(renderer.unit_ids().size()==20,"two producers cannot exceed population twenty")
	check(bool(info.get("production_population_blocked",false)),"blocked population flag reaches renderer")
	check(info.construction_queue.size()==1,"blocked unit remains queued")
	var panel = preload("res://ui/hud/SelectionPanel.gd").new()
	add_child(panel)
	panel.show_building(info)
	check(panel._detail.text.contains(LocaleService.t("hud.production_population_blocked")),"selection panel explains population waiting")
	await ticks(12)
	check(renderer.unit_ids().size()==20,"repeated ticks do not spawn past cap")
	fixture.free_slot(SimulationManager)
	await ticks()
	info = renderer.get_building_info(b)
	check(info.construction_queue.is_empty(),"queue resumes when a slot becomes free")
	check(not bool(info.get("production_population_blocked",true)),"waiting flag clears after resume")
	print("PRODUCTION_POPULATION_CAP_V1_CHECK %s checks=%s" % ["FAIL" if failed else "PASS",checks])
	get_tree().quit(1 if failed else 0)

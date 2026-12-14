extends Node3D
var failed := false
var checks := 0
@onready var renderer = $WorldRenderer
func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("BUILDING_NAVIGATION_V1 " + message)
func ticks() -> void:
	for i in 3:
		await SimulationManager.tick_completed
	await get_tree().physics_frame
	await get_tree().physics_frame
func solid(id: int) -> bool:
	return not renderer._buildings[id].get_node("NavBody").get_child(0).disabled
func _ready() -> void:
	get_tree().create_timer(30, true, false, true).timeout.connect(func(): get_tree().quit(2))
	SimulationManager.initialize_game({"debug_units_per_player": 0})
	var fixture = preload("res://scenes/benchmark/BuildingNavigationV1Fixture.cs").new()
	fixture.configure(SimulationManager)
	# Exercise both real simulation diffs and the deferred physics shape update.
	var farm: int = SimulationManager.debug_spawn_building("farm", 1, Vector3(0,0,0))
	var house: int = SimulationManager.debug_spawn_building("house", 1, Vector3(10,0,0))
	var farm_site: int = fixture.site(SimulationManager, "farm", Vector3(0,0,10))
	var house_site: int = fixture.site(SimulationManager, "house", Vector3(10,0,10))
	await ticks()
	check(not solid(farm), "completed field has no solid body")
	check(not solid(farm_site), "field foundation has no solid body")
	check(solid(house), "completed house remains solid")
	check(solid(house_site), "waiting house foundation remains solid")
	check(fixture.walkable(SimulationManager, Vector3.ZERO), "field is open in core walk grid")
	check(not fixture.walkable(SimulationManager, Vector3(10,0,0)), "house is blocked in core walk grid")
	SimulationManager.debug_set_building_hp(house, 10)
	await ticks()
	check(solid(house), "damaged house keeps its full obstacle")
	SimulationManager.debug_set_building_hp(house_site, 0)
	await ticks()
	check(not renderer._buildings.has(house_site), "dead foundation is removed")
	check(fixture.walkable(SimulationManager, Vector3(10,0,10)), "removed foundation opens walking space")
	print("BUILDING_NAVIGATION_V1_CHECK %s checks=%s" % ["FAIL" if failed else "PASS", checks])
	get_tree().quit(1 if failed else 0)

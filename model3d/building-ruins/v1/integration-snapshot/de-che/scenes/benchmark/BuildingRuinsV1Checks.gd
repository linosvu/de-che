extends Node3D
var failed := false
var checks := 0
@onready var renderer = $WorldRenderer
func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("BUILDING_RUINS_V1 " + message)
func ticks(n: int = 3) -> void:
	for i in n:
		await SimulationManager.tick_completed
	await get_tree().process_frame
func _ready() -> void:
	get_tree().create_timer(30,true,false,true).timeout.connect(func(): get_tree().quit(2))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	preload("res://scenes/benchmark/BuildingNavigationV1Fixture.cs").new().configure(SimulationManager)
	var fixture = preload("res://scenes/benchmark/BuildingRuinsV1Fixture.cs").new()
	var position_a := Vector3(-5,0,0)
	var position_b := Vector3(6,0,0)
	var a: int = SimulationManager.debug_spawn_building("house",1,position_a)
	var b: int = SimulationManager.debug_spawn_building("blacksmith",1,position_b)
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(30,24)
	ground.mesh = plane
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(.27,.36,.17)
	ground.material_override = mat
	add_child(ground)
	$Camera3D.position = Vector3(12,14,18)
	$Camera3D.look_at(Vector3(0,0,0))
	await ticks()
	check(renderer._building_ruins_v1.entries.is_empty(),"living buildings do not produce ruins")
	fixture.destroy(SimulationManager,a)
	fixture.destroy(SimulationManager,b)
	await ticks(10)
	var ruins = renderer._building_ruins_v1
	check(not renderer._buildings.has(a) and not renderer._buildings.has(b),"combat removes both buildings")
	check(ruins.entries.size()==2,"combat creates foundation stamps")
	if ruins.entries.size()==2:
		for entry: Dictionary in ruins.entries:
			check(entry.node is MeshInstance3D and entry.node.get_child_count()==0,"ruin has only visual geometry, no collider")
			check(entry.node.mesh.get_aabb().size.y<.2,"foundation stamp stays low")
		check(ruins.entries[0].node.mesh.get_aabb().size.x<ruins.entries[1].node.mesh.get_aabb().size.x,"footprint follows building size")
	check(preload("res://scenes/benchmark/BuildingNavigationV1Fixture.cs").new().walkable(SimulationManager,position_a),"destroyed house opens core navigation")
	# Capture is optional; headless checks must not wait for a rendered frame.
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="):
			SimulationManager.set_game_speed(0)
			await RenderingServer.frame_post_draw
			get_viewport().get_texture().get_image().save_png(arg.substr(10))
			SimulationManager.set_game_speed(1)
	SimulationManager.debug_spawn_building("house",1,position_a)
	await ticks()
	check(ruins.entries.size()==1,"rebuilding clears only overlapping stamp")
	SimulationManager.set_game_speed(0)
	var age: float = ruins.entries[0].time if not ruins.entries.is_empty() else 0.0
	await get_tree().create_timer(.1).timeout
	check(ruins.entries.is_empty() or is_equal_approx(float(ruins.entries[0].time),age),"pause freezes ruin lifetime")
	SimulationManager.set_game_speed(1)
	ruins.update(181.0)
	check(ruins.entries.is_empty(),"old stamps expire")
	# Fields replaced after harvest are not destruction remains.
	var dummy := Node3D.new()
	dummy.set_meta("building_type","farm")
	dummy.set_meta("depleted_farm_v1",true)
	ruins.add(renderer,999,dummy)
	check(ruins.entries.is_empty(),"farm replacement does not create building rubble")
	dummy.free()
	var farm: int = SimulationManager.debug_spawn_building("farm",1,Vector3(0,0,10))
	await ticks()
	fixture.destroy(SimulationManager,farm)
	await ticks(10)
	check(not renderer._buildings.has(farm) and ruins.entries.size()==1,"an active farm destroyed in combat leaves a stamp")
	ruins.clear()
	var source: Node3D = renderer._buildings.values()[0]
	for i in 130:
		ruins.add(renderer,1000+i,source)
	check(ruins.entries.size()==128,"ruin count is bounded")
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	check(ruins.entries.is_empty(),"new game clears old stamps")
	print("BUILDING_RUINS_V1_CHECK %s checks=%s" % ["FAIL" if failed else "PASS",checks])
	get_tree().quit(1 if failed else 0)

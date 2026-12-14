extends Node3D
var failed:=false
@onready var renderer=$WorldRenderer
func check(ok: bool,message: String) -> void:
	if not ok:
		failed=true
		push_error("UNIT_SPACING_CHECK FAIL: "+message)
func ticks(count: int) -> void:
	for i in count: await SimulationManager.tick_completed
func minimum(ids: Array) -> float:
	var gap:=INF
	for i in ids.size():
		for j in range(i+1,ids.size()):
			var a: Vector3=SimulationManager.get_unit_position(ids[i])
			var b: Vector3=SimulationManager.get_unit_position(ids[j])
			gap=minf(gap,Vector2(a.x,a.z).distance_to(Vector2(b.x,b.z)))
	return gap
func _ready() -> void:
	print("UNIT_SPACING_STAGE ready")
	get_tree().create_timer(30.0,true,false,true).timeout.connect(func():get_tree().quit(2))
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size=Vector2i(1600,900)
	Engine.max_fps=144
	Engine.time_scale=4
	var ground:=preload("res://nodes/visuals/TerrainVisual.gd").new()
	add_child(ground)
	$Camera3D.position=Vector3(15,24,26)
	$Camera3D.look_at(Vector3(0,0,1))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	print("UNIT_SPACING_STAGE initialized")
	preload("res://scenes/benchmark/WorkerGameplayFixture.cs").new().configure(SimulationManager)
	# Keep both sides alive so the short fixture does not end by annihilation.
	SimulationManager.debug_spawn_building("town_center",2,Vector3(45,0,45))
	SimulationManager.debug_set_stockpile(1,1000,1000,1000,1000)
	SimulationManager.debug_spawn_building("barracks",1,Vector3(-10,0,-2))
	var workers: Array=[]
	var soldiers: Array=[]
	for i in 3:
		workers.append(SimulationManager.debug_spawn_unit("villager",1,Vector3(-3.4+i*.12,0,4)))
		soldiers.append(SimulationManager.debug_spawn_unit("militiaman",1,Vector3(6+i*.12,0,-5)))
	await ticks(2)
	print("UNIT_SPACING_STAGE spawned tick=",SimulationManager.current_tick)
	SimulationManager.submit_command("build",{"player_id":1,"unit_ids":workers,"building_type":"house","position":Vector3(0,0,4)})
	await ticks(100)
	print("UNIT_SPACING_STAGE built tick=",SimulationManager.current_tick)
	check(minimum(workers)>=1.4,"workers stand apart at a flat building edge")
	check(minimum(soldiers)>=1.48,"idle soldiers spread apart")
	for id in workers: check(renderer.get_unit_info(id).behavior=="building","spaced workers keep building")
	var selected: Array=[]
	for id in workers+soldiers: selected.append(renderer.get_unit_info(id))
	SelectionManager.select_many(selected,false)
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	var directory:=ProjectSettings.globalize_path("res://../docs/art/unit-spacing")
	DirAccess.make_dir_recursive_absolute(directory)
	get_viewport().get_texture().get_image().save_png(directory+"/building-and-soldiers.png")
	print("UNIT_SPACING_GAPS workers=%s soldiers=%s" % [minimum(workers),minimum(soldiers)])
	# A stationary crowd should finish relaxing, rather than drifting every frame.
	var positions: Array=[]
	for id in soldiers: positions.append(SimulationManager.get_unit_position(id))
	await ticks(20)
	for i in soldiers.size(): check(SimulationManager.get_unit_position(soldiers[i])==positions[i],"settled soldiers do not jitter")
	Engine.time_scale=1
	print("UNIT_SPACING_CHECK "+("FAIL" if failed else "PASS"))
	get_tree().quit(1 if failed else 0)

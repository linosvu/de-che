extends Node3D
var failed:=false
@onready var renderer=$WorldRenderer
@onready var camera: Camera3D=$Camera3D

func check(ok: bool, message: String) -> void:
	if not ok:
		failed=true
		push_error("TERRAIN_CHECK FAIL: "+message)

func capture(path: String, focus: Vector3, distance: float) -> void:
	camera.position=focus+Vector3(0,sin(deg_to_rad(50))*distance,cos(deg_to_rad(50))*distance)
	camera.look_at(focus)
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(path)

func _ready() -> void:
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size=Vector2i(1600,900)
	Engine.max_fps=120
	var terrain:=preload("res://nodes/visuals/TerrainVisual.gd").new()
	terrain.land_size=Vector2(128,128)
	add_child(terrain)
	SimulationManager.initialize_game({"debug_units_per_player":0})
	var town: int=SimulationManager.debug_spawn_building("town_center",1,Vector3.ZERO)
	SimulationManager.debug_spawn_building("house",1,Vector3(12,0,-3))
	var worker: int=SimulationManager.debug_spawn_unit("villager",1,Vector3(4,0,7))
	for i in 18: SimulationManager.debug_spawn_resource("wood",Vector3((i%6-2.5)*2.5,0,-12-int(i/6)*2.5),125,1,1)
	for i in 4: await SimulationManager.tick_completed
	await get_tree().process_frame
	check(terrain._buildings.size()==2,"building dirt tracks live buildings")
	var center: Color=terrain._mask.get_pixel(terrain._mask.get_width()/2,terrain._mask.get_height()/2)
	check(center.r>.9,"dirt below town footprint")
	check(terrain._mask.get_pixel(10,10).r<.01,"no building dirt in distant grass")
	var rebuilds: int=terrain.mask_rebuilds
	SimulationManager.debug_set_building_hp(town,1800)
	for i in 5: await SimulationManager.tick_completed
	await get_tree().process_frame
	check(terrain.mask_rebuilds==rebuilds,"health/tick changes do not rebake dirt mask")
	for texture: Texture2D in [terrain.GRASS,terrain.DIRT,terrain.SAND,terrain.GRASS_NORMAL,terrain.DIRT_NORMAL,terrain.SAND_NORMAL]:
		check(texture.get_image().has_mipmaps(),"terrain tile has mipmaps")
	SelectionManager.select_single(worker)
	var directory: String=ProjectSettings.globalize_path("res://../docs/art/terrain")
	await capture(directory+"/village.png",Vector3(2,0,0),42)
	await capture(directory+"/coast.png",Vector3(61,0,5),57)
	await capture(directory+"/large-area.png",Vector3.ZERO,140)
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	check(terrain._buildings.is_empty() and terrain._mask.get_pixel(128,128).r<.01,"new match clears old dirt")
	terrain.configure(Vector2(4096,4096),71)
	check(terrain._mask.get_width()==2048,"mask memory bounded on largest map")
	check((terrain.mesh as PlaneMesh).size==Vector2(4608,4608),"visual ocean outside original playable bounds")
	check(not terrain.contains_ground(Vector3(2050,0,0)),"ocean excluded from ground commands")
	print("TERRAIN_CHECK "+("FAIL" if failed else "PASS"))
	get_tree().quit(1 if failed else 0)

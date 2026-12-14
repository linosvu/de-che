extends Node3D
## Compare real GPU silhouettes against mouse picking, including stretched windows.
var failed := false
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $Camera3D

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error("PICKING_CHECK FAIL: "+message)

func solid(color: Color) -> StandardMaterial3D:
	var material := StandardMaterial3D.new()
	material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	material.albedo_color = color
	return material

func _ready() -> void:
	Engine.max_fps = 120
	get_viewport().set_disable_input(true)
	SimulationManager.initialize_game({"debug_units_per_player":0})
	var town: int = SimulationManager.debug_spawn_building("town_center",1,Vector3.ZERO)
	# Dense rows in front of and behind the house reveal category/depth priority bugs.
	for z in [-6.,6.]:
		for x in [-4.,-2.,0.,2.,4.]:
			SimulationManager.debug_spawn_resource("wood",Vector3(x,0,z),125,1,1)
	for i in 3: await SimulationManager.tick_completed
	await get_tree().process_frame
	renderer.set_process(false)
	var samples := 0
	var empty_samples := 0
	for stretch in [false,true]:
		get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_CANVAS_ITEMS if stretch else Window.CONTENT_SCALE_MODE_DISABLED
		get_window().content_scale_size = Vector2i(960,540) if stretch else Vector2i.ZERO
		get_window().size = Vector2i(1600,900)
		await get_tree().process_frame
		for distance in [25.,55.,110.]:
			camera.position = Vector3(0,sin(deg_to_rad(50))*distance,cos(deg_to_rad(50))*distance)
			camera.look_at(Vector3.ZERO)
			renderer._update_static_lods()
			var root: Node3D = renderer._buildings[town]
			root.get_node("Body").material_override = solid(Color.RED)
			root.get_node("HpBar").hide()
			for batch in renderer._res_batches.values(): batch.crown_mmi.material_override = solid(Color.GREEN)
			await RenderingServer.frame_post_draw
			var picture := get_viewport().get_texture().get_image()
			var logical := get_viewport().get_visible_rect().size
			var scale := Vector2(picture.get_size()) / logical
			var errors := 0
			var tree_samples := 0
			var house_samples := 0
			# Ignore antialiasing boundaries: all four surrounding pixels must agree.
			for y in range(8,picture.get_height()-8,13):
				for x in range(8,picture.get_width()-8,13):
					var color := picture.get_pixel(x,y)
					var is_tree := color.g > .95 and color.r < .05 and color.b < .05
					var is_house := color.r > .95 and color.g < .05 and color.b < .05
					var is_empty := color.r < .01 and color.g < .01 and color.b < .01
					if not (is_tree or is_house or is_empty): continue
					var interior := true
					for offset in [Vector2i(-2,0),Vector2i(2,0),Vector2i(0,-2),Vector2i(0,2)]:
						if not picture.get_pixel(x+offset.x,y+offset.y).is_equal_approx(color): interior = false
					if not interior: continue
					var screen := Vector2(x+.5,y+.5)/scale
					var hit: Dictionary = renderer.pick_at_screen(camera,screen)
					var expected := "resource" if is_tree else ("building" if is_house else "")
					if hit.get("kind","") != expected:
						errors += 1
						if errors < 4: print("PICK_MISMATCH screen=%s expected=%s hit=%s" % [screen,expected,hit])
					if is_tree: tree_samples += 1
					if is_house: house_samples += 1
					if is_empty: empty_samples += 1
					samples += 1
			check(errors==0,"GPU silhouette matches ray hits stretch=%s distance=%s errors=%s" % [stretch,distance,errors])
			check(tree_samples>0 and house_samples>0,"both visible categories tested")
			print("PICK_ORACLE stretch=%s zoom=%s viewport=%s texture=%s trees=%s house=%s errors=%s" % [stretch,distance,logical,picture.get_size(),tree_samples,house_samples,errors])
	# Check the actual input handler uses that same nearest visible target.
	var rig := preload("res://nodes/camera/CameraController.gd").new()
	rig.name = "Rig"
	var input_camera := Camera3D.new()
	input_camera.name = "Camera3D"
	rig.add_child(input_camera)
	add_child(rig)
	rig.set_process(false)
	input_camera.current = true
	input_camera.global_transform = camera.global_transform
	input_camera.fov = camera.fov
	var handler := preload("res://nodes/input/GameInputHandler.gd").new()
	handler.renderer_path = NodePath("../WorldRenderer")
	handler.camera_rig_path = NodePath("../Rig")
	add_child(handler)
	var worker: int = SimulationManager.debug_spawn_unit("villager",1,Vector3(12,0,0))
	for i in 3: await SimulationManager.tick_completed
	await get_tree().process_frame
	for height in [.15,.85,1.6]:
		var screen := input_camera.unproject_position(Vector3(12,height,0))
		handler._click_select(screen,false)
		check(SelectionManager.selected_unit_ids.has(worker),"click farmer feet/body/head at rendered position")
	var isolated_tree: int = SimulationManager.debug_spawn_resource("wood",Vector3(16,0,5),125,1,1)
	for i in 2: await SimulationManager.tick_completed
	renderer._flush_pending_resources()
	await get_tree().process_frame
	var canopy := input_camera.unproject_position(Vector3(16,2,5))
	handler._command_at(canopy)
	check(renderer._marked_id==isolated_tree and renderer._marked_kind=="resource","right click chooses the visible tree ID")
	for i in 65: await SimulationManager.tick_completed
	check(int(renderer.get_unit_info(worker).get("carried_amount",0))>0,"right click visible tree starts gathering")
	var ground := Vector3(20,0,5)
	var ground_screen := input_camera.unproject_position(ground)
	check(renderer.pick_at_screen(input_camera,ground_screen).is_empty(),"empty ground beside forest has no target")
	handler._command_at(ground_screen)
	for i in 2: await SimulationManager.tick_completed
	check(SimulationManager.debug_unit_state(worker).target_position.distance_to(ground)<.1,"right click ground moves to that ground coordinate")
	# Capture with the regular materials, after the silhouette comparison.
	for batch in renderer._res_batches.values():
		batch.crown_mmi.material_override = renderer._static_catalog.pine_materials[batch.lod]
	var house: Node3D = renderer._buildings[town]
	house.get_node("Body").material_override = renderer._static_catalog.town_material(1,renderer.TEAM_COLORS[1],int(house.get_meta("visual_lod")))
	input_camera.position = Vector3(7,35,30)
	input_camera.look_at(Vector3(5,0,0))
	renderer.set_process(true)
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="): get_viewport().get_texture().get_image().save_png(arg.substr(10))
	print("PICKING_CHECK %s samples=%s empty=%s" % ["FAIL" if failed else "PASS",samples,empty_samples])
	get_tree().quit(1 if failed else 0)

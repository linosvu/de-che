extends Node3D
var failed := false
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $Camera3D

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error("MILITIA_CHECK FAIL: "+message)

func ticks(count: int) -> void:
	for i in count: await SimulationManager.tick_completed
	await get_tree().process_frame
	await get_tree().process_frame

func _ready() -> void:
	get_tree().create_timer(45.0,true,false,true).timeout.connect(func(): get_tree().quit(2))
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1280,720)
	camera.position = Vector3(5,7,10)
	camera.look_at(Vector3.ZERO)
	SimulationManager.initialize_game({"debug_units_per_player":0})
	preload("res://scenes/benchmark/WorkerGameplayFixture.cs").new().configure(SimulationManager)
	var local: int = SimulationManager.debug_spawn_unit("militiaman",1,Vector3.ZERO)
	var other: int = SimulationManager.debug_spawn_unit("militiaman",2,Vector3(-24,0,0))
	var villager: int = SimulationManager.debug_spawn_unit("villager",1,Vector3(0,0,4))
	var fallback: int = SimulationManager.debug_spawn_unit("spearman",1,Vector3(4,0,4))
	await ticks(3)
	var catalog = renderer._visual_catalog
	for lod in 3:
		var mesh: Mesh = catalog.militia_meshes[lod]
		var arrays := mesh.surface_get_arrays(0)
		check(mesh.get_surface_count()==1,"single surface")
		check(arrays[Mesh.ARRAY_INDEX].size()/3==[1100,1058,956][lod],"triangle budget")
		check(mesh.shadow_mesh==null,"shadow vertices retain animation tags")
		check(absf(mesh.get_aabb().position.y)<.001 and absf(mesh.get_aabb().size.y-1.77)<.01,"ground pivot and height")
		var data: Dictionary = catalog.MILITIA_DATA.lods[lod]
		var animation: Image = catalog.MILITIA_TEXTURES[lod].get_image()
		check(animation.get_size()==Vector2i(int(data.vat_width),int(data.vat_height)),"VAT size matches LOD")
		var vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
		var tags: PackedVector2Array = arrays[Mesh.ARRAY_TEX_UV2]
		var rest_error := 0.0
		for i in vertices.size():
			var column := int(floor(tags[i].x*data.vat_width))
			check(column>=0 and column<int(data.vat_width),"VAT column bounds")
			var p := animation.get_pixel(column,0)
			rest_error=maxf(rest_error,vertices[i].distance_to(Vector3(p.r,p.g,p.b)))
		check(rest_error<.004,"GLB vertices align to VAT rest positions")
		var has_team := false
		var has_plain := false
		for tag in arrays[Mesh.ARRAY_TEX_UV2]:
			has_team = has_team or tag.y>.9
			has_plain = has_plain or tag.y<.1
		check(has_team and has_plain,"team mask imported")
		for clip_name in ["idle","walk","run","attack"]:
			var clip: Dictionary = catalog.MILITIA_DATA.clips[clip_name]
			var max_motion := 0.0
			for column in int(data.vat_width):
				var p0 := animation.get_pixel(column,int(clip.offset))
				var p1 := animation.get_pixel(column,int(clip.offset+clip.frames/3))
				max_motion=maxf(max_motion,Vector3(p0.r,p0.g,p0.b).distance_to(Vector3(p1.r,p1.g,p1.b)))
			check(max_motion>(.005 if clip_name=="idle" else .05),"real motion in "+clip_name)
	var batch: Dictionary = renderer._batches[renderer._slots[local].key]
	var enemy: Dictionary = renderer._batches[renderer._slots[other].key]
	check(batch.mm.use_custom_data and batch.militia,"animated militia batch")
	check(batch.mmi.material_override!=enemy.mmi.material_override,"separate owner colors")
	check(batch.mmi.material_override==catalog.militia_material(1,renderer.TEAM_COLORS[1]),"shared owner material")
	check(enemy.mmi.material_override.next_pass==null,"enemy has no occluded reveal")
	check(renderer._batches[renderer._slots[villager].key].farmer,"villager VAT preserved")
	check(not renderer._batches[renderer._slots[fallback].key].mm.use_custom_data,"other unit fallback preserved")
	check(batch.mm.get_instance_transform(0).origin.y==0.0,"runtime feet grounded")
	SimulationManager.submit_command("move",{"player_id":1,"unit_ids":[local],"destination":Vector3(3,0,0)})
	await ticks(5)
	check(batch.mm.get_instance_custom_data(0).r>.05,"walking follows simulation motion")
	SimulationManager.submit_command("stop",{"player_id":1,"unit_ids":[local]})
	await ticks(3)
	check(absf(batch.mm.get_instance_custom_data(0).r)<.01,"stop returns to idle")
	SimulationManager.submit_command("attack_move",{"player_id":1,"unit_ids":[local],"destination":Vector3(6,0,0)})
	await ticks(5)
	check(batch.mm.get_instance_custom_data(0).r<-.05,"attack move uses run clip")
	SimulationManager.submit_command("stop",{"player_id":1,"unit_ids":[local]})
	await ticks(3)
	var target: int = SimulationManager.debug_spawn_unit("villager",2,SimulationManager.get_unit_position(local)+Vector3(.7,0,0))
	SimulationManager.submit_command("attack",{"player_id":1,"unit_ids":[local],"target_id":target})
	await ticks(3)
	check(batch.mm.get_instance_custom_data(0).b==3,"simulation attack reaches GPU")
	check(batch.mm.get_instance_custom_data(0).g<0,"attack starts on per-unit clock")
	var target_info: Dictionary = renderer.get_unit_info(target)
	check(target_info.get("current_hp",999)<target_info.get("max_hp",0),"melee attack applies damage")
	var states: Array[int] = []
	for distance in [12.0,50.0,160.0]:
		camera.position=Vector3(0,sin(deg_to_rad(50))*distance,cos(deg_to_rad(50))*distance)
		camera.look_at(Vector3.ZERO)
		await get_tree().process_frame
		renderer._update_farmer_lod()
		states.append(renderer._farmer_lod)
		check(batch.mm.mesh==catalog.militia_meshes[renderer._farmer_lod],"LOD applied to militia")
		check(batch.mmi.material_override.get_shader_parameter("animation_texture")==catalog.MILITIA_TEXTURES[renderer._farmer_lod],"LOD swaps matching VAT")
	check(states==[0,1,2],"near/mid/far LOD: %s" % [states])
	SimulationManager.set_game_speed(0)
	await get_tree().process_frame
	var clock: float = renderer._crowd_time
	await get_tree().process_frame
	check(is_equal_approx(clock,renderer._crowd_time),"pause freezes animation")
	camera.position=Vector3(4,6,9)
	camera.look_at(Vector3.ZERO)
	renderer._update_farmer_lod()
	await get_tree().process_frame
	var p: Vector3 = renderer.get_visual_position(local)
	var hit: Dictionary = renderer.pick_at_screen(camera,camera.unproject_position(p+Vector3.UP*.9))
	check(hit.get("kind","")=="unit" and hit.get("id",-1)==local,"body picking")
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="): get_viewport().get_texture().get_image().save_png(arg.substr(10))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	check(renderer._batches.is_empty(),"reset clears crowd")
	print("MILITIA_CHECK "+("FAIL" if failed else "PASS"))
	get_tree().quit(1 if failed else 0)

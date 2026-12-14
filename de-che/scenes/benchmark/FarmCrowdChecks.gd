extends Node3D
## Dense-field smoke check with real building nodes and shared renderer assets.
var failed := false
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $Camera3D

func check(ok: bool, message: String) -> void:
	if not ok:
		failed=true
		push_error("FARM_CROWD FAIL: "+message)

func _ready() -> void:
	get_tree().create_timer(40.0,true,false,true).timeout.connect(func():get_tree().quit(2))
	get_window().size=Vector2i(1920,1080)
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_DISABLED
	get_viewport().set_disable_input(true)
	Engine.max_fps=120
	var ground:=MeshInstance3D.new()
	var plane:=PlaneMesh.new()
	plane.size=Vector2(240,240)
	ground.mesh=plane
	var material:=StandardMaterial3D.new()
	material.albedo_color=Color(.29,.34,.25)
	ground.material_override=material
	add_child(ground)
	for count in [100,300]:
		SimulationManager.initialize_game({"debug_units_per_player":0})
		SimulationManager.set_game_speed(1)
		var cols:=10 if count==100 else 20
		var rows: int=int(count)/cols
		for i in count:
			SimulationManager.debug_spawn_building("farm",1,Vector3((i%cols-(cols-1)*.5)*6.2,0,(int(i/cols)-(rows-1)*.5)*6.2))
		await SimulationManager.tick_completed
		await SimulationManager.tick_completed
		SimulationManager.set_game_speed(0)
		camera.position=Vector3(22,70,80) if count==100 else Vector3(28,125,145)
		camera.look_at(Vector3.ZERO)
		await get_tree().process_frame
		renderer._update_static_lods()
		for i in 30:await get_tree().process_frame
		check(renderer._buildings.size()==count,"all farm nodes registered")
		var lods: Array[int]=[0,0,0]
		for root: Node3D in renderer._buildings.values():
			var body: MeshInstance3D=root.get_node("Body")
			var lod:=int(root.get_meta("visual_lod"))
			lods[lod]+=1
			check(body.mesh==renderer._static_catalog.farm_meshes[lod],"shared LOD mesh")
			check(body.material_override==renderer._static_catalog.farm_material,"shared material")
			check(body.get_child_count()==0,"no per-plant nodes")
		var samples: Array[float]=[]
		var previous:=Time.get_ticks_usec()
		for i in 120:
			await get_tree().process_frame
			var now:=Time.get_ticks_usec()
			samples.append((now-previous)/1000.0)
			previous=now
		samples.sort()
		print("FARM_CROWD count=%s lod_counts=%s p95_frame_ms=%.2f fps_cap=120" % [count,lods,samples[int(samples.size()*.95)]])
		await RenderingServer.frame_post_draw
		for arg in OS.get_cmdline_user_args():
			if arg.begins_with("--capture=") and count==300:get_viewport().get_texture().get_image().save_png(arg.substr(10))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	check(renderer._buildings.is_empty(),"reset clears dense field")
	print("FARM_CROWD "+("FAIL" if failed else "PASS"))
	get_tree().quit(1 if failed else 0)

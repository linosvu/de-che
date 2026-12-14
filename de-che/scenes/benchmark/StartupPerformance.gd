extends Node
## Reproducible real Playground profiling. Does not write user settings/setup/save.
var options: Dictionary={}
var scene: Node

func value(key: String, fallback): return options.get(key,fallback)
func percentile(values: Array, fraction: float) -> float:
	if values.is_empty(): return 0.0
	values.sort()
	return float(values[mini(values.size()-1,int(values.size()*fraction))])

func _ready() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--"):
			var pair:=arg.substr(2).split("=",true,1)
			options[pair[0]]=pair[1] if pair.size()>1 else true
	Engine.max_fps=0
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	var quality:=int(value("quality",2))
	HubFlow.quality=quality
	var vp:=get_viewport()
	vp.msaa_3d=[Viewport.MSAA_DISABLED,Viewport.MSAA_2X,Viewport.MSAA_4X,Viewport.MSAA_8X][quality]
	vp.scaling_3d_scale=1.0
	# Fixed render target: OS/DPI/window resizing must not alter GPU workload.
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_VIEWPORT
	get_window().content_scale_size=Vector2i(int(value("width",1920)),int(value("height",1080)))
	get_window().size=Vector2i(1600,900)
	HubFlow.apply_render_quality()
	if options.has("scale"): vp.scaling_3d_scale=float(options.scale)
	RenderingServer.viewport_set_measure_render_time(vp.get_viewport_rid(),true)
	HubFlow.launch={"map_kind":"sample","map_id":str(value("map","skirmish2")),"map_seed":152847,"players":2,"ai_difficulty":"normal","civilization_id":"default","opponent_civilization_id":"default","win_mode":"annihilation"}
	HubFlow.armed=true
	scene=preload("res://scenes/m2/Playground.tscn").instantiate()
	add_child(scene)
	get_tree().create_timer(120.0,true,false,true).timeout.connect(func():get_tree().quit(2))
	while not SimulationManager.is_running: await get_tree().process_frame
	var renderer=scene.get_node("WorldRenderer")
	while renderer.pending_resource_count()>0: await get_tree().process_frame
	var rig=scene.get_node("CameraRig")
	rig.set_process(false)
	rig.set_process_input(false)
	var camera: Camera3D=rig.camera
	var focus: Vector3=SimulationManager.player_start(1)
	var distance:=float(value("distance",70))
	camera.global_position=focus+Vector3(0,sin(deg_to_rad(50))*distance,cos(deg_to_rad(50))*distance)
	camera.look_at(focus)
	var locals: Array=[]
	for id in renderer.unit_ids():
		if renderer.get_unit_info(id).player_id==1: locals.append(renderer.get_unit_info(id))
	SelectionManager.select_many(locals,false)
	await get_tree().create_timer(2.0).timeout
	renderer._update_static_lods()
	renderer._update_farmer_lod()
	if options.has("reference"):
		renderer._static_catalog.OCCLUDER_PASS.shader=preload("res://scenes/benchmark/static_occluder_reference.gdshader")
		for node in scene._hud.find_children("*","Control",true,false):
			if node.get_script()==preload("res://ui/hud/MinimapDisplay.gd"): node.cache_idle_motion=false
	if options.has("no-occlusion"):
		for mat in renderer._visual_catalog._materials.values(): mat.next_pass=null
		for mat in renderer._materials.values(): mat.next_pass=null
		renderer._ring_material.next_pass=null
	if options.has("no-occlusion") or options.has("no-stencil"):
		for mat in renderer._static_catalog.pine_materials: mat.next_pass=null
		for mat in renderer._static_catalog._town_materials.values(): mat.next_pass=null
		for mat in renderer._res_materials.values(): mat.next_pass=null
		renderer._bark_material.next_pass=null
		for root in renderer._buildings.values(): root.get_node("Body").material_override.next_pass=null
	if options.has("no-terrain"):
		var ground=scene.get_node("NavRegion/Ground/Mesh")
		var flat:=StandardMaterial3D.new()
		flat.albedo_color=Color(.42,.55,.32)
		ground.material_override=flat
	if options.has("no-hud"):
		scene._hud.hide()
		scene._hud.process_mode=Node.PROCESS_MODE_DISABLED
	if options.has("no-shadows"): scene.get_node("Sun").shadow_enabled=false
	await get_tree().create_timer(2.0).timeout
	SimulationManager.reset_tick_stats()
	var frames: Array=[]
	var gpu: Array=[]
	var render_cpu: Array=[]
	var process: Array=[]
	var draws: Array=[]
	var started:=Time.get_ticks_usec()
	var previous:=started
	while float(Time.get_ticks_usec()-started)/1000000.<float(value("measure",10)):
		await get_tree().process_frame
		var now:=Time.get_ticks_usec()
		frames.append(float(now-previous)/1000.)
		previous=now
		gpu.append(RenderingServer.viewport_get_measured_render_time_gpu(vp.get_viewport_rid()))
		render_cpu.append(RenderingServer.viewport_get_measured_render_time_cpu(vp.get_viewport_rid()))
		process.append(Performance.get_monitor(Performance.TIME_PROCESS)*1000.)
		draws.append(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME))
	var total:=float(Time.get_ticks_usec()-started)/1000.
	var result={"options":options,"viewport":str(vp.get_texture().get_size()),"msaa":vp.msaa_3d,"render_scale":vp.scaling_3d_scale,"units":SimulationManager.unit_count,"resources":SimulationManager.resource_count,"fps":frames.size()*1000./total,"frame_p50_ms":percentile(frames,.5),"frame_p99_ms":percentile(frames,.99),"gpu_p50_ms":percentile(gpu,.5),"gpu_p99_ms":percentile(gpu,.99),"render_cpu_p50_ms":percentile(render_cpu,.5),"process_p50_ms":percentile(process,.5),"draw_calls_p50":percentile(draws,.5),"tick_avg_ms":SimulationManager.avg_tick_ms,"emit_avg_ms":SimulationManager.avg_emit_ms,"cpu":OS.get_processor_name(),"gpu":RenderingServer.get_video_adapter_name()}
	print("STARTUP_PERF "+JSON.stringify(result))
	if options.has("out"):
		var file:=FileAccess.open(str(options.out),FileAccess.WRITE)
		file.store_string(JSON.stringify(result,"  "))
	if options.has("capture"):
		await RenderingServer.frame_post_draw
		vp.get_texture().get_image().save_png(str(options.capture))
	get_tree().quit()

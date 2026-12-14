extends Node3D
## Reproducible A/B on the real WorldRenderer + simulation. See docs/art pipeline.
var _units := 5000
var _capsules := false
var _fixed_lod := -1
var _elapsed := 0.0
var _frames := PackedFloat32Array()
var _last_usec := 0
var _draw_sum := 0.0
var _primitives_sum := 0.0
var _nodes_max := 0
var _capture := ""
var _finish := false
var _animate_all := false

func _ready() -> void:
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_DISABLED
	get_window().content_scale_factor=1.0
	get_window().size=Vector2i(1920,1080)
	Engine.max_fps=0
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	DisplayServer.window_set_flag(DisplayServer.WINDOW_FLAG_NO_FOCUS,true)
	get_viewport().set_disable_input(true)
	for arg in OS.get_cmdline_user_args():
		if arg == "--capsules": _capsules=true
		if arg == "--animate-all": _animate_all=true
		if arg.begins_with("--units="): _units=int(arg.get_slice("=",1))
		if arg.begins_with("--lod="): _fixed_lod=int(arg.get_slice("=",1))
		if arg.begins_with("--capture="): _capture=arg.get_slice("=",1)
	$WorldRenderer.use_farmer_visual = not _capsules
	if _fixed_lod >= 0:
		$WorldRenderer._farmer_lod=clampi(_fixed_lod,0,2)
		$WorldRenderer._lod_elapsed=-INF
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size=Vector2(180,160)
	ground.mesh=plane
	add_child(ground)
	$Camera3D.projection=Camera3D.PROJECTION_PERSPECTIVE
	$Camera3D.fov=30
	$Camera3D.position=Vector3(0,sin(deg_to_rad(50))*140,cos(deg_to_rad(50))*140)
	$Camera3D.look_at(Vector3.ZERO)
	SimulationManager.initialize_game({"debug_units_per_player":_units/2,"debug_unit_spacing":1.0,
		"debug_origin_x_1":-52.0,"debug_origin_x_2":2.0,
		"debug_origin_z_1":-25.0,"debug_origin_z_2":-25.0,"profile_simulation":true})
	await SimulationManager.tick_completed
	var ids: Array = []
	for id in $WorldRenderer.unit_ids():
		if ids.size() >= 25: break
		if $WorldRenderer.get_unit_info(id).get("player_id") == 1: ids.append(id)
	SimulationManager.submit_command("move",{"player_id":1,"unit_ids":ids,"destination":Vector3(-10,0,-40)})
	if _animate_all:
		# Render-only stress: preserve the actual batches, freeze CPU simulation/buffer writes.
		SimulationManager.set_game_speed(0)
		await get_tree().process_frame
		$WorldRenderer.set_process(false)
		for batch: Dictionary in $WorldRenderer._batches.values():
			var mm: MultiMesh = batch.mm
			if mm.use_custom_data:
				for i in batch.count:
					mm.set_instance_custom_data(i,Color(1.0,fmod(i*.6180339,1.0),0.0,0.0))
	_last_usec=Time.get_ticks_usec()

func _process(delta: float) -> void:
	if _last_usec == 0 or _finish: return
	var now := Time.get_ticks_usec()
	var ms := (now-_last_usec)/1000.0
	_last_usec=now
	_elapsed+=delta
	if _animate_all:
		$WorldRenderer._visual_catalog.set_time(_elapsed)
	if _elapsed < 3.0: return
	_frames.append(ms)
	_draw_sum+=Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)
	_primitives_sum+=Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME)
	_nodes_max=maxi(_nodes_max,int(Performance.get_monitor(Performance.OBJECT_NODE_COUNT)))
	if _elapsed >= 11.0:
		_finish=true
		_frames.sort()
		var sum_ms := 0.0
		for frame in _frames: sum_ms+=frame
		print("FARMER_BENCH capsules=%s animate_all=%s units=%d lod=%d render_size=%s frames=%d avg_ms=%.3f p99_ms=%.3f max_ms=%.3f fps=%.1f draws_avg=%.1f primitives_avg=%.0f nodes_max=%d tick_avg_ms=%.3f emit_avg_ms=%.3f" % [
			_capsules,_animate_all,$WorldRenderer.unit_count(),$WorldRenderer._farmer_lod,get_viewport().get_texture().get_size(),
			_frames.size(),sum_ms/_frames.size(),_frames[int(_frames.size()*.99)],_frames[-1],1000.0*_frames.size()/sum_ms,
			_draw_sum/_frames.size(),_primitives_sum/_frames.size(),_nodes_max,SimulationManager.avg_tick_ms,SimulationManager.avg_emit_ms])
		if not _capture.is_empty():
			await RenderingServer.frame_post_draw
			get_viewport().get_texture().get_image().save_png(_capture)
		get_tree().quit()

extends Node
## Replays a copied save; never alters the user's live match or save slots.
func median(values: Array) -> float:
	if values.is_empty(): return 0.0
	values.sort()
	return float(values[values.size()/2])
func _ready() -> void:
	Engine.max_fps = 0
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_VIEWPORT
	get_window().content_scale_size = Vector2i(1152,648)
	get_window().size = Vector2i(1152,648)
	HubFlow.launch = {"map_kind":"sample","map_id":"skirmish2","players":2,"ai_difficulty":"normal"}
	HubFlow.armed = true
	var scene = preload("res://scenes/m2/Playground.tscn").instantiate()
	add_child(scene)
	get_tree().create_timer(90,true,false,true).timeout.connect(func(): get_tree().quit(2))
	while not SimulationManager.is_running: await get_tree().process_frame
	var renderer = scene.get_node("WorldRenderer")
	var rig = scene.get_node("CameraRig")
	rig.set_process(false)
	rig.set_process_input(false)
	var camera: Camera3D = rig.camera
	var focus: Vector3 = SimulationManager.player_start(1)
	camera.global_position = focus + Vector3(0,85,70)
	camera.look_at(focus)
	var vp := get_viewport()
	RenderingServer.viewport_set_measure_render_time(vp.get_viewport_rid(),true)
	for speed in [0.0,1.0,2.0]:
		var error: String = SimulationManager.load_from_file("D:/APP/GAME1/docs/idle-fps-audit-v1/session-snapshot.json")
		if not error.is_empty():
			push_error(error)
			get_tree().quit(1)
			return
		SimulationManager.set_game_speed(speed)
		while renderer.pending_resource_count()>0: await get_tree().process_frame
		await get_tree().create_timer(1.5).timeout
		SimulationManager.reset_tick_stats()
		var frames: Array = []
		var gpu: Array = []
		var render_cpu: Array = []
		var draws: Array = []
		var start := Time.get_ticks_usec()
		var previous := start
		while Time.get_ticks_usec()-start<4000000:
			await get_tree().process_frame
			var now := Time.get_ticks_usec()
			frames.append(float(now-previous)/1000.0)
			previous = now
			gpu.append(RenderingServer.viewport_get_measured_render_time_gpu(vp.get_viewport_rid()))
			render_cpu.append(RenderingServer.viewport_get_measured_render_time_cpu(vp.get_viewport_rid()))
			draws.append(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME))
		print("IDLE_SESSION_PERF "+JSON.stringify({"speed":speed,"fps":frames.size()*1000000.0/float(Time.get_ticks_usec()-start),"frame_p50_ms":median(frames),"gpu_p50_ms":median(gpu),"render_cpu_p50_ms":median(render_cpu),"draw_calls_p50":median(draws),"tick_avg_ms":SimulationManager.avg_tick_ms,"emit_avg_ms":SimulationManager.avg_emit_ms,"units":SimulationManager.unit_count,"resources":SimulationManager.resource_count,"viewport":str(vp.get_texture().get_size())}))
	get_tree().quit()

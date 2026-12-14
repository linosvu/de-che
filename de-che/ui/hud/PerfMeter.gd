extends Label
## Góc phải trên: FPS / CPU / RAM, chữ trắng không nền, cập nhật theo thời gian thực.

const REFRESH_SECONDS := 0.25
const FRAME_BUDGET := 1.0 / 60.0

var _accum := 0.0
var _frames := 0
var _process_sum := 0.0
var _last_usec := 0
var _capture_start := 0
var _capture_frames: Array = []
var _capture_gpu: Array = []
var _capture_render_cpu: Array = []
var _capture_directory := "user://diagnostics"


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	anchor_left = 1.0
	anchor_right = 1.0
	anchor_top = 0.0
	anchor_bottom = 0.0
	offset_left = -300
	offset_right = -8
	offset_top = 38
	offset_bottom = 58
	horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	add_theme_font_size_override("font_size", 13)
	add_theme_color_override("font_color", Color(1.0, 1.0, 1.0, 0.92))
	add_theme_color_override("font_outline_color", Color(0.0, 0.0, 0.0, 0.55))
	add_theme_constant_override("outline_size", 2)
	text = "FPS —  ·  CPU —  ·  RAM —"
	tooltip_text = LocaleService.t("hud.perf_capture_hint")

func _input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo and event.keycode==KEY_F10:
		if _capture_start!=0: return
		_capture_frames.clear()
		_capture_gpu.clear()
		_capture_render_cpu.clear()
		RenderingServer.viewport_set_measure_render_time(get_viewport().get_viewport_rid(),true)
		_capture_start=Time.get_ticks_usec()
		tooltip_text=LocaleService.t("hud.perf_capturing")
		get_viewport().set_input_as_handled()


func _process(delta: float) -> void:
	var now := Time.get_ticks_usec()
	if _last_usec == 0:
		_last_usec = now
		return
	var frame_ms:=float(now-_last_usec)/1000.0
	if _capture_start!=0:
		_capture_frames.append(frame_ms)
		var rid:=get_viewport().get_viewport_rid()
		var gpu:=RenderingServer.viewport_get_measured_render_time_gpu(rid)
		if gpu>0: _capture_gpu.append(gpu)
		_capture_render_cpu.append(RenderingServer.viewport_get_measured_render_time_cpu(rid))
		if now-_capture_start>=8000000: _save_capture()
	_accum += frame_ms/1000.0
	_last_usec = now
	_frames += 1
	_process_sum += float(Performance.get_monitor(Performance.TIME_PROCESS))
	if _accum < REFRESH_SECONDS:
		return
	var fps := float(_frames) / _accum
	var process_avg := _process_sum / float(maxi(_frames, 1))
	var ram_mb := float(Performance.get_monitor(Performance.MEMORY_STATIC)) / (1024.0 * 1024.0)
	text = "FPS %.0f  ·  CPU %.1f ms  ·  MEM %.0f MB" % [fps, process_avg * 1000.0, ram_mb]
	_accum = 0.0
	_frames = 0
	_process_sum = 0.0

func _sample(values: Array, fraction: float) -> float:
	if values.is_empty(): return 0.0
	values.sort()
	return float(values[mini(values.size()-1,int(values.size()*fraction))])

func _save_capture() -> void:
	_capture_start=0
	var total:=0.0
	for ms in _capture_frames: total+=float(ms)
	var vp:=get_viewport()
	var setup:=HubFlow.armed_match()
	var result={"time":Time.get_datetime_string_from_system(),"scene":get_tree().current_scene.scene_file_path,"map_id":setup.get("map_id",""),"map_size":setup.get("map_size",0),"units":SimulationManager.unit_count,"resources":SimulationManager.resource_count,"viewport_pixels":str(vp.get_texture().get_size()),"logical_viewport":str(vp.get_visible_rect().size),"window_size":str(get_window().size),"render_scale":vp.scaling_3d_scale,"msaa":vp.msaa_3d,"quality":HubFlow.quality,"vsync":DisplayServer.window_get_vsync_mode(),"fps_limit":Engine.max_fps,"debugger_attached":EngineDebugger.is_active(),"gpu":RenderingServer.get_video_adapter_name(),"cpu":OS.get_processor_name(),"frames":_capture_frames.size(),"fps":_capture_frames.size()*1000./maxf(total,.001),"frame_p50_ms":_sample(_capture_frames,.5),"frame_p99_ms":_sample(_capture_frames,.99),"gpu_p50_ms":_sample(_capture_gpu,.5),"gpu_p99_ms":_sample(_capture_gpu,.99),"render_cpu_p50_ms":_sample(_capture_render_cpu,.5),"tick_avg_ms":SimulationManager.avg_tick_ms,"emit_avg_ms":SimulationManager.avg_emit_ms}
	var directory:=_capture_directory
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(directory))
	var path:=directory+"/performance-"+Time.get_datetime_string_from_system().replace(":","-")+".json"
	var file:=FileAccess.open(path,FileAccess.WRITE)
	if file!=null:
		file.store_string(JSON.stringify(result,"  "))
		tooltip_text=ProjectSettings.globalize_path(path)
		print("PERF_CAPTURE "+tooltip_text)
	RenderingServer.viewport_set_measure_render_time(vp.get_viewport_rid(),false)

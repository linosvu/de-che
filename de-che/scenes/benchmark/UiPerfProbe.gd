extends Node
## Gắn vào Playground khi có --ui-perf: đo FPS/CPU sau warmup, in BENCH rồi thoát.
## Chạy: Godot --path de-che -- --ui-perf [--map_size=512] (HubFlow đã arm hoặc probe tự arm).

const WARMUP := 5.0
const MEASURE := 15.0

var _elapsed := 0.0
var _last_usec := 0
var _measuring := false
var _frames := 0
var _frame_ms := PackedFloat32Array()
var _process_sum := 0.0


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	print("UI_PERF probe ready warmup=%.0fs measure=%.0fs" % [WARMUP, MEASURE])


func _process(delta: float) -> void:
	var now := Time.get_ticks_usec()
	if _last_usec == 0:
		_last_usec = now
		return
	var wall_delta := float(now - _last_usec) / 1000000.0
	_last_usec = now
	_elapsed += wall_delta
	if _elapsed < WARMUP:
		return
	if not _measuring:
		_measuring = true
		_frames = 0
		_frame_ms.clear()
		_process_sum = 0.0
		print("UI_PERF measure_start resources=%s units=%s nodes=%s" % [
			SimulationManager.resource_count,
			SimulationManager.unit_count,
			Performance.get_monitor(Performance.OBJECT_NODE_COUNT),
		])
	_frames += 1
	_frame_ms.append(wall_delta * 1000.0)
	_process_sum += float(Performance.get_monitor(Performance.TIME_PROCESS))
	if _elapsed < WARMUP + MEASURE:
		return
	_report_and_quit()


func _report_and_quit() -> void:
	var sorted := _frame_ms.duplicate()
	sorted.sort()
	var n := sorted.size()
	if n == 0:
		print("BENCH gate fps=false reason=no_frames")
		get_tree().quit(1)
		return
	var total := 0.0
	for t in sorted:
		total += t
	var p99 := sorted[mini(n - 1, int(n * 0.99))]
	var over_33 := 0
	for t in sorted:
		if t > 33.3:
			over_33 += 1
	var fps_avg := n / (total / 1000.0)
	var process_avg := _process_sum / float(n)
	var cpu_pct := process_avg / (1.0 / 60.0) * 100.0
	print("BENCH mode=ui_playground")
	print("BENCH resources=%s" % SimulationManager.resource_count)
	print("BENCH units=%s" % SimulationManager.unit_count)
	print("BENCH nodes=%s" % int(Performance.get_monitor(Performance.OBJECT_NODE_COUNT)))
	print("BENCH fps_avg=%s" % fps_avg)
	print("BENCH fps_1pct_low=%s" % (1000.0 / maxf(p99, 0.001)))
	print("BENCH frame_ms_p50=%s" % sorted[int(n * 0.5)])
	print("BENCH frame_ms_p99=%s" % p99)
	print("BENCH frames_over_33ms=%s" % over_33)
	print("BENCH cpu_pct_avg=%s" % cpu_pct)
	print("BENCH process_ms_avg=%s" % (process_avg * 1000.0))
	print("BENCH draw_calls=%s" % int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)))
	var ok := fps_avg >= 60.0
	print("BENCH gate fps=%s" % ok)
	get_tree().quit(0 if ok else 1)

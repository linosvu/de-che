extends Node
func _ready() -> void:
	var meter:=preload("res://ui/hud/PerfMeter.gd").new()
	meter._capture_directory="res://../docs/performance-audit-2026-10-30/diagnostics"
	add_child(meter)
	var event:=InputEventKey.new()
	event.keycode=KEY_F10
	event.pressed=true
	meter._input(event)
	while meter._capture_start!=0: await get_tree().process_frame
	var report: Variant=JSON.parse_string(FileAccess.get_file_as_string(meter.tooltip_text))
	var ok: bool=report is Dictionary and report.frames>0 and report.frame_p50_ms>0 and report.has("gpu_p50_ms") and report.has("viewport_pixels") and report.has("vsync")
	print("PERFORMANCE_DIAGNOSTICS_CHECK "+("PASS" if ok else "FAIL"))
	get_tree().quit(0 if ok else 1)

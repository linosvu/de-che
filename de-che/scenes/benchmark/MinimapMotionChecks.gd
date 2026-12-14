extends Node

class MarkerSource extends Node:
	var x := 0.0
	var samples := 0
	var bakes := 0
	var version := 1
	var motion_revision := 0
	func minimap_motion_stamp() -> Vector2i:
		return Vector2i(motion_revision,0)
	func team_colors() -> Dictionary:
		return {1: Color.BLUE}
	func building_markers() -> Array:
		return []
	func resource_marker_version() -> int:
		return version
	func resource_markers() -> Array:
		bakes += 1
		return [{"pos": Vector3.ZERO, "type": "wood", "color": Color.GREEN}]
	func minimap_lines(projection: Transform2D, _half: float, radius: float) -> Dictionary:
		samples += 1
		var point := projection * Vector2(x, 0)
		return {1: PackedVector2Array([point - Vector2(radius, 0), point + Vector2(radius, 0)])}

class TestRig extends Node3D:
	var center := Vector3.ZERO
	func ground_view_corners() -> PackedVector3Array:
		return PackedVector3Array([center, center + Vector3.RIGHT, center + Vector3.ONE, center + Vector3.FORWARD])

var _failed := false

func _check(ok: bool, message: String) -> void:
	if not ok:
		_failed = true
		push_error("MINIMAP_MOTION_CHECK FAIL: " + message)

func _ready() -> void:
	Engine.max_fps = 60
	var source := MarkerSource.new()
	var rig := TestRig.new()
	var map = preload("res://ui/hud/MinimapDisplay.gd").new()
	add_child(source)
	add_child(rig)
	add_child(map)
	map.size = Vector2(200, 200)
	map.bind(source, rig)
	map.refresh()
	for i in 12:
		source.motion_revision += 1
		source.x = float(i)
		rig.center.x = float(i)
		rig.rotation.y = float(i) * 0.05
		await get_tree().process_frame
		await RenderingServer.frame_post_draw
		var lines: PackedVector2Array = map._unit_lines[1]
		_check(((lines[0] + lines[1]) * 0.5).is_equal_approx(map._world_to_map(Vector3(source.x, 0, 0))), "unit follows render frame and yaw")
		_check(map._view == rig.ground_view_corners(), "camera frame follows render frame")
	_check(source.samples >= 13, "motion updates between HUD refreshes")
	_check(source.bakes == 1, "static resources stay cached while moving")
	var idle_samples := source.samples
	for i in 8: await get_tree().process_frame
	_check(source.samples==idle_samples,"idle minimap reuses packed markers without redraw sampling")
	source.x += 2.0
	source.motion_revision += 1
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	_check(source.samples==idle_samples+1,"unit-only motion invalidates idle cache without camera motion")
	map.hide()
	await get_tree().process_frame
	var hidden_samples := source.samples
	await get_tree().process_frame
	await get_tree().process_frame
	_check(source.samples == hidden_samples, "hidden large map does no sampling")
	map.show()
	source.version += 1
	map.refresh()
	_check(source.bakes == 2, "resource removal still invalidates cache")
	print("MINIMAP_MOTION_CHECK " + ("FAIL" if _failed else "PASS") + " samples=%s resource_bakes=%s" % [source.samples, source.bakes])
	get_tree().quit(1 if _failed else 0)

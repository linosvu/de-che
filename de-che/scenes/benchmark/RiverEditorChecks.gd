extends Node

var failed := false
var checks := 0

func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("RIVER_EDITOR_CHECK FAIL: " + message)

func _ready() -> void:
	get_tree().create_timer(55).timeout.connect(func() -> void: get_tree().quit(2))
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1600, 1000)
	Engine.max_fps = 120
	var editor = preload("res://scenes/tools/MapEditor.tscn").instantiate()
	add_child(editor)
	editor._load_path("res://maps/riverlands.json")
	for i in 5: await get_tree().process_frame
	var original_terrain: Dictionary = editor._terrain_spec.duplicate(true)
	var original_resources: Array = editor._resources.duplicate(true)
	var original_paths: int = editor._terrain_spec.rivers.size()
	editor._set_tool("river")
	editor._river_width.value = 64
	editor._begin_river_stroke(Vector3(-100, 0, 0))
	editor._append_river_point(Vector3(-40, 0, 20))
	editor._append_river_point(Vector3(40, 0, -15))
	editor._append_river_point(Vector3(105, 0, 0))
	check(editor._river_preview.visible, "freehand stroke previews its full width")
	editor._finish_river_stroke()
	check(editor._terrain_spec.rivers.size() == original_paths + 1, "painting adds a custom river")
	check(float(editor._terrain_spec.rivers[-1].points[0].width) == 64.0, "painting uses chosen width")
	check(not editor._can_place_resource(Vector3(-80, 0, 5), "wood"), "painted river blocks resource placement")
	check(SimulationManager.validate_map_json(editor._draft_json()).is_empty(), "flooded resources are cleaned so the map can be saved")
	var edited_paths: int = editor._terrain_spec.rivers.size()
	editor._river_list.select(edited_paths)
	editor._river_width.value = 100
	editor._resize_selected_river()
	check(float(editor._terrain_spec.rivers[-1].points[-1].width) == 100.0, "selected river can be widened")
	editor._undo_river()
	check(float(editor._terrain_spec.rivers[-1].points[0].width) == 64.0, "undo restores width")
	editor._erase_river_at(Vector3(-100, 0, 0))
	check(editor._terrain_spec.rivers.size() == original_paths, "river erase removes the clicked stroke")
	editor._undo_river()
	check(editor._terrain_spec.rivers.size() == original_paths + 1, "undo restores an erased stroke")
	editor._undo_river()
	check(editor._terrain_spec == original_terrain and editor._resources == original_resources, "undo painting restores terrain and resources exactly")
	editor._set_tool("ford")
	editor._river_width.value = 16
	editor._begin_river_stroke(Vector3(-30, 0, 0))
	editor._append_river_point(Vector3(30, 0, 0))
	editor._finish_river_stroke()
	check(bool(editor._terrain_spec.rivers[-1].shallow), "ford tool paints a shallow overlay")
	editor._undo_river()
	editor._clear_rivers()
	check(editor._terrain_spec.rivers.is_empty(), "clear removes every river")
	editor._undo_river()
	check(editor._terrain_spec == original_terrain, "undo restores the river network")
	editor._river_width.value = 80
	editor._river_seed.value = 123
	editor._river_winding.value = 1.5
	editor._generate_rivers(false)
	check(int(editor._terrain_spec.seed) == 123, "generation uses the requested seed")
	check(editor._terrain_spec != original_terrain, "generation changes river shape and orientation")
	check(SimulationManager.validate_map_json(editor._draft_json()).is_empty(), "generated rivers keep the edited map valid")
	var resources_for_seed: Array = editor._resources.duplicate(true)
	editor._river_seed.value = 321
	editor._generate_rivers(false)
	editor._river_seed.value = 123
	editor._generate_rivers(false)
	check(editor._resources == resources_for_seed, "trying other seeds does not permanently erase forests")
	var draft: Dictionary = JSON.parse_string(editor._draft_json())
	check(draft.terrain.rivers.size() == editor._terrain_spec.rivers.size(), "map export preserves all river paths")
	# Reject a deliberate flood through a starting town without changing resources.
	var before: Dictionary = editor._terrain_spec.duplicate(true)
	var town: Dictionary = editor._buildings[0]
	editor._set_tool("river")
	editor._begin_river_stroke(Vector3(float(town.x) - 15, 0, float(town.z)))
	editor._append_river_point(Vector3(float(town.x) + 15, 0, float(town.z)))
	editor._finish_river_stroke()
	check(editor._terrain_spec == before, "painting cannot flood the starting town")
	# Drive actual input dispatch as well as the editing helpers.
	editor._set_tool("river")
	editor._river_width.value = 12
	var count_before_input: int = editor._terrain_spec.rivers.size()
	var from: Vector2 = editor._canvas_to_screen(editor._camera.unproject_position(Vector3(100, 0, 0)))
	var to: Vector2 = editor._canvas_to_screen(editor._camera.unproject_position(Vector3(135, 0, 20)))
	var press := InputEventMouseButton.new()
	press.button_index = MOUSE_BUTTON_LEFT
	press.button_mask = MOUSE_BUTTON_MASK_LEFT
	press.position = from
	press.global_position = from
	press.pressed = true
	Input.parse_input_event(press)
	await get_tree().process_frame
	var move := InputEventMouseMotion.new()
	move.button_mask = MOUSE_BUTTON_MASK_LEFT
	move.position = to
	move.global_position = to
	move.relative = to - from
	Input.parse_input_event(move)
	await get_tree().process_frame
	var release := InputEventMouseButton.new()
	release.button_index = MOUSE_BUTTON_LEFT
	release.position = to
	release.global_position = to
	release.pressed = false
	Input.parse_input_event(release)
	await get_tree().process_frame
	check(editor._terrain_spec.rivers.size() == count_before_input + 1, "real mouse press-drag-release creates a river")
	check(not editor._river_drawing, "releasing the mouse completes the river stroke")
	for i in 10: await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(ProjectSettings.globalize_path("res://../docs/wide-river-editor.png"))
	print("RIVER_EDITOR_CHECK %s checks=%d" % ["FAIL" if failed else "PASS", checks])
	get_tree().quit(1 if failed else 0)

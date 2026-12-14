extends Node

var failed := false
var checks := 0

func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("TERRAIN_CONFLICT_CHECK FAIL: " + message)

func _ready() -> void:
	get_tree().create_timer(55).timeout.connect(func() -> void: get_tree().quit(2))
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1600, 1000)
	Engine.max_fps = 120
	var editor = preload("res://scenes/tools/MapEditor.tscn").instantiate()
	add_child(editor)
	for i in 6: await get_tree().process_frame
	var original: Array = editor._resources.duplicate(true)
	editor._river_width.value = 64
	editor._river_seed.value = 7
	# Dispatch the exact preset control used in the reported screenshot.
	editor._terrain_choice.select(2)
	editor._terrain_choice.item_selected.emit(2)
	check(editor._terrain_spec.get("rivers") is Array, "preset stores editable paths instead of enabling the legacy formula")
	check(editor._river_list.item_count >= 5, "preset populates river and ford selection")
	var paths: Array = editor._terrain_spec.get("rivers", [])
	check(not paths.is_empty(), "preset generates a channel")
	for path: Dictionary in paths:
		check(not bool(path.get("protect_bases", false)), "base safety is resolved in geometry, without cutting the channel")
	if not paths.is_empty():
		var widths: Array = paths[0].points.map(func(p: Dictionary) -> float: return float(p.width))
		check(float(widths.reduce(func(a: float, b: float) -> float: return a + b, 0.0)) / widths.size() > 40.0, "preset uses the requested wide river")
	var river_terrain: Dictionary = editor._terrain_spec.duplicate(true)
	check(SimulationManager.validate_map_json(editor._draft_json()).is_empty(), "hills/rivers keep towns, villagers and resources valid")
	var draft: Dictionary = JSON.parse_string(editor._draft_json())
	check(draft.terrain == editor._terrain_spec, "JSON export retains the preview channel geometry")
	var preview: Dictionary = SimulationManager.preview_map_surface(editor._draft_json(), 449)
	check(preview.masks == editor._ground._surface_data.masks and preview.heights == editor._ground._surface_data.heights, "export and preview use the same masks and surface")
	for style_index in [1, 0]:
		editor._terrain_choice.select(style_index)
		editor._terrain_choice.item_selected.emit(style_index)
		check(editor._terrain_spec.rivers.is_empty(), "switching to a dry preset removes river and ford masks")
		check(editor._resources.size() == original.size(), "switching to dry land restores river-cleared resources")
		check(SimulationManager.validate_map_json(editor._draft_json()).is_empty(), "dry terrain remains valid")
	editor._undo_river()
	editor._undo_river()
	check(editor._terrain_spec == river_terrain, "undo restores the exact previous channel")
	editor._clear_rivers()
	check(editor._terrain_spec.rivers.is_empty(), "cleared rivers do not reactivate legacy water")
	check(editor._resources.size() == original.size(), "clearing water restores its resource pool")
	editor._undo_river()
	for i in 6: await get_tree().process_frame
	editor._editor_ui.tabs.current_tab = 1
	editor._fit_camera()
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(ProjectSettings.globalize_path("res://../docs/terrain-conflict-editor.png"))
	print("TERRAIN_CONFLICT_CHECK %s checks=%d" % ["FAIL" if failed else "PASS", checks])
	get_tree().quit(1 if failed else 0)

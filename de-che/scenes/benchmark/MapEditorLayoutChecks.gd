extends Node

var failed := false
var checks := 0
var editor

func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("MAP_EDITOR_LAYOUT_CHECK FAIL: " + message)

func settle() -> void:
	for i in 6: await get_tree().process_frame

func capture(label: String) -> void:
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(ProjectSettings.globalize_path("res://../docs/map-editor-%s.png" % label))

func _ready() -> void:
	get_tree().create_timer(55).timeout.connect(func() -> void: get_tree().quit(2))
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	Engine.max_fps = 120
	editor = preload("res://scenes/tools/MapEditor.tscn").instantiate()
	add_child(editor)
	await settle()
	var ui = editor._editor_ui
	var width_id: int = editor._river_width.get_instance_id()
	for resolution in [Vector2i(800, 600), Vector2i(1024, 768), Vector2i(1280, 720), Vector2i(1920, 1080), Vector2i(2560, 1440)]:
		get_window().size = resolution
		await settle()
		var screen := get_viewport().get_visible_rect()
		var canvas: Rect2 = editor._canvas.get_global_rect()
		var side: Rect2 = ui.sidebar.get_global_rect()
		var header: Rect2 = ui.header.get_global_rect()
		var footer: Rect2 = ui.footer.get_global_rect()
		check(screen.encloses(canvas), "%s canvas stays inside window" % resolution)
		check(screen.encloses(header) and screen.encloses(footer), "%s chrome stays inside window" % resolution)
		check(side.end.x <= canvas.position.x, "%s sidebar never covers the map" % resolution)
		check(header.end.y <= canvas.position.y and footer.position.y >= canvas.end.y, "%s header/footer reserve their own space" % resolution)
		check(canvas.size.x >= resolution.x * 0.58 and canvas.size.y >= resolution.y * 0.72, "%s map keeps the majority of workspace" % resolution)
		check(Vector2(editor._world_view.size).distance_to(canvas.size) <= 2.0, "%s viewport matches canvas dimensions" % resolution)
		for tool in ["town_center", "wood", "erase", "river", "ford", "river_erase"]:
			editor._set_tool(tool)
			await settle()
			check(editor._canvas.get_global_rect().is_equal_approx(canvas), "%s switching %s does not move or cover the map" % [resolution, tool])
			check(ui._player_section.visible == (tool == "town_center"), "owner setting is contextual")
			check(ui._brush_section.visible == (tool in ["wood", "erase"]), "brush setting is contextual")
			check(ui._river_section.visible == (tool in ["river", "ford", "river_erase"]), "river setting is contextual")
		ui.tabs.current_tab = 1
		await settle()
		check(editor._river_width.get_instance_id() == width_id, "map tab reuses the same width control")
		editor._river_width.value = 84
		check(ui._river_section.get_parent() == ui._map_river_slot, "shared river settings mount in the map tab")
		check(editor._canvas.get_global_rect().is_equal_approx(canvas), "changing tabs keeps the map fixed")
		ui.tabs.current_tab = 0
		await settle()
		check(editor._river_width.get_instance_id() == width_id and ui._river_section.get_parent() == ui._tool_river_slot, "tool tab retains the same fields and values")
		check(editor._river_width.value == 84, "changing tabs preserves the chosen width")
	# Repeated UI operations must preserve scene instances and document state.
	editor._load_path("res://maps/skirmish.json")
	await settle()
	var original: String = editor._draft_json()
	var batches_before: int = editor.resource_batch_rebuilds
	var mesh_ids: Dictionary = {}
	for kind in editor._res_batches: mesh_ids[kind] = editor._res_batches[kind].mmi.get_instance_id()
	var terrain_revision: int = editor._ground.surface_revision
	for i in 8:
		editor._set_tool("wood" if i % 2 else "river")
		editor._zoom_camera(1.0)
		editor._rebuild_markers()
		editor._refresh_terrain()
	check(editor.resource_batch_rebuilds == batches_before, "unchanged resource batches are reused")
	check(editor._ground.surface_revision == terrain_revision, "unchanged terrain is not regenerated")
	for kind in mesh_ids: check(editor._res_batches[kind].mmi.get_instance_id() == mesh_ids[kind], "unchanged %s mesh keeps its instance" % kind)
	check(editor._draft_json() == original and not ui._dirty, "changing tools and tabs does not change map data")
	# Sidebar input cannot place objects, draw rivers or zoom the world.
	get_window().size = Vector2i(1280, 720)
	await settle()
	var before_count: int = editor._resources.size()
	var before_zoom: float = editor._camera.size
	var point: Vector2 = ui._tool_buttons.wood.get_global_rect().get_center()
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_WHEEL_UP
	event.position = point
	event.global_position = point
	event.pressed = true
	Input.parse_input_event(event)
	await settle()
	check(is_equal_approx(before_zoom, editor._camera.size), "wheel over sidebar never zooms map")
	check(editor._resources.size() == before_count and not editor._river_drawing, "sidebar input never edits the map")
	# Editing one resource type should retain every other batch.
	editor._set_tool("wood")
	editor._brush_slider.value = 1
	var changed := false
	for z in range(-200, 201, 20):
		for x in range(-200, 201, 20):
			if not changed and editor._can_place_resource(Vector3(x, 0, z), "wood"):
				editor._place_at(Vector3(x, 0, z))
				changed = true
	check(changed and editor.resource_batch_rebuilds == batches_before + 1, "one wood edit rebuilds only the wood batch")
	for kind in mesh_ids:
		if kind != "wood": check(editor._res_batches[kind].mmi.get_instance_id() == mesh_ids[kind], "%s stays cached after editing wood" % kind)
	check(ui._dirty, "editing the document shows the unsaved indicator")
	var edited_document: String = editor._draft_json()
	ui._request_open_path("res://maps/riverlands.json")
	await settle()
	check(ui._confirm.visible and editor._draft_json() == edited_document, "opening another map protects unsaved changes")
	ui._confirm.hide()
	ui._confirm.canceled.emit()
	check(editor._draft_json() == edited_document, "canceling open preserves the edited document")
	ui._request_open_path("res://maps/riverlands.json")
	ui._confirm.hide()
	ui._confirm.confirmed.emit()
	await settle()
	check(editor._map_id == "riverlands" and not ui._dirty, "confirming open loads the chosen map and resets dirty state")
	# A long message or map name must not resize the workspace.
	var stable_canvas: Rect2 = editor._canvas.get_global_rect()
	editor._status.text = "Thông báo kiểm tra dài · ".repeat(50)
	editor._id_edit.text = "ten_ban_do_dai_de_kiem_tra_bo_cuc_khong_bi_lech"
	await settle()
	check(editor._canvas.get_global_rect().is_equal_approx(stable_canvas), "long labels do not shift the workspace")
	editor._load_path("res://maps/riverlands.json")
	editor._set_tool("river")
	get_window().size = Vector2i(1600, 1000)
	await settle()
	await capture("workspace")
	ui.tabs.current_tab = 1
	await settle()
	await capture("settings")
	get_window().size = Vector2i(800, 600)
	await settle()
	await capture("compact")
	print("MAP_EDITOR_LAYOUT_CHECK %s checks=%d" % ["FAIL" if failed else "PASS", checks])
	get_tree().quit(1 if failed else 0)

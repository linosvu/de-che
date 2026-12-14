extends Node3D
## Editor bản đồ thủ công — đặt/xóa TC và tài nguyên trên lưới 1 wu, lưu maps/<id>.json.
## Không chạy TickSystem. Mở từ Hub hoặc: Godot --path de-che res://scenes/tools/MapEditor.tscn

## Khớp ResourceNodePlacer / MapGenerator (1 ô AoE = 2 wu).
const MAP_SIZES := [256, 320, 384, 448, 512, 1024, 2048, 4096]
const TOOLS := ["town_center", "wood", "food", "gold", "stone", "relic", "erase"]
const TOOL_LABELS := {
	"town_center": "Nhà chính",
	"wood": "Gỗ",
	"food": "Thức ăn",
	"gold": "Vàng",
	"stone": "Đá",
	"relic": "Relic",
	"erase": "Xóa",
	"river": "Vẽ sông",
	"ford": "Vẽ bãi cạn",
	"river_erase": "Xóa nét sông",
}
const FOOTPRINT := {
	"town_center": Vector2(8, 8),
	"wood": Vector2(1, 1),
	"food": Vector2(1, 1),
	"gold": Vector2(4, 4),
	"stone": Vector2(4, 4),
	"relic": Vector2(1, 1),
}
## Bước lưới khi brush: cây/berry/relic cách 2 wu; mỏ = cạnh footprint.
const PLACE_STEP := {
	"wood": 2,
	"food": 2,
	"gold": 4,
	"stone": 4,
	"relic": 2,
}
const AMOUNTS := {
	"wood": 125,
	"food": 125,
	"gold": 5600,
	"stone": 1750,
	"relic": 1,
}
const RESOURCE_COLOR := {
	"wood": Color(0.18, 0.45, 0.16),
	"food": Color(0.55, 0.32, 0.16),
	"gold": Color(0.85, 0.72, 0.2),
	"stone": Color(0.55, 0.55, 0.58),
	"relic": Color(0.75, 0.55, 0.95),
}
const TEAM_COLORS := {
	1: Color(0.2, 0.45, 0.95), 2: Color(0.9, 0.25, 0.2),
	3: Color(0.25, 0.7, 0.3), 4: Color(0.95, 0.8, 0.2),
	5: Color(0.3, 0.8, 0.85), 6: Color(0.75, 0.35, 0.85),
	7: Color(0.6, 0.6, 0.6), 8: Color(0.95, 0.55, 0.2),
}
const BRUSH_MIN := 1
const BRUSH_MAX := 1000
const NODE_CAP_MIN := 800
const NODE_CAP_MAX := 24000

var _map_id := "draft"
var _size := 256
var _player_slot := 1
var _tool := "town_center"
var _brush_count := 1
var _buildings: Array[Dictionary] = []
var _resources: Array[Dictionary] = []
var _players: Array[Dictionary] = []
var _terrain_spec: Dictionary = {}
var _terrain_choice: OptionButton
var _river_width: SpinBox
var _river_winding: SpinBox
var _river_seed: SpinBox
var _river_list: OptionButton
var _river_history: Array[Dictionary] = []
var _river_stroke: Array[Dictionary] = []
var _river_drawing := false
var _river_preview: MeshInstance3D
var _markers: Dictionary = {}  # building key -> Node3D
var _res_batches: Dictionary = {}  # type -> {mmi, mm, mats}
var _status: Label
var _id_edit: LineEdit
var _size_option: OptionButton
var _player_option: OptionButton
var _brush_slider: HSlider
var _brush_label: Label
var _camera: Camera3D
var _ground: MeshInstance3D
var _cursor: MeshInstance3D
var _panning := false
var _cam_size_fit := 256.0
var _editor_ui
var _canvas: SubViewportContainer
var _world_view: SubViewport
var _world_root: Node3D
var _fit_queued := false
var _loading_map := false
var _terrain_preview_key := ""
var _last_canvas_mouse := Vector2(INF, INF)
var _cursor_dirty := true
var _resource_signatures: Dictionary = {}
var resource_batch_rebuilds := 0


func _ready() -> void:
	SimulationManager.set_game_speed(0)
	_build_ui()
	_build_world()
	_load_path("res://maps/skirmish.json")
	_set_tool("town_center")
	# Viewport size sẵn sau 1 frame — fit lại cho đúng tỉ lệ màn.
	_fit_camera.call_deferred()


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo:
		var key := event as InputEventKey
		if key.keycode == KEY_1:
			_set_tool("town_center")
		elif key.keycode == KEY_2:
			_set_tool("wood")
		elif key.keycode == KEY_3:
			_set_tool("food")
		elif key.keycode == KEY_4:
			_set_tool("gold")
		elif key.keycode == KEY_5:
			_set_tool("stone")
		elif key.keycode == KEY_6:
			_set_tool("relic")
		elif key.keycode == KEY_X or key.keycode == KEY_DELETE:
			_set_tool("erase")
		elif key.keycode == KEY_S and key.ctrl_pressed:
			_save()
		elif key.keycode == KEY_O and key.ctrl_pressed:
			_editor_ui.open_map_dialog()
		elif key.keycode == KEY_ESCAPE:
			if _river_drawing:
				_cancel_river_stroke()
			else:
				var focus := get_viewport().gui_get_focus_owner()
				if focus != null: focus.release_focus()
		elif key.keycode == KEY_Z and key.ctrl_pressed:
			_undo_river()
		elif key.keycode == KEY_F or key.keycode == KEY_HOME:
			_fit_camera()
		return

func _on_canvas_input(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		var mouse := event as InputEventMouseButton
		if mouse.button_index == MOUSE_BUTTON_WHEEL_UP and mouse.pressed:
			_zoom_camera(0.9)
			get_viewport().set_input_as_handled()
			return
		if mouse.button_index == MOUSE_BUTTON_WHEEL_DOWN and mouse.pressed:
			_zoom_camera(1.1)
			get_viewport().set_input_as_handled()
			return
		if mouse.button_index == MOUSE_BUTTON_MIDDLE:
			_panning = mouse.pressed
			get_viewport().set_input_as_handled()
			return
		if mouse.button_index == MOUSE_BUTTON_LEFT and not mouse.pressed and _river_drawing:
			_finish_river_stroke()
			return
		if not mouse.pressed:
			return
		var hit: Variant = _pick_ground(mouse.position)
		if typeof(hit) != TYPE_VECTOR3:
			return
		var point: Vector3 = hit
		var cell := _snap_cell(point)
		if mouse.button_index == MOUSE_BUTTON_LEFT:
			if _tool in ["river", "ford"]:
				_begin_river_stroke(cell)
			elif _tool == "river_erase":
				_erase_river_at(cell)
			elif _tool == "erase":
				_erase_at(cell)
			else:
				_place_at(cell)
		elif mouse.button_index == MOUSE_BUTTON_RIGHT:
			if _river_drawing:
				_cancel_river_stroke()
			elif _tool in ["river", "ford", "river_erase"]:
				_erase_river_at(cell)
			else:
				_erase_at(cell)
	elif event is InputEventMouseMotion and _panning:
		var motion := event as InputEventMouseMotion
		_pan_camera(motion.relative)
		get_viewport().set_input_as_handled()
	elif event is InputEventMouseMotion and _river_drawing:
		var point: Variant = _pick_ground(event.position)
		if point is Vector3:
			_append_river_point(point)


func _process(_delta: float) -> void:
	if _river_drawing and not Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT):
		_finish_river_stroke()
	if not Input.is_mouse_button_pressed(MOUSE_BUTTON_MIDDLE): _panning = false
	var mouse := _canvas.get_local_mouse_position()
	if mouse == _last_canvas_mouse and not _cursor_dirty: return
	_last_canvas_mouse = mouse
	_cursor_dirty = false
	var hit: Variant = _pick_ground(mouse)
	if typeof(hit) != TYPE_VECTOR3:
		_cursor.visible = false
		_editor_ui.fields.coords.text = "X: —   Z: —"
		return
	var point: Vector3 = hit
	_cursor.visible = true
	var cell := _snap_cell(point)
	_cursor.position = Vector3(cell.x, _ground.sample_height(cell) + 0.05, cell.z)
	_editor_ui.fields.coords.text = "X: %d   Z: %d" % [roundi(cell.x), roundi(cell.z)]


func _build_world() -> void:
	_world_root = Node3D.new()
	_world_root.name = "EditorWorld"
	_world_view.add_child(_world_root)
	var env := WorldEnvironment.new()
	var environment := Environment.new()
	environment.background_mode = Environment.BG_COLOR
	environment.background_color = Color(0.55, 0.7, 0.85)
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	environment.ambient_light_color = Color(0.65, 0.65, 0.7)
	env.environment = environment
	_world_root.add_child(env)

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, 35, 0)
	sun.shadow_enabled = true
	_world_root.add_child(sun)

	_ground = preload("res://nodes/visuals/TerrainVisual.gd").new()
	_ground.land_size = Vector2(_size, _size)
	_ground.ocean_margin = 0
	_ground.name = "Ground"
	var plane := PlaneMesh.new()
	plane.size = Vector2(_size, _size)
	_ground.mesh = plane
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(0.35, 0.48, 0.28)
	_ground.material_override = mat
	_world_root.add_child(_ground)

	var body := StaticBody3D.new()
	body.name = "TerrainBody"
	body.collision_layer = 4
	var shape := CollisionShape3D.new()
	shape.name = "CollisionShape3D"
	var box := BoxShape3D.new()
	box.size = Vector3(_size, 1.0, _size)
	shape.shape = box
	shape.position.y = -0.5
	body.add_child(shape)
	_ground.add_child(body)

	_camera = Camera3D.new()
	_camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	_camera.position = Vector3(0, 200, 0)
	_camera.rotation_degrees = Vector3(-90, 0, 0)
	_camera.current = true
	_world_root.add_child(_camera)
	_fit_camera()

	_cursor = MeshInstance3D.new()
	var cursor_mesh := BoxMesh.new()
	cursor_mesh.size = Vector3(1.0, 0.08, 1.0)
	_cursor.mesh = cursor_mesh
	var cursor_mat := StandardMaterial3D.new()
	cursor_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	cursor_mat.albedo_color = Color(1, 1, 0.2, 0.35)
	cursor_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_cursor.material_override = cursor_mat
	_world_root.add_child(_cursor)
	_update_cursor_scale()
	_river_preview = MeshInstance3D.new()
	var river_mat := StandardMaterial3D.new()
	river_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	river_mat.albedo_color = Color(0.12, 0.65, 0.88, 0.58)
	river_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	river_mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	_river_preview.material_override = river_mat
	_river_preview.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_world_root.add_child(_river_preview)


func _build_ui() -> void:
	var layer := CanvasLayer.new()
	add_child(layer)
	_editor_ui = preload("res://ui/editor/MapEditorUI.gd").new()
	layer.add_child(_editor_ui)
	_editor_ui.build(MAP_SIZES)
	_canvas = _editor_ui.canvas
	_world_view = _editor_ui.world_view
	_id_edit = _editor_ui.fields.map_id
	_size_option = _editor_ui.fields.size
	_player_option = _editor_ui.fields.player
	_brush_slider = _editor_ui.fields.brush_slider
	_brush_label = _editor_ui.fields.brush_label
	_terrain_choice = _editor_ui.fields.terrain
	_river_width = _editor_ui.fields.river_width
	_river_list = _editor_ui.fields.river_list
	_river_seed = _editor_ui.fields.river_seed
	_river_winding = _editor_ui.fields.river_winding
	_status = _editor_ui.fields.status
	_editor_ui.action_requested.connect(_on_ui_action)
	_editor_ui.tool_selected.connect(_set_tool)
	_canvas.gui_input.connect(_on_canvas_input)
	_canvas.resized.connect(_queue_fit)
	_id_edit.text_changed.connect(func(_text: String) -> void: _mark_dirty())
	_size_option.item_selected.connect(func(index: int) -> void: _set_size(_size_option.get_item_id(index)))
	_player_option.item_selected.connect(func(index: int) -> void: _player_slot = _player_option.get_item_id(index))
	_brush_slider.value_changed.connect(_on_brush_changed)
	_river_width.value_changed.connect(func(_value: float) -> void: _update_cursor_scale())
	_river_list.item_selected.connect(func(index: int) -> void:
		var paths: Variant = _terrain_spec.get("rivers", [])
		if paths is Array and index > 0 and index - 1 < paths.size():
			_river_width.value = float(paths[index - 1].points[0].width)
		_sync_ui()
	)
	_terrain_choice.item_selected.connect(func(index: int) -> void:
		_change_terrain_style(str(_terrain_choice.get_item_metadata(index)))
	)

func _on_ui_action(action: String, value: Variant) -> void:
	match action:
		"open": _editor_ui.open_map_dialog()
		"open_path": _load_path(str(value))
		"save": _save()
		"clear": _clear()
		"hub": _back_to_hub()
		"fit": _fit_camera()
		"zoom_in": _zoom_camera(0.85)
		"zoom_out": _zoom_camera(1.0 / 0.85)
		"undo": _undo_river()
		"generate": _generate_rivers(bool(value))
		"clear_rivers": _clear_rivers()
		"resize_river": _resize_selected_river()
		"validate":
			var errors: Array = SimulationManager.validate_map_json(_draft_json())
			_status.text = "Bản đồ hợp lệ, sẵn sàng lưu" if errors.is_empty() else "Lỗi: " + str(errors[0])
			if not errors.is_empty(): _editor_ui.show_validation(errors)

func _sync_ui() -> void:
	if _editor_ui == null: return
	_editor_ui.select_tool(_tool)
	_editor_ui.set_summary(_size, _resources.size(), _buildings.size(), _players.size())
	var paths: Variant = _terrain_spec.get("rivers", [])
	_editor_ui.sync_rivers(paths.size() if paths is Array else 0, not _river_history.is_empty())
	if _camera != null:
		_editor_ui.fields.zoom.text = "%d%%" % roundi(_cam_size_fit / maxf(_camera.size, 0.01) * 100.0)

func _mark_dirty() -> void:
	if not _loading_map and _editor_ui != null: _editor_ui.set_dirty(true)

func _queue_fit() -> void:
	if _fit_queued: return
	_fit_queued = true
	_fit_after_layout.call_deferred()

func _fit_after_layout() -> void:
	_fit_queued = false
	_fit_camera()

func _canvas_to_screen(point: Vector2) -> Vector2:
	return _canvas.get_global_transform() * (point * _canvas.size / Vector2(_world_view.size))

func _on_brush_changed(value: float) -> void:
	_brush_count = clampi(int(value), BRUSH_MIN, BRUSH_MAX)
	_brush_label.text = str(_brush_count)
	_update_cursor_scale()
	_refresh_status()


func _set_tool(tool_id: String) -> void:
	_cancel_river_stroke()
	_tool = tool_id
	_update_cursor_scale()
	_refresh_status()


func _resource_cap() -> int:
	# ResourceNodePlacer.MaxNodesFor: gấp đôi trần cũ, kẹp 800..24000.
	var map := maxi(256, _size)
	return clampi(int(map * map / 64) * 2, NODE_CAP_MIN, NODE_CAP_MAX)


func _place_step_for(kind: String) -> int:
	return int(PLACE_STEP.get(kind, maxi(1, int(FOOTPRINT.get(kind, Vector2.ONE).x))))


func _snap_cell(point: Vector3) -> Vector3:
	var step := 1.0
	if _tool in ["river", "ford", "river_erase"]:
		step = 1.0
	elif _tool != "erase" and _tool != "town_center":
		step = float(_place_step_for(_tool))
	elif _tool == "erase":
		step = 2.0
	return Vector3(roundf(point.x / step) * step, 0.0, roundf(point.z / step) * step)


func _refresh_status() -> void:
	_status.text = "%s · %d × %d · %d/%d tài nguyên · %d phe" % [
		TOOL_LABELS[_tool], _size, _size, _resources.size(), _resource_cap(), _players.size(),
	]
	_sync_ui()


func _set_size(size: int) -> void:
	_cancel_river_stroke()
	_river_history.clear()
	_size = _nearest_map_size(size)
	if not _loading_map:
		_refresh_terrain()
		_rebuild_markers()
		_mark_dirty()
		_queue_fit()
	if _size_option != null:
		for i in _size_option.item_count:
			if _size_option.get_item_id(i) == _size:
				_size_option.select(i)
				break
	if not _loading_map: _set_tool(_tool)


## Ortho size = chiều cao khung nhìn. Trước đây ×0.55 nên chỉ thấy ~nửa map.
func _fit_camera() -> void:
	if _camera == null:
		return
	var viewport := Vector2(_world_view.size)
	var aspect := 1.0
	if viewport.y > 1.0:
		aspect = viewport.x / viewport.y
	# Cần phủ đủ cạnh map (size) + lề UI; cạnh hẹp màn hình quyết định.
	var need := float(_size) * 1.08
	if aspect >= 1.0:
		_cam_size_fit = need
	else:
		_cam_size_fit = need / maxf(aspect, 0.01)
	_camera.size = _cam_size_fit
	_camera.position = Vector3(0.0, 200.0, 0.0)
	_cursor_dirty = true
	_sync_ui()


func _zoom_camera(factor: float) -> void:
	if _camera == null:
		return
	var lo := float(_size) * 0.08
	var hi := _cam_size_fit * 1.5
	_camera.size = clampf(_camera.size * factor, lo, hi)
	_cursor_dirty = true
	_sync_ui()


func _pan_camera(relative: Vector2) -> void:
	if _camera == null:
		return
	var viewport := Vector2(_world_view.size)
	if viewport.y < 1.0:
		return
	var world_per_px := _camera.size / viewport.y
	# Nhìn từ trên: X màn → X thế giới, Y màn → −Z thế giới.
	_camera.position.x -= relative.x * world_per_px
	_camera.position.z -= relative.y * world_per_px
	var half := float(_size) * 0.55
	_camera.position.x = clampf(_camera.position.x, -half, half)
	_camera.position.z = clampf(_camera.position.z, -half, half)
	_cursor_dirty = true


func _nearest_map_size(size: int) -> int:
	var best := MAP_SIZES[0]
	var best_d := absi(size - best)
	for candidate in MAP_SIZES:
		var d := absi(size - candidate)
		if d < best_d:
			best = candidate
			best_d = d
	return best


func _pick_ground(screen: Vector2) -> Variant:
	if _camera == null or _canvas == null or not Rect2(Vector2.ZERO, _canvas.size).has_point(screen):
		return null
	screen = screen * Vector2(_world_view.size) / _canvas.size
	var from := _camera.project_ray_origin(screen)
	var dir := _camera.project_ray_normal(screen)
	if absf(dir.y) < 0.0001:
		return null
	var t := -from.y / dir.y
	if t < 0.0:
		return null
	var point := from + dir * t
	if absf(point.x) > _size * 0.5 or absf(point.z) > _size * 0.5:
		return null
	point.y = _ground.sample_height(point)
	return point


func _place_at(cell: Vector3) -> void:
	if absf(cell.x) > _size * 0.5 - 1.0 or absf(cell.z) > _size * 0.5 - 1.0:
		_status.text = "Ngoài bản đồ"
		return
	if _tool == "town_center" and not _ground.resource_safe(cell, FOOTPRINT["town_center"]):
		_status.text = "Không thể đặt Nhà chính trên sông hoặc bãi cạn"
		return
	_river_history.clear()
	if _tool == "town_center":
		_buildings = _buildings.filter(func(b): return int(b.player) != _player_slot)
		_buildings.append({"type": "town_center", "player": _player_slot, "x": cell.x, "y": 0.0, "z": cell.z})
		_ensure_player(_player_slot, cell)
		_refresh_terrain()
		_mark_dirty()
		_rebuild_markers()
		_refresh_status()
		return

	var want := _brush_count
	var cap := _resource_cap()
	var room := cap - _resources.size()
	if room <= 0:
		_status.text = "Đã đủ %d resource node (trần map)" % cap
		return
	want = mini(want, room)
	var step := _place_step_for(_tool)
	var placed := 0
	for offset in _brush_offsets(want, step):
		var at := Vector3(cell.x + offset.x, 0.0, cell.z + offset.y)
		if not _can_place_resource(at, _tool):
			continue
		var fp: Vector2 = FOOTPRINT[_tool]
		_resources.append({
			"type": _tool,
			"x": at.x, "y": 0.0, "z": at.z,
			"amount": AMOUNTS.get(_tool, 100),
			"footprint": [fp.x, fp.y],
		})
		placed += 1
		if placed >= want:
			break
	if placed > 0: _mark_dirty()
	_rebuild_markers()
	_status.text = "Đặt %d/%d %s (tổng %d/%d)" % [
		placed, _brush_count, TOOL_LABELS[_tool], _resources.size(), _resource_cap(),
	]


func _erase_at(cell: Vector3) -> void:
	_river_history.clear()
	var before_b := _buildings.size()
	var before_r := _resources.size()
	var radius := _erase_radius()
	_buildings = _buildings.filter(func(b): return not _near(Vector3(b.x, 0, b.z), cell, maxf(4.0, radius)))
	_resources = _resources.filter(func(r): return not _near(Vector3(r.x, 0, r.z), cell, radius))
	if _buildings.size() != before_b: _refresh_terrain()
	if _buildings.size() != before_b or _resources.size() != before_r: _mark_dirty()
	_rebuild_markers()
	_status.text = "Đã xóa %d mục (bán kính %.0f)" % [
		(before_b - _buildings.size()) + (before_r - _resources.size()), radius,
	]


func _erase_radius() -> float:
	# Bán kính xóa theo brush: cạnh lưới ~sqrt(N) * bước đặt.
	var step := 2.0
	if _tool != "erase" and _tool != "town_center":
		step = float(_place_step_for(_tool))
	var side := ceili(sqrt(float(_brush_count)))
	return maxf(1.5, float(side) * step * 0.5 + step)


func _brush_offsets(count: int, step: int) -> Array[Vector2]:
	# Lưới vuông tâm click, đủ ô cho count node, spacing = footprint.
	var offsets: Array[Vector2] = []
	if count <= 0:
		return offsets
	var side := ceili(sqrt(float(count)))
	var half := (side - 1) * 0.5
	for z in side:
		for x in side:
			if offsets.size() >= count:
				return offsets
			offsets.append(Vector2((float(x) - half) * float(step), (float(z) - half) * float(step)))
	return offsets


func _can_place_resource(at: Vector3, kind: String) -> bool:
	var fp: Vector2 = FOOTPRINT[kind]
	if not _ground.resource_safe(at, fp):
		return false
	var half := _size * 0.5
	if at.x - fp.x * 0.5 < -half or at.x + fp.x * 0.5 > half:
		return false
	if at.z - fp.y * 0.5 < -half or at.z + fp.y * 0.5 > half:
		return false
	for building in _buildings:
		if _boxes_overlap(at, fp, Vector3(building.x, 0, building.z), FOOTPRINT["town_center"]):
			return false
	for resource in _resources:
		var other: String = resource.type
		var other_fp: Vector2 = FOOTPRINT.get(other, Vector2.ONE)
		if _boxes_overlap(at, fp, Vector3(resource.x, 0, resource.z), other_fp):
			return false
	return true


func _boxes_overlap(a: Vector3, af: Vector2, b: Vector3, bf: Vector2) -> bool:
	return absf(a.x - b.x) < (af.x + bf.x) * 0.5 and absf(a.z - b.z) < (af.y + bf.y) * 0.5


func _update_cursor_scale() -> void:
	_cursor_dirty = true
	if _cursor == null:
		return
	var side := 1
	var step := 1.0
	if _tool in ["river", "ford", "river_erase"]:
		step = float(_river_width.value) if _river_width != null else 48.0
	elif _tool == "town_center":
		side = 1
		step = FOOTPRINT["town_center"].x
	elif _tool == "erase":
		side = ceili(sqrt(float(_brush_count)))
		step = 2.0
	else:
		side = ceili(sqrt(float(_brush_count)))
		step = float(_place_step_for(_tool))
	var extent := maxf(1.0, float(side) * step)
	_cursor.scale = Vector3(extent, 1.0, extent)


func _near(a: Vector3, b: Vector3, radius: float) -> bool:
	return Vector2(a.x - b.x, a.z - b.z).length() <= radius


func _ensure_player(slot: int, town: Vector3) -> void:
	_players = _players.filter(func(p): return int(p.slot) != slot)
	_players.append({
		"slot": slot,
		"start": {"x": town.x, "y": 0.0, "z": town.z + 8.0},
		"villagers": 3,
		"stockpile": {"food": 200, "wood": 200, "gold": 100, "stone": 0},
	})


func _clear() -> void:
	_cancel_river_stroke()
	_river_history.clear()
	_buildings.clear()
	_resources.clear()
	_players.clear()
	_refresh_terrain()
	_mark_dirty()
	_rebuild_markers()
	_status.text = "Đã xóa hết"


func _back_to_hub() -> void:
	get_tree().change_scene_to_file("res://scenes/Hub.tscn")


func _rebuild_markers() -> void:
	var building_keys: Dictionary = {}
	for building in _buildings:
		var key := "%s:%s:%s" % [building.player, building.x, building.z]
		building_keys[key] = true
		var node: MeshInstance3D = _markers.get(key)
		if node == null:
			node = _box_marker(FOOTPRINT["town_center"], TEAM_COLORS.get(int(building.player), Color.GRAY))
			_world_root.add_child(node)
			_markers[key] = node
		node.position = Vector3(float(building.x), 2.0, float(building.z))
		node.position.y += _ground.sample_height(node.position)
	for key in _markers.keys():
		if not building_keys.has(key):
			_markers[key].queue_free()
			_markers.erase(key)
	# MultiMesh theo type — 2000+ MeshInstance làm editor chỉ còn thấy một phần / giật.
	var by_type: Dictionary = {}
	for resource in _resources:
		var kind := str(resource.get("type", "wood"))
		if not by_type.has(kind):
			by_type[kind] = []
		(by_type[kind] as Array).append(resource)
	for kind in by_type:
		var signature := PackedFloat64Array()
		signature.resize(2 + by_type[kind].size() * 5)
		signature[0] = float(_ground.surface_revision)
		signature[1] = float(_size)
		var offset := 2
		for resource: Dictionary in by_type[kind]:
			var fp := _resource_footprint(resource, str(kind))
			signature[offset] = float(resource.x)
			signature[offset + 1] = float(resource.z)
			signature[offset + 2] = fp.x
			signature[offset + 3] = fp.y
			signature[offset + 4] = float(resource.get("amount", 0))
			offset += 5
		if _resource_signatures.get(kind) != signature:
			if _res_batches.has(kind):
				_res_batches[kind].mmi.queue_free()
			_build_resource_batch(str(kind), by_type[kind])
			_resource_signatures[kind] = signature
	for kind in _res_batches.keys():
		if not by_type.has(kind):
			_res_batches[kind].mmi.queue_free()
			_res_batches.erase(kind)
			_resource_signatures.erase(kind)
	_sync_ui()


func _resource_footprint(resource: Dictionary, kind: String) -> Vector2:
	var fp: Variant = resource.get("footprint", null)
	if fp is Array and (fp as Array).size() >= 2:
		return Vector2(float(fp[0]), float(fp[1]))
	return FOOTPRINT.get(kind, Vector2.ONE)


func _build_resource_batch(kind: String, entries: Array) -> void:
	if entries.is_empty():
		return
	resource_batch_rebuilds += 1
	var sample: Dictionary = entries[0]
	var fp := _resource_footprint(sample, kind)
	# Khi fit full map, node 1×1 gần như mất — nâng tối thiểu để nhìn được.
	var min_side := maxf(2.0, float(_size) * 0.004)
	var vis := Vector2(maxf(fp.x, min_side), maxf(fp.y, min_side))
	var box := BoxMesh.new()
	box.size = Vector3(vis.x, maxf(1.2, vis.y * 0.5), vis.y)
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = box
	mm.instance_count = entries.size()
	mm.visible_instance_count = entries.size()
	for i in entries.size():
		var resource: Dictionary = entries[i]
		var pos := Vector3(float(resource.x), box.size.y * 0.5, float(resource.z))
		pos.y += _ground.sample_height(pos)
		mm.set_instance_transform(i, Transform3D(Basis.IDENTITY, pos))
	var mmi := MultiMeshInstance3D.new()
	mmi.name = "Res_%s" % kind
	mmi.multimesh = mm
	var mat := StandardMaterial3D.new()
	mat.albedo_color = RESOURCE_COLOR.get(kind, Color.WHITE)
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mmi.material_override = mat
	mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_world_root.add_child(mmi)
	_res_batches[kind] = {"mmi": mmi, "mm": mm}


func _box_marker(footprint: Vector2, color: Color) -> MeshInstance3D:
	var mesh_inst := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size = Vector3(footprint.x, maxf(1.0, footprint.y), footprint.y)
	mesh_inst.mesh = box
	var mat := StandardMaterial3D.new()
	mat.albedo_color = color
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mesh_inst.material_override = mat
	mesh_inst.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return mesh_inst


func _draft_json() -> String:
	_map_id = _id_edit.text.strip_edges()
	if _map_id.is_empty():
		_map_id = "draft"
	_sync_players_from_buildings()
	var data := {
		"format": 1,
		"id": _map_id,
		"size": {"x": int(_size), "z": int(_size)},
		"terrain": _terrain_spec if not _terrain_spec.is_empty() else null,
		"players": _export_players(),
		"buildings": _export_buildings(),
		"resources": _export_resources(),
	}
	return JSON.stringify(data, "\t")


## Godot parse JSON → mọi số thành float; ép int trước khi lưu để MapLoader không báo "Thiếu slot".
func _sync_players_from_buildings() -> void:
	for building in _buildings:
		if str(building.get("type", "")) != "town_center":
			continue
		var slot := int(building.get("player", 0))
		if slot <= 0:
			continue
		var town := Vector3(float(building.x), 0.0, float(building.z))
		var exists := false
		for player in _players:
			if int(player.get("slot", 0)) == slot:
				exists = true
				break
		if not exists:
			_ensure_player(slot, town)


func _export_players() -> Array:
	var out: Array = []
	for player in _players:
		var start: Dictionary = player.get("start", {})
		var stock: Dictionary = player.get("stockpile", {})
		out.append({
			"slot": int(player.get("slot", 0)),
			"start": {
				"x": float(start.get("x", 0.0)),
				"y": float(start.get("y", 0.0)),
				"z": float(start.get("z", 0.0)),
			},
			"villagers": int(player.get("villagers", 3)),
			"stockpile": {
				"food": int(stock.get("food", 200)),
				"wood": int(stock.get("wood", 200)),
				"gold": int(stock.get("gold", 100)),
				"stone": int(stock.get("stone", 0)),
			},
		})
	return out


func _export_buildings() -> Array:
	var out: Array = []
	for building in _buildings:
		out.append({
			"type": str(building.get("type", "town_center")),
			"player": int(building.get("player", 1)),
			"x": float(building.get("x", 0.0)),
			"y": float(building.get("y", 0.0)),
			"z": float(building.get("z", 0.0)),
		})
	return out


func _export_resources() -> Array:
	var out: Array = []
	for resource in _resources:
		var fp: Variant = resource.get("footprint", [1.0, 1.0])
		var fx := 1.0
		var fz := 1.0
		if fp is Array and (fp as Array).size() >= 2:
			fx = float(fp[0])
			fz = float(fp[1])
		elif FOOTPRINT.has(str(resource.get("type", ""))):
			var box: Vector2 = FOOTPRINT[str(resource.type)]
			fx = box.x
			fz = box.y
		out.append({
			"type": str(resource.get("type", "wood")),
			"x": float(resource.get("x", 0.0)),
			"y": float(resource.get("y", 0.0)),
			"z": float(resource.get("z", 0.0)),
			"amount": int(resource.get("amount", 100)),
			"footprint": [fx, fz],
		})
	return out


func _save() -> void:
	if _id_edit.text.strip_edges().is_empty():
		_status.text = "Nhập tên bản đồ trước khi lưu"
		return
	var json := _draft_json()
	var valid_name := RegEx.new()
	valid_name.compile("^[a-zA-Z0-9_]+$")
	if valid_name.search(_map_id) == null:
		_status.text = "Tên bản đồ chỉ dùng chữ, số và dấu gạch dưới"
		return
	var errors: Array = SimulationManager.validate_map_json(json)
	if not errors.is_empty():
		_status.text = "Lỗi: %s" % str(errors[0])
		return
	var path := "res://maps/%s.json" % _map_id
	var abs_path := ProjectSettings.globalize_path(path)
	var file := FileAccess.open(abs_path, FileAccess.WRITE)
	if file == null:
		_status.text = "Không ghi được %s" % path
		return
	file.store_string(json)
	file.close()
	_editor_ui.set_dirty(false)
	_status.text = "Đã lưu %s (%d nhà, %d tài nguyên)" % [path, _buildings.size(), _resources.size()]


func _load_path(path: String) -> void:
	if not FileAccess.file_exists(path):
		_status.text = "Không thấy %s" % path
		return
	var parsed: Variant = JSON.parse_string(FileAccess.get_file_as_string(path))
	if parsed is not Dictionary:
		_status.text = "JSON hỏng"
		return
	var data: Dictionary = parsed
	if not data.has_all(["format", "size", "players", "buildings", "resources"]) or not (data["size"] is Dictionary) or not (data.players is Array) or not (data.buildings is Array) or not (data.resources is Array):
		_status.text = "File không đúng định dạng bản đồ"
		return
	_loading_map = true
	_cancel_river_stroke()
	_river_history.clear()
	var terrain_spec: Variant = data.get("terrain", {})
	_terrain_spec = terrain_spec if terrain_spec is Dictionary else {}
	for i in _terrain_choice.item_count:
		if str(_terrain_choice.get_item_metadata(i)) == str(_terrain_spec.get("style", "flat")):
			_terrain_choice.select(i)
	_map_id = str(data.get("id", "draft"))
	_id_edit.text = _map_id
	var size_obj: Variant = data.get("size", {})
	if size_obj is Dictionary:
		_set_size(int((size_obj as Dictionary).get("x", 512)))
		for i in _size_option.item_count:
			if _size_option.get_item_id(i) == _size:
				_size_option.select(i)
				break
	_players.clear()
	for entry in data.get("players", []):
		if entry is Dictionary:
			_players.append(entry)
	_buildings.clear()
	for entry in data.get("buildings", []):
		if entry is Dictionary:
			_buildings.append(entry)
	_resources.clear()
	for entry in data.get("resources", []):
		if entry is Dictionary:
			_resources.append(entry)
	_loading_map = false
	_refresh_terrain()
	_rebuild_markers()
	_editor_ui.set_dirty(false)
	_queue_fit()
	_status.text = "Đã mở %s" % path

func _refresh_terrain() -> void:
	if _ground == null:
		return
	var draft := JSON.stringify({"size": {"x": _size, "z": _size}, "terrain": _terrain_spec if not _terrain_spec.is_empty() else null, "buildings": _export_buildings()})
	if draft != _terrain_preview_key:
		_ground.land_size = Vector2(_size, _size)
		_ground.apply_preview(SimulationManager.preview_map_surface(draft, clampi(_size + 1, 65, 513)))
		_terrain_preview_key = draft
		_cursor_dirty = true
	_refresh_river_list()


func _river_snapshot() -> Dictionary:
	return {"terrain": _terrain_spec.duplicate(true), "resources": _resources.duplicate(true)}

func _change_terrain_style(style: String) -> void:
	if style == "rivers":
		# A preset uses the current width/seed and the same generator as the button.
		# A missing path list must never silently reactivate the legacy formula.
		_generate_rivers(false)
		return
	var before := _river_snapshot()
	_terrain_spec["style"] = style
	_terrain_spec["seed"] = int(_terrain_spec.get("seed", 7))
	_terrain_spec["rivers"] = []
	_commit_river_edit(before)

func _ensure_river_paths() -> void:
	if _terrain_spec.get("rivers") is Array:
		return
	if str(_terrain_spec.get("style", "flat")) == "rivers":
		_terrain_spec = JSON.parse_string(SimulationManager.editable_legacy_rivers(int(_terrain_spec.get("seed", 7)), _size))
	else:
		_terrain_spec["style"] = str(_terrain_spec.get("style", "flat"))
		_terrain_spec["seed"] = int(_terrain_spec.get("seed", 7))
		_terrain_spec["rivers"] = []

func _begin_river_stroke(point: Vector3) -> void:
	_river_stroke.clear()
	_river_drawing = true
	_append_river_point(point)

func _append_river_point(point: Vector3) -> void:
	if not _river_drawing or _river_stroke.size() >= 512:
		return
	var half := float(_size) * 0.5
	point.x = clampf(point.x, -half, half)
	point.z = clampf(point.z, -half, half)
	if not _river_stroke.is_empty():
		var previous: Dictionary = _river_stroke[-1]
		if Vector2(point.x - float(previous.x), point.z - float(previous.z)).length() < maxf(2.0, float(_river_width.value) * 0.1):
			return
	_river_stroke.append({"x": point.x, "z": point.z, "width": float(_river_width.value)})
	_update_river_preview()

func _update_river_preview() -> void:
	if _river_preview == null:
		return
	var mesh := ImmediateMesh.new()
	if _river_stroke.size() > 1:
		mesh.surface_begin(Mesh.PRIMITIVE_TRIANGLES)
		for i in range(1, _river_stroke.size()):
			var a := Vector3(float(_river_stroke[i - 1].x), 0.8, float(_river_stroke[i - 1].z))
			var b := Vector3(float(_river_stroke[i].x), 0.8, float(_river_stroke[i].z))
			var normal := Vector3(b.z - a.z, 0, a.x - b.x).normalized() * float(_river_width.value) * 0.5
			for p in [a - normal, a + normal, b + normal, a - normal, b + normal, b - normal]:
				p.y = _ground.sample_height(p) + 0.8
				mesh.surface_add_vertex(p)
		mesh.surface_end()
	_river_preview.mesh = mesh
	_river_preview.visible = true

func _cancel_river_stroke() -> void:
	_river_drawing = false
	_river_stroke.clear()
	if _river_preview != null:
		_river_preview.hide()

func _finish_river_stroke() -> void:
	if not _river_drawing:
		return
	var points: Array = _river_stroke.duplicate(true)
	var shallow := _tool == "ford"
	_cancel_river_stroke()
	if points.is_empty():
		return
	if points.size() == 1:
		var p: Dictionary = points[0].duplicate()
		p.x = float(p.x) + 0.1
		points.append(p)
	var before := _river_snapshot()
	_ensure_river_paths()
	(_terrain_spec.rivers as Array).append({"points": points, "shallow": shallow, "protect_bases": false})
	_commit_river_edit(before)

func _commit_river_edit(before: Dictionary) -> bool:
	# Re-evaluate the same resource pool when changing presets, shrinking a river,
	# or removing water. Object edits reset history, so deleted nodes stay deleted.
	var pool: Dictionary = {}
	for snapshot: Dictionary in _river_history + [before]:
		for resource: Dictionary in snapshot.resources:
			pool["%s:%s:%s" % [resource.type, resource.x, resource.z]] = resource
	_resources.assign(pool.values())
	var result: Dictionary = SimulationManager.sanitize_editor_rivers(_draft_json())
	var error := str(result.get("error", ""))
	if not error.is_empty():
		_terrain_spec = before.terrain
		_resources.assign(before.resources)
		_refresh_river_list()
		_status.text = error
		return false
	_river_history.append(before)
	if _river_history.size() > 30:
		_river_history.pop_front()
	_resources.assign(result.get("resources", []))
	_refresh_terrain()
	_mark_dirty()
	_rebuild_markers()
	_status.text = "Đã cập nhật sông · Dọn %d tài nguyên trên lòng sông/lối qua · Ctrl+Z để hoàn tác" % int(result.get("removed", 0))
	return true

func _undo_river() -> void:
	_cancel_river_stroke()
	if _river_history.is_empty():
		_status.text = "Chưa có sửa đổi sông để hoàn tác"
		return
	var previous: Dictionary = _river_history.pop_back()
	_terrain_spec = previous.terrain
	_resources.assign(previous.resources)
	_refresh_terrain()
	_mark_dirty()
	_rebuild_markers()
	_status.text = "Đã hoàn tác sông và khôi phục tài nguyên"

func _generate_rivers(randomize: bool) -> void:
	var before := _river_snapshot()
	if randomize:
		_river_seed.value = randi_range(1, 999983)
	_terrain_spec = JSON.parse_string(SimulationManager.generate_editor_rivers(int(_river_seed.value), _size, float(_river_width.value), float(_river_winding.value), _draft_json()))
	_commit_river_edit(before)

func _clear_rivers() -> void:
	var before := _river_snapshot()
	_ensure_river_paths()
	_terrain_spec.rivers = []
	_commit_river_edit(before)

func _resize_selected_river() -> void:
	var index := _river_list.selected - 1
	_ensure_river_paths()
	var rivers: Array = _terrain_spec.rivers
	if index < 0 or index >= rivers.size():
		_status.text = "Chọn một nét sông trong danh sách trước khi đổi độ rộng"
		return
	var before := _river_snapshot()
	for point: Dictionary in rivers[index].points:
		point.width = float(_river_width.value)
	_commit_river_edit(before)

func _erase_river_at(point: Vector3) -> void:
	var before := _river_snapshot()
	_ensure_river_paths()
	var rivers: Array = _terrain_spec.rivers
	var nearest := -1
	var best := INF
	for i in rivers.size():
		var points: Array = rivers[i].points
		for k in range(1, points.size()):
			var a := Vector2(float(points[k - 1].x), float(points[k - 1].z))
			var b := Vector2(float(points[k].x), float(points[k].z))
			var close := Geometry2D.get_closest_point_to_segment(Vector2(point.x, point.z), a, b)
			var distance := Vector2(point.x, point.z).distance_to(close)
			var rank := distance - (10000.0 if i == _river_list.selected - 1 else 1000.0 if bool(rivers[i].get("shallow", false)) else 0.0)
			if distance < maxf(float(points[k].width) * 0.5, 4.0) and rank < best:
				best = rank
				nearest = i
	if nearest >= 0:
		rivers.remove_at(nearest)
		_commit_river_edit(before)
	else:
		_terrain_spec = before.terrain
		_status.text = "Không có nét sông ở vị trí này"

func _refresh_river_list() -> void:
	if _river_list == null:
		return
	var keep := _river_list.selected
	_river_list.clear()
	_river_list.add_item("Chọn nét sông…")
	var paths: Variant = _terrain_spec.get("rivers", [])
	if paths is Array:
		for i in paths.size():
			_river_list.add_item("%s %d" % ["Bãi cạn" if bool(paths[i].get("shallow", false)) else "Sông", i + 1])
	_river_list.select(clampi(keep, 0, _river_list.item_count - 1))
	if _terrain_choice != null:
		for i in _terrain_choice.item_count:
			if str(_terrain_choice.get_item_metadata(i)) == str(_terrain_spec.get("style", "flat")):
				_terrain_choice.select(i)
	if _river_seed != null:
		_river_seed.value = int(_terrain_spec.get("seed", 7))
	_sync_ui()

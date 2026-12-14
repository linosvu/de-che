extends Control
## Bản đồ nhỏ góc phải dưới, hình thoi theo hướng camera (cùng kiểu AoE).
## Đỉnh trên của thoi là phía trên màn hình. Click/kéo nhảy camera; chuột phải ra lệnh đi.
## Resource bake vào ImageTexture — không draw_circle 1500 lần/frame (nguyên nhân FPS ~10 trên Playground).
## Cụm gần nhau (cùng bước lưới place) được tô ô thế giới → khối đặc, không 4 chấm rời.

signal move_ordered(world: Vector3)
const Layers = preload("res://ui/hud/MinimapLayers.gd")

## Khớp MapEditor PLACE_STEP: cây/berry cách 2 wu, mỏ 4 wu — tô đầy ô để hàng xóm dính thành khối.
const MERGE_STEP := {
	"wood": 2.0,
	"food": 2.0,
	"gold": 4.0,
	"stone": 4.0,
	"relic": 2.0,
}
const MERGE_PAINT_ORDER := ["wood", "food", "gold", "stone", "relic"]

var _map_min := -64.0
var _map_max := 64.0

var _renderer: Node
var _rig: Node3D
var _dragging := false
var _unit_markers: Array[Dictionary] = []
var _building_lines: Dictionary = {}
var _building_version := -1
var _building_projection := Transform2D.IDENTITY
var _building_half := 0.0
var _building_radius := 0.0
var building_batch_rebuilds := 0
var _unit_lines: Dictionary = {}
var _team_colors: Dictionary = {}
var _view: PackedVector3Array = PackedVector3Array()

var _res_tex: ImageTexture = ImageTexture.new()
var _res_img: Image
var _res_version := -1
var _res_size: Vector2 = Vector2.ZERO
var resource_bake_usec := 0
var _detail := false
var _unit_dot := 1.6
var _building_dot := 2.8
var _detail_flag := 0
var _motion_cached := false
var _motion_stamp := Vector2i(-1,-1)
var _motion_projection := Transform2D.IDENTITY
var _motion_half := 0.0
var _motion_dot := 0.0
var _local_player := 1
@export var cache_idle_motion := true


func _ready() -> void:
	custom_minimum_size = Vector2(148, 148)
	size_flags_horizontal = Control.SIZE_SHRINK_END
	size_flags_vertical = Control.SIZE_SHRINK_CENTER
	mouse_filter = Control.MOUSE_FILTER_STOP
	# Linear filter làm 1px resource nhòe thành đốm to → rừng “dính” trái–phải trên minimap.
	texture_filter = TEXTURE_FILTER_NEAREST
	tooltip_text = "Click/kéo: di chuyển camera · Chuột phải: lệnh đi\nQuân nằm trên công trình; quân địch có viền sáng. Màu theo từng phe."


func bind(renderer: Node, rig: Node3D) -> void:
	_motion_cached = false
	_building_version = -1
	_building_lines.clear()
	_unit_markers.clear()
	_unit_lines.clear()
	_building_radius = -1.0
	_res_version = -1
	_renderer = renderer
	_rig = rig


func set_world_half(half: float) -> void:
	var extent := maxf(1.0, half)
	_map_min = -extent
	_map_max = extent
	_res_version = -1
	queue_redraw()


## true = bản đồ lớn: bake resource denser + chấm unit/nhà rõ hơn.
func set_detail_mode(on: bool) -> void:
	if _detail == on:
		return
	_detail = on
	_detail_flag = 1 if on else 0
	_unit_dot = 2.5 if on else 1.6
	_building_dot = 4.2 if on else 2.8
	_res_version = -1
	queue_redraw()


func refresh() -> void:
	if _renderer == null:
		_unit_markers.clear()
		_building_lines.clear()
		_unit_lines.clear()
		_view = PackedVector3Array()
		queue_redraw()
		return
	var colors: Dictionary = _renderer.team_colors()
	_team_colors = colors
	_ensure_building_markers()
	_ensure_resource_texture()
	_sample_motion()
	queue_redraw()


func _process(_delta: float) -> void:
	if not is_visible_in_tree() or _renderer == null:
		return
	if _sample_motion(): queue_redraw()


func _sample_motion() -> bool:
	_local_player = int(SimulationManager.local_player_id)
	var axes := _screen_axes()
	var right: Vector2 = axes[0]
	var up: Vector2 = axes[1]
	var map_scale := _scale()
	var projection := Transform2D(Vector2(right.x, -up.x) * map_scale,
		Vector2(right.y, -up.y) * map_scale, _center())
	_rebuild_building_lines(projection)
	var view: PackedVector3Array = _rig.ground_view_corners() if _rig != null and _rig.has_method("ground_view_corners") else PackedVector3Array()
	if cache_idle_motion and _renderer.has_method("minimap_motion_stamp"):
		var stamp: Vector2i = _renderer.minimap_motion_stamp()
		if _motion_cached and stamp==_motion_stamp and projection==_motion_projection and view==_view and _motion_half==_half() and _motion_dot==_unit_dot:
			return false
		_motion_cached = true
		_motion_stamp = stamp
		_motion_projection = projection
		_motion_half = _half()
		_motion_dot = _unit_dot
	_unit_lines = _renderer.minimap_lines(projection, _half(), _unit_dot)
	_view = view
	return true

func _ensure_building_markers() -> void:
	var version := int(_renderer.building_marker_version()) if _renderer.has_method("building_marker_version") else _building_version + 1
	if version == _building_version: return
	_building_version = version
	_unit_markers.clear()
	for entry: Dictionary in _renderer.building_markers(): _unit_markers.append(entry)
	_building_radius = -1.0

func _rebuild_building_lines(projection: Transform2D) -> void:
	if projection == _building_projection and _building_half == _half() and _building_radius == _building_dot: return
	_building_projection = projection
	_building_half = _half()
	_building_radius = _building_dot
	building_batch_rebuilds += 1
	var batches: Dictionary = {}
	var occupied: Dictionary = {}
	for marker: Dictionary in _unit_markers:
		var player := int(marker.get("player_id", 0))
		var world: Vector3 = marker.pos
		if not _inside_map(world): continue
		var point := projection * Vector2(world.x, world.z)
		var key := Vector3i(player, floori(point.x), floori(point.y))
		if occupied.has(key): continue
		occupied[key] = true
		if not batches.has(player): batches[player] = PackedVector2Array()
		batches[player].append(point - Vector2(_building_dot, 0))
		batches[player].append(point + Vector2(_building_dot, 0))
	_building_lines = batches


func _ensure_resource_texture() -> void:
	var version := int(_renderer.resource_marker_version()) if _renderer.has_method("resource_marker_version") else 0
	var terrain := get_tree().get_first_node_in_group("terrain_surface")
	if terrain != null:
		version += int(terrain.surface_revision) * 1000000
	# Mini: 256–512; bản đồ lớn: 768–1024 — ánh xạ dày hơn.
	var side: int
	if _detail:
		side = clampi(maxi(int(size.x), int(size.y)) * 2, 768, 1024)
	else:
		side = clampi(maxi(int(size.x), int(size.y)) * 3, 256, 512)
	var tex_size := Vector2i(side, side)
	if version == _res_version \
			and _res_size == Vector2(tex_size) and _detail_flag == (1 if _detail else 0):
		return
	var bake_start := Time.get_ticks_usec()
	_res_version = version
	_res_size = Vector2(tex_size)
	_detail_flag = 1 if _detail else 0
	if _res_img == null or _res_img.get_width() != tex_size.x or _res_img.get_height() != tex_size.y:
		_res_img = Image.create(tex_size.x, tex_size.y, false, Image.FORMAT_RGBA8)
	_res_img.fill(Color(0, 0, 0, 0))
	if terrain != null and terrain.minimap_image != null:
		var ground: Image = terrain.minimap_image.duplicate()
		ground.resize(side, side, Image.INTERPOLATE_BILINEAR)
		_res_img.copy_from(ground)
	var markers: Array = _renderer.resource_markers() if _renderer.has_method("resource_markers") else []
	# Bin theo ô lưới place → 4 cây góc vuông = 4 ô kề → 1 khối đặc khi tô đầy.
	var bins: Dictionary = {}
	for marker in markers:
		if not (marker is Dictionary):
			continue
		var pos: Vector3 = marker.get("pos", Vector3.ZERO)
		if not _inside_map(pos):
			continue
		var kind := str(marker.get("type", "wood"))
		var step: float = float(MERGE_STEP.get(kind, 2.0))
		var cell := Vector2i(roundi(pos.x / step), roundi(pos.z / step))
		if not bins.has(kind):
			bins[kind] = {}
		var col: Color = marker.get("color", Color(0.4, 0.7, 0.3))
		col.a = 1.0
		(bins[kind] as Dictionary)[cell] = col
	# Bake in world coordinates; camera yaw rotates the cached texture at draw time.
	var map_scale := float(side) / (_half() * 2.0)
	var center_px := Vector2.ONE * float(side) * 0.5
	for kind in MERGE_PAINT_ORDER:
		if not bins.has(kind):
			continue
		var step: float = float(MERGE_STEP.get(kind, 2.0))
		var by_cell: Dictionary = bins[kind]
		for cell: Vector2i in by_cell:
			var col: Color = by_cell[cell]
			var world_c := Vector3(float(cell.x) * step, 0.0, float(cell.y) * step)
			_fill_world_cell(tex_size, map_scale, center_px, world_c, step, col)
	if _res_tex.get_width() == side and _res_tex.get_height() == side:
		_res_tex.update(_res_img)
	else:
		_res_tex.set_image(_res_img)
	resource_bake_usec = Time.get_ticks_usec() - bake_start


## Tô đầy hình chữ nhật thế giới (XZ) — ô kề chung cạnh → khối thống nhất trên map thoi.
func _fill_world_cell(
		tex_size: Vector2i,
		map_scale: float,
		center_px: Vector2,
		center: Vector3,
		step: float,
		col: Color) -> void:
	# Native rectangular fill replaces the per-pixel GDScript projection loop.
	# Pixel-center bounds preserve neighboring cells without swelling the forest.
	var point := center_px + Vector2(center.x, center.z) * map_scale
	var half_px := (step * 0.5 + 0.04) * map_scale
	var low := Vector2i(ceili(point.x - half_px - 0.5), ceili(point.y - half_px - 0.5))
	var high := Vector2i(floori(point.x + half_px - 0.5), floori(point.y + half_px - 0.5))
	# Even an isolated node smaller than a texel stays represented on huge maps.
	if high.x < low.x: low.x = floori(point.x); high.x = low.x
	if high.y < low.y: low.y = floori(point.y); high.y = low.y
	low = low.clamp(Vector2i.ZERO, tex_size - Vector2i.ONE)
	high = high.clamp(Vector2i.ZERO, tex_size - Vector2i.ONE)
	_res_img.fill_rect(Rect2i(low, high - low + Vector2i.ONE), col)


func _draw() -> void:
	draw_rect(Rect2(Vector2.ZERO, size), Color(0.04, 0.04, 0.035, 0.96), true)
	var diamond := _diamond()
	if diamond.size() < 3:
		return
	draw_colored_polygon(diamond, Color(0.40, 0.47, 0.25))
	draw_polyline(diamond + PackedVector2Array([diamond[0]]), Color(0.72, 0.62, 0.28), 2.0, true)
	var axes := _screen_axes()
	var right: Vector2 = axes[0]
	var up: Vector2 = axes[1]
	var center := _center()
	var map_scale := _scale()
	if _res_tex.get_width() > 0:
		var side := float(_res_tex.get_width())
		var ratio := map_scale * _half() * 2.0 / side
		var x_axis := Vector2(right.x, -up.x) * ratio
		var y_axis := Vector2(right.y, -up.y) * ratio
		draw_set_transform_matrix(Transform2D(x_axis, y_axis, center - (x_axis + y_axis) * side * 0.5))
		draw_texture_rect(_res_tex, Rect2(Vector2.ZERO, Vector2.ONE * side), false)
		draw_set_transform_matrix(Transform2D.IDENTITY)
	# Static objects first. Even a dense allied base cannot cover moving threats.
	for player in Layers.player_order(_building_lines.keys(), _local_player):
		var col: Color = _team_colors.get(player, Color.GRAY)
		draw_multiline(_building_lines[player], col.darkened(0.18), _building_dot * 2.0)
	if _view.size() == 4:
		var frame := PackedVector2Array()
		for corner in Layers.clip_view(_view, _half()):
			frame.append(_world_to_map(corner))
		if frame.size() >= 3:
			draw_polyline(frame + PackedVector2Array([frame[0]]), Color(0.92, 0.96, 0.91, 0.65), 1.0, true)
	for player in Layers.player_order(_unit_lines.keys(), _local_player):
		var lines: PackedVector2Array = _unit_lines[player]
		var col: Color = _team_colors.get(player, Color.GRAY)
		var enemy := Layers.hostile(int(player), _local_player)
		# Per-team batches keep draw cost bounded. A two-tone outline remains
		# readable over blue bases, trees, water and the white camera rectangle.
		if enemy:
			draw_multiline(lines, Color(0.025, 0.03, 0.035), _unit_dot * 2.0 + 2.5)
			draw_multiline(lines, Color(1.0, 0.92, 0.72), _unit_dot * 2.0 + 1.0)
		draw_multiline(lines, col, _unit_dot * 2.0)


func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_LEFT:
			_dragging = mb.pressed and _contains_local(mb.position)
			if _dragging:
				_teleport(mb.position)
				accept_event()
		elif mb.button_index == MOUSE_BUTTON_RIGHT and mb.pressed:
			if not _contains_local(mb.position): return
			move_ordered.emit(_map_to_world(mb.position))
			accept_event()
	elif event is InputEventMouseMotion and _dragging:
		_teleport((event as InputEventMouseMotion).position)
		accept_event()


func _teleport(local: Vector2) -> void:
	if _rig == null or not _rig.has_method("teleport_to"):
		return
	_rig.teleport_to(_map_to_world(local))


func _yaw() -> float:
	return _rig.rotation.y if _rig != null else deg_to_rad(45.0)


## Phải và phía trên màn hình, chiếu xuống mặt XZ.
func _screen_axes() -> Array[Vector2]:
	var yaw := _yaw()
	return [
		Vector2(cos(yaw), -sin(yaw)),
		Vector2(-sin(yaw), -cos(yaw)),
	]


func _half() -> float:
	return maxf(1.0, (_map_max - _map_min) * 0.5)


func _fit_extent() -> float:
	var axes := _screen_axes()
	var right: Vector2 = axes[0]
	var up: Vector2 = axes[1]
	var half := _half()
	return half * maxf(absf(right.x) + absf(right.y), absf(up.x) + absf(up.y))


func _scale() -> float:
	var pad := 8.0
	var half_px := minf(size.x, size.y) * 0.5 - pad
	return maxf(half_px, 1.0) / _fit_extent()


func _center() -> Vector2:
	return size * 0.5


func _project(world: Vector3) -> Vector2:
	var axes := _screen_axes()
	var right: Vector2 = axes[0]
	var up: Vector2 = axes[1]
	var dx := world.x
	var dz := world.z
	return Vector2(dx * right.x + dz * right.y, dx * up.x + dz * up.y)


func _world_to_map(world: Vector3) -> Vector2:
	var plane := _project(world)
	return _center() + Vector2(plane.x, -plane.y) * _scale()


func _map_to_world(local: Vector2) -> Vector3:
	var axes := _screen_axes()
	var right: Vector2 = axes[0]
	var up: Vector2 = axes[1]
	var plane := (local - _center()) / _scale()
	var along_right := plane.x
	var along_up := -plane.y
	var world := Vector3(
		along_right * right.x + along_up * up.x,
		0.0,
		along_right * right.y + along_up * up.y)
	var half := _half()
	world.x = clampf(world.x, -half, half)
	world.z = clampf(world.z, -half, half)
	return world


func _inside_map(world: Vector3) -> bool:
	var half := _half()
	return world.is_finite() and absf(world.x) <= half and absf(world.z) <= half

func _contains_local(local: Vector2) -> bool:
	return Geometry2D.is_point_in_polygon(local, _diamond())


func _diamond() -> PackedVector2Array:
	var half := _half()
	return PackedVector2Array([
		_world_to_map(Vector3(half, 0, half)),
		_world_to_map(Vector3(half, 0, -half)),
		_world_to_map(Vector3(-half, 0, -half)),
		_world_to_map(Vector3(-half, 0, half)),
	])

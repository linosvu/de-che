extends Node

const Map = preload("res://ui/hud/MinimapDisplay.gd")
const Layers = preload("res://ui/hud/MinimapLayers.gd")
var failed := false
var checks := 0

class Rig extends Node3D:
	var last := Vector3(INF, INF, INF)
	func teleport_to(point: Vector3) -> void: last = point
	func ground_view_corners() -> PackedVector3Array:
		# Camera outline crosses the invader exactly; it must not conceal it.
		return PackedVector3Array([Vector3(-200, 0, -25), Vector3(0, 0, -25), Vector3(0, 0, 200), Vector3(-200, 0, 200)])

func check(ok: bool, message: String) -> void:
	checks += 1
	if not ok:
		failed = true
		push_error("MINIMAP_DENSITY_CHECK FAIL: " + message)

func settle() -> void:
	await get_tree().process_frame
	await get_tree().process_frame
	await RenderingServer.frame_post_draw

func red_at(image: Image, point: Vector2) -> bool:
	for y in range(-1, 2):
		for x in range(-1, 2):
			var pixel := Vector2i(point) + Vector2i(x, y)
			var col := image.get_pixelv(pixel)
			if col.r > 0.7 and col.g < 0.4 and col.b < 0.4: return true
	return false

func _ready() -> void:
	get_tree().create_timer(50).timeout.connect(func() -> void: get_tree().quit(2))
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1280, 850)
	Engine.max_fps = 60
	var source = preload("res://scenes/benchmark/MinimapDensityFixture.cs").new()
	add_child(source)
	source.populate(2000)
	var rig := Rig.new()
	add_child(rig)
	var maps: Array = []
	for config in [[148, Vector2(20, 70), false], [300, Vector2(20, 285), false], [650, Vector2(390, 70), true]]:
		var map = Map.new()
		add_child(map)
		map.position = config[1]
		map.size = Vector2.ONE * config[0]
		map.set_world_half(64)
		map.bind(source, rig)
		map.set_detail_mode(config[2])
		map.refresh()
		maps.append(map)
		var label := Label.new()
		label.position = map.position - Vector2(0, 25)
		label.text = "%d px · 2.000 quân ta + quân địch + công trình" % config[0]
		add_child(label)
	for yaw in [0.0, 0.7, PI * 0.5, PI, deg_to_rad(45)]:
		rig.rotation.y = yaw
		await settle()
		var image := get_viewport().get_texture().get_image()
		for map in maps:
			check(map._unit_lines[1].size() == 2, "2,000 overlapping allies share one pixel primitive")
			check(map._unit_lines[2].size() == 4, "both enemies survive crowd aggregation; dead and out-of-map entries are excluded")
			check(map._unit_lines.has(3), "third player's color stays distinct")
			check(map._building_lines[1].size() == 2, "400 overlapping buildings share one primitive")
			check(red_at(image, map.position + map._world_to_map(Vector3.ZERO)), "enemy remains visible over allied units, buildings and camera frame at yaw %s" % yaw)
			var lines: PackedVector2Array = map._unit_lines[2]
			check(((lines[0] + lines[1]) * 0.5).is_equal_approx(map._world_to_map(Vector3.ZERO)), "aggregation preserves the exact enemy position")
			for p in [Vector3(60, 0, -60), Vector3.ZERO, Vector3(-60, 0, 50)]:
				check(map._map_to_world(map._world_to_map(p)).is_equal_approx(p), "map click projection round trip")
	check(Layers.player_order([3, 1, 2, 0], 1) == [0, 1, 2, 3], "owner draws before every hostile independently of insertion order")
	check(Layers.player_order([3, 1, 2, 0], 3) == [0, 3, 1, 2], "priority supports a local player other than player one")
	var clipped := Layers.clip_view(rig.ground_view_corners(), 64)
	check(clipped.size() >= 3, "camera polygon intersects map")
	for p in clipped: check(absf(p.x) <= 64.001 and absf(p.z) <= 64.001, "camera outline is clipped to playable bounds")
	var idle_samples: int = source.samples
	var idle_bakes: int = source.resource_bakes
	var building_samples: int = source.building_samples
	var building_batches: int = maps[0].building_batch_rebuilds
	for i in 8:
		for map in maps: map.refresh()
		await get_tree().process_frame
	check(source.samples == idle_samples, "idle unit batches stay cached")
	check(source.resource_bakes == idle_bakes, "static terrain/resources stay cached")
	check(source.building_samples == building_samples and maps[0].building_batch_rebuilds == building_batches, "unchanged buildings are not rescanned/reprojected at each HUD refresh")
	source.reverse_buildings()
	for map in maps: map.refresh()
	await settle()
	var after_reorder := get_viewport().get_texture().get_image()
	for map in maps: check(red_at(after_reorder, map.position + map._world_to_map(Vector3.ZERO)), "reversing building insertion cannot cover enemy")
	after_reorder.save_png(ProjectSettings.globalize_path("res://../docs/minimap-density-redesign.png"))
	source.remove_buildings()
	for map in maps: map.refresh()
	check(maps[0]._building_lines.is_empty(), "building deletion invalidates the static overlay")
	var map = maps[1]
	var orders: Array = []
	map.move_ordered.connect(func(point: Vector3) -> void: orders.append(point))
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_RIGHT
	event.pressed = true
	event.position = Vector2(1, 1)
	map._gui_input(event)
	check(orders.is_empty(), "clicks in the black corner do not issue clamped edge orders")
	var target := Vector3(24, 0, -30)
	event.position = map._world_to_map(target)
	map._gui_input(event)
	check(orders.size() == 1 and orders[0].distance_to(target) < 0.001, "right click orders preserve world coordinates")
	event.button_index = MOUSE_BUTTON_LEFT
	map._gui_input(event)
	check(rig.last.distance_to(target) < 0.001, "camera navigation uses the same projection")
	map.set_world_half(2048)
	map.refresh()
	var pixel := Vector2i((Vector2(25, 25) / 4096.0 + Vector2.ONE * 0.5) * map._res_img.get_width())
	check(map._res_img.get_pixelv(pixel).g > 0.2, "isolated subpixel resources remain represented on a 4096-wide map")
	print("MINIMAP_RESOURCE_BAKE usec=%d" % map.resource_bake_usec)
	# Verify production building metadata, not only the controlled marker source.
	var renderer = preload("res://nodes/WorldRenderer.gd").new()
	renderer.use_static_visuals = false
	add_child(renderer)
	renderer._on_tick_completed(source.building_proxy(0))
	var actual: Array = renderer.building_markers()
	check(actual.size() == 8, "production renderer exports every player's building")
	for marker: Dictionary in actual:
		check(marker.color == renderer.team_colors()[marker.player_id], "building uses its actual owner palette")
	var version: int = renderer.building_marker_version()
	renderer._on_tick_completed(source.building_proxy(1))
	check(renderer.building_marker_version() == version, "building HP/production updates do not invalidate marker geometry")
	renderer._on_tick_completed(source.building_proxy(2))
	check(renderer.building_marker_version() > version, "ownership changes invalidate building cache")
	for marker: Dictionary in renderer.building_markers():
		if marker.id == 201: check(marker.player_id == 3 and marker.color == renderer.team_colors()[3], "captured building changes to new owner color")
	renderer._on_tick_completed(source.building_proxy(3))
	check(renderer.building_markers().size() == 7, "destroyed buildings disappear immediately")
	renderer._on_tick_completed(source.building_proxy(4))
	check(renderer.building_markers().size() == 7, "removed buildings do not return from stale cache")
	renderer._on_game_initialized()
	check(renderer.building_markers().is_empty(), "new match clears building overlay")
	print("MINIMAP_DENSITY_CHECK %s checks=%d" % ["FAIL" if failed else "PASS", checks])
	get_tree().quit(1 if failed else 0)

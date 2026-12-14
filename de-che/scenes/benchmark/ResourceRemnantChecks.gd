extends Node3D
## Exercise the actual renderer with controlled diffs: permanent clearing,
## late depletion, sector boundaries, swaps, rotated footprints and match reset.
class RenderDiff:
	extends RefCounted
	var updated_resources: Array = []
	var removed_resource_ids: Array = []
	var updated_buildings: Array = []
	var removed_building_ids: Array = []

var failed := false
@onready var renderer = $WorldRenderer
@onready var camera: Camera3D = $Camera3D

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error("REMNANT_CHECK FAIL: "+message)

func resource(id: int, kind: String, pos: Vector3, amount: int) -> Dictionary:
	return {"resource_id":id,"type":kind,"position":pos,"amount":amount,"footprint_x":1.0,"footprint_z":1.0}

func building(id: int, kind: String, pos: Vector3, angle: float = 0.0) -> Dictionary:
	return {"building_id":id,"building_type":kind,"position":pos,"player_id":1,
		"rotation_y":angle,"status":"under_construction","current_hp":1,"max_hp":900,
		"construction_queue":[]}

func add_building(state: Dictionary) -> void:
	var diff := RenderDiff.new()
	diff.updated_buildings = [state]
	renderer._sync_buildings(diff)

func validate_slots() -> void:
	var remains = renderer._resource_remnants
	var total := 0
	for batches in [renderer._stump_batches,renderer._depleted_berry_batches]:
		for batch: Dictionary in batches.values():
			check(batch.count==batch.ids.size() and batch.mm.visible_instance_count==batch.count,"visible count/slot count")
			total += int(batch.count)
			var sum := Vector3.ZERO
			for index in range(batch.count):
				var id: int = batch.ids[index]
				var record: Dictionary = remains._records[id]
				check(int(record.index)==index,"swap updates moved ID")
				check(batch.mm.get_instance_transform(index).origin.is_equal_approx(record.position),"survivor transform preserved")
				sum += record.position
			check(sum.is_equal_approx(batch.position_sum),"LOD center excludes cleared remains")
	check(total==remains._records.size(),"all visible remains have one record")

func _ready() -> void:
	get_tree().create_timer(45.0,true,false,true).timeout.connect(func():get_tree().quit(2))
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size = Vector2i(1280,800)
	SimulationManager.initialize_game({"debug_units_per_player":0})
	SimulationManager.set_game_speed(0)
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(35,28)
	ground.mesh = plane
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(.29,.33,.23)
	ground.material_override = mat
	ground.position.y = -.02
	add_child(ground)
	camera.position = Vector3(11,13,18)
	camera.look_at(Vector3(0,0,0))
	# Same batch slots include survivors, so clearing cannot be implemented by
	# hiding an entire forest/berry sector or zero-scaling thousands of entries.
	for pair in [[1,Vector3(-1,0,0)],[2,Vector3(1,0,0)],[3,Vector3(8,0,0)]]:
		renderer._add_stump(pair[0],pair[1])
	for pair in [[4,Vector3(0,0,1)],[5,Vector3(2.35,0,0)],[6,Vector3(8,0,2)]]:
		renderer._add_depleted_berry(pair[0],pair[1])
	check(renderer.stump_render_count()==3 and renderer.depleted_berry_render_count()==3,"initial remains")
	var capture_dir := ""
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture-dir="): capture_dir = arg.trim_prefix("--capture-dir=")
	await get_tree().process_frame
	if not capture_dir.is_empty():
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_png(capture_dir.path_join("remnants-before.png"))
	var house := building(100,"house",Vector3.ZERO)
	add_building(house)
	check(renderer.stump_render_count()==1 and renderer.depleted_berry_render_count()==1,"foundation clears inside and overlapping-edge remains only")
	check(renderer._resource_remnants._records.has(3) and renderer._resource_remnants._records.has(6),"nearby outside remains stay")
	validate_slots()
	# Resource diffs arriving after the foundation must not recreate decoration.
	var late := RenderDiff.new()
	late.updated_resources = [resource(7,"food",Vector3.ZERO,0),resource(8,"wood",Vector3(.5,0,0),0)]
	renderer._sync_resources(late)
	renderer._flush_pending_resources()
	check(not renderer._res_slots.has(7) and not renderer._res_slots.has(8),"zero nodes never occupy live slots")
	check(renderer.stump_render_count()==1 and renderer.depleted_berry_render_count()==1,"late zero-resource snapshot suppressed")
	late.updated_resources.clear()
	late.removed_resource_ids = [7,8]
	renderer._sync_resources(late)
	# Ordinary complete/HP updates leave the spatial building entry untouched.
	var footprint_entry: Dictionary = renderer._resource_remnants._buildings[100]
	house.current_hp = 900
	house.status = "complete"
	add_building(house)
	check(is_same(footprint_entry,renderer._resource_remnants._buildings[100]),"HP-only update keeps footprint index")
	await get_tree().process_frame
	renderer._update_static_lods()
	if not capture_dir.is_empty():
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_png(capture_dir.path_join("remnants-after.png"))
	# Demolition does not restore cleared stump/bush IDs, but future resource IDs
	# may leave remains in the newly empty area.
	var removed := RenderDiff.new()
	removed.removed_building_ids = [100]
	renderer._sync_buildings(removed)
	renderer._add_stump(1,Vector3(-1,0,0))
	check(renderer.stump_render_count()==1,"demolition does not resurrect cleared remains")
	renderer._add_stump(9,Vector3.ZERO)
	check(renderer.stump_render_count()==2,"building footprint removed from occupancy index")
	# Rotation: a long gate rotated across Z must clear the right region.
	renderer._add_stump(10,Vector3(-10,0,3))
	renderer._add_stump(11,Vector3(-7,0,0))
	add_building(building(101,"gate",Vector3(-10,0,0),PI*.5))
	check(not renderer._resource_remnants._records.has(10) and renderer._resource_remnants._records.has(11),"rotated footprint clearing")
	# Negative coordinates and separate sectors; partial silhouette overlap counts.
	renderer._add_depleted_berry(12,Vector3(64.3,0,-8))
	add_building(building(102,"house",Vector3(62,0,-8)))
	check(not renderer._resource_remnants._records.has(12),"cross-sector/cell silhouette overlap")
	# New foundation never destroys or unselects active resource slots.
	var active := RenderDiff.new()
	active.updated_resources = [resource(13,"food",Vector3(13,0,0),50)]
	renderer._sync_resources(active)
	renderer._flush_pending_resources()
	add_building(building(103,"house",Vector3(13,0,0)))
	check(renderer._res_slots.has(13) and renderer._resources[13].amount==50,"active gathering resources untouched")
	validate_slots()
	# O(local) work: unrelated remains in a distant region retain slots.
	for i in range(2000): renderer._add_stump(1000+i,Vector3(100+i%100,0,100+int(i/100)))
	var retained: int = renderer.stump_render_count()
	add_building(building(104,"house",Vector3(0,0,0)))
	check(renderer.stump_render_count()==retained-1,"distant forest survives local clear")
	validate_slots()
	check(renderer._resource_remnants._records.size()<2100,"clearing removes records rather than hidden slots")
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	check(renderer.stump_render_count()==0 and renderer.depleted_berry_render_count()==0,"reset clears all decoration")
	check(renderer._resource_remnants._cells.is_empty() and renderer._resource_remnants._building_cells.is_empty() and renderer._resource_remnants._cleared_ids.is_empty(),"reset clears spatial indexes and tombstones")
	print("REMNANT_CHECK "+("FAIL" if failed else "PASS"))
	get_tree().quit(1 if failed else 0)

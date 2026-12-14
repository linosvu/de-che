extends Node3D
## Áp SimulationDiffProxy vào scene. Chỉ đọc state, không bao giờ ghi vị trí gameplay.
## Unit: MultiMeshInstance3D theo (unit_type, player_id) — ~3000 unit không tạo Node/Area/Anim.
## Tài nguyên: MultiMesh theo type(+sector) — không Area3D/NavObstacle/Node mỗi cây (DINO-style).
## Chọn bằng ray 3D theo hình học visual; Ring/HP chỉ cho unit đang chọn/mark (≤40).

const _UnitRenderBuffer = preload("res://nodes/UnitRenderBuffer.cs")
const _UnitRenderRegistry = preload("res://nodes/UnitRenderRegistry.cs")
const _UnitVisualCatalog = preload("res://nodes/visuals/UnitVisualCatalog.gd")
const _StaticVisualCatalog = preload("res://nodes/visuals/StaticVisualCatalog.gd")
const _VisualPicker = preload("res://nodes/visuals/VisualPicker.gd")
const _ResourceRemnantBatches = preload("res://nodes/visuals/ResourceRemnantBatches.gd")
const _BuildingEffectsV2 = preload("res://assets/building_effects/v2/BuildingEffectsV2.gd")
const _WallVisualsV2 = preload("res://assets/buildings/stone_wall/v2/WallVisualsV2.gd")
var _walls_v2=_WallVisualsV2.new()
const _BuildingRuinsV1 = preload("res://nodes/visuals/BuildingRuinsV1.gd")
var _building_ruins_v1 = _BuildingRuinsV1.new()
var _visual_picker = _VisualPicker.new()
var _render_registry = _UnitRenderRegistry.new()
var _visual_catalog = _UnitVisualCatalog.new()
var _static_catalog = _StaticVisualCatalog.new()
var _farmer_lod := 0
## -1 follows screen size; 0–2 force the villager and tree model LOD for inspection.
var model_lod_override := -1
var _lod_elapsed := 0.0
var _crowd_time := 0.0
var _minimap_revision := 0
var _building_marker_revision := 0
var _building_marker_cache_revision := -1
var _building_marker_cache: Array[Dictionary] = []
var _tick_has_motion := false
## Read at batch creation; useful for controlled A/B performance checks.
@export var use_farmer_visual := true
@export var use_militia_visual := true
@export var use_static_visuals := true

const TEAM_COLORS := {
	1: Color(0.2, 0.45, 0.95), 2: Color(0.9, 0.25, 0.2), 3: Color(0.25, 0.7, 0.3), 4: Color(0.95, 0.8, 0.2),
	5: Color(0.3, 0.8, 0.85), 6: Color(0.75, 0.35, 0.85), 7: Color(0.6, 0.6, 0.6), 8: Color(0.95, 0.55, 0.2),
}
const BASE_TICK_SECONDS := 0.05
const CAPSULE_RADIUS := 0.4
const CAPSULE_HEIGHT := 1.75
const LAYER_BUILDINGS := 2
const PICK_PIXEL_THRESHOLD := 28.0
const OVERLAY_CAP := 40
const BUILDING_SIZE := {
	"town_center": Vector3(8, 8, 8),
	"barracks": Vector3(6, 3.7, 6),
	"house": Vector3(4, 2.8, 4),
	"farm": Vector3(6, 0.6, 6),
	"lumber_camp": Vector3(4, 2.6, 4),
	"mining_camp": Vector3(4, 2.6, 4),
	"archery_range": Vector3(6, 3, 6),
	"stable": Vector3(6, 3.2, 6),
	"siege_workshop": Vector3(6, 3.5, 6),
	"castle": Vector3(8, 8, 8),
	"monastery": Vector3(6, 4.5, 6),
	"university": Vector3(6, 4.96, 6),
	"watch_tower": Vector3(2, 5.6, 2),
	"blacksmith": Vector3(6, 3.5, 6),
	"mill": Vector3(4, 3.5, 4),
	"market": Vector3(6, 3.5, 6),
	"wonder": Vector3(10, 10, 10),
	"palisade_wall": Vector3(2, 2.5, 2),
	"stone_wall": Vector3(2, 3.5, 2),
	"gate": Vector3(8, 4, 2),
}

const RESOURCE_COLOR := {
	"wood": Color(0.18, 0.45, 0.16),
	"food": Color(0.55, 0.32, 0.16),
	"gold": Color(0.85, 0.72, 0.2),
	"stone": Color(0.55, 0.55, 0.58),
	"relic": Color(0.75, 0.55, 0.95),
}
## Sector MultiMesh: mỗi ô 64 wu một batch — frustum cull theo sector khi camera xa.
const RESOURCE_SECTOR := 64.0
const RESOURCE_SPAWN_PER_FRAME := 256
const RESOURCE_PICK_THRESHOLD := 36.0

## unit_id -> { key, index } trong MultiMesh batch
var _slots: Dictionary = {}
## batch_key -> { mmi, mm, ids: Array[int], count: int }
var _batches: Dictionary = {}
## resource_id -> { type, position, amount, footprint_x, footprint_z }
var _resources: Dictionary = {}
## resource_id -> { key, index }
var _res_slots: Dictionary = {}
## batch_key -> { crown_mmi, crown_mm, trunk_mmi, trunk_mm, ids, count }
var _res_batches: Dictionary = {}
var _stump_batches: Dictionary = {}
var _depleted_berry_batches: Dictionary = {}
var _resource_remnants
var _res_pending: Array = []
var _res_pending_head := 0
var _res_marker_version := 0
var _res_marker_cache: Array[Dictionary] = []
var _res_marker_cache_version := -1
var _res_mark_ring: MeshInstance3D
var _buildings: Dictionary = {}  # building_id -> Node3D
var _overlays: Dictionary = {}   # unit_id -> Node3D (ring + HpBar)
var _marked_kind := ""
var _marked_id := -1
var _marked_ring: MeshInstance3D
var _info: Dictionary = {}       # static owner index; live UI metadata is queried from the registry
var _prev_pos: Dictionary = {}   # unit_id -> Vector3
var _next_pos: Dictionary = {}   # unit_id -> Vector3
var _facing: Dictionary = {}     # unit_id -> float
var _scale_of: Dictionary = {}   # unit_id -> Vector3
var _since_tick := 0.0
var _tick_interval := BASE_TICK_SECONDS
var _materials: Dictionary = {}
var _res_materials: Dictionary = {}
var _capsule := CapsuleMesh.new()
var _trunk_mesh := CylinderMesh.new()
var _crown_mesh := SphereMesh.new()
var _bark_material := StandardMaterial3D.new()
var _ring_mesh := TorusMesh.new()
var _ring_material := StandardMaterial3D.new()
var _hp_mesh := BoxMesh.new()
var _hp_material := StandardMaterial3D.new()
var _batch_root: Node3D
var _res_batch_root: Node3D
var _overlay_root: Node3D


func _ready() -> void:
	_capsule.radius = CAPSULE_RADIUS
	_capsule.height = CAPSULE_HEIGHT
	_capsule.radial_segments = 12
	_capsule.rings = 4
	_trunk_mesh.top_radius = 0.12
	_trunk_mesh.bottom_radius = 0.16
	_trunk_mesh.height = 1.1
	_trunk_mesh.radial_segments = 8
	_trunk_mesh.rings = 1
	_crown_mesh.radius = 0.7
	_crown_mesh.height = 1.3
	_crown_mesh.radial_segments = 10
	_crown_mesh.rings = 4
	_bark_material.albedo_color = Color(0.35, 0.22, 0.1)
	_bark_material.next_pass=_StaticVisualCatalog.OCCLUDER_PASS
	_ring_mesh.inner_radius = 0.55
	_ring_mesh.outer_radius = 0.68
	_ring_mesh.rings = 24
	_ring_mesh.ring_segments = 4
	_ring_material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_ring_material.albedo_color = Color(0.3, 1.0, 0.4)
	# Ground marker: obey scene depth so it cannot paint over a unit or roof.
	_ring_material.no_depth_test = false
	_ring_material.render_priority = 0
	var covered_ring:=ShaderMaterial.new()
	covered_ring.shader=preload("res://assets/units/villager/selection_occluded.gdshader")
	covered_ring.render_priority=2
	_ring_material.next_pass=covered_ring
	_hp_mesh.size = Vector3(0.7, 0.08, 0.08)
	_hp_material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_hp_material.albedo_color = Color(0.85, 0.2, 0.15)
	_hp_material.no_depth_test = true
	_hp_material.render_priority = 2
	_batch_root = Node3D.new()
	_batch_root.name = "UnitBatches"
	add_child(_batch_root)
	_res_batch_root = Node3D.new()
	_res_batch_root.name = "ResourceBatches"
	add_child(_res_batch_root)
	_resource_remnants = _ResourceRemnantBatches.new(_res_batch_root,_static_catalog)
	_stump_batches = _resource_remnants.stump_batches
	_depleted_berry_batches = _resource_remnants.berry_batches
	_overlay_root = Node3D.new()
	_overlay_root.name = "UnitOverlays"
	add_child(_overlay_root)
	_res_mark_ring = _make_ring(1.15)
	_res_mark_ring.name = "ResourceMark"
	add_child(_res_mark_ring)
	SimulationManager.tick_completed.connect(_on_tick_completed)
	SimulationManager.game_initialized.connect(_on_game_initialized)
	SelectionManager.selection_changed.connect(_on_selection_changed)


func resource_render_count() -> int:
	return _res_slots.size()


func pending_resource_count() -> int:
	return _res_pending.size() - _res_pending_head


func team_colors() -> Dictionary:
	return TEAM_COLORS


func unit_count() -> int:
	return _slots.size()


func unit_ids() -> Array:
	return _slots.keys()


func iter_unit_ids() -> Array:
	return _slots.keys()


## [PackedInt32Array p1, PackedInt32Array p2] — Benchmark random mode.
func get_unit_ids_by_player() -> Array:
	var p1 := PackedInt32Array()
	var p2 := PackedInt32Array()
	for id in _info:
		var pid := int(_info[id].get("player_id", 0))
		if pid == 1:
			p1.append(id)
		elif pid == 2:
			p2.append(id)
	if p1.is_empty() and p2.is_empty() and SimulationManager.has_method("get_unit_ids_by_player"):
		return SimulationManager.get_unit_ids_by_player()
	return [p1, p2]


func get_unit_info(unit_id: int) -> Dictionary:
	return _render_registry.unit_info(unit_id)


func minimap_units() -> Dictionary:
	var t := clampf(_since_tick / _tick_interval, 0.0, 1.0)
	return _render_registry.minimap_units(t)


func minimap_lines(projection: Transform2D, half: float, radius: float) -> Dictionary:
	var t := clampf(_since_tick / _tick_interval, 0.0, 1.0)
	return _render_registry.minimap_lines(t, projection, half, radius)

func minimap_motion_stamp() -> Vector2i:
	# Idle frames reuse packed markers; moving units still track every render frame.
	var interpolating := _tick_has_motion and _since_tick < _tick_interval
	return Vector2i(_minimap_revision,Engine.get_process_frames() if interpolating else -1)


## Vị trí đang hiển thị (đã nội suy), dùng cho chọn bằng khung trên màn hình.
func get_visual_position(unit_id: int) -> Vector3:
	if not _prev_pos.has(unit_id) or not _next_pos.has(unit_id):
		return Vector3.INF
	var t := clampf(_since_tick / _tick_interval, 0.0, 1.0) if _tick_interval > 0.0 else 1.0
	return _prev_pos[unit_id].lerp(_next_pos[unit_id], t)


## Compatibility entry point; uses the same depth-aware ray as click commands.
func pick_nearest_unit(camera: Camera3D, screen_pos: Vector2, threshold_px: float = PICK_PIXEL_THRESHOLD) -> int:
	return pick_unit_at_screen(camera, screen_pos, threshold_px)


func pick_unit_at_screen(camera: Camera3D, screen_pos: Vector2, threshold_px: float = PICK_PIXEL_THRESHOLD) -> int:
	# Compatibility argument retained; picking no longer grows by a fixed pixel radius.
	var hit := pick_at_screen(camera,screen_pos)
	return int(hit.id) if hit.get("kind","") == "unit" else -1


func pick_at_screen(camera: Camera3D, screen_pos: Vector2, units_only: bool = false, own_only: bool = false) -> Dictionary:
	if camera == null: return {}
	var origin := camera.project_ray_origin(screen_pos)
	var direction := camera.project_ray_normal(screen_pos)
	var best: Dictionary = {}
	var depth := INF
	# Animated farmers use a body capsule at the same interpolated position and scale
	# as their GPU instance; static geometry uses the exact currently displayed LOD.
	for id in _slots:
		if own_only and int(_info[id].player_id)!=SimulationManager.local_player_id: continue
		var basis := Basis(Vector3.UP,float(_facing.get(id,0.0))).scaled(_scale_of[id])
		var transform := Transform3D(basis,get_visual_position(id))
		transform.origin += Vector3.UP * CAPSULE_HEIGHT * .5 * _scale_of[id].y
		var distance: float = _visual_picker.mesh_distance(_capsule,global_transform*transform,origin,direction)
		if distance < depth:
			depth = distance
			best = {"kind":"unit","id":int(id),"distance":distance}
	if units_only: return best
	for id in _buildings:
		var body: MeshInstance3D = _buildings[id].get_node("Body")
		if not body.is_visible_in_tree(): continue
		var distance: float = _visual_picker.mesh_distance(body.mesh,body.global_transform,origin,direction)
		var effects = _buildings[id].get_node_or_null("BuildingEffectsV2")
		if effects!=null and effects.rotor!=null and effects.rotor.visible:
			distance=minf(distance,_visual_picker.mesh_distance(effects.rotor.mesh,effects.rotor.global_transform,origin,direction))
		if _buildings[id].get_meta(&"static_farm",false) and not is_finite(distance):
			# Gaps between organic crop beds still belong to the farm's work footprint.
			var root: Node3D = _buildings[id]
			var local_hit = AABB(Vector3(-3,0,-3),Vector3(6,.6,6)).intersects_ray(root.to_local(origin),root.global_basis.inverse()*direction)
			if local_hit is Vector3: distance = origin.distance_to(root.to_global(local_hit))
		if distance < depth:
			depth = distance
			best = {"kind":"building","id":int(id),"distance":distance}
	for id in _res_slots:
		if int(_resources[id].amount) <= 0: continue
		var slot: Dictionary = _res_slots[id]
		var batch: Dictionary = _res_batches[slot.key]
		for part in ["crown","trunk"]:
			var mm: MultiMesh = batch[part+"_mm"]
			if mm == null: continue
			var mmi: MultiMeshInstance3D = batch[part+"_mmi"]
			var transform := mmi.global_transform * mm.get_instance_transform(int(slot.index))
			var distance: float = _visual_picker.mesh_distance(mm.mesh,transform,origin,direction)
			if distance < depth:
				depth = distance
				best = {"kind":"resource","id":int(id),"distance":distance}
	return best

func _on_game_initialized() -> void:
	_walls_v2.clear()
	_building_ruins_v1.clear()
	_minimap_revision += 1
	_building_marker_revision += 1
	_tick_has_motion = false
	_clear_units()
	_visual_catalog.reset_materials()
	_materials.clear()
	_clear_resources()
	_marked_kind = ""
	_marked_id = -1
	_marked_ring = null
	_res_mark_ring.visible = false
	for id in _buildings:
		_buildings[id].queue_free()
	_buildings.clear()


func _clear_resources() -> void:
	_resource_remnants.clear()
	_res_marker_version += 1
	_res_pending.clear()
	_res_pending_head = 0
	for key in _res_batches:
		var batch: Dictionary = _res_batches[key]
		batch["crown_mmi"].queue_free()
		if batch.get("trunk_mmi") != null:
			batch["trunk_mmi"].queue_free()
	_res_batches.clear()
	_res_slots.clear()
	_resources.clear()


func _clear_units() -> void:
	_render_registry.clear()
	for id in _overlays:
		_overlays[id].queue_free()
	_overlays.clear()
	for key in _batches:
		var batch: Dictionary = _batches[key]
		batch["mmi"].queue_free()
	_batches.clear()
	_slots.clear()
	_info.clear()
	_prev_pos.clear()
	_next_pos.clear()
	_facing.clear()
	_scale_of.clear()


func _on_selection_changed(ids: PackedInt32Array) -> void:
	_sync_overlays(ids)


func _sync_overlays(selected: PackedInt32Array) -> void:
	var keep: Dictionary = {}
	var n := 0
	for id in selected:
		if n >= OVERLAY_CAP:
			break
		if not _slots.has(id):
			continue
		keep[id] = true
		n += 1
		_ensure_overlay(id)
		_refresh_overlay_hp(id)
	if _marked_kind == "unit" and _slots.has(_marked_id):
		keep[_marked_id] = true
		_ensure_overlay(_marked_id)
	for id in _overlays.keys():
		if not keep.has(id):
			_overlays[id].queue_free()
			_overlays.erase(id)
		else:
			var ring: MeshInstance3D = _overlays[id].get_node("SelectionIndicator")
			ring.visible = selected.has(id) or (_marked_kind == "unit" and id == _marked_id)


func _ensure_overlay(unit_id: int) -> void:
	if _overlays.has(unit_id):
		return
	var root := Node3D.new()
	root.name = "UnitOverlay_%d" % unit_id
	root.position = get_visual_position(unit_id)
	var ring := MeshInstance3D.new()
	ring.name = "SelectionIndicator"
	ring.mesh = _ring_mesh
	ring.material_override = _ring_material
	ring.position.y = 0.05
	ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	ring.visible = true
	root.add_child(ring)
	var hp := MeshInstance3D.new()
	hp.name = "HpBar"
	hp.mesh = _hp_mesh
	hp.position = Vector3(0, CAPSULE_HEIGHT + 0.25, 0)
	hp.material_override = _hp_material
	hp.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	hp.visible = false
	root.add_child(hp)
	_overlay_root.add_child(root)
	_overlays[unit_id] = root
	_refresh_overlay_hp(unit_id)


func _refresh_overlay_hp(unit_id: int) -> void:
	var root: Node3D = _overlays.get(unit_id)
	if root == null:
		return
	var unit: Dictionary = get_unit_info(unit_id)
	var bar: MeshInstance3D = root.get_node("HpBar")
	if int(unit.get("max_hp", 0)) <= 0:
		bar.visible = false
		return
	var ratio := clampf(float(unit["current_hp"]) / float(unit["max_hp"]), 0.0, 1.0)
	bar.visible = ratio < 0.999
	bar.scale.x = maxf(ratio, 0.05)


func _on_tick_completed(diff) -> void:
	_tick_has_motion = false
	_since_tick = 0.0
	var speed: float = diff.game_speed_multiplier
	_tick_interval = BASE_TICK_SECONDS / speed if speed > 0.0 else INF

	for batch: Dictionary in _batches.values():
		batch["buffer"].begin_tick(batch["count"])
	for id in _next_pos:
		_prev_pos[id] = _next_pos[id]

	_render_registry.apply_diff(diff,_crowd_time)
	var full_ids: PackedInt32Array = diff.updated_unit_ids
	var full_positions: PackedVector3Array = diff.updated_positions
	var full_facings: PackedFloat32Array = diff.updated_facings
	for i in full_ids.size():
		var id := full_ids[i]
		var pos := full_positions[i]
		_tick_has_motion = _tick_has_motion or (_prev_pos.has(id) and _prev_pos[id]!=pos)
		if not _slots.has(id):
			var unit: Dictionary = _render_registry.unit_info(id)
			_prev_pos[id] = pos
			_register_unit(unit)
			_info[id] = {"player_id": int(unit["player_id"])}
		_next_pos[id] = pos
		_facing[id] = full_facings[i]
		if _overlays.has(id):
			_refresh_overlay_hp(id)
	for id in _render_registry.rebatch_ids:
		var unit: Dictionary = _render_registry.unit_info(id)
		_maybe_rebatch(unit)
		_info[id] = {"player_id": int(unit["player_id"])}

	var moved_ids: PackedInt32Array = diff.moved_unit_ids
	_tick_has_motion = _tick_has_motion or not moved_ids.is_empty()
	if not full_ids.is_empty() or not moved_ids.is_empty() or not diff.removed_unit_ids.is_empty():
		_minimap_revision += 1
	var moved_positions: PackedVector3Array = diff.moved_positions
	var moved_facings: PackedFloat32Array = diff.moved_facings
	for i in moved_ids.size():
		var id := moved_ids[i]
		if not _slots.has(id):
			continue
		_next_pos[id] = moved_positions[i]
		_facing[id] = moved_facings[i]

	_sync_resources(diff)
	_sync_buildings(diff)

	for id in diff.removed_unit_ids:
		_drop_mark("unit", int(id))
		_unregister_unit(int(id))


func _process(delta: float) -> void:
	_flush_pending_resources()
	_building_ruins_v1.update(delta * SimulationManager.game_speed_multiplier)
	_crowd_time += delta * SimulationManager.game_speed_multiplier
	_visual_catalog.set_time(_crowd_time)
	_lod_elapsed += delta
	if _lod_elapsed >= 0.25:
		_lod_elapsed = 0.0
		_update_farmer_lod()
		_update_static_lods()
	_since_tick += delta
	var t := clampf(_since_tick / _tick_interval, 0.0, 1.0)
	for batch: Dictionary in _batches.values():
		batch["buffer"].render(batch["mm"], batch["count"], t)
	for id in _overlays:
		_overlays[id].position = get_visual_position(id)


func _update_farmer_lod() -> void:
	var camera := get_viewport().get_camera_3d()
	if camera == null:
		return
	var forward := -camera.global_basis.z
	if forward.y >= -0.01:
		return
	# Sample projected unit height at camera's ground focus. O(batches), not O(units).
	var focus := camera.global_position + forward * (-camera.global_position.y / forward.y)
	var pixels := camera.unproject_position(focus).distance_to(camera.unproject_position(focus + Vector3.UP * CAPSULE_HEIGHT))
	# unproject_position returns stretched UI coordinates, not physical render pixels.
	var logical_height := get_viewport().get_visible_rect().size.y
	if logical_height > 0.0:
		pixels *= get_viewport().get_texture().get_height() / logical_height
	var next_lod := _farmer_lod
	match _farmer_lod:
		0:
			if pixels < 48.0: next_lod = 1 if pixels >= 20.0 else 2
		1:
			if pixels > 56.0: next_lod = 0
			elif pixels < 20.0: next_lod = 2
		2:
			if pixels > 56.0: next_lod = 0
			elif pixels > 26.0: next_lod = 1
	if model_lod_override >= 0:
		next_lod = clampi(model_lod_override, 0, 2)
	if next_lod == _farmer_lod:
		return
	_farmer_lod = next_lod
	for batch: Dictionary in _batches.values():
		if batch.get("farmer", false):
			batch["mm"].mesh = _visual_catalog.farmer_meshes[_farmer_lod]
			var player: int = batch["player"]
			batch["mmi"].material_override = _visual_catalog.farmer_material(player,TEAM_COLORS.get(player,Color.GRAY),_farmer_lod)
		elif batch.get("militia", false):
			batch["mm"].mesh = _visual_catalog.militia_meshes[_farmer_lod]
			var player: int = batch["player"]
			batch["mmi"].material_override = _visual_catalog.militia_material(player,TEAM_COLORS.get(player,Color.GRAY),_farmer_lod)


func _projected_static_height(pos: Vector3, height: float) -> float:
	var camera := get_viewport().get_camera_3d()
	if camera == null or camera.is_position_behind(pos): return 0.0
	var pixels := camera.unproject_position(pos).distance_to(camera.unproject_position(pos+Vector3.UP*height))
	var logical_height := get_viewport().get_visible_rect().size.y
	if logical_height > 0.0: pixels *= get_viewport().get_texture().get_height()/logical_height
	return pixels


func _update_static_lods() -> void:
	_walls_v2.update(self,.25)
	for batch: Dictionary in _depleted_berry_batches.values():
		var center: Vector3 = batch.position_sum/float(batch.count)
		var level := _StaticVisualCatalog.lod_for_pixels(_projected_static_height(center,0.70),int(batch.lod),42.0,14.0)
		if level != int(batch.lod):
			batch.lod = level
			batch.mm.mesh = _static_catalog.berry_depleted_meshes[level]
	for batch: Dictionary in _res_batches.values():
		if batch.get("relic",false) and batch.count > 0:
			var relic_center: Vector3 = batch.position_sum/float(batch.count)
			var relic_lod := _StaticVisualCatalog.lod_for_pixels(_projected_static_height(relic_center,1.46),int(batch.lod),64.0,22.0)
			if relic_lod != int(batch.lod):
				batch.lod = relic_lod
				batch.crown_mm.mesh = _static_catalog.relic_meshes[relic_lod]
			continue
		if batch.get("mineral",false) and batch.count > 0:
			var mineral_center: Vector3 = batch.position_sum/float(batch.count)
			var mineral_lod := _StaticVisualCatalog.lod_for_pixels(_projected_static_height(mineral_center,3.19),int(batch.lod),100.0,35.0)
			if mineral_lod != int(batch.lod):
				batch.lod = mineral_lod
				batch.crown_mm.mesh = _static_catalog.mineral_meshes[mineral_lod]
			continue
		if batch.get("berry",false) and batch.count > 0:
			var berry_center: Vector3 = batch.position_sum/float(batch.count)
			var berry_lod := _StaticVisualCatalog.lod_for_pixels(_projected_static_height(berry_center,0.74),int(batch.lod),42.0,14.0)
			if berry_lod != int(batch.lod):
				batch.lod = berry_lod
				batch.crown_mm.mesh = _static_catalog.berry_depleted_meshes[berry_lod] if batch.depleted else _static_catalog.berry_meshes[berry_lod]
			continue
		if not batch.get("tree",false) or batch.count == 0: continue
		var center: Vector3 = batch.position_sum/float(batch.count)
		var level := clampi(model_lod_override, 0, 2) if model_lod_override >= 0 else _StaticVisualCatalog.lod_for_pixels(_projected_static_height(center,4.0),int(batch.lod),100.0,35.0)
		if level != int(batch.lod):
			batch.lod = level
			batch.crown_mm.mesh = _static_catalog.pine_meshes[level]
			batch.crown_mmi.material_override = _static_catalog.pine_materials[level]
	for root: Node3D in _buildings.values():
		var extra: String = root.get_meta(&"static_extra","")
		if not extra.is_empty():
			var extra_height: float = _StaticVisualCatalog.EXTRA_HEIGHTS[extra]
			var extra_level := _StaticVisualCatalog.lod_for_pixels(_projected_static_height(root.global_position,extra_height),int(root.get_meta(&"visual_lod",2)),100.0,35.0)
			_set_palette_building_lod(root,extra_level)
			continue
		if root.get_meta(&"static_farm",false):
			_update_farm_lod(root)
			continue
		if root.get_meta(&"static_house",false) or root.get_meta(&"static_barracks",false) or root.get_meta(&"static_lumber",false) or root.get_meta(&"static_mining",false) or root.get_meta(&"static_blacksmith",false) or root.get_meta(&"static_mill",false) or root.get_meta(&"static_stable",false):
			var height := 2.55 if root.get_meta(&"static_lumber",false) or root.get_meta(&"static_mining",false) else (3.64 if root.get_meta(&"static_barracks",false) else 2.74)
			if root.get_meta(&"static_blacksmith",false): height = 3.01
			if root.get_meta(&"static_mill",false): height = 3.48
			if root.get_meta(&"static_stable",false): height = 3.14
			var house_level := _StaticVisualCatalog.lod_for_pixels(_projected_static_height(root.global_position,height),int(root.get_meta(&"visual_lod",2)),100.0,35.0)
			_set_palette_building_lod(root,house_level)
			continue
		if not root.get_meta(&"static_town",false): continue
		var level := _StaticVisualCatalog.lod_for_pixels(_projected_static_height(root.global_position,7.8),int(root.get_meta(&"visual_lod",2)),220.0,80.0)
		_set_town_lod(root,level)


func _set_town_lod(root: Node3D, level: int) -> void:
	if int(root.get_meta(&"visual_lod",-1)) == level: return
	var body: MeshInstance3D = root.get_node("Body")
	var player := int(root.get_meta(&"player_id",1))
	body.mesh = _static_catalog.town_meshes[level]
	body.material_override = _static_catalog.town_material(player,TEAM_COLORS.get(player,Color.GRAY),level)
	root.set_meta(&"visual_lod",level)

func _set_palette_building_lod(root: Node3D, level: int) -> void:
	if int(root.get_meta(&"visual_lod",-1)) == level: return
	var body: MeshInstance3D = root.get_node("Body")
	var player := int(root.get_meta(&"player_id",1))
	body.mesh = _static_catalog.barracks_meshes[level] if root.get_meta(&"static_barracks",false) else _static_catalog.house_meshes[level]
	if root.get_meta(&"static_lumber",false): body.mesh = _static_catalog.lumber_meshes[level]
	if root.get_meta(&"static_mining",false): body.mesh = _static_catalog.mining_meshes[level]
	if root.get_meta(&"static_mill",false): body.mesh = _static_catalog.mill_meshes[level]
	if root.get_meta(&"static_stable",false): body.mesh = _static_catalog.stable_meshes[level]
	body.material_override = _static_catalog.house_material(player,TEAM_COLORS.get(player,Color.GRAY))
	var extra: String = root.get_meta(&"static_extra","")
	if not extra.is_empty(): body.mesh = _static_catalog.extra_meshes[extra][level]
	if root.get_meta(&"static_blacksmith",false):
		body.mesh = _static_catalog.blacksmith_meshes[level]
		body.material_override = _static_catalog.blacksmith_material(player,TEAM_COLORS.get(player,Color.GRAY))
	root.set_meta(&"visual_lod",level)
	if root.get_meta(&"static_mill",false):
		var effects=root.get_node_or_null("BuildingEffectsV2")
		if effects!=null: effects.apply(body,_static_catalog.mill_meshes[level],root.get_meta(&"status","")=="complete")

func _update_farm_lod(root: Node3D) -> void:
	# A low field needs ground span, not crop height, to choose a useful LOD.
	var camera := get_viewport().get_camera_3d()
	var pixels := 0.0
	var pos := root.global_position
	if camera != null and not camera.is_position_behind(pos):
		for axis in [Vector3.RIGHT,Vector3.FORWARD]:
			pixels = maxf(pixels,camera.unproject_position(pos-axis*3.0).distance_to(camera.unproject_position(pos+axis*3.0)))
		var logical_height := get_viewport().get_visible_rect().size.y
		if logical_height > 0.0: pixels *= get_viewport().get_texture().get_height()/logical_height
	var level := _StaticVisualCatalog.lod_for_pixels(pixels,int(root.get_meta(&"visual_lod",2)),180.0,70.0)
	if int(root.get_meta(&"visual_lod",-1)) == level: return
	var body: MeshInstance3D = root.get_node("Body")
	body.mesh = _static_catalog.farm_meshes[level]
	body.material_override = _static_catalog.farm_material
	body.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF if level==2 else GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	root.set_meta(&"visual_lod",level)


func _batch_key(unit_type: String, player_id: int) -> String:
	return "%s:%d" % [unit_type, player_id]


func _ensure_batch(unit_type: String, player_id: int) -> Dictionary:
	var key := _batch_key(unit_type, player_id)
	if _batches.has(key):
		return _batches[key]
	var mm := MultiMesh.new()
	# Explicit white instance colors preserve vertex palettes in Compatibility.
	mm.transform_format = MultiMesh.TRANSFORM_3D
	var farmer := use_farmer_visual and unit_type == "villager"
	mm.use_colors = farmer
	var militia := use_militia_visual and unit_type == "militiaman"
	var animated := farmer or militia
	mm.use_custom_data = animated
	mm.mesh = _visual_catalog.farmer_meshes[_farmer_lod] if farmer else _capsule
	if militia: mm.mesh = _visual_catalog.militia_meshes[_farmer_lod]
	mm.instance_count = 0
	var mmi := MultiMeshInstance3D.new()
	mmi.name = "Batch_%s" % key.replace(":", "_")
	mmi.multimesh = mm
	mmi.material_override = _visual_catalog.farmer_material(player_id, TEAM_COLORS.get(player_id, Color.GRAY),_farmer_lod) if farmer else _team_material(player_id)
	if militia: mmi.material_override = _visual_catalog.militia_material(player_id,TEAM_COLORS.get(player_id,Color.GRAY),_farmer_lod)
	if animated:
		mmi.extra_cull_margin = 1.1
	mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	_batch_root.add_child(mmi)
	var buffer = _UnitRenderBuffer.new()
	buffer.configure(0.0 if animated else CAPSULE_HEIGHT * 0.5, animated)
	buffer.bind_ground(SimulationManager)
	var batch := {"key": key, "mmi": mmi, "mm": mm, "buffer": buffer, "farmer": farmer, "militia": militia, "player": player_id, "ids": [], "count": 0}
	_batches[key] = batch
	return batch


func _register_unit(unit: Dictionary) -> void:
	var id: int = unit["unit_id"]
	var unit_type := str(unit["unit_type"])
	var player_id: int = unit["player_id"]
	var scale := _unit_scale(unit_type)
	_scale_of[id] = scale
	_facing[id] = float(unit.get("facing_y", 0.0))
	var batch := _ensure_batch(unit_type, player_id)
	var index: int = batch["count"]
	batch["count"] = index + 1
	batch["ids"].append(id)
	var mm: MultiMesh = batch["mm"]
	_ensure_multimesh_capacity(mm, batch["count"])
	mm.visible_instance_count = batch["count"]
	_slots[id] = {"key": batch["key"], "index": index}
	_render_registry.register_slot(id, batch["buffer"], index, scale)
	_write_instance_transform(id, unit["position"], _facing[id], true)


func _maybe_rebatch(unit: Dictionary) -> void:
	var id: int = unit["unit_id"]
	var unit_type := str(unit["unit_type"])
	var player_id: int = unit["player_id"]
	var key := _batch_key(unit_type, player_id)
	var slot: Dictionary = _slots[id]
	_scale_of[id] = _unit_scale(unit_type)
	if str(slot["key"]) == key:
		return
	var pos: Vector3 = _next_pos.get(id, unit["position"])
	var facing: float = _facing.get(id, float(unit.get("facing_y", 0.0)))
	_remove_from_batch(id)
	_register_unit(unit)
	_prev_pos[id] = _prev_pos.get(id, pos)
	_next_pos[id] = pos
	_facing[id] = facing
	_write_instance_transform(id, _prev_pos[id], facing, true)
	_write_instance_transform(id, pos, facing)


func _unregister_unit(unit_id: int) -> void:
	_render_registry.forget_unit(unit_id)
	if _overlays.has(unit_id):
		_overlays[unit_id].queue_free()
		_overlays.erase(unit_id)
	if _slots.has(unit_id):
		_remove_from_batch(unit_id)
	_info.erase(unit_id)
	_prev_pos.erase(unit_id)
	_next_pos.erase(unit_id)
	_facing.erase(unit_id)
	_scale_of.erase(unit_id)


func _remove_from_batch(unit_id: int) -> void:
	var slot: Dictionary = _slots[unit_id]
	_render_registry.remove_slot(unit_id)
	var key: String = slot["key"]
	var index: int = slot["index"]
	var batch: Dictionary = _batches[key]
	var last: int = batch["count"] - 1
	batch["buffer"].remove_swap(index, last)
	var mm: MultiMesh = batch["mm"]
	var ids: Array = batch["ids"]
	if index != last:
		var last_id: int = ids[last]
		mm.set_instance_transform(index, mm.get_instance_transform(last))
		ids[index] = last_id
		_slots[last_id]["index"] = index
		_render_registry.move_slot(last_id, index)
	ids.pop_back()
	batch["count"] = last
	mm.visible_instance_count = last
	_slots.erase(unit_id)
	if last == 0:
		batch["mmi"].queue_free()
		_batches.erase(key)


func _write_instance_transform(unit_id: int, pos: Vector3, facing: float, reset: bool = false) -> void:
	var slot: Dictionary = _slots.get(unit_id)
	if slot == null:
		return
	var batch: Dictionary = _batches.get(slot["key"])
	if batch == null:
		return
	var scale: Vector3 = _scale_of.get(unit_id, Vector3.ONE)
	batch["buffer"].set_target(slot["index"], pos, facing, scale, reset)


func _unit_scale(unit_type: String) -> Vector3:
	match unit_type:
		"militiaman":
			return Vector3.ONE if use_militia_visual else Vector3(1.12, 1.05, 1.12)
		"man_at_arms":
			return Vector3(1.2, 1.12, 1.2)
		"long_swordsman":
			return Vector3(1.28, 1.2, 1.28)
		"champion":
			return Vector3(1.35, 1.28, 1.35)
		"spearman":
			return Vector3(0.92, 1.18, 0.92)
		"archer":
			return Vector3(0.82, 1.0, 0.82)
		"crossbowman":
			return Vector3(0.86, 1.05, 0.86)
		"scout_cavalry":
			return Vector3(1.45, 0.72, 1.15)
		"knight":
			return Vector3(1.75, 0.95, 1.4)
		"paladin":
			return Vector3(1.9, 1.05, 1.55)
		"heavy_cavalry_archer":
			return Vector3(1.55, 0.85, 1.25)
		"battering_ram":
			return Vector3(2.4, 0.85, 1.6)
		"trebuchet":
			return Vector3(2.8, 1.4, 2.2)
		_:
			return Vector3.ONE


func get_resource_position(resource_id: int) -> Vector3:
	var info: Dictionary = _resources.get(resource_id, {})
	return info.get("position", Vector3.INF) if not info.is_empty() else Vector3.INF


func pick_nearest_resource(camera: Camera3D, screen_pos: Vector2, threshold_px: float = RESOURCE_PICK_THRESHOLD) -> int:
	var hit := pick_at_screen(camera,screen_pos)
	return int(hit.id) if hit.get("kind","") == "resource" else -1


func _sync_resources(diff) -> void:
	# Chỉ bump version khi layout minimap đổi (thêm/xóa/đổi chỗ/type).
	# Gather chỉ sửa amount mỗi tick — nếu bump thì bake khối ô đắt → FPS tụt khi dân làm việc.
	var layout_changed := false
	for resource in diff.updated_resources:
		var id: int = resource["resource_id"]
		var entry := {
			"type": str(resource["type"]),
			"position": resource["position"] as Vector3,
			"amount": int(resource["amount"]),
			"footprint_x": float(resource.get("footprint_x", 1.0)),
			"footprint_z": float(resource.get("footprint_z", 1.0)),
		}
		if use_static_visuals and entry.amount == 0 and entry.type in ["wood","food"]:
			# Depleted nodes may survive a tick (or load from a snapshot). Put all
			# decorative remains through the same indexed lifecycle, never leave
			# a live resource slot that can reappear through a new foundation.
			layout_changed = layout_changed or _resources.has(id)
			_drop_mark("resource",id)
			_unregister_resource(id,false)
			if entry.type == "wood": _add_stump(id,entry.position)
			else: _add_depleted_berry(id,entry.position)
			continue
		if _res_slots.has(id):
			var prev: Dictionary = _resources.get(id, {})
			var new_key := _resource_batch_key(entry["type"],entry["position"],use_static_visuals and entry["type"] == "food" and entry["amount"] == 0)
			if new_key != str(_res_slots[id].key):
				_unregister_resource(id,false)
				_resources[id] = entry
				_register_resource(id)
				layout_changed = layout_changed or prev.get("type","") != entry["type"] or prev.get("position",Vector3.INF) != entry["position"]
				continue
			if prev.get("position",Vector3.INF) != entry["position"]:
				_res_batches[new_key].position_sum += entry["position"]-prev["position"]
			_resources[id] = entry
			_write_resource_transform(id)
			if _marked_kind == "resource" and _marked_id == id:
				_res_mark_ring.position = entry["position"]
			if str(prev.get("type", "")) != entry["type"] \
					or prev.get("position", Vector3.INF) != entry["position"]:
				layout_changed = true
		elif _resources.has(id):
			# Đang xếp hàng spawn — cập nhật payload.
			var prev_pending: Dictionary = _resources[id]
			_resources[id] = entry
			if str(prev_pending.get("type", "")) != entry["type"] \
					or prev_pending.get("position", Vector3.INF) != entry["position"]:
				layout_changed = true
		else:
			_resources[id] = entry
			_res_pending.append(id)
			layout_changed = true
	for id in diff.removed_resource_ids:
		_drop_mark("resource", int(id))
		_unregister_resource(int(id))
		layout_changed = true
	if layout_changed:
		_res_marker_version += 1


func _flush_pending_resources() -> void:
	var n := mini(RESOURCE_SPAWN_PER_FRAME, _res_pending.size() - _res_pending_head)
	for _i in n:
		var id: int = _res_pending[_res_pending_head]
		_res_pending_head += 1
		if not _resources.has(id) or _res_slots.has(id):
			continue
		_register_resource(id)
	if _res_pending_head == _res_pending.size():
		_res_pending.clear()
		_res_pending_head = 0


func _resource_batch_key(kind: String, pos: Vector3, depleted: bool = false) -> String:
	var sx := int(floor(pos.x / RESOURCE_SECTOR))
	var sz := int(floor(pos.z / RESOURCE_SECTOR))
	return ("%s:%d:%d" % [kind, sx, sz]) + (":depleted" if kind == "food" and depleted else "")


func _ensure_resource_batch(kind: String, pos: Vector3, depleted: bool = false) -> Dictionary:
	var key := _resource_batch_key(kind, pos, depleted)
	if _res_batches.has(key):
		return _res_batches[key]
	var crown_mm := MultiMesh.new()
	crown_mm.transform_format = MultiMesh.TRANSFORM_3D
	var tree := use_static_visuals and kind == "wood"
	var berry := use_static_visuals and kind == "food"
	var mineral := use_static_visuals and kind in ["stone", "gold"]
	var relic := use_static_visuals and kind == "relic"
	if relic:
		crown_mm.mesh = _static_catalog.relic_meshes[2]
	elif mineral:
		crown_mm.mesh = _static_catalog.mineral_meshes[2]
	elif berry:
		crown_mm.mesh = _static_catalog.berry_depleted_meshes[2] if depleted else _static_catalog.berry_meshes[2]
	else:
		crown_mm.mesh = _static_catalog.pine_meshes[2] if tree else _crown_mesh
	crown_mm.instance_count = 0
	var crown_mmi := MultiMeshInstance3D.new()
	crown_mmi.name = "ResCrown_%s" % key.replace(":", "_")
	crown_mmi.multimesh = crown_mm
	crown_mmi.material_override = _static_catalog.berry_material if berry else (_static_catalog.pine_materials[2] if tree else _resource_material(kind))
	if mineral: crown_mmi.material_override = _static_catalog.mineral_materials[kind]
	if relic: crown_mmi.material_override = _static_catalog.relic_material
	crown_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if tree or berry or mineral or relic else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_res_batch_root.add_child(crown_mmi)
	var trunk_mmi: MultiMeshInstance3D = null
	var trunk_mm: MultiMesh = null
	if kind == "wood" and not tree:
		trunk_mm = MultiMesh.new()
		trunk_mm.transform_format = MultiMesh.TRANSFORM_3D
		trunk_mm.mesh = _trunk_mesh
		trunk_mm.instance_count = 0
		trunk_mmi = MultiMeshInstance3D.new()
		trunk_mmi.name = "ResTrunk_%s" % key.replace(":", "_")
		trunk_mmi.multimesh = trunk_mm
		trunk_mmi.material_override = _bark_material
		trunk_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_res_batch_root.add_child(trunk_mmi)
	var batch := {
		"key": key, "kind": kind,
		"tree": tree, "berry": berry, "mineral": mineral, "relic": relic, "depleted": depleted, "lod": 2, "position_sum": Vector3.ZERO,
		"crown_mmi": crown_mmi, "crown_mm": crown_mm,
		"trunk_mmi": trunk_mmi, "trunk_mm": trunk_mm,
		"ids": [], "count": 0,
	}
	_res_batches[key] = batch
	return batch


## Godot xóa toàn bộ transform khi đổi instance_count — phải snapshot trước rồi ghi lại.
func _ensure_multimesh_capacity(mm: MultiMesh, need: int) -> void:
	if mm.instance_count >= need:
		return
	var capacity := maxi(need, mm.instance_count * 2 if mm.instance_count > 0 else 8)
	var transforms := mm.buffer
	var stride := 12 + (4 if mm.use_custom_data else 0) + (4 if mm.use_colors else 0)
	transforms.resize(capacity * stride)
	mm.instance_count = capacity
	mm.buffer = transforms


func _register_resource(resource_id: int) -> void:
	var info: Dictionary = _resources[resource_id]
	var kind: String = info["type"]
	var pos: Vector3 = info["position"]
	var batch := _ensure_resource_batch(kind, pos, use_static_visuals and kind == "food" and int(info["amount"]) == 0)
	var index: int = batch["count"]
	batch["count"] = index + 1
	batch["position_sum"] += pos
	batch["ids"].append(resource_id)
	var need: int = batch["count"]
	var crown_mm: MultiMesh = batch["crown_mm"]
	_ensure_multimesh_capacity(crown_mm, need)
	crown_mm.visible_instance_count = need
	if batch["trunk_mm"] != null:
		var trunk_mm: MultiMesh = batch["trunk_mm"]
		_ensure_multimesh_capacity(trunk_mm, need)
		trunk_mm.visible_instance_count = need
	_res_slots[resource_id] = {"key": batch["key"], "index": index}
	_write_resource_transform(resource_id)


func _unregister_resource(resource_id: int, leave_stump: bool = true) -> void:
	var previous: Dictionary = _resources.get(resource_id,{})
	if leave_stump and use_static_visuals and previous.get("type","") == "wood" and int(previous.get("amount",1)) == 0:
		_add_stump(resource_id,previous["position"])
	if leave_stump and use_static_visuals and previous.get("type","") == "food" and int(previous.get("amount",1)) == 0:
		_add_depleted_berry(resource_id,previous["position"])
	_resources.erase(resource_id)
	if not _res_slots.has(resource_id):
		return
	var slot: Dictionary = _res_slots[resource_id]
	var key: String = slot["key"]
	var index: int = slot["index"]
	if not _res_batches.has(key):
		_res_slots.erase(resource_id)
		return
	var batch: Dictionary = _res_batches[key]
	batch["position_sum"] -= previous.get("position",Vector3.ZERO)
	var last: int = batch["count"] - 1
	var ids: Array = batch["ids"]
	var crown_mm: MultiMesh = batch["crown_mm"]
	var trunk_mm: MultiMesh = batch["trunk_mm"]
	if index != last:
		var last_id: int = ids[last]
		crown_mm.set_instance_transform(index, crown_mm.get_instance_transform(last))
		if trunk_mm != null:
			trunk_mm.set_instance_transform(index, trunk_mm.get_instance_transform(last))
		ids[index] = last_id
		_res_slots[last_id]["index"] = index
	ids.pop_back()
	batch["count"] = last
	crown_mm.visible_instance_count = last
	if trunk_mm != null:
		trunk_mm.visible_instance_count = last
	_res_slots.erase(resource_id)
	if last == 0:
		batch["crown_mmi"].queue_free()
		if batch["trunk_mmi"] != null:
			batch["trunk_mmi"].queue_free()
		_res_batches.erase(key)


func _write_resource_transform(resource_id: int) -> void:
	var slot: Dictionary = _res_slots.get(resource_id)
	if slot == null:
		return
	var batch: Dictionary = _res_batches.get(slot["key"])
	if batch == null:
		return
	var info: Dictionary = _resources[resource_id]
	var pos: Vector3 = info["position"]
	var amount := float(info["amount"])
	if batch.get("relic",false):
		# Relics have amount=1. Use their authored size and ground pivot, not
		# the placeholder sphere's amount/100 scale and floating 1.45m offset.
		var relic_basis := Basis(Vector3.UP,fmod(resource_id*.61803398875,1.0)*TAU)
		if is_zero_approx(amount): relic_basis = relic_basis.scaled(Vector3.ZERO)
		batch["crown_mm"].set_instance_transform(slot["index"],Transform3D(relic_basis,pos))
		return
	if batch.get("mineral",false):
		# Authored ground pivot and full size until exhausted; simulation owns yield.
		batch["crown_mm"].set_instance_transform(slot["index"],Transform3D(_StaticVisualCatalog.mineral_basis(resource_id,amount > 0.0),pos))
		return
	if batch.get("berry",false):
		# Foot-origin mesh already has the right size; never use the sphere's 1.45m offset.
		batch["crown_mm"].set_instance_transform(slot["index"],Transform3D(_StaticVisualCatalog.berry_basis(resource_id),pos))
		return
	if batch.get("tree",false):
		var tree_scale := 0.0 if is_zero_approx(amount) else 1.0
		batch["crown_mm"].set_instance_transform(slot["index"],Transform3D(_StaticVisualCatalog.pine_basis(resource_id,tree_scale),pos))
		return
	var scale := clampf(amount / 100.0, 0.35, 1.0)
	var crown_basis := Basis.IDENTITY.scaled(Vector3.ONE * scale)
	batch["crown_mm"].set_instance_transform(slot["index"], Transform3D(crown_basis, pos + Vector3(0.0, 1.45, 0.0)))
	if batch["trunk_mm"] != null:
		batch["trunk_mm"].set_instance_transform(slot["index"], Transform3D(Basis.IDENTITY, pos + Vector3(0.0, 0.55, 0.0)))


func _add_stump(resource_id: int, pos: Vector3) -> void:
	_resource_remnants.add(resource_id,"stump",pos,_StaticVisualCatalog.pine_basis(resource_id))


func stump_render_count() -> int:
	var count := 0
	for batch: Dictionary in _stump_batches.values(): count += int(batch.count)
	return count


func _add_depleted_berry(resource_id: int, pos: Vector3) -> void:
	_resource_remnants.add(resource_id,"berry",pos,_StaticVisualCatalog.berry_basis(resource_id))


func depleted_berry_render_count() -> int:
	var count := 0
	for batch: Dictionary in _depleted_berry_batches.values(): count += int(batch.count)
	return count


func _resource_material(kind: String) -> StandardMaterial3D:
	if not _res_materials.has(kind):
		var mat := StandardMaterial3D.new()
		mat.next_pass=_StaticVisualCatalog.OCCLUDER_PASS
		mat.albedo_color = RESOURCE_COLOR.get(kind, Color(0.2, 0.5, 0.2))
		_res_materials[kind] = mat
	return _res_materials[kind]


func _sync_buildings(diff) -> void:
	var walls_dirty:=false
	for building in diff.updated_buildings:
		walls_dirty=walls_dirty or str(building["building_type"])=="stone_wall" or not _buildings.has(int(building["building_id"]))
		var id: int = building["building_id"]
		var signature := [building.position, int(building.player_id), str(building.building_type), str(building.status) == "destroyed" or int(building.current_hp) <= 0]
		if not _buildings.has(id) or _buildings[id].get_meta(&"minimap_signature", []) != signature:
			_building_marker_revision += 1
		if not _buildings.has(id):
			var size: Vector3 = BUILDING_SIZE.get(building["building_type"], Vector3(4, 3, 4))
			_building_ruins_v1.cover(building["position"],size,float(building.get("rotation_y",0.0)))
			var root := Node3D.new()
			root.name = "Building_%d" % id
			root.position = building["position"]
			root.set_meta(&"static_town",use_static_visuals and building["building_type"] == "town_center")
			root.set_meta(&"static_house",use_static_visuals and building["building_type"] == "house")
			root.set_meta(&"static_barracks",use_static_visuals and building["building_type"] == "barracks")
			root.set_meta(&"static_farm",use_static_visuals and building["building_type"] == "farm")
			root.set_meta(&"static_lumber",use_static_visuals and building["building_type"] == "lumber_camp")
			root.set_meta(&"static_mining",use_static_visuals and building["building_type"] == "mining_camp")
			root.set_meta(&"static_blacksmith",use_static_visuals and building["building_type"] == "blacksmith")
			root.set_meta(&"static_mill",use_static_visuals and building["building_type"] == "mill")
			root.set_meta(&"static_stable",use_static_visuals and building["building_type"] == "stable")
			root.set_meta(&"static_extra",str(building["building_type"]) if use_static_visuals and _StaticVisualCatalog.EXTRA_HEIGHTS.has(str(building["building_type"])) else "")
			var mesh := MeshInstance3D.new()
			mesh.name = "Body"
			var box := BoxMesh.new()
			box.size = size
			mesh.mesh = box
			var mat := StandardMaterial3D.new()
			mat.next_pass=_StaticVisualCatalog.OCCLUDER_PASS
			mesh.material_override = mat
			root.add_child(mesh)
			var bar := MeshInstance3D.new()
			bar.name = "HpBar"
			var bar_mesh := BoxMesh.new()
			bar_mesh.size = Vector3(size.x, 0.12, 0.12)
			bar.mesh = bar_mesh
			var bar_mat := StandardMaterial3D.new()
			bar_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			bar_mat.albedo_color = Color(0.3, 0.85, 0.35)
			bar.material_override = bar_mat
			bar.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			root.add_child(bar)
			var pick := Area3D.new()
			pick.name = "PickArea"
			pick.collision_layer = LAYER_BUILDINGS
			pick.collision_mask = 0
			pick.monitoring = false
			pick.set_meta(&"building_id", id)
			var shape := CollisionShape3D.new()
			var body := BoxShape3D.new()
			body.size = size
			shape.shape = body
			shape.position.y = size.y * 0.5
			pick.add_child(shape)
			root.add_child(pick)
			# StaticBody cho nav bake; không dùng NavigationObstacle.affect_navigation_mesh (đắt ×N).
			var solid := StaticBody3D.new()
			solid.name = "NavBody"
			solid.collision_layer = LAYER_BUILDINGS
			solid.collision_mask = 0
			var solid_shape := CollisionShape3D.new()
			var solid_box := BoxShape3D.new()
			solid_box.size = size
			solid_shape.shape = solid_box
			solid_shape.position.y = size.y * 0.5
			solid.add_child(solid_shape)
			root.add_child(solid)
			root.add_child(_make_ring(maxf(size.x, size.z) * 0.5 + 0.4))
			root.set_meta(&"full_size", size)
			add_child(root)
			_buildings[id] = root
		_buildings[id].position = building["position"]
		_buildings[id].set_meta(&"minimap_signature", signature)
		_apply_building(_buildings[id], building)
		if str(building["status"]) != "destroyed":
			_resource_remnants.update_building(id,building["position"],_buildings[id].get_meta(&"full_size"),float(building.get("rotation_y",0.0)))
		else:
			_resource_remnants.remove_building(id)
	for id in diff.removed_building_ids:
		walls_dirty=true
		_drop_mark("building", int(id))
		_resource_remnants.remove_building(int(id))
		if _buildings.has(id):
			_building_marker_revision += 1
			_building_ruins_v1.add(self,int(id),_buildings[id])
			_buildings[id].queue_free()
			_buildings.erase(id)
	if walls_dirty:_walls_v2.sync(self)


func _apply_building(root: Node3D, building: Dictionary) -> void:
	var size: Vector3 = root.get_meta(&"full_size")
	var mesh: MeshInstance3D = root.get_node("Body")
	var town: bool = root.get_meta(&"static_town",false)
	var house: bool = root.get_meta(&"static_house",false)
	var barracks: bool = root.get_meta(&"static_barracks",false)
	var farm: bool = root.get_meta(&"static_farm",false)
	var lumber: bool = root.get_meta(&"static_lumber",false)
	var mining: bool = root.get_meta(&"static_mining",false)
	var blacksmith: bool = root.get_meta(&"static_blacksmith",false)
	var mill: bool = root.get_meta(&"static_mill",false)
	var stable: bool = root.get_meta(&"static_stable",false)
	var extra: String = root.get_meta(&"static_extra","")
	var ratio := 1.0
	if int(building["max_hp"]) > 0:
		ratio = clampf(float(building["current_hp"]) / float(building["max_hp"]), 0.08, 1.0)
	var constructing: bool = building["status"] == "under_construction"
	var food_capacity := int(building.get("food_capacity",0))
	var food_remaining := int(building.get("food_remaining",food_capacity))
	var inert := str(building["status"]) == "destroyed" or int(building["current_hp"]) <= 0 or (str(building["building_type"]) == "farm" and not constructing and food_capacity > 0 and food_remaining <= 0)
	var pick: Area3D = root.get_node("PickArea")
	pick.collision_layer = 0 if inert else LAYER_BUILDINGS
	var food_ratio := clampf(float(food_remaining)/maxi(food_capacity,1),0.0,1.0)
	mesh.visible = food_capacity <= 0 or food_remaining > 0 or constructing
	var nav_shape: CollisionShape3D = root.get_node("NavBody").get_child(0)
	# Keep the physics/query obstacle consistent with the authoritative walk grid.
	# Fields reserve building space but are traversable in every build stage.
	var blocks_movement := bool(building.get("blocks_movement",str(building["building_type"]) != "farm" and str(building["status"]) in ["under_construction","complete"] and int(building["current_hp"]) > 0))
	if nav_shape.disabled == blocks_movement:
		nav_shape.set_deferred("disabled",not blocks_movement)
	var damaged: bool = not constructing and int(building["current_hp"]) < int(building["max_hp"])
	if str(building["building_type"])=="stone_wall" and use_static_visuals:
		root.rotation.y=0
		mesh.position=Vector3.ZERO
		mesh.scale=Vector3(1,ratio if constructing else 1,1)
		mesh.set_instance_shader_parameter("building_progress",ratio if constructing else 1.0)
		mesh.set_instance_shader_parameter("damage_amount",1.0-ratio if damaged else 0.0)
	elif farm:
		root.rotation.y = float(building.get("rotation_y",0.0))
		_update_farm_lod(root)
		mesh.set_instance_shader_parameter("food_ratio",food_ratio if food_capacity > 0 else 1.0)
		mesh.position = Vector3.ZERO
		# Crop-only growth and row reveal are in the shader; never shrink the dirt beds.
		mesh.scale = Vector3.ONE
		mesh.set_instance_shader_parameter("building_progress",ratio if constructing else 1.0)
		mesh.set_instance_shader_parameter("damage_amount",1.0-ratio if damaged else 0.0)
	elif town or house or barracks or lumber or mining or blacksmith or mill or stable or not extra.is_empty():
		var owner := int(building["player_id"])
		if int(root.get_meta(&"player_id",-1)) != owner: root.set_meta(&"visual_lod",-1)
		root.set_meta(&"player_id",owner)
		root.rotation.y = float(building.get("rotation_y",0.0))
		if house or barracks or lumber or mining or blacksmith or mill or stable or not extra.is_empty():
			var height := 2.55 if lumber or mining else (3.64 if barracks else 2.74)
			if blacksmith: height = 3.01
			if mill: height = 3.48
			if stable: height = 3.14
			if not extra.is_empty(): height = _StaticVisualCatalog.EXTRA_HEIGHTS[extra]
			var level := _StaticVisualCatalog.lod_for_pixels(_projected_static_height(root.global_position,height),int(root.get_meta(&"visual_lod",2)),100.0,35.0)
			_set_palette_building_lod(root,level)
		else:
			var level := _StaticVisualCatalog.lod_for_pixels(_projected_static_height(root.global_position,7.8),int(root.get_meta(&"visual_lod",2)),220.0,80.0)
			_set_town_lod(root,level)
		mesh.position = Vector3.ZERO
		mesh.scale = Vector3(1,ratio if constructing else 1.0,1)
		mesh.set_instance_shader_parameter("building_progress",ratio if constructing else 1.0)
		mesh.set_instance_shader_parameter("damage_amount",1.0-ratio if damaged else 0.0)
	elif constructing or damaged:
		var mat: StandardMaterial3D = mesh.material_override
		mesh.scale = Vector3(1, ratio, 1)
		mesh.position.y = size.y * ratio * 0.5
		mat.albedo_color = Color(0.62, 0.45, 0.22) if constructing else TEAM_COLORS.get(building["player_id"], Color.GRAY)
	else:
		var mat: StandardMaterial3D = mesh.material_override
		mesh.scale = Vector3.ONE
		mesh.position.y = size.y * 0.5
		mat.albedo_color = Color(0.35, 0.62, 0.22) if str(building["building_type"]) == "farm" else TEAM_COLORS.get(building["player_id"], Color.GRAY)
	var bar: MeshInstance3D = root.get_node("HpBar")
	bar.visible = constructing or damaged
	bar.scale.x = ratio
	bar.position = Vector3(0, size.y * (1.0 if (town or house or barracks or farm or lumber or mining or blacksmith or mill or stable or not extra.is_empty()) and not constructing else ratio) + 0.35, 0)
	root.set_meta(&"player_id", int(building["player_id"]))
	root.set_meta(&"building_type", str(building["building_type"]))
	root.set_meta(&"queue_count", building["construction_queue"].size())
	root.set_meta(&"construction_queue", building["construction_queue"])
	root.set_meta(&"production_progress", float(building.get("production_progress", 0.0)))
	root.set_meta(&"production_population_blocked", bool(building.get("production_population_blocked", false)))
	root.set_meta(&"active_research", str(building.get("active_research", "")))
	root.set_meta(&"research_progress", float(building.get("research_progress", 0.0)))
	root.set_meta(&"status", str(building["status"]))
	root.set_meta(&"current_hp", int(building["current_hp"]))
	root.set_meta(&"max_hp", int(building["max_hp"]))
	root.set_meta(&"builder_count", int(building.get("builder_count", 0)))
	root.set_meta(&"food_remaining", food_remaining)
	root.set_meta(&"food_capacity", food_capacity)
	root.set_meta(&"depleted_farm_v1", str(building["building_type"]) == "farm" and not constructing and food_capacity > 0 and food_remaining <= 0)
	if mill or blacksmith:
		var effects=root.get_node_or_null("BuildingEffectsV2")
		if effects==null:
			effects=_BuildingEffectsV2.new()
			effects.name="BuildingEffectsV2"
			root.add_child(effects)
			effects.configure("mill" if mill else "blacksmith")
		var source: Mesh=_static_catalog.mill_meshes[int(root.get_meta(&"visual_lod",2))] if mill else mesh.mesh
		effects.apply(mesh,source,str(building["status"])=="complete" and int(building["current_hp"])>0)


func mark_unit(unit_id: int) -> void:
	clear_mark()
	if not _slots.has(unit_id):
		return
	_ensure_overlay(unit_id)
	var root: Node3D = _overlays.get(unit_id)
	if root == null:
		return
	_marked_kind = "unit"
	_marked_id = unit_id
	_marked_ring = root.get_node("SelectionIndicator")
	_marked_ring.visible = true


func mark_building(building_id: int) -> void:
	var root: Node3D = _buildings.get(building_id)
	_show_mark("building", building_id, root.get_node_or_null("SelectionIndicator") if root != null else null)


func mark_resource(resource_id: int) -> void:
	clear_mark()
	if not _resources.has(resource_id):
		return
	_marked_kind = "resource"
	_marked_id = resource_id
	_marked_ring = _res_mark_ring
	_res_mark_ring.position = _resources[resource_id]["position"]
	_res_mark_ring.visible = true


func clear_mark() -> void:
	if _marked_kind == "unit" and _overlays.has(_marked_id):
		var ring: MeshInstance3D = _overlays[_marked_id].get_node("SelectionIndicator")
		ring.visible = SelectionManager.is_selected(_marked_id)
		if not SelectionManager.is_selected(_marked_id):
			_overlays[_marked_id].queue_free()
			_overlays.erase(_marked_id)
	elif _marked_kind == "resource":
		_res_mark_ring.visible = false
	elif _marked_ring != null and is_instance_valid(_marked_ring):
		_marked_ring.visible = false
	_marked_kind = ""
	_marked_id = -1
	_marked_ring = null


func _show_mark(kind: String, id: int, ring: MeshInstance3D) -> void:
	clear_mark()
	if ring == null:
		return
	_marked_kind = kind
	_marked_id = id
	_marked_ring = ring
	ring.visible = true


func _drop_mark(kind: String, id: int) -> void:
	if _marked_kind != kind or _marked_id != id:
		return
	if kind == "resource":
		_res_mark_ring.visible = false
	_marked_kind = ""
	_marked_id = -1
	_marked_ring = null


func _make_ring(radius: float) -> MeshInstance3D:
	var ring := MeshInstance3D.new()
	ring.name = "SelectionIndicator"
	ring.mesh = _ring_mesh
	ring.material_override = _ring_material
	ring.position.y = 0.06
	ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var scale := radius / _ring_mesh.outer_radius
	ring.scale = Vector3(scale, 1.0, scale)
	ring.visible = false
	return ring


func find_complete_building(player_id: int, building_type: String) -> int:
	for id in _buildings:
		var root: Node3D = _buildings[id]
		if not root.has_meta(&"player_id"):
			continue
		if int(root.get_meta(&"player_id")) == player_id and str(root.get_meta(&"building_type")) == building_type and str(root.get_meta(&"status")) == "complete":
			return int(id)
	return -1


func get_resource_info(resource_id: int) -> Dictionary:
	if not _resources.has(resource_id):
		return {}
	var info: Dictionary = _resources[resource_id]
	return {
		"resource_id": resource_id,
		"type": info.get("type", "wood"),
		"amount": info.get("amount", 0),
		"position": info.get("position", Vector3.ZERO),
	}


func marked_kind() -> String:
	return _marked_kind


func marked_id() -> int:
	return _marked_id


func get_building_info(building_id: int) -> Dictionary:
	if not _buildings.has(building_id):
		return {}
	var root: Node3D = _buildings[building_id]
	return {
		"building_id": building_id,
		"player_id": root.get_meta(&"player_id"),
		"building_type": root.get_meta(&"building_type") if root.has_meta(&"building_type") else "",
		"status": root.get_meta(&"status"),
		"queue_count": root.get_meta(&"queue_count") if root.has_meta(&"queue_count") else 0,
		"current_hp": root.get_meta(&"current_hp"),
		"max_hp": root.get_meta(&"max_hp"),
		"position": root.position,
		"construction_queue": root.get_meta(&"construction_queue") if root.has_meta(&"construction_queue") else [],
		"production_progress": root.get_meta(&"production_progress") if root.has_meta(&"production_progress") else 0.0,
		"production_population_blocked": bool(root.get_meta(&"production_population_blocked",false)),
		"active_research": root.get_meta(&"active_research") if root.has_meta(&"active_research") else "",
		"research_progress": root.get_meta(&"research_progress") if root.has_meta(&"research_progress") else 0.0,
		"builder_count": root.get_meta(&"builder_count") if root.has_meta(&"builder_count") else 0,
		"food_remaining": root.get_meta(&"food_remaining",0),
		"food_capacity": root.get_meta(&"food_capacity",0),
	}


func building_marker_version() -> int:
	return _building_marker_revision

func building_markers() -> Array[Dictionary]:
	if _building_marker_cache_revision == _building_marker_revision: return _building_marker_cache
	var out: Array[Dictionary] = []
	for id in _buildings:
		var root: Node3D = _buildings[id]
		if str(root.get_meta(&"status", "")) == "destroyed" or int(root.get_meta(&"current_hp", 1)) <= 0: continue
		var player := int(root.get_meta(&"player_id")) if root.has_meta(&"player_id") else 0
		out.append({
			"id": int(id),
			"player_id": player,
			"pos": root.global_position,
			"color": TEAM_COLORS.get(player, Color.GRAY),
			"size": 2.8,
		})
	_building_marker_cache = out
	_building_marker_cache_revision = _building_marker_revision
	return out


func resource_marker_version() -> int:
	return _res_marker_version


func resource_markers() -> Array[Dictionary]:
	if _res_marker_cache_version == _res_marker_version:
		return _res_marker_cache
	var out: Array[Dictionary] = []
	for id in _resources:
		var info: Dictionary = _resources[id]
		var kind := str(info.get("type", "wood"))
		out.append({
			"type": kind,
			"pos": info.get("position", Vector3.ZERO),
			"color": RESOURCE_COLOR.get(kind, Color(0.4, 0.7, 0.3)),
			"size": 1.0,
		})
	_res_marker_cache = out
	_res_marker_cache_version = _res_marker_version
	return out


func _team_material(player_id: int) -> StandardMaterial3D:
	if not _materials.has(player_id):
		var mat := StandardMaterial3D.new()
		mat.albedo_color = TEAM_COLORS.get(player_id, Color.GRAY)
		if player_id==SimulationManager.local_player_id:
			var ghost:=ShaderMaterial.new()
			ghost.shader=_UnitVisualCatalog.UNIT_OCCLUDED_SHADER
			ghost.set_shader_parameter("team_color",mat.albedo_color)
			ghost.render_priority=1
			mat.next_pass=ghost
		_materials[player_id] = mat
	return _materials[player_id]

extends Node3D
## Áp SimulationDiffProxy vào scene. Chỉ đọc state, không bao giờ ghi vị trí gameplay.
## Placeholder unit: Node3D -> Mesh + Anim (AnimationPlayer, walk tại chỗ)
##   + PickArea (Area3D, layer Units) / CollisionShape3D + SelectionIndicator.
## Nội suy vị trí giữa hai tick để hình chạy mượt ở 20 Hz.

const TEAM_COLORS := {1: Color(0.2, 0.45, 0.95), 2: Color(0.9, 0.25, 0.2)}
const BASE_TICK_SECONDS := 0.05
const CAPSULE_RADIUS := 0.4
const CAPSULE_HEIGHT := 1.75
const LAYER_UNITS := 1

var _units: Dictionary = {}      # unit_id -> Node3D
var _anims: Dictionary = {}      # unit_id -> AnimationPlayer
var _rings: Dictionary = {}      # unit_id -> MeshInstance3D
var _info: Dictionary = {}       # unit_id -> Dictionary cuối cùng nhận từ updated_units
var _prev_pos: Dictionary = {}   # unit_id -> Vector3
var _next_pos: Dictionary = {}   # unit_id -> Vector3
var _since_tick := 0.0
var _tick_interval := BASE_TICK_SECONDS
var _materials: Dictionary = {}
var _capsule := CapsuleMesh.new()
var _pick_shape := CapsuleShape3D.new()
var _ring_mesh := TorusMesh.new()
var _ring_material := StandardMaterial3D.new()
var _anim_library := _build_anim_library()


func _ready() -> void:
	_capsule.radius = CAPSULE_RADIUS
	_capsule.height = CAPSULE_HEIGHT
	_capsule.radial_segments = 12
	_capsule.rings = 4
	_pick_shape.radius = CAPSULE_RADIUS + 0.1
	_pick_shape.height = CAPSULE_HEIGHT
	_ring_mesh.inner_radius = 0.55
	_ring_mesh.outer_radius = 0.68
	_ring_mesh.rings = 24
	_ring_mesh.ring_segments = 4
	_ring_material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_ring_material.albedo_color = Color(0.3, 1.0, 0.4)
	SimulationManager.tick_completed.connect(_on_tick_completed)
	SimulationManager.game_initialized.connect(_on_game_initialized)
	SelectionManager.selection_changed.connect(_on_selection_changed)


func unit_count() -> int:
	return _units.size()


func unit_ids() -> Array:
	return _units.keys()


func get_unit_info(unit_id: int) -> Dictionary:
	return _info.get(unit_id, {})


## Vị trí đang hiển thị (đã nội suy), dùng cho chọn bằng khung trên màn hình.
func get_visual_position(unit_id: int) -> Vector3:
	var node: Node3D = _units.get(unit_id)
	return node.global_position if node else Vector3.INF


func _on_game_initialized() -> void:
	for id in _units:
		_units[id].queue_free()
	_units.clear()
	_anims.clear()
	_rings.clear()
	_info.clear()
	_prev_pos.clear()
	_next_pos.clear()


func _on_selection_changed(ids: PackedInt32Array) -> void:
	for id in _rings:
		_rings[id].visible = ids.has(id)


func _on_tick_completed(diff) -> void:
	_since_tick = 0.0
	var speed: float = diff.game_speed_multiplier
	_tick_interval = BASE_TICK_SECONDS / speed if speed > 0.0 else INF

	for id in _next_pos:
		_prev_pos[id] = _next_pos[id]

	for unit in diff.updated_units:
		var id: int = unit["unit_id"]
		var pos: Vector3 = unit["position"]
		var node: Node3D = _units.get(id)
		if node == null:
			node = _spawn_unit_node(unit)
			_prev_pos[id] = pos
		_next_pos[id] = pos
		_info[id] = unit
		node.rotation.y = unit["facing_y"]
		var clip := &"walk" if unit["behavior"] == "moving" else &"idle"
		var anim: AnimationPlayer = _anims[id]
		if anim.current_animation != clip:
			anim.play(clip)

	var moved_ids: PackedInt32Array = diff.moved_unit_ids
	var moved_positions: PackedVector3Array = diff.moved_positions
	var moved_facings: PackedFloat32Array = diff.moved_facings
	for i in moved_ids.size():
		var id := moved_ids[i]
		var node: Node3D = _units.get(id)
		if node == null:
			continue
		_next_pos[id] = moved_positions[i]
		node.rotation.y = moved_facings[i]

	for id in diff.removed_unit_ids:
		if _units.has(id):
			_units[id].queue_free()
			_units.erase(id)
			_anims.erase(id)
			_rings.erase(id)
			_info.erase(id)
			_prev_pos.erase(id)
			_next_pos.erase(id)


func _process(delta: float) -> void:
	_since_tick += delta
	var t := clampf(_since_tick / _tick_interval, 0.0, 1.0)
	for id in _units:
		_units[id].position = _prev_pos[id].lerp(_next_pos[id], t)


func _spawn_unit_node(unit: Dictionary) -> Node3D:
	var id: int = unit["unit_id"]
	var root := Node3D.new()
	root.name = "Unit_%d" % id
	root.position = unit["position"]

	var mesh := MeshInstance3D.new()
	mesh.name = "Mesh"
	mesh.mesh = _capsule
	mesh.position.y = CAPSULE_HEIGHT * 0.5
	mesh.material_override = _team_material(unit["player_id"])
	root.add_child(mesh)

	var anim := AnimationPlayer.new()
	anim.name = "Anim"
	anim.add_animation_library(&"", _anim_library)
	root.add_child(anim)

	var pick := Area3D.new()
	pick.name = "PickArea"
	pick.collision_layer = LAYER_UNITS
	pick.collision_mask = 0
	pick.monitoring = false
	pick.set_meta(&"unit_id", id)
	var shape := CollisionShape3D.new()
	shape.shape = _pick_shape
	shape.position.y = CAPSULE_HEIGHT * 0.5
	pick.add_child(shape)
	root.add_child(pick)

	var ring := MeshInstance3D.new()
	ring.name = "SelectionIndicator"
	ring.mesh = _ring_mesh
	ring.material_override = _ring_material
	ring.position.y = 0.05
	ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	ring.visible = SelectionManager.is_selected(id)
	root.add_child(ring)

	add_child(root)
	_units[id] = root
	_anims[id] = anim
	_rings[id] = ring
	anim.play(&"idle")
	anim.seek(randf() * 0.5)
	return root


func _team_material(player_id: int) -> StandardMaterial3D:
	if not _materials.has(player_id):
		var mat := StandardMaterial3D.new()
		mat.albedo_color = TEAM_COLORS.get(player_id, Color.GRAY)
		_materials[player_id] = mat
	return _materials[player_id]


static func _build_anim_library() -> AnimationLibrary:
	var library := AnimationLibrary.new()
	library.add_animation(&"idle", _bob_animation(1.6, 0.03))
	library.add_animation(&"walk", _bob_animation(0.5, 0.15))
	return library


static func _bob_animation(length: float, height: float) -> Animation:
	var anim := Animation.new()
	anim.length = length
	anim.loop_mode = Animation.LOOP_LINEAR
	var track := anim.add_track(Animation.TYPE_VALUE)
	anim.track_set_path(track, NodePath("Mesh:position:y"))
	var base := CAPSULE_HEIGHT * 0.5
	anim.track_insert_key(track, 0.0, base)
	anim.track_insert_key(track, length * 0.5, base + height)
	anim.track_insert_key(track, length, base)
	return anim

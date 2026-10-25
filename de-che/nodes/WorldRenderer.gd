extends Node3D
## Áp SimulationDiffProxy vào scene. Chỉ đọc state, không bao giờ ghi vị trí gameplay.
## M0: mỗi unit là một capsule; nội suy giữa hai tick để hình chạy mượt ở 20 Hz.

const TEAM_COLORS := {1: Color(0.2, 0.45, 0.95), 2: Color(0.9, 0.25, 0.2)}
const BASE_TICK_SECONDS := 0.05

var _unit_nodes: Dictionary = {}   # unit_id -> MeshInstance3D
var _prev_pos: Dictionary = {}     # unit_id -> Vector3
var _next_pos: Dictionary = {}     # unit_id -> Vector3
var _since_tick := 0.0
var _tick_interval := BASE_TICK_SECONDS
var _materials: Dictionary = {}
var _capsule := CapsuleMesh.new()


func _ready() -> void:
	_capsule.radius = 0.4
	_capsule.height = 1.75
	SimulationManager.tick_completed.connect(_on_tick_completed)


func unit_count() -> int:
	return _unit_nodes.size()


func _on_tick_completed(diff) -> void:
	_since_tick = 0.0
	var speed: float = diff.game_speed_multiplier
	_tick_interval = BASE_TICK_SECONDS / speed if speed > 0.0 else INF

	for id in _next_pos:
		_prev_pos[id] = _next_pos[id]

	for unit in diff.updated_units:
		var id: int = unit["unit_id"]
		var pos: Vector3 = unit["position"]
		var node: MeshInstance3D = _unit_nodes.get(id)
		if node == null:
			node = _spawn_unit_node(unit)
			_prev_pos[id] = pos
		_next_pos[id] = pos
		node.rotation.y = unit["facing_y"]

	for id in diff.removed_unit_ids:
		if _unit_nodes.has(id):
			_unit_nodes[id].queue_free()
			_unit_nodes.erase(id)
			_prev_pos.erase(id)
			_next_pos.erase(id)


func _process(delta: float) -> void:
	_since_tick += delta
	var t := clampf(_since_tick / _tick_interval, 0.0, 1.0)
	for id in _unit_nodes:
		var node: MeshInstance3D = _unit_nodes[id]
		var target: Vector3 = _prev_pos[id].lerp(_next_pos[id], t)
		node.position = target + Vector3(0, _capsule.height * 0.5, 0)


func _spawn_unit_node(unit: Dictionary) -> MeshInstance3D:
	var node := MeshInstance3D.new()
	node.name = "Unit_%d" % unit["unit_id"]
	node.mesh = _capsule
	node.material_override = _team_material(unit["player_id"])
	add_child(node)
	_unit_nodes[unit["unit_id"]] = node
	return node


func _team_material(player_id: int) -> StandardMaterial3D:
	if not _materials.has(player_id):
		var mat := StandardMaterial3D.new()
		mat.albedo_color = TEAM_COLORS.get(player_id, Color.GRAY)
		_materials[player_id] = mat
	return _materials[player_id]

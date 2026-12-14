extends RefCounted
## Shared mesh/material factory. Import once per renderer, never once per unit.
## Keep the original capsule path for unit types without an approved visual.

const FARMER_SHADER = preload("res://assets/units/villager/farmer_crowd.gdshader")
const FARMER_SCENES = [
	preload("res://assets/units/villager/villager_lod0.glb"),
	preload("res://assets/units/villager/villager_lod1.glb"),
	preload("res://assets/units/villager/villager_lod2.glb"),
]
var farmer_meshes: Array[Mesh] = []
var _materials: Dictionary = {}

func _init() -> void:
	for packed: PackedScene in FARMER_SCENES:
		var root := packed.instantiate()
		var mesh_node := _find_mesh(root)
		assert(mesh_node != null, "Farmer GLB must contain one mesh")
		farmer_meshes.append(mesh_node.mesh)
		root.free()

func _find_mesh(node: Node) -> MeshInstance3D:
	if node is MeshInstance3D:
		return node
	for child in node.get_children():
		var found := _find_mesh(child)
		if found != null:
			return found
	return null

func farmer_material(player_id: int, color: Color) -> ShaderMaterial:
	if not _materials.has(player_id):
		var mat := ShaderMaterial.new()
		mat.shader = FARMER_SHADER
		mat.set_shader_parameter("team_color", color)
		_materials[player_id] = mat
	return _materials[player_id]

func set_time(seconds: float) -> void:
	for mat: ShaderMaterial in _materials.values():
		mat.set_shader_parameter("crowd_time", seconds)

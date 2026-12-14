extends RefCounted
## Shared mesh/material factory. Import once per renderer, never once per unit.
## Keep the original capsule path for unit types without an approved visual.

const FARMER_SHADER = preload("res://assets/units/villager/farmer_crowd.gdshader")
const FARMER_DATA = preload("res://assets/units/villager/FarmerAssetData.gd").DATA
const FARMER_TEXTURES = [
	preload("res://assets/units/villager/farmer_lod0_vat.res"),
	preload("res://assets/units/villager/farmer_lod1_vat.res"),
	preload("res://assets/units/villager/farmer_lod2_vat.res"),
]
const FARMER_SCENES = [
	preload("res://assets/units/villager/villager_lod0.glb"),
	preload("res://assets/units/villager/villager_lod1.glb"),
	preload("res://assets/units/villager/villager_lod2.glb"),
]
var farmer_meshes: Array[Mesh] = []
var _materials: Dictionary = {}
var _time := 0.0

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

func farmer_material(player_id: int, color: Color, lod: int = 0) -> ShaderMaterial:
	var key := Vector2i(player_id,lod)
	if not _materials.has(key):
		var mat := ShaderMaterial.new()
		mat.shader = FARMER_SHADER
		mat.set_shader_parameter("team_color", color)
		mat.set_shader_parameter("crowd_time",_time)
		mat.set_shader_parameter("animation_texture",FARMER_TEXTURES[lod])
		mat.set_shader_parameter("normal_offset",int(FARMER_DATA.lods[lod].normal_offset))
		for clip_name in ["walk","run","chop"]:
			var clip: Dictionary = FARMER_DATA.clips[clip_name]
			mat.set_shader_parameter(clip_name+"_clip",Vector3(clip.offset,clip.frames,clip.duration))
		_materials[key] = mat
	return _materials[key]

func set_time(seconds: float) -> void:
	_time=seconds
	for mat: ShaderMaterial in _materials.values():
		mat.set_shader_parameter("crowd_time", seconds)

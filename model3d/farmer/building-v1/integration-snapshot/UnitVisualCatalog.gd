extends RefCounted
## Shared mesh/material factory. Import once per renderer, never once per unit.
## Keep the original capsule path for unit types without an approved visual.

const FARMER_SHADER = preload("res://assets/units/villager/farmer_crowd.gdshader")
const OCCLUDED_SHADER = preload("res://assets/units/villager/farmer_occluded.gdshader")
const UNIT_OCCLUDED_SHADER = preload("res://assets/units/villager/unit_occluded.gdshader")
const FARMER_DATA = preload("res://assets/units/villager/FarmerAssetData.gd").DATA
const FARMER_ALBEDO = preload("res://assets/units/villager/farmer_albedo.jpg")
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
const MILITIA_SHADER = preload("res://assets/units/militiaman/militia_crowd.gdshader")
const MILITIA_OCCLUDED = preload("res://assets/units/militiaman/militia_occluded.gdshader")
const MILITIA_DATA = preload("res://assets/units/militiaman/MilitiaAssetData.gd").DATA
const MILITIA_TEXTURES = [
	preload("res://assets/units/militiaman/militia_lod0_vat.res"),
	preload("res://assets/units/militiaman/militia_lod1_vat.res"),
	preload("res://assets/units/militiaman/militia_lod2_vat.res"),
]
const MILITIA_SCENES = [
	preload("res://assets/units/militiaman/militiaman_lod0.glb"),
	preload("res://assets/units/militiaman/militiaman_lod1.glb"),
	preload("res://assets/units/militiaman/militiaman_lod2.glb"),
]
var militia_meshes: Array[Mesh] = []
var _militia_materials: Dictionary = {}
var _materials: Dictionary = {}
var _time := 0.0

func _init() -> void:
	for packed: PackedScene in MILITIA_SCENES:
		var root := packed.instantiate()
		var mesh_node := _find_mesh(root)
		assert(mesh_node != null, "Militia GLB must contain one mesh")
		militia_meshes.append(mesh_node.mesh)
		root.free()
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
		mat.set_shader_parameter("albedo_texture",FARMER_ALBEDO)
		mat.set_shader_parameter("use_albedo",bool(FARMER_DATA.lods[lod].get("uses_albedo",false)))
		mat.set_shader_parameter("normal_offset",int(FARMER_DATA.lods[lod].normal_offset))
		for clip_name in ["idle","walk","run","chop","carry_wood_walk","carry_wood_idle","berry_pick","carry_berry_walk","carry_berry_idle","mine","farm","build"]:
			var clip: Dictionary = FARMER_DATA.clips[clip_name]
			mat.set_shader_parameter(clip_name+"_clip",Vector3(clip.offset,clip.frames,clip.duration))
		if player_id==SimulationManager.local_player_id:
			var ghost:=ShaderMaterial.new()
			ghost.shader=OCCLUDED_SHADER
			ghost.render_priority=1
			for name in ["team_color","crowd_time","animation_texture","normal_offset","idle_clip","walk_clip","run_clip","chop_clip","carry_wood_walk_clip","carry_wood_idle_clip","berry_pick_clip","carry_berry_walk_clip","carry_berry_idle_clip","mine_clip","farm_clip","build_clip"]:
				ghost.set_shader_parameter(name,mat.get_shader_parameter(name))
			mat.next_pass=ghost
		_materials[key] = mat
	return _materials[key]

func militia_material(player_id: int, color: Color, lod: int = 0) -> ShaderMaterial:
	var key := Vector2i(player_id,lod)
	if not _militia_materials.has(key):
		var mat := ShaderMaterial.new()
		mat.shader = MILITIA_SHADER
		mat.set_shader_parameter("team_color",color)
		mat.set_shader_parameter("crowd_time",_time)
		mat.set_shader_parameter("animation_texture",MILITIA_TEXTURES[lod])
		mat.set_shader_parameter("normal_offset",int(MILITIA_DATA.lods[lod].normal_offset))
		for clip_name in ["idle","walk","run","attack"]:
			var clip: Dictionary = MILITIA_DATA.clips[clip_name]
			mat.set_shader_parameter(clip_name+"_clip",Vector3(clip.offset,clip.frames,clip.duration))
		if player_id == SimulationManager.local_player_id:
			var ghost := ShaderMaterial.new()
			ghost.shader = MILITIA_OCCLUDED
			ghost.render_priority = 1
			ghost.set_shader_parameter("team_color",color)
			ghost.set_shader_parameter("crowd_time",_time)
			for parameter in ["animation_texture","normal_offset","idle_clip","walk_clip","run_clip","attack_clip"]:
				ghost.set_shader_parameter(parameter,mat.get_shader_parameter(parameter))
			mat.next_pass = ghost
		_militia_materials[key] = mat
	return _militia_materials[key]

func set_time(seconds: float) -> void:
	_time=seconds
	for mat: ShaderMaterial in _militia_materials.values():
		mat.set_shader_parameter("crowd_time",seconds)
		if mat.next_pass != null: mat.next_pass.set_shader_parameter("crowd_time",seconds)
	for mat: ShaderMaterial in _materials.values():
		mat.set_shader_parameter("crowd_time", seconds)
		if mat.next_pass!=null: mat.next_pass.set_shader_parameter("crowd_time",seconds)

func reset_materials() -> void:
	# A new match/save may change the local owner; never retain an enemy reveal pass.
	_materials.clear()
	_militia_materials.clear()

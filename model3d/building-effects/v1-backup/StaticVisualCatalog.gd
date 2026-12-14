extends RefCounted
## Shared static meshes/materials; trees and berry bushes use sector MultiMeshes.
const HOUSE_SCENES = [
	preload("res://assets/buildings/house/house_lod0.glb"),
	preload("res://assets/buildings/house/house_lod1.glb"),
	preload("res://assets/buildings/house/house_lod2.glb"),
]
const HOUSE_SHADER = preload("res://assets/buildings/house/house.gdshader")
const WONDER_SCENES = [
	preload("res://assets/buildings/wonder/wonder_lod0.glb"),
	preload("res://assets/buildings/wonder/wonder_lod1.glb"),
	preload("res://assets/buildings/wonder/wonder_lod2.glb"),
]
const UNIVERSITY_SCENES = [
	preload("res://assets/buildings/university/university_lod0.glb"),
	preload("res://assets/buildings/university/university_lod1.glb"),
	preload("res://assets/buildings/university/university_lod2.glb"),
]
const CASTLE_SCENES = [
	preload("res://assets/buildings/castle/castle_lod0.glb"),
	preload("res://assets/buildings/castle/castle_lod1.glb"),
	preload("res://assets/buildings/castle/castle_lod2.glb"),
]
const WORKSHOP_SCENES = [
	preload("res://assets/buildings/siege_workshop/siege_workshop_lod0.glb"),
	preload("res://assets/buildings/siege_workshop/siege_workshop_lod1.glb"),
	preload("res://assets/buildings/siege_workshop/siege_workshop_lod2.glb"),
]
const MONASTERY_SCENES = [
	preload("res://assets/buildings/monastery/monastery_lod0.glb"),
	preload("res://assets/buildings/monastery/monastery_lod1.glb"),
	preload("res://assets/buildings/monastery/monastery_lod2.glb"),
]
const ARCHERY_SCENES = [
	preload("res://assets/buildings/archery_range/archery_range_lod0.glb"),
	preload("res://assets/buildings/archery_range/archery_range_lod1.glb"),
	preload("res://assets/buildings/archery_range/archery_range_lod2.glb"),
]
const TOWER_SCENES = [
	preload("res://assets/buildings/watch_tower/watch_tower_lod0.glb"),
	preload("res://assets/buildings/watch_tower/watch_tower_lod1.glb"),
	preload("res://assets/buildings/watch_tower/watch_tower_lod2.glb"),
]
const MARKET_SCENES = [
	preload("res://assets/buildings/market/market_lod0.glb"),
	preload("res://assets/buildings/market/market_lod1.glb"),
	preload("res://assets/buildings/market/market_lod2.glb"),
]
const STABLE_SCENES = [
	preload("res://assets/buildings/stable/stable_lod0.glb"),
	preload("res://assets/buildings/stable/stable_lod1.glb"),
	preload("res://assets/buildings/stable/stable_lod2.glb"),
]
const MILL_SCENES = [
	preload("res://assets/buildings/mill/mill_lod0.glb"),
	preload("res://assets/buildings/mill/mill_lod1.glb"),
	preload("res://assets/buildings/mill/mill_lod2.glb"),
]
const BLACKSMITH_SCENES = [
	preload("res://assets/buildings/blacksmith/blacksmith_lod0.glb"),
	preload("res://assets/buildings/blacksmith/blacksmith_lod1.glb"),
	preload("res://assets/buildings/blacksmith/blacksmith_lod2.glb"),
]
const BLACKSMITH_SHADER = preload("res://assets/buildings/blacksmith/blacksmith.gdshader")
const MINING_SCENES = [
	preload("res://assets/buildings/mining_camp/mining_camp_lod0.glb"),
	preload("res://assets/buildings/mining_camp/mining_camp_lod1.glb"),
	preload("res://assets/buildings/mining_camp/mining_camp_lod2.glb"),
]
const LUMBER_SCENES = [
	preload("res://assets/buildings/lumber_camp/lumber_camp_lod0.glb"),
	preload("res://assets/buildings/lumber_camp/lumber_camp_lod1.glb"),
	preload("res://assets/buildings/lumber_camp/lumber_camp_lod2.glb"),
]
const FARM_SCENES = [
	preload("res://assets/buildings/farm/farm_lod0.glb"),
	preload("res://assets/buildings/farm/farm_lod1.glb"),
	preload("res://assets/buildings/farm/farm_lod2.glb"),
]
const FARM_SHADER = preload("res://assets/buildings/farm/farm.gdshader")
const BARRACKS_SCENES = [
	preload("res://assets/buildings/barracks/barracks_lod0.glb"),
	preload("res://assets/buildings/barracks/barracks_lod1.glb"),
	preload("res://assets/buildings/barracks/barracks_lod2.glb"),
]
const TOWN_SCENES = [
	preload("res://assets/buildings/town_center/town_center_lod0.glb"),
	preload("res://assets/buildings/town_center/town_center_lod1.glb"),
	preload("res://assets/buildings/town_center/town_center_lod2.glb"),
]
const PINE_SCENES = [
	preload("res://assets/resources/pine/pine_lod0.glb"),
	preload("res://assets/resources/pine/pine_lod1.glb"),
	preload("res://assets/resources/pine/pine_lod2.glb"),
]
const STUMP_SCENE = preload("res://assets/resources/pine/pine_stump.glb")
const MINERAL_SCENES = [
	preload("res://assets/resources/minerals/ore_cluster_lod0.glb"),
	preload("res://assets/resources/minerals/ore_cluster_lod1.glb"),
	preload("res://assets/resources/minerals/ore_cluster_lod2.glb"),
]
const MINERAL_STONE = preload("res://assets/resources/minerals/stone.tres")
const MINERAL_GOLD = preload("res://assets/resources/minerals/gold.tres")
const BERRY_SCENES = [
	preload("res://assets/resources/berry/berry_lod0.glb"),
	preload("res://assets/resources/berry/berry_lod1.glb"),
	preload("res://assets/resources/berry/berry_lod2.glb"),
]
const RELIC_SCENES = [
	preload("res://assets/resources/relic/relic_lod0.glb"),
	preload("res://assets/resources/relic/relic_lod1.glb"),
	preload("res://assets/resources/relic/relic_lod2.glb"),
]
const BERRY_DEPLETED_SCENES = [
	preload("res://assets/resources/berry/berry_depleted_lod0.glb"),
	preload("res://assets/resources/berry/berry_depleted_lod1.glb"),
	preload("res://assets/resources/berry/berry_depleted_lod2.glb"),
]
const TOWN_SHADER = preload("res://assets/buildings/town_center/town_center.gdshader")
const OCCLUDER_PASS = preload("res://assets/units/villager/static_occluder.tres")
const TEAM_MASKS = [
	preload("res://assets/buildings/town_center/town_center_lod0_team_mask.png"),
	preload("res://assets/buildings/town_center/town_center_lod1_team_mask.png"),
	preload("res://assets/buildings/town_center/town_center_lod2_team_mask.png"),
]
var town_meshes: Array[Mesh] = []
var house_meshes: Array[Mesh] = []
var lumber_meshes: Array[Mesh] = []
var mining_meshes: Array[Mesh] = []
var blacksmith_meshes: Array[Mesh] = []
var mill_meshes: Array[Mesh] = []
var stable_meshes: Array[Mesh] = []
var extra_meshes: Dictionary = {"watch_tower":[],"market":[],"archery_range":[],"siege_workshop":[],"monastery":[],"castle":[],"university":[],"wonder":[]}
const EXTRA_HEIGHTS = {"watch_tower":5.53,"market":2.88,"archery_range":2.98,"siege_workshop":3.48,"monastery":4.48,"castle":7.47,"university":4.96,"wonder":9.98}
var _blacksmith_materials: Dictionary = {}
var barracks_meshes: Array[Mesh] = []
var farm_meshes: Array[Mesh] = []
var farm_material: ShaderMaterial
var _house_materials: Dictionary = {}
var pine_meshes: Array[Mesh] = []
var pine_materials: Array[Material] = []
var berry_meshes: Array[Mesh] = []
var berry_depleted_meshes: Array[Mesh] = []
var berry_material: StandardMaterial3D
var relic_meshes: Array[Mesh] = []
var relic_material: StandardMaterial3D
var mineral_meshes: Array[Mesh] = []
var mineral_materials: Dictionary = {}
var stump_mesh: Mesh
var stump_material: StandardMaterial3D
var _town_materials: Dictionary = {}

func _init() -> void:
	for packed: PackedScene in WONDER_SCENES: extra_meshes.wonder.append(_extract(packed))
	for packed: PackedScene in UNIVERSITY_SCENES: extra_meshes.university.append(_extract(packed))
	for packed: PackedScene in CASTLE_SCENES: extra_meshes.castle.append(_extract(packed))
	for packed: PackedScene in WORKSHOP_SCENES: extra_meshes.siege_workshop.append(_extract(packed))
	for packed: PackedScene in MONASTERY_SCENES: extra_meshes.monastery.append(_extract(packed))
	for packed: PackedScene in ARCHERY_SCENES: extra_meshes.archery_range.append(_extract(packed))
	for packed: PackedScene in TOWER_SCENES: extra_meshes.watch_tower.append(_extract(packed))
	for packed: PackedScene in MARKET_SCENES: extra_meshes.market.append(_extract(packed))
	for packed: PackedScene in STABLE_SCENES: stable_meshes.append(_extract(packed))
	for packed: PackedScene in MILL_SCENES: mill_meshes.append(_extract(packed))
	for packed: PackedScene in BLACKSMITH_SCENES: blacksmith_meshes.append(_extract(packed))
	for packed: PackedScene in MINING_SCENES: mining_meshes.append(_extract(packed))
	for packed: PackedScene in LUMBER_SCENES: lumber_meshes.append(_extract(packed))
	for packed: PackedScene in FARM_SCENES: farm_meshes.append(_extract(packed))
	farm_material = ShaderMaterial.new()
	farm_material.shader = FARM_SHADER
	for packed: PackedScene in HOUSE_SCENES: house_meshes.append(_extract(packed))
	for packed: PackedScene in BARRACKS_SCENES: barracks_meshes.append(_extract(packed))
	for packed: PackedScene in MINERAL_SCENES: mineral_meshes.append(_extract(packed))
	for kind in ["stone", "gold"]:
		var material: ShaderMaterial = (MINERAL_GOLD if kind == "gold" else MINERAL_STONE).duplicate()
		material.next_pass = OCCLUDER_PASS
		mineral_materials[kind] = material
	for packed: PackedScene in TOWN_SCENES: town_meshes.append(_extract(packed))
	for packed: PackedScene in PINE_SCENES:
		var mesh := _extract(packed)
		pine_meshes.append(mesh)
		var material: Material=mesh.surface_get_material(0).duplicate()
		material.next_pass=OCCLUDER_PASS
		pine_materials.append(material)
	stump_mesh = _extract(STUMP_SCENE)
	stump_material = stump_mesh.surface_get_material(0).duplicate()
	stump_material.vertex_color_use_as_albedo = true
	stump_material.cull_mode = BaseMaterial3D.CULL_BACK
	for packed: PackedScene in BERRY_SCENES: berry_meshes.append(_extract(packed))
	for packed: PackedScene in BERRY_DEPLETED_SCENES: berry_depleted_meshes.append(_extract(packed))
	berry_material = berry_meshes[0].surface_get_material(0).duplicate()
	berry_material.vertex_color_use_as_albedo = true
	berry_material.albedo_color = Color.WHITE
	berry_material.cull_mode = BaseMaterial3D.CULL_BACK
	berry_material.roughness = 0.9
	for packed: PackedScene in RELIC_SCENES: relic_meshes.append(_extract(packed))
	relic_material = relic_meshes[0].surface_get_material(0).duplicate()
	relic_material.vertex_color_use_as_albedo = true
	relic_material.albedo_color = Color.WHITE
	relic_material.cull_mode = BaseMaterial3D.CULL_BACK
	relic_material.roughness = 0.67
	relic_material.metallic = 0.22

func _extract(packed: PackedScene) -> Mesh:
	var root := packed.instantiate()
	var node := _find_mesh(root)
	assert(node != null)
	var mesh := node.mesh
	root.free()
	return mesh

func _find_mesh(node: Node) -> MeshInstance3D:
	if node is MeshInstance3D: return node
	for child in node.get_children():
		var found := _find_mesh(child)
		if found != null: return found
	return null

func town_material(player: int, color: Color, lod: int) -> ShaderMaterial:
	var key := Vector2i(player,lod)
	if not _town_materials.has(key):
		var source: StandardMaterial3D = town_meshes[lod].surface_get_material(0)
		var mat := ShaderMaterial.new()
		mat.shader = TOWN_SHADER
		mat.next_pass=OCCLUDER_PASS
		mat.set_shader_parameter("albedo_texture",source.albedo_texture)
		mat.set_shader_parameter("normal_texture",source.normal_texture)
		mat.set_shader_parameter("team_mask_texture",TEAM_MASKS[lod])
		mat.set_shader_parameter("team_color",color)
		_town_materials[key] = mat
	return _town_materials[key]

func house_material(player: int, color: Color) -> ShaderMaterial:
	if not _house_materials.has(player):
		var mat := ShaderMaterial.new()
		mat.shader = HOUSE_SHADER
		mat.next_pass = OCCLUDER_PASS
		mat.set_shader_parameter("team_color",color)
		_house_materials[player] = mat
	return _house_materials[player]

func blacksmith_material(player: int, color: Color) -> ShaderMaterial:
	if not _blacksmith_materials.has(player):
		var mat := ShaderMaterial.new()
		mat.shader = BLACKSMITH_SHADER
		mat.next_pass = OCCLUDER_PASS
		mat.set_shader_parameter("team_color",color)
		_blacksmith_materials[player] = mat
	return _blacksmith_materials[player]

static func pine_basis(resource_id: int, scale_factor: float = 1.0) -> Basis:
	var variant := posmod(resource_id,3)
	var shape := Vector3.ONE
	var yaw := 0.0
	if variant == 1:
		shape = Vector3(.90,1.12,1.02)
		yaw = .55
	elif variant == 2:
		shape = Vector3(1.12,.88,.94)
		yaw = -.45
	# Small deterministic yaw variation, stable across LOD swaps and save/load.
	yaw += fmod(resource_id*.61803398875,1.0)*TAU
	return Basis(Vector3.UP,yaw)*Basis.from_scale(shape*scale_factor)

static func berry_basis(resource_id: int) -> Basis:
	# Stable yaw across save/load, slot swaps and full/depleted LOD changes.
	return Basis(Vector3.UP,fmod(resource_id*.61803398875,1.0)*TAU)

static func mineral_basis(resource_id: int, visible: bool = true) -> Basis:
	return Basis(Vector3.UP,fmod(resource_id*.61803398875,1.0)*TAU).scaled(Vector3.ONE if visible else Vector3.ZERO)

static func lod_for_pixels(pixels: float, current: int, near_px: float, far_px: float) -> int:
	current = clampi(current,0,2)
	var margin := 1.15
	match current:
		0:
			if pixels < near_px: return 1 if pixels >= far_px else 2
		1:
			if pixels > near_px*margin: return 0
			if pixels < far_px: return 2
		2:
			if pixels > near_px*margin: return 0
			if pixels > far_px*margin: return 1
	return current

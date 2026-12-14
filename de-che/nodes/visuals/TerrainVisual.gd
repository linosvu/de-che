extends MeshInstance3D
## One terrain draw, periodic world-space tiles, event-driven building dirt mask.
const SHADER = preload("res://assets/terrain/terrain.gdshader")
const GRASS = preload("res://assets/terrain/grass_albedo.png")
const DIRT = preload("res://assets/terrain/dirt_albedo.png")
const SAND = preload("res://assets/terrain/sand_albedo.png")
const GRASS_NORMAL = preload("res://assets/terrain/grass_normal.png")
const DIRT_NORMAL = preload("res://assets/terrain/dirt_normal.png")
const SAND_NORMAL = preload("res://assets/terrain/sand_normal.png")
const BLEND_NOISE = preload("res://assets/terrain/blend_noise.png")
const SIZES = preload("res://nodes/WorldRenderer.gd").BUILDING_SIZE
@export var land_size := Vector2(512,512)
@export var seed_value := 7
@export var ocean_margin := 256.0
var material: ShaderMaterial
var _buildings: Dictionary = {}
var _dirty := false
var _mask: Image
var _texture: ImageTexture
var mask_rebuilds := 0
var surface_revision := 0
var minimap_image: Image
var _surface_data: Dictionary = {}
var _height_texture: ImageTexture
var _surface_texture: ImageTexture
var _field_image: Image
var _surface_image: Image
var _ocean: MeshInstance3D

func _ready() -> void:
	add_to_group("terrain_surface")
	material=ShaderMaterial.new()
	material.shader=SHADER
	HubFlow.render_quality_changed.connect(_apply_quality)
	_apply_quality()
	material.set_shader_parameter("blend_noise",BLEND_NOISE)
	for kind in ["grass","dirt","sand"]:
		material.set_shader_parameter(kind+"_albedo",[GRASS,DIRT,SAND][["grass","dirt","sand"].find(kind)])
		material.set_shader_parameter(kind+"_normal",[GRASS_NORMAL,DIRT_NORMAL,SAND_NORMAL][["grass","dirt","sand"].find(kind)])
	material_override=material
	cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	configure(land_size,seed_value)
	SimulationManager.game_initialized.connect(_reset)
	SimulationManager.tick_completed.connect(_on_tick)

func contains_ground(point: Vector3) -> bool:
	return absf(point.x)<land_size.x*.5 and absf(point.z)<land_size.y*.5

func _apply_quality() -> void:
	if material!=null: material.set_shader_parameter("detail_normals",HubFlow.quality>=2)

func configure(size: Vector2, map_seed: int = 7) -> void:
	land_size=size
	seed_value=map_seed
	if material==null: return
	var plane:=PlaneMesh.new()
	plane.size=land_size+Vector2.ONE*ocean_margin*2.0
	if not _surface_data.is_empty():
		# Match the height-field vertices and diagonal split exactly. Including
		# the ocean margin here previously shifted every terrain sample location.
		plane.size = land_size
		plane.subdivide_width = int(_surface_data.resolution) - 2
		plane.subdivide_depth = int(_surface_data.resolution) - 2
	mesh=plane
	custom_aabb = AABB(Vector3(-plane.size.x * 0.5, -0.1, -plane.size.y * 0.5), Vector3(plane.size.x, 8, plane.size.y))
	material.set_shader_parameter("land_size",land_size)
	material.set_shader_parameter("noise_offset",Vector2(posmod(map_seed,997),posmod(map_seed*31,991)))
	_configure_ocean()
	var resolution:=clampi(ceili(maxf(size.x,size.y)),256,2048)
	_mask=Image.create(resolution,resolution,false,Image.FORMAT_R8)
	_texture=null
	_rebuild_mask()

func _configure_ocean() -> void:
	if _surface_data.is_empty() or ocean_margin <= 0:
		if _ocean != null:
			_ocean.hide()
		return
	if _ocean == null:
		_ocean = MeshInstance3D.new()
		_ocean.name = "OuterOcean"
		_ocean.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(_ocean)
	var plane := PlaneMesh.new()
	plane.size = land_size + Vector2.ONE * ocean_margin * 2.0
	_ocean.mesh = plane
	var ocean_material: ShaderMaterial = material.duplicate()
	ocean_material.set_shader_parameter("ocean_only", true)
	ocean_material.set_shader_parameter("has_surface", false)
	_ocean.material_override = ocean_material
	_ocean.show()

func _reset() -> void:
	_buildings.clear()
	_dirty=true
	_apply_surface()

func _apply_surface() -> void:
	apply_preview(SimulationManager.terrain_surface_data(clampi(ceili(maxf(land_size.x, land_size.y)) + 1, 65, 513)))

func apply_preview(data: Dictionary) -> void:
	_surface_data = data
	surface_revision += 1
	minimap_image = null
	_field_image = null
	_surface_image = null
	material.set_shader_parameter("has_surface", not _surface_data.is_empty())
	if _surface_data.is_empty():
		configure(land_size, seed_value)
		_update_collision(PackedFloat32Array(), 0)
		return
	land_size = _surface_data["size"]
	var side: int = _surface_data.resolution
	var heights: PackedFloat32Array = _surface_data.heights
	var masks: PackedByteArray = _surface_data.masks
	var field := Image.create_from_data(side, side, false, Image.FORMAT_RF, heights.to_byte_array())
	_field_image = field
	var surface := Image.create_from_data(side, side, false, Image.FORMAT_RGBA8, masks)
	_surface_image = surface
	_height_texture = ImageTexture.create_from_image(field)
	_surface_texture = ImageTexture.create_from_image(surface)
	material.set_shader_parameter("height_field", _height_texture)
	material.set_shader_parameter("surface_field", _surface_texture)
	material.set_shader_parameter("field_side", float(side))
	minimap_image = Image.create(side, side, false, Image.FORMAT_RGBA8)
	for z in side:
		for x in side:
			var sample := surface.get_pixel(x, z)
			var col := Color(0.40, 0.47, 0.25).lerp(Color(0.57, 0.55, 0.33), sample.b * 0.75)
			col = col.lerp(Color(0.67, 0.60, 0.39), sample.g * 0.7)
			if sample.r > 0.5:
				col = Color(0.29, 0.60, 0.60) if sample.a > 0.5 else Color(0.08, 0.32, 0.46)
			minimap_image.set_pixel(x, z, col)
	configure(land_size, seed_value)
	_update_collision(heights, side)

func _update_collision(heights: PackedFloat32Array, side: int) -> void:
	var body := get_parent() as StaticBody3D
	if body == null:
		body = get_node_or_null("TerrainBody") as StaticBody3D
	if body == null:
		return
	var collider := body.get_node_or_null("CollisionShape3D") as CollisionShape3D
	if collider == null:
		return
	collider.scale = Vector3.ONE
	if side == 0:
		var box := BoxShape3D.new()
		box.size = Vector3(land_size.x, 1, land_size.y)
		collider.position = Vector3(0, -0.5, 0)
		collider.shape = box
	else:
		var shape := HeightMapShape3D.new()
		shape.map_width = side
		shape.map_depth = side
		shape.map_data = heights
		collider.position = Vector3.ZERO
		collider.scale = Vector3(land_size.x / (side - 1), 1, land_size.y / (side - 1))
		collider.shape = shape

func sample_height(point: Vector3) -> float:
	if _field_image == null:
		return 0.0
	var pixel := (Vector2(point.x, point.z) / land_size + Vector2.ONE * 0.5) * (_field_image.get_width() - 1)
	pixel = pixel.clamp(Vector2.ZERO, Vector2(_field_image.get_size() - Vector2i.ONE))
	var low := Vector2i(pixel.floor()).clamp(Vector2i.ZERO, _field_image.get_size() - Vector2i(2, 2))
	var high := low + Vector2i.ONE
	var fraction := pixel - Vector2(low)
	var a := _field_image.get_pixel(low.x, low.y).r
	var b := _field_image.get_pixel(high.x, low.y).r
	var c := _field_image.get_pixel(low.x, high.y).r
	var d := _field_image.get_pixel(high.x, high.y).r
	if fraction.x + fraction.y <= 1.0:
		return a + (b - a) * fraction.x + (c - a) * fraction.y
	return d + (c - d) * (1.0 - fraction.x) + (b - d) * (1.0 - fraction.y)

func resource_safe(point: Vector3, footprint: Vector2) -> bool:
	if _surface_image == null:
		return true
	var pad := maxf(footprint.x, footprint.y) * 0.5 + 2.0
	for z in [-1, 0, 1]:
		for x in [-1, 0, 1]:
			var pos := Vector2(point.x + x * pad, point.z + z * pad)
			var pixel := Vector2i((pos / land_size + Vector2.ONE * 0.5) * (_surface_image.get_width() - 1))
			pixel = pixel.clamp(Vector2i.ZERO, _surface_image.get_size() - Vector2i.ONE)
			var sample := _surface_image.get_pixelv(pixel)
			if sample.r > 0.1 or sample.a > 0.1:
				return false
	return true

func _on_tick(diff) -> void:
	for building in diff.updated_buildings:
		var id:=int(building.building_id)
		var entry: Array=[building.position,str(building.building_type),float(building.get("rotation_y",0.0))]
		if _buildings.get(id,[])!=entry:
			_buildings[id]=entry
			_dirty=true
	for id in diff.removed_building_ids:
		if _buildings.erase(int(id)): _dirty=true

func _process(_delta: float) -> void:
	if _dirty: _rebuild_mask()

func _rebuild_mask() -> void:
	if _mask==null: return
	_mask.clear_mipmaps()
	_mask.fill(Color.BLACK)
	var resolution:=Vector2(_mask.get_size())
	var density:=resolution/land_size
	for entry: Array in _buildings.values():
		var pos: Vector3=entry[0]
		var size: Vector3=SIZES.get(entry[1],Vector3(4,3,4))
		var center:=Vector2(pos.x,pos.z)
		var half:=Vector2(size.x,size.z)*.5
		var radius:=half.length()+3.5
		var low:=Vector2i(((center-Vector2.ONE*radius)/land_size+Vector2(.5,.5))*resolution).clamp(Vector2i.ZERO,Vector2i(resolution)-Vector2i.ONE)
		var high:=Vector2i(((center+Vector2.ONE*radius)/land_size+Vector2(.5,.5))*resolution).clamp(Vector2i.ZERO,Vector2i(resolution)-Vector2i.ONE)
		for y in range(low.y,high.y+1):
			for x in range(low.x,high.x+1):
				var world:=(Vector2(x+.5,y+.5)-resolution*.5)/density-center
				world=world.rotated(-float(entry[2]))
				var q:=world.abs()-half+Vector2.ONE*.6
				var distance:=Vector2(maxf(q.x,0),maxf(q.y,0)).length()+minf(maxf(q.x,q.y),0)
				var weight:=1.0-smoothstep(-.6,3.0,distance)
				weight=maxf(weight,_mask.get_pixel(x,y).r)
				_mask.set_pixel(x,y,Color(weight,weight,weight,1))
	_mask.generate_mipmaps()
	if _texture==null: _texture=ImageTexture.create_from_image(_mask)
	else: _texture.update(_mask)
	material.set_shader_parameter("building_mask",_texture)
	_dirty=false
	mask_rebuilds+=1

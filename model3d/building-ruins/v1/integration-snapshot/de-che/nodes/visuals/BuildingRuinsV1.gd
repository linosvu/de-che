extends RefCounted
## Low foundation-shaped destruction stamps. Decorative only: no physics,
## selection areas or simulation entities. Geometry is built only on destruction.
const MAX_RUINS := 128
const LIFETIME := 180.0
var entries: Array[Dictionary] = []
var material: StandardMaterial3D
var _unit_box := BoxMesh.new()

func _init() -> void:
	material = StandardMaterial3D.new()
	material.vertex_color_use_as_albedo = true
	material.roughness = 1.0
	_unit_box.size = Vector3.ONE

func clear() -> void:
	for entry in entries:
		entry.node.queue_free()
	entries.clear()

func _point(local: Vector3, pos: Vector3, angle: float) -> Vector3:
	var rotated := local.rotated(Vector3.UP, angle)
	# Follow the same rendered terrain surface as units, including hills.
	rotated.y = SimulationManager.terrain_height(pos.x + rotated.x, pos.z + rotated.z) - pos.y + local.y
	return rotated

func _box(tool: SurfaceTool, center: Vector3, size: Vector3, color: Color, pos: Vector3, angle: float) -> void:
	var arrays := _unit_box.surface_get_arrays(0)
	for index in arrays[Mesh.ARRAY_INDEX]:
		var vertex: Vector3 = arrays[Mesh.ARRAY_VERTEX][index]
		tool.set_color(color)
		tool.add_vertex(_point(center + vertex * size, pos, angle))

func _soil(tool: SurfaceTool, center: Vector3, size: Vector2, pos: Vector3, angle: float) -> void:
	var corners := [Vector3(-size.x,0,-size.y),Vector3(size.x,0,-size.y),Vector3(size.x,0,size.y),Vector3(-size.x,0,size.y)]
	for index in [0,1,2,0,2,3]:
		tool.set_color(Color(.16,.13,.10))
		tool.add_vertex(_point(center+corners[index]*.5,pos,angle))

func add(renderer: Node3D, id: int, root: Node3D) -> void:
	var kind := str(root.get_meta("building_type", ""))
	# Stone walls already have their own rubble. A harvested field being
	# replaced is dirt, rather than a destroyed building.
	if kind == "stone_wall" or (kind == "farm" and bool(root.get_meta("depleted_farm_v1",false))):
		return
	if str(root.get_meta("status", "")) not in ["complete", "under_construction", "destroyed"]:
		return
	var size: Vector3 = root.get_meta("full_size")
	var pos := root.position
	var angle := root.rotation.y
	var random := RandomNumberGenerator.new()
	random.seed = id * 7919 + 17
	var tool := SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_smooth_group(-1)
	# Dark earth follows the footprint, rather than a flattened full house.
	# Small tiles conform to slopes without a large floating plane.
	for z in 4:
		for x in 4:
			if x in [0,3] and z in [0,3]:
				continue
			var center := Vector3((float(x)-1.5)*size.x*.235, .012, (float(z)-1.5)*size.z*.235)
			_soil(tool,center,Vector2(size.x,size.z)*.235,pos,angle)
	# Broken strips of the original foundation, kept low enough to walk over.
	for side in 4:
		for segment in 4:
			if (segment + side + id) % 5 == 0:
				continue
			var along := (float(segment)-1.5)*.235
			var center := Vector3(along*size.x,.045,(-.44 if side==0 else .44)*size.z) if side<2 else Vector3((-.44 if side==2 else .44)*size.x,.045,along*size.z)
			var block_size := Vector3(size.x*.19,.08,minf(.20,size.z*.08)) if side<2 else Vector3(minf(.20,size.x*.08),.08,size.z*.19)
			_box(tool,center,block_size,Color(.39,.36,.30),pos,angle)
	for i in 6:
		var center := Vector3(random.randf_range(-.33,.33)*size.x,.04,random.randf_range(-.33,.33)*size.z)
		var block_size := Vector3(random.randf_range(.18,.36),random.randf_range(.05,.10),random.randf_range(.15,.30))
		_box(tool,center,block_size,Color(.32,.29,.24),pos,angle)
	tool.generate_normals()
	tool.index()
	var node := MeshInstance3D.new()
	node.name = "BuildingRuinV1_%d" % id
	node.mesh = tool.commit()
	node.material_override = material
	node.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	node.position = pos
	renderer.add_child(node)
	var c := absf(cos(angle))
	var s := absf(sin(angle))
	var extent := Vector2(c*size.x+s*size.z,s*size.x+c*size.z)*.5
	entries.append({"node":node,"time":0.0,"bounds":Rect2(Vector2(pos.x,pos.z)-extent,extent*2)})
	while entries.size()>MAX_RUINS:
		entries.pop_front().node.queue_free()

func cover(pos: Vector3, size: Vector3, angle: float) -> void:
	var c := absf(cos(angle))
	var s := absf(sin(angle))
	var extent := Vector2(c*size.x+s*size.z,s*size.x+c*size.z)*.5
	var bounds := Rect2(Vector2(pos.x,pos.z)-extent,extent*2)
	for entry in entries.duplicate():
		if bounds.intersects(entry.bounds):
			entry.node.queue_free()
			entries.erase(entry)

func update(delta: float) -> void:
	for entry in entries.duplicate():
		entry.time += delta
		if entry.time >= LIFETIME:
			entry.node.queue_free()
			entries.erase(entry)

extends RefCounted
## Decorative harvest remains. Indexed by small world cells, removed in O(local
## candidates) on placement and O(1) per batch slot. No Node/collider per remnant.
const CELL_SIZE := 8.0
const SECTOR_SIZE := 64.0
var stump_batches: Dictionary = {}
var berry_batches: Dictionary = {}
var _records: Dictionary = {}
var _cells: Dictionary = {}
var _buildings: Dictionary = {}
var _building_cells: Dictionary = {}
var _cleared_ids: Dictionary = {}
var _parent: Node3D
var _catalog

func _init(parent: Node3D, catalog) -> void:
	_parent = parent
	_catalog = catalog

func clear() -> void:
	for batches in [stump_batches,berry_batches]:
		for batch: Dictionary in batches.values(): batch.mmi.queue_free()
		batches.clear()
	_records.clear()
	_cells.clear()
	_buildings.clear()
	_building_cells.clear()
	_cleared_ids.clear()

func _cell_range(bounds: Rect2) -> Array[Vector2i]:
	var result: Array[Vector2i] = []
	var first := Vector2i(floori(bounds.position.x/CELL_SIZE),floori(bounds.position.y/CELL_SIZE))
	var last := Vector2i(floori(bounds.end.x/CELL_SIZE),floori(bounds.end.y/CELL_SIZE))
	for z in range(first.y,last.y+1):
		for x in range(first.x,last.x+1): result.append(Vector2i(x,z))
	return result

func _index_add(index: Dictionary, cells: Array[Vector2i], id: int) -> void:
	for cell in cells:
		if not index.has(cell): index[cell] = {}
		index[cell][id] = true

func _index_remove(index: Dictionary, cells: Array[Vector2i], id: int) -> void:
	for cell in cells:
		var bucket: Dictionary = index.get(cell,{})
		bucket.erase(id)
		if bucket.is_empty(): index.erase(cell)

func _candidates(index: Dictionary, cells: Array[Vector2i]) -> Dictionary:
	var result: Dictionary = {}
	for cell in cells:
		for id in index.get(cell,{}): result[id] = true
	return result

func _hits(pos: Vector3, radius: float, building: Dictionary) -> bool:
	# Circle versus oriented footprint, including remains whose center is just
	# outside the building but whose visible mesh reaches under its foundation.
	var local: Vector3 = (pos-building.position).rotated(Vector3.UP,-float(building.rotation))
	var half_size: Vector2 = building.half_size
	var dx := maxf(absf(local.x)-half_size.x,0.0)
	var dz := maxf(absf(local.z)-half_size.y,0.0)
	return dx*dx+dz*dz <= radius*radius

func update_building(id: int, pos: Vector3, size: Vector3, rotation: float) -> void:
	var half_size := Vector2(size.x,size.z)*.5
	var old: Dictionary = _buildings.get(id,{})
	# HP/progress/production updates do not scan remains or rebuild the index.
	if not old.is_empty() and old.position == pos and old.half_size == half_size and is_equal_approx(float(old.rotation),rotation):
		return
	remove_building(id)
	var c := absf(cos(rotation))
	var s := absf(sin(rotation))
	var extent := Vector2(c*half_size.x+s*half_size.y,s*half_size.x+c*half_size.y)
	var bounds := Rect2(Vector2(pos.x,pos.z)-extent,extent*2)
	var cells := _cell_range(bounds)
	var entry := {"position":pos,"half_size":half_size,"rotation":rotation,"cells":cells}
	_buildings[id] = entry
	_index_add(_building_cells,cells,id)
	for resource_id in _candidates(_cells,cells):
		var record: Dictionary = _records[resource_id]
		if _hits(record.position,float(record.radius),entry): _remove(resource_id)

func remove_building(id: int) -> void:
	if not _buildings.has(id): return
	_index_remove(_building_cells,_buildings[id].cells,id)
	_buildings.erase(id)

func _radius(kind: String, basis: Basis) -> float:
	var meshes: Array = [_catalog.stump_mesh] if kind == "stump" else _catalog.berry_depleted_meshes
	var radius := 0.0
	for mesh: Mesh in meshes:
		var bounds := mesh.get_aabb()
		for i in range(8):
			var corner := bounds.position+Vector3(bounds.size.x if (i&1)!=0 else 0.0,bounds.size.y if (i&2)!=0 else 0.0,bounds.size.z if (i&4)!=0 else 0.0)
			var transformed := basis*corner
			radius = maxf(radius,Vector2(transformed.x,transformed.z).length())
	return radius

func add(id: int, kind: String, pos: Vector3, basis: Basis) -> void:
	if _cleared_ids.has(id) or _records.has(id): return
	var radius := _radius(kind,basis)
	var bounds := Rect2(Vector2(pos.x,pos.z)-Vector2.ONE*radius,Vector2.ONE*radius*2)
	var cells := _cell_range(bounds)
	for building_id in _candidates(_building_cells,cells):
		if _hits(pos,radius,_buildings[building_id]):
			_cleared_ids[id] = true
			return
	var batches: Dictionary = stump_batches if kind == "stump" else berry_batches
	var sector := Vector2i(floori(pos.x/SECTOR_SIZE),floori(pos.z/SECTOR_SIZE))
	var key := "%s:%d:%d" % [kind,sector.x,sector.y]
	if not batches.has(key):
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		mm.mesh = _catalog.stump_mesh if kind == "stump" else _catalog.berry_depleted_meshes[2]
		var mmi := MultiMeshInstance3D.new()
		mmi.name = ("Stumps_" if kind == "stump" else "DepletedBerries_")+key.replace(":","_")
		mmi.multimesh = mm
		mmi.material_override = _catalog.stump_material if kind == "stump" else _catalog.berry_material
		mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_parent.add_child(mmi)
		batches[key] = {"mm":mm,"mmi":mmi,"count":0,"ids":[],"position_sum":Vector3.ZERO,"lod":2}
	var batch: Dictionary = batches[key]
	var index := int(batch.count)
	if batch.mm.instance_count < index+1:
		var buffer: PackedFloat32Array = batch.mm.buffer
		var capacity := maxi(index+1,maxi(batch.mm.instance_count*2,8))
		buffer.resize(capacity*12)
		batch.mm.instance_count = capacity
		batch.mm.buffer = buffer
	batch.mm.set_instance_transform(index,Transform3D(basis,pos))
	batch.ids.append(id)
	batch.count += 1
	batch.position_sum += pos
	batch.mm.visible_instance_count = batch.count
	_records[id] = {"kind":kind,"key":key,"index":index,"position":pos,"radius":radius,"cells":cells}
	_index_add(_cells,cells,id)

func _remove(id: int) -> void:
	var record: Dictionary = _records[id]
	var batches: Dictionary = stump_batches if record.kind == "stump" else berry_batches
	var batch: Dictionary = batches[record.key]
	var last := int(batch.count)-1
	var index := int(record.index)
	if index != last:
		var moved_id: int = batch.ids[last]
		batch.mm.set_instance_transform(index,batch.mm.get_instance_transform(last))
		batch.ids[index] = moved_id
		_records[moved_id].index = index
	batch.ids.pop_back()
	batch.count = last
	batch.position_sum -= record.position
	batch.mm.visible_instance_count = last
	_index_remove(_cells,record.cells,id)
	_records.erase(id)
	_cleared_ids[id] = true
	if last == 0:
		batch.mmi.queue_free()
		batches.erase(record.key)

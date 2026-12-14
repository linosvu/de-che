extends RefCounted
const DIRS=[Vector2i(1,0),Vector2i(1,1),Vector2i(0,1),Vector2i(-1,1),Vector2i(-1,0),Vector2i(-1,-1),Vector2i(0,-1),Vector2i(1,-1)]
var modules:Dictionary={}
var meshes:Dictionary={}
var entries:Dictionary={}
var rubble:Array=[]

func _init()->void:
	for state in ["intact","damaged","rubble"]:
		for part in ["pier","arm"]:
			for lod in 3:
				var path="res://assets/buildings/stone_wall/v2/%s_%s_lod%d.glb" % [part,state,lod]
				var root=(load(path) as PackedScene).instantiate()
				modules["%s:%s:%d" % [part,state,lod]]=find_mesh(root)
				root.free()
func find_mesh(node:Node)->Mesh:
	if node is MeshInstance3D:return node.mesh
	for child in node.get_children():
		var mesh=find_mesh(child)
		if mesh!=null:return mesh
	return null
func combined(mask:int,state:String,lod:int,slopes:PackedInt32Array=PackedInt32Array(),progress:float=1.0)->Mesh:
	var key="%d:%s:%d:%s:%.2f" % [mask,state,lod,str(slopes),progress]
	if meshes.has(key):return meshes[key]
	# Heights are quantized to centimetres; bound shared cache on varied terrain.
	if meshes.size()>=2048:meshes.clear()
	var tool:=SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	var skirt:=0.0
	for rise in slopes:skirt=maxf(skirt,absf(float(rise))*.003)
	append(tool,modules["pier:%s:%d" % [state,lod]],Transform3D(Basis.from_scale(Vector3(1,progress,1)),Vector3.ZERO),skirt)
	for i in 8:
		if mask & (1<<i):
			var dir:Vector2i=DIRS[i]
			var basis:=Basis(Vector3.UP,-atan2(float(dir.y),float(dir.x)))
			basis=basis.scaled_local(Vector3(Vector2(dir).length(),1,1))
			basis.y*=progress
			# Each arm reaches the midpoint between two centres. Shear its top
			# and bottom by half the height delta so the opposite arms meet.
			var axis:=basis.x
			axis.y=float(slopes[i])*.005 if slopes.size()==8 else 0.0
			basis.x=axis
			append(tool,modules["arm:%s:%d" % [state,lod]],Transform3D(basis,Vector3.ZERO),skirt)
	tool.index()
	meshes[key]=tool.commit()
	return meshes[key]
func append(tool:SurfaceTool,mesh:Mesh,t:Transform3D,skirt:float=0.0)->void:
	var a=mesh.surface_get_arrays(0)
	for i in a[Mesh.ARRAY_INDEX]:
		tool.set_normal((t.basis.inverse().transposed()*a[Mesh.ARRAY_NORMAL][i]).normalized())
		tool.set_color(a[Mesh.ARRAY_COLOR][i])
		var vertex:Vector3=t*a[Mesh.ARRAY_VERTEX][i]
		if a[Mesh.ARRAY_VERTEX][i].y<.08:vertex.y-=skirt
		tool.add_vertex(vertex)
func sync(renderer:Node)->void:
	var grid:Dictionary={}
	var live:Dictionary={}
	for id in renderer._buildings:
		var root:Node3D=renderer._buildings[id]
		if root.get_meta("building_type","")!="stone_wall":continue
		var p:=root.position
		var cell:=Vector2i(roundi(p.x/2),roundi(p.z/2))
		grid[Vector3i(cell.x,cell.y,int(root.get_meta("player_id")))]=id
		live[id]={"root":root,"cell":cell,"mask":0,"position":p,"slopes":PackedInt32Array([0,0,0,0,0,0,0,0]),"complete":root.get_meta("status")=="complete"}
	for id in live:
		var entry:Dictionary=live[id]
		var owner:int=entry.root.get_meta("player_id")
		for i in 8:
			var at:Vector2i=entry.cell+DIRS[i]
			# At an L corner, the cardinal join already connects both pieces.
			# Avoid a second diagonal shortcut cutting across that corner.
			if i%2==1:
				var dx:Vector2i=entry.cell+Vector2i(DIRS[i].x,0)
				var dz:Vector2i=entry.cell+Vector2i(0,DIRS[i].y)
				if grid.has(Vector3i(dx.x,dx.y,owner)) or grid.has(Vector3i(dz.x,dz.y,owner)):continue
			if grid.has(Vector3i(at.x,at.y,owner)):
				var neighbor:Node3D=renderer._buildings[grid[Vector3i(at.x,at.y,owner)]]
				var rise:float=neighbor.position.y-entry.position.y
				if absf(rise)<=1.6:
					entry.mask|=1<<i
					entry.slopes[i]=roundi(rise*100)
		var ratio:=float(entry.root.get_meta("current_hp"))/maxf(1,float(entry.root.get_meta("max_hp")))
		entry.state="damaged" if entry.complete and ratio<.45 else "intact"
		entry.progress=1.0 if entry.complete else maxf(.01,ceilf(ratio*20.0)/20.0)
		entry.root.set_meta("wall_mask_v2",entry.mask)
		entry.root.set_meta("wall_state_v2",entry.state)
		entry.root.set_meta("wall_slopes_v3",entry.slopes)
		apply(renderer,entry)
	for id in entries:
		if not live.has(id) and entries[id].complete:
			var old:Dictionary=entries[id]
			var debris:=MeshInstance3D.new()
			debris.mesh=combined(old.mask,"rubble",2,old.slopes)
			debris.material_override=renderer._static_catalog.house_material(0,Color.GRAY)
			debris.position=old.position
			debris.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			renderer.add_child(debris)
			rubble.append({"node":debris,"time":0.0})
	entries=live
	# Rebuilding on any debris clears that decorative remnant.
	for item in rubble.duplicate():
		for root:Node3D in renderer._buildings.values():
			var size:Vector3=root.get_meta("full_size")
			if absf(root.position.x-item.node.position.x)<size.x*.5+.4 and absf(root.position.z-item.node.position.z)<size.z*.5+.4:
				item.node.queue_free();rubble.erase(item);break
	while rubble.size()>128:
		rubble.pop_front().node.queue_free()
func apply(renderer:Node,entry:Dictionary)->void:
	var root:Node3D=entry.root
	var pixels:float=renderer._projected_static_height(root.position,3.2)
	var lod:int=renderer._StaticVisualCatalog.lod_for_pixels(pixels,int(root.get_meta("wall_lod_v2",2)),90,30)
	root.set_meta("wall_lod_v2",lod)
	var body:MeshInstance3D=root.get_node("Body")
	body.scale=Vector3.ONE
	body.mesh=combined(entry.mask,entry.state,lod,entry.slopes,entry.progress)
	var owner:int=root.get_meta("player_id")
	body.material_override=renderer._static_catalog.house_material(owner,renderer.TEAM_COLORS.get(owner,Color.GRAY))
func update(renderer:Node,delta:float)->void:
	for entry in entries.values():apply(renderer,entry)
	for item in rubble.duplicate():
		item.time+=delta*SimulationManager.game_speed_multiplier
		if item.time>45:item.node.queue_free();rubble.erase(item)
func clear()->void:
	for item in rubble:item.node.queue_free()
	rubble.clear();entries.clear()

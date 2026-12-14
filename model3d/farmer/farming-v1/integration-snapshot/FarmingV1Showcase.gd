extends Node3D
var catalog=preload("res://nodes/visuals/UnitVisualCatalog.gd").new()
var clock:=0.0
var capture:=false
func unit(at:Vector3,angle:float,phase:float,moving:bool,lod:int=0,picking:bool=false,stone:bool=false)->void:
	var mm:=MultiMesh.new();mm.transform_format=MultiMesh.TRANSFORM_3D;mm.use_custom_data=true
	mm.use_colors=true
	mm.mesh=catalog.farmer_meshes[lod];mm.instance_count=1
	mm.set_instance_transform(0,Transform3D(Basis(Vector3.UP,angle),at))
	mm.set_instance_custom_data(0,Color(1 if moving else 0,phase,1 if picking else 4,10 if picking else 11))
	mm.set_instance_color(0,Color.WHITE)
	var node:=MultiMeshInstance3D.new();node.multimesh=mm
	node.material_override=catalog.farmer_material(1,Color(.2,.45,.95),lod)
	node.extra_cull_margin=1.2;add_child(node)
func label_at(at:Vector3,text:String)->void:
	var label:=Label3D.new();label.text=text;label.position=at
	label.billboard=BaseMaterial3D.BILLBOARD_ENABLED;label.font_size=40;label.pixel_size=.006
	add_child(label)
func _ready()->void:
	get_window().size=Vector2i(1600,900)
	var ground:=MeshInstance3D.new();var plane:=PlaneMesh.new();plane.size=Vector2(40,40);ground.mesh=plane
	var mat:=StandardMaterial3D.new();mat.albedo_color=Color(.16,.20,.17);ground.material_override=mat;add_child(ground)
	if "--hero" in OS.get_cmdline_user_args():
		unit(Vector3.ZERO,0,0,false,0,true)
		var farm=preload("res://assets/buildings/farm/farm_lod0.glb").instantiate()
		farm.position=Vector3(0,0,1.8);add_child(farm)
		var farm_mat:=ShaderMaterial.new();farm_mat.shader=preload("res://assets/buildings/farm/farm.gdshader")
		catalog._find_mesh(farm).material_override=farm_mat
		$Camera3D.position=Vector3(3,2.7,4.5);$Camera3D.look_at(Vector3(0,.8,.35));$Camera3D.size=2.8
	else:
		_gallery()
	var layer:=CanvasLayer.new();add_child(layer)
	var heading:=Label.new();heading.text="FARMING V1   |   Hoe soil • Carry grain • GPU animation"
	heading.position=Vector2(30,24);heading.add_theme_font_size_override("font_size",28);layer.add_child(heading)
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="):
			capture=true;catalog.set_time(.235)
			await get_tree().process_frame
			await get_tree().process_frame
			await get_tree().process_frame
			await RenderingServer.frame_post_draw
			get_viewport().get_texture().get_image().save_png(arg.substr(10));get_tree().quit()
func _gallery()->void:
	for i in 3:
		unit(Vector3((i-1)*3.8,0,-2.5),[0.0,PI/2,PI][i],0,false,0,true)
		label_at(Vector3((i-1)*3.8,2.15,-2.5),["FRONT","SIDE","BACK"][i])
	for i in 8:
		unit(Vector3((i-3.5)*1.65,0,2),.65,i/8.0,false,0,true)
		label_at(Vector3((i-3.5)*1.65,-.12,2.2),str(i+1))
	for lod in 3:
		unit(Vector3((lod-1)*3,0,5.5),.4,0,true,lod,false,lod==1)
		label_at(Vector3((lod-1)*3,-.1,5.8),"LOD%d" % lod)
	$Camera3D.position=Vector3(0,8,15);$Camera3D.look_at(Vector3(0,.65,0));$Camera3D.size=8.6
func _process(delta:float)->void:
	if not capture:clock+=delta;catalog.set_time(clock)



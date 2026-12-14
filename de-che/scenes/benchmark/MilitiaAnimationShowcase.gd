extends Node3D
## Deterministic visual review of all four GPU clips; no gameplay changes.
func _ready() -> void:
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size=Vector2i(1100,650)
	var catalog = preload("res://nodes/visuals/UnitVisualCatalog.gd").new()
	var meshes: Array[MultiMeshInstance3D] = []
	var materials: Array[ShaderMaterial] = []
	var camera: Camera3D = $Camera3D
	camera.projection=Camera3D.PROJECTION_ORTHOGONAL
	camera.size=7.7
	camera.position=Vector3(2.5,4.0,8.0)
	camera.look_at(Vector3(0,1,0))
	var floor_node := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size=Vector3(11,.08,5)
	floor_node.mesh=box
	floor_node.position.y=-.055
	var ground := StandardMaterial3D.new()
	ground.albedo_color=Color(.20,.25,.21)
	floor_node.material_override=ground
	add_child(floor_node)
	var canvas := CanvasLayer.new()
	add_child(canvas)
	for index in 4:
		var mm := MultiMesh.new()
		mm.transform_format=MultiMesh.TRANSFORM_3D
		mm.use_custom_data=true
		mm.mesh=catalog.militia_meshes[0]
		mm.instance_count=1
		mm.set_instance_transform(0,Transform3D(Basis.IDENTITY,Vector3((index-1.5)*1.65,0,0)))
		mm.set_instance_custom_data(0,[Color(0,0,0,0),Color(1,0,0,0),Color(-1,0,0,0),Color(0,-1,3,0)][index])
		var node := MultiMeshInstance3D.new()
		node.multimesh=mm
		node.extra_cull_margin=1.2
		var material: ShaderMaterial = catalog.militia_material(1,Color(.2,.45,.95),0).duplicate()
		material.next_pass=null
		node.material_override=material
		add_child(node)
		meshes.append(node)
		materials.append(material)
		var label := Label.new()
		label.text=["IDLE","ĐI","CHẠY","ĐÁNH"][index]
		label.add_theme_font_size_override("font_size",24)
		label.position=camera.unproject_position(Vector3((index-1.5)*1.65,0,-.8))+Vector2(-30,20)
		canvas.add_child(label)
	var output := ""
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture-dir="):output=arg.substr(14)
	if output.is_empty():return
	DirAccess.make_dir_recursive_absolute(output)
	for frame in 72:
		for material in materials:material.set_shader_parameter("crowd_time",float(frame)/24.0)
		await get_tree().process_frame
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_png(output.path_join("frame%03d.png" % frame))
	print("MILITIA_SHOWCASE captured 72 frames")
	get_tree().quit()

func _process(_delta: float) -> void:
	# In interactive mode use a regular clock; deterministic capture owns its clock.
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture-dir="):return
	for child in get_children():
		if child is MultiMeshInstance3D:
			child.material_override.set_shader_parameter("crowd_time",Time.get_ticks_msec()/1000.0)

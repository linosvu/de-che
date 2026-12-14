extends Node3D
## Art review in the actual game shader. Run this scene to inspect 8 directions,
## team colors, walk/work poses and all three LODs; no simulation modification.
var _catalog = preload("res://nodes/visuals/UnitVisualCatalog.gd").new()
var _preview_time := 0.0
var _capture := false

func _ready() -> void:
	var walk_review := "--walk-review" in OS.get_cmdline_user_args()
	var hero := "--hero" in OS.get_cmdline_user_args() or walk_review
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="): _capture=true
	DisplayServer.window_set_flag(DisplayServer.WINDOW_FLAG_NO_FOCUS,true)
	get_viewport().set_disable_input(true)
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(40,40) if hero else Vector2(18,12)
	ground.mesh = plane
	var ground_mat := StandardMaterial3D.new()
	ground_mat.albedo_color = Color(0.29,0.34,0.25)
	ground.material_override = ground_mat
	add_child(ground)
	if "--teams" in OS.get_cmdline_user_args():
		await _team_review()
		return
	var teams := [Color(0.2,0.45,0.95),Color(0.9,0.25,0.2),Color(0.25,0.7,0.3)]
	for lod in (1 if hero else 3):
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		mm.use_custom_data = true
		mm.use_colors = true
		mm.mesh = _catalog.farmer_meshes[lod]
		mm.instance_count = 3 if hero else 8
		for i in mm.instance_count:
			mm.set_instance_color(i,Color.WHITE)
			var angle: float = [PI/2,-PI/2,0.0][i] if walk_review else ([0.0,PI,-0.7][i] if hero else i*TAU/8)
			var t := Transform3D(Basis(Vector3.UP,angle),Vector3((i-1)*1.9,0,0) if hero else Vector3((i-3.5)*1.55,0,(lod-1)*3.2))
			mm.set_instance_transform(i,t)
			mm.set_instance_custom_data(i,Color(0.0,i*.13,1 if i==2 else 0,1 if i==2 else 0) if hero else Color(1.0 if i==5 else 0.0,i*.13,1 if i>=6 else 0,1 if i==6 else (2 if i==7 else 0)))
			if walk_review: mm.set_instance_custom_data(i,Color(1.0,0.0,0.0,0.0))
		var mesh_node := MultiMeshInstance3D.new()
		mesh_node.multimesh = mm
		mesh_node.material_override = _catalog.farmer_material(lod,teams[lod],lod)
		mesh_node.extra_cull_margin = 1.1
		add_child(mesh_node)
		var label := Label3D.new()
		label.text = "" if hero else "LOD%d / %d tris" % [lod,int(_catalog.FARMER_DATA.lods[lod].triangles)]
		label.position = Vector3(-7,0.1,(lod-1)*3.2)
		label.rotation_degrees.x = -90
		label.font_size = 48
		add_child(label)
	_catalog.set_time(0.45 if hero else 0.22)
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--time="):_catalog.set_time(float(arg.get_slice("=",1)))
	$Camera3D.size = 4.3 if hero else 15.0
	$Camera3D.position = Vector3(1.3,4.5,9) if hero else Vector3(7,13,16)
	$Camera3D.look_at(Vector3(0,0.6,0))
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	var path := ""
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="):path=arg.substr(10)
	if not path.is_empty():
		get_viewport().get_texture().get_image().save_png(path)
		print("FARMER_SHOWCASE "+path)
		get_tree().quit()

func _process(delta: float) -> void:
	if not _capture:
		_preview_time += delta
		_catalog.set_time(_preview_time)

func _team_review() -> void:
	var colors: Dictionary = preload("res://nodes/WorldRenderer.gd").TEAM_COLORS
	for row in 3:
		for player in range(1,9):
			var lod := 0 if row < 2 else (1 if player <= 4 else 2)
			var mm := MultiMesh.new()
			mm.transform_format = MultiMesh.TRANSFORM_3D
			mm.use_custom_data = true
			mm.use_colors = true
			mm.mesh = _catalog.farmer_meshes[lod]
			mm.instance_count = 1
			mm.set_instance_color(0,Color.WHITE)
			mm.set_instance_transform(0,Transform3D(Basis(Vector3.UP,PI if row == 1 else 0),Vector3((player-4.5)*1.8,0,(row-1)*3.0)))
			mm.set_instance_custom_data(0,Color(0,0.0,0,0))
			var instance := MultiMeshInstance3D.new()
			instance.multimesh = mm
			instance.material_override = _catalog.farmer_material(player,colors[player],lod)
			instance.extra_cull_margin = 1.1
			add_child(instance)
	_catalog.set_time(0.0)
	$Camera3D.size = 10.5
	$Camera3D.position = Vector3(0,12,20)
	$Camera3D.look_at(Vector3(0,0.7,0))
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="):
			get_viewport().get_texture().get_image().save_png(arg.substr(10))
			print("FARMER_TEAM_SHOWCASE "+arg.substr(10))
			get_tree().quit()

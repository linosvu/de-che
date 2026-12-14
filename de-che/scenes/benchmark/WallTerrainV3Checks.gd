extends Node3D
var failed:=false
var checks:=0
func check(ok:bool,message:String)->void:
	checks+=1
	if not ok:failed=true;push_error("WALL_TERRAIN_V3 "+message)
func tick()->void:
	await SimulationManager.tick_completed
	await get_tree().process_frame
func _ready()->void:
	get_tree().create_timer(45,true,false,true).timeout.connect(func():get_tree().quit(2))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	SimulationManager.set_game_speed(2)
	var site:int=preload("res://scenes/benchmark/WallTerrainV3Fixture.cs").new().setup(SimulationManager)
	$Camera3D.position=Vector3(15,19,23);$Camera3D.look_at(Vector3(0,4,3));$Camera3D.projection=Camera3D.PROJECTION_ORTHOGONAL;$Camera3D.size=18
	var ground:=MeshInstance3D.new();var surface:=SurfaceTool.new();surface.begin(Mesh.PRIMITIVE_TRIANGLES)
	for p in [Vector2(-18,-12),Vector2(-18,16),Vector2(18,16),Vector2(-18,-12),Vector2(18,16),Vector2(18,-12)]:
		surface.set_normal(Vector3(-.25,1,0).normalized());surface.add_vertex(Vector3(p.x,3+.25*p.x-.06,p.y))
	ground.mesh=surface.commit();var mat:=StandardMaterial3D.new();mat.albedo_color=Color(.25,.34,.18);mat.cull_mode=BaseMaterial3D.CULL_DISABLED;ground.material_override=mat;add_child(ground)
	await tick();await tick();await tick()
	var walls=$WorldRenderer._walls_v2
	var slopes:=PackedInt32Array([100,0,0,0,0,0,0,0])
	for lod in 3:
		var mesh:Mesh=walls.combined(1,"intact",lod,slopes)
		check(mesh.get_surface_count()==1,"sloped wall keeps one surface")
		var flat:Mesh=walls.combined(1,"intact",lod)
		check(mesh.get_faces().size()==flat.get_faces().size(),"slope adds no triangles")
		var found:=false
		var points:PackedVector3Array=mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
		var normal:PackedVector3Array=mesh.surface_get_arrays(0)[Mesh.ARRAY_NORMAL]
		for i in points.size():
			if absf(points[i].x-1)<.001 and absf(points[i].y-2.99)<.02:found=true
			check(points[i].is_finite() and normal[i].is_finite(),"finite sheared vertices/normals")
		check(found,"arm endpoint rises half neighbouring centre delta")
	var joins:=false
	for root in $WorldRenderer._buildings.values():
		var rise:PackedInt32Array=root.get_meta("wall_slopes_v3",PackedInt32Array())
		if rise.has(100) and int(root.get_meta("wall_mask_v2",0))!=0:joins=true
	check(joins,"height gap above old 0.8 limit now joins")
	for i in 650:
		await tick()
		if SimulationManager.debug_building_hp(site)>=900:break
	check(SimulationManager.debug_building_hp(site)==900,"worker reaches alternate side and finishes hill foundation")
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="):get_viewport().get_texture().get_image().save_png(arg.substr(10))
	print("WALL_TERRAIN_V3_CHECK %s checks=%d" % ["FAIL" if failed else "PASS",checks])
	get_tree().quit(1 if failed else 0)

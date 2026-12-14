extends Node3D
var failed:=false
var checks:=0
func check(ok: bool,message: String)->void:
	checks+=1
	if not ok:
		failed=true
		push_error("EFFECTS_V2 "+message)
func _ready()->void:
	get_tree().create_timer(30,true,false,true).timeout.connect(func():get_tree().quit(2))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	var mill:int=SimulationManager.debug_spawn_building("mill",1,Vector3(-3,0,0))
	var forge:int=SimulationManager.debug_spawn_building("blacksmith",1,Vector3(3,0,0))
	$Camera3D.position=Vector3(7,9,13)
	$Camera3D.look_at(Vector3(0,1,0))
	var plane:=MeshInstance3D.new()
	var mesh:=PlaneMesh.new()
	mesh.size=Vector2(40,40)
	plane.mesh=mesh
	add_child(plane)
	for i in 3: await SimulationManager.tick_completed
	await get_tree().process_frame
	var root:Node3D=$WorldRenderer._buildings[mill]
	var effects=root.get_node("BuildingEffectsV2")
	var smoke=$WorldRenderer._buildings[forge].get_node("BuildingEffectsV2").smoke
	check(smoke.emitting and smoke.amount==12,"chimney smoke emitting")
	check(smoke.position.is_equal_approx(Vector3(-.9,3.03,-1.54)),"chimney placement")
	var angle:float=effects.rotor.rotation.z
	await get_tree().create_timer(.5).timeout
	check(effects.rotor.rotation.z!=angle,"rotor turns")
	SimulationManager.set_game_speed(0)
	await get_tree().process_frame
	angle=effects.rotor.rotation.z
	await get_tree().create_timer(.2).timeout
	check(is_equal_approx(angle,effects.rotor.rotation.z),"pause stops rotor")
	for lod in 3:
		root.set_meta("visual_lod",-1)
		$WorldRenderer._set_palette_building_lod(root,lod)
		var a:Mesh=root.get_node("Body").mesh
		var b:Mesh=effects.rotor.mesh
		var original:Mesh=$WorldRenderer._static_catalog.mill_meshes[lod]
		check(a.get_faces().size()+b.get_faces().size()==original.get_faces().size(),"LOD preserves triangle count")
		check(b.get_faces().size()>0,"rotor exists at every LOD")
		check(is_equal_approx(angle,effects.rotor.rotation.z),"LOD keeps rotation")
		check(effects.rotor.material_override==root.get_node("Body").material_override,"shared owner material")
	var info:Dictionary=$WorldRenderer.get_building_info(mill).duplicate(true)
	info.status="under_construction"
	$WorldRenderer._apply_building(root,info)
	check(not effects.rotor.visible,"unfinished rotor hidden")
	info.status="complete"
	$WorldRenderer._apply_building(root,info)
	check(effects.rotor.visible,"completed rotor visible")
	# Pick a point in the actual rotated sail mesh, not its original orientation.
	var picked:=false
	for vertex in effects.rotor.mesh.get_faces():
		var p:Vector3=effects.rotor.to_global(vertex)
		var hit:Dictionary=$WorldRenderer.pick_at_screen($Camera3D,$Camera3D.unproject_position(p))
		if hit.get("kind")=="building" and int(hit.get("id",-1))==mill:
			picked=true
			break
	check(picked,"rotated rotor remains selectable")
	SimulationManager.set_game_speed(1)
	await get_tree().create_timer(3).timeout
	await RenderingServer.frame_post_draw
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--capture="):get_viewport().get_texture().get_image().save_png(arg.substr(10))
	SimulationManager.initialize_game({"debug_units_per_player":0})
	await get_tree().process_frame
	check($WorldRenderer._buildings.is_empty(),"reset cleans effects")
	print("BUILDING_EFFECTS_V2_CHECK %s checks=%s" % ["FAIL" if failed else "PASS",checks])
	get_tree().quit(1 if failed else 0)

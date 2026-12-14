extends "res://scenes/benchmark/sample2_trial/Sample2Trial.gd"
## Trial only: no catalog, unit definitions or gameplay assets are replaced.
const LODS = [
	preload("res://scenes/benchmark/sample2_lod_trial/sample2_lod0.glb"),
	preload("res://scenes/benchmark/sample2_lod_trial/sample2_lod1.glb"),
	preload("res://scenes/benchmark/sample2_lod_trial/sample2_lod2.glb"),
]
var catalog
var label: Label
var selected := 1

func view_close() -> void:
	camera.position=Vector3(4,5,12)
	camera.look_at(Vector3(0,.8,0))

func _ready() -> void:
	get_window().title="Sample2 LOD TEST ONLY | 1: gần 2: RTS 3: chân | Tab: chọn LOD"
	get_window().size=Vector2i(1440,900)
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_DISABLED
	check_mode="--check" in OS.get_cmdline_user_args()
	var terrain := preload("res://nodes/visuals/TerrainVisual.gd").new()
	terrain.land_size=Vector2(64,64)
	add_child(terrain)
	catalog=preload("res://nodes/visuals/UnitVisualCatalog.gd").new()
	var civilian := MultiMeshInstance3D.new()
	var mm := MultiMesh.new()
	mm.transform_format=MultiMesh.TRANSFORM_3D
	mm.use_custom_data=true
	mm.mesh=catalog.farmer_meshes[0]
	mm.instance_count=1
	mm.set_instance_transform(0,Transform3D(Basis.IDENTITY,Vector3(-4.4,0,0)))
	mm.set_instance_custom_data(0,Color(1,0,0,0))
	civilian.multimesh=mm
	civilian.extra_cull_margin=1.1
	civilian.material_override=catalog.farmer_material(1,Color(.2,.45,.95),0)
	add_child(civilian)
	for index in 4:
		var packed: PackedScene = SAMPLE if index==0 else LODS[index-1]
		var model: Node3D = packed.instantiate()
		model.position=Vector3(-2.2+index*2.2,0,0)
		model.scale=Vector3.ONE*1.75/.9995117
		add_child(model)
		samples.append(model)
		var player := find_type(model,"AnimationPlayer") as AnimationPlayer
		var rig := find_type(model,"Skeleton3D") as Skeleton3D
		check(player!=null and rig!=null,"rig and animation present")
		if player==null or rig==null:continue
		players.append(player)
		rigs.append(rig)
		check(rig.get_bone_count()==65,"65 bones")
		var clip := ""
		for name in player.get_animation_list():
			if name!="RESET":clip=name;break
		check(not clip.is_empty(),"walk present")
		if clip.is_empty():continue
		player.get_animation(clip).loop_mode=Animation.LOOP_LINEAR
		player.play(clip)
		var body := find_type(model,"MeshInstance3D") as MeshInstance3D
		var arrays := body.mesh.surface_get_arrays(0)
		var triangles: int = arrays[Mesh.ARRAY_INDEX].size()/3
		if index>0:check(triangles==[1396,588,290][index-1],"manual triangle budget")
		check(body.mesh.get_surface_count()==1,"one surface")
		print("SAMPLE2_LOD index=%d triangles=%d vertices=%d" % [index,triangles,arrays[Mesh.ARRAY_VERTEX].size()])
	var canvas := CanvasLayer.new()
	add_child(canvas)
	label=Label.new()
	label.position=Vector2(20,18)
	label.add_theme_font_size_override("font_size",21)
	canvas.add_child(label)
	refresh_label()
	view_close()
	if check_mode:await run_lod_checks()

func refresh_label() -> void:
	label.text="THỬ LOD — chưa thay asset chính\nTừ trái: Dân hiện tại | Gốc 2518 | LOD0 1396 | LOD1 588 | LOD2 290\n1: gần   2: RTS   3: cận chân   Tab: đổi mẫu   Space: dừng/tiếp tục\nĐang chọn: "+["Gốc","LOD0","LOD1","LOD2"][selected]

func run_lod_checks() -> void:
	check(players.size()==4,"four native sample instances")
	var originals: Array[Node3D] = samples.duplicate()
	for lod in 3:
		samples=[originals[0],originals[lod+1]]
		capture_suffix="-lod%d" % lod
		await check_feet(players[lod+1],rigs[lod+1])
	samples=originals
	for player in players:player.pause();player.seek(.3,true)
	catalog.set_time(.3)
	view_close()
	for i in 5:await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(ProjectSettings.globalize_path("res://").path_join("../docs/sample2-lods-close.png"))
	camera.position=Vector3(8,16,18)
	camera.look_at(Vector3.ZERO)
	for i in 5:await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(ProjectSettings.globalize_path("res://").path_join("../docs/sample2-lods-rts.png"))
	print("SAMPLE2_LOD_CHECK "+("FAIL" if failed else "PASS"))
	get_tree().quit(1 if failed else 0)

func _process(delta: float) -> void:
	if check_mode or paused:return
	clock+=delta
	if catalog!=null:catalog.set_time(clock)

func _unhandled_key_input(event: InputEvent) -> void:
	if not event.is_pressed() or event.is_echo():return
	if event.is_action_pressed("ui_cancel"):get_tree().quit()
	if event is InputEventKey:
		if event.keycode==KEY_1:view_close()
		if event.keycode==KEY_2:
			camera.position=Vector3(8,16,18)
			camera.look_at(Vector3.ZERO)
		if event.keycode==KEY_3:
			camera.position=samples[selected].position+Vector3(.9,.65,1.8)
			camera.look_at(samples[selected].position+Vector3(0,.26,0))
		if event.keycode==KEY_TAB:
			selected=(selected+1)%4
			refresh_label()
		if event.keycode==KEY_SPACE:
			paused=not paused
			for player in players:
				if paused:player.pause()
				else:player.play()

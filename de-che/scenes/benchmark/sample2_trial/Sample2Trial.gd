extends Node3D
## Isolated asset review. No unit definitions/catalog/renderer are replaced.
const SAMPLE = preload("res://scenes/benchmark/sample2_trial/sample2_trial.glb")
var players: Array[AnimationPlayer] = []
var rigs: Array[Skeleton3D] = []
var samples: Array[Node3D] = []
var clock := 0.0
var paused := false
var check_mode := false
var failed := false
var capture_suffix := ""
@onready var camera: Camera3D = $Camera3D

func find_type(node: Node, kind: String) -> Node:
	if node.is_class(kind): return node
	for child in node.get_children():
		var found := find_type(child,kind)
		if found != null:return found
	return null

func check(ok: bool, message: String) -> void:
	if not ok:
		failed=true
		push_error("SAMPLE2_TRIAL FAIL: "+message)

func view_close() -> void:
	camera.position=Vector3(4,4.5,8)
	camera.look_at(Vector3(0,.8,0))

func view_feet() -> void:
	camera.position=samples[1].position+Vector3(.9,.65,1.8)
	camera.look_at(samples[1].position+Vector3(0,.26,0))

func _ready() -> void:
	get_window().title="Sample2 — TEST ONLY | 1: gần  2: RTS  3: chân  Space: tạm dừng"
	get_window().size=Vector2i(1280,800)
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_DISABLED
	check_mode="--check" in OS.get_cmdline_user_args()
	if "--no-shadows" in OS.get_cmdline_user_args():
		$Sun.shadow_enabled=false
		capture_suffix="-no-shadows"
	var terrain := preload("res://nodes/visuals/TerrainVisual.gd").new()
	terrain.land_size=Vector2(64,64)
	add_child(terrain)
	var catalog = preload("res://nodes/visuals/UnitVisualCatalog.gd").new()
	var civilian := MeshInstance3D.new()
	civilian.mesh=catalog.farmer_meshes[0]
	civilian.material_override=catalog.farmer_material(1,Color(.2,.45,.95),0)
	civilian.position=Vector3(-3,0,0)
	add_child(civilian)
	var militia := MeshInstance3D.new()
	militia.mesh=catalog.militia_meshes[0]
	militia.material_override=catalog.militia_material(1,Color(.2,.45,.95),0)
	militia.position=Vector3(3,0,0)
	add_child(militia)
	for i in 2:
		var model: Node3D = SAMPLE.instantiate()
		model.scale=Vector3.ONE*1.75/.9995117
		model.position=Vector3((i-.5)*1.4,0,0)
		add_child(model)
		samples.append(model)
		var player := find_type(model,"AnimationPlayer") as AnimationPlayer
		var rig := find_type(model,"Skeleton3D") as Skeleton3D
		check(player!=null and rig!=null,"GLB contains rig and animation")
		if player==null or rig==null:continue
		players.append(player)
		rigs.append(rig)
		check(rig.get_bone_count()==65,"65 bones imported")
		var clip := ""
		for name in player.get_animation_list():
			if name!="RESET":clip=name;break
		check(not clip.is_empty(),"walk clip imported")
		if clip.is_empty():continue
		var animation := player.get_animation(clip)
		check(animation.length>2.0 and animation.length<2.5,"walk length retained")
		animation.loop_mode=Animation.LOOP_LINEAR
		player.play(clip)
		if i==0:
			player.seek(0,true)
			player.pause()
		print("SAMPLE2_TRIAL clip=%s duration=%s bones=%s" % [clip,animation.length,rig.get_bone_count()])
	var ui := CanvasLayer.new()
	add_child(ui)
	var label := Label.new()
	label.text="THỬ SAMPLE2 — đã sửa trọng số chân, chưa thay asset chính\nTrái: Dân hiện tại | Giữa: sample2 pose đầu + đi | Phải: Dân quân hiện tại\n1: nhìn gần   2: góc RTS   3: cận chân   Space: dừng/tiếp tục"
	label.position=Vector2(20,18)
	label.add_theme_font_size_override("font_size",20)
	ui.add_child(label)
	view_close()
	if check_mode:await run_checks()

func run_checks() -> void:
	check(players.size()==2,"both sample instances load")
	if players.size()==2:
		var player := players[1]
		var rig := rigs[1]
		player.pause()
		player.seek(.1,true)
		await get_tree().process_frame
		rig.force_update_all_bone_transforms()
		var before: Array[Transform3D] = []
		for b in rig.get_bone_count():before.append(rig.get_bone_global_pose(b))
		player.seek(.7,true)
		await get_tree().process_frame
		rig.force_update_all_bone_transforms()
		var moved := 0
		for b in rig.get_bone_count():
			var pose := rig.get_bone_global_pose(b)
			check(pose.origin.is_finite(),"finite bone positions")
			if not pose.is_equal_approx(before[b]):moved+=1
		check(moved>10,"walk actually moves skeleton")
		print("SAMPLE2_TRIAL moving_bones=%d" % moved)
		await check_feet(player,rig)
	for i in 8:await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(ProjectSettings.globalize_path("res://").path_join("../docs/sample2-trial-close.png"))
	camera.position=Vector3(8,15,14)
	camera.look_at(Vector3.ZERO)
	for i in 8:await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(ProjectSettings.globalize_path("res://").path_join("../docs/sample2-trial-rts.png"))
	print("SAMPLE2_TRIAL "+("FAIL" if failed else "PASS"))
	get_tree().quit(1 if failed else 0)

func check_feet(player: AnimationPlayer, rig: Skeleton3D) -> void:
	var body := find_type(samples[1],"MeshInstance3D") as MeshInstance3D
	check(body!=null and body.skin!=null,"skinned feet mesh available")
	if body==null or body.skin==null:return
	var arrays := body.mesh.surface_get_arrays(0)
	var vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var bones: PackedInt32Array = arrays[Mesh.ARRAY_BONES]
	var weights: PackedFloat32Array = arrays[Mesh.ARRAY_WEIGHTS]
	var indices: PackedInt32Array = arrays[Mesh.ARRAY_INDEX]
	var stride := int(bones.size()/vertices.size())
	var foot_ids: Array[int] = []
	for i in vertices.size():
		if vertices[i].y<.22:foot_ids.append(i)
	var min_ground := INF
	var max_stretch := 1.0
	for frame in 57:
		player.seek(float(frame)/24.0,true)
		await get_tree().process_frame
		rig.force_update_all_bone_transforms()
		var transforms: Array[Transform3D] = []
		for bind in body.skin.get_bind_count():
			var name := body.skin.get_bind_name(bind)
			var bone := rig.find_bone(name) if not name.is_empty() else body.skin.get_bind_bone(bind)
			transforms.append(rig.get_bone_global_pose(bone)*body.skin.get_bind_pose(bind))
		var posed := PackedVector3Array()
		posed.resize(vertices.size())
		for i in foot_ids:
			var point := Vector3.ZERO
			for influence in stride:
				var address := i*stride+influence
				if weights[address]>.00001:point+=(transforms[bones[address]]*vertices[i])*weights[address]
			posed[i]=point
			min_ground=minf(min_ground,(rig.global_transform*point).y)
		for t in range(0,indices.size(),3):
			for edge in 3:
				var a := indices[t+edge]
				var b := indices[t+(edge+1)%3]
				if vertices[a].y>=.22 or vertices[b].y>=.22:continue
				var rest := vertices[a].distance_to(vertices[b])
				if rest>.005:max_stretch=maxf(max_stretch,posed[a].distance_to(posed[b])/rest)
	check(min_ground>-.004,"feet do not penetrate floor beyond 4mm tolerance")
	check(max_stretch<2.0,"no extreme foot stretching")
	print("SAMPLE2_FEET frames=57 min_ground=%s max_stretch=%s" % [min_ground,max_stretch])
	view_feet()
	for frame in [7,21]:
		player.seek(float(frame)/24.0,true)
		await get_tree().process_frame
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_png(ProjectSettings.globalize_path("res://").path_join("../docs/sample2-feet-fixed-%d%s.png" % [frame,capture_suffix]))
	view_close()

func _unhandled_key_input(event: InputEvent) -> void:
	if not event.is_pressed() or event.is_echo():return
	if event.is_action_pressed("ui_cancel"):get_tree().quit()
	if event is InputEventKey:
		if event.keycode==KEY_1:view_close()
		if event.keycode==KEY_2:
			camera.position=Vector3(8,15,14)
			camera.look_at(Vector3.ZERO)
		if event.keycode==KEY_3:view_feet()
		if event.keycode==KEY_SPACE:
			paused=not paused
			for i in range(1,players.size()):
				if paused:players[i].pause()
				else:players[i].play()

extends Node3D

var _failed := false
@onready var renderer = $WorldRenderer

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error("FARMER_CHECK FAIL: " + message)
		_failed = true

func _ticks(count: int) -> void:
	for i in count:
		await SimulationManager.tick_completed

func _ready() -> void:
	if DisplayServer.get_name() == "headless":
		printerr("FARMER_CHECK requires a real renderer; run without --headless")
		get_tree().quit(2)
		return
	get_window().content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	get_window().content_scale_factor = 1.0
	get_window().size = Vector2i(1920,1080)
	await get_tree().process_frame
	await get_tree().process_frame
	var catalog = preload("res://nodes/visuals/UnitVisualCatalog.gd").new()
	var expected := [1510, 640, 450]
	for lod in 3:
		var mesh: Mesh = catalog.farmer_meshes[lod]
		_check(mesh.get_surface_count() == 1, "single surface LOD %d" % lod)
		var arrays := mesh.surface_get_arrays(0)
		var indices: PackedInt32Array = arrays[Mesh.ARRAY_INDEX]
		var vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
		var tags: PackedVector2Array = arrays[Mesh.ARRAY_TEX_UV2]
		var colors: PackedColorArray = arrays[Mesh.ARRAY_COLOR]
		var data: Dictionary = catalog.FARMER_DATA.lods[lod]
		_check(indices.size() / 3 == int(data.triangles) and indices.size()/3 <= expected[lod], "triangle budget LOD %d" % lod)
		_check(tags.size() == vertices.size() and colors.size() == vertices.size(), "vertex channels retained")
		var min_y := INF
		var max_y := -INF
		var front_mask := 0
		var back_mask := 0
		var skin_count := 0
		var animation_image: Image = catalog.FARMER_TEXTURES[lod].get_image()
		_check(animation_image.get_size() == Vector2i(int(data.vat_width),int(data.vat_height)), "VAT size matches mesh")
		var uv: PackedVector2Array = arrays[Mesh.ARRAY_TEX_UV]
		var max_rest_error := 0.0
		for i in vertices.size():
			min_y = minf(min_y, vertices[i].y)
			if uv[i].x >= 0.0: max_y = maxf(max_y, vertices[i].y)
			var column := int(floor(tags[i].x*data.vat_width))
			_check(column >= 0 and column < int(data.vat_width), "VAT column range")
			if column >= 0 and column < int(data.vat_width):
				var p := animation_image.get_pixel(column,0)
				max_rest_error = maxf(max_rest_error,vertices[i].distance_to(Vector3(p.r,p.g,p.b)))
			if tags[i].y > 0.5:
				if vertices[i].z > 0.05: front_mask += 1
				if vertices[i].z < -0.05: back_mask += 1
			else:
				skin_count += 1
		_check(min_y >= -0.001 and min_y < 0.025, "foot pivot LOD %d" % lod)
		_check(max_y >= 1.70 and max_y <= 1.76, "height LOD %d" % lod)
		_check(mesh.shadow_mesh == null, "no stripped shadow mesh: shader needs UV2 in shadow pass")
		_check(front_mask > 0 and back_mask > 0 and skin_count > 0, "team mask front/back separated from body")
		_check(max_rest_error < 0.004, "VAT rest data aligns to imported vertex IDs")
		for clip_name in ["idle","walk","run","chop"]:
			var clip: Dictionary = catalog.FARMER_DATA.clips[clip_name]
			var moved_vertices := 0
			for column in int(data.vat_width):
				var rest := animation_image.get_pixel(column,0)
				var pose := animation_image.get_pixel(column,int(clip.offset+clip.frames/3))
				if Vector3(rest.r,rest.g,rest.b).distance_to(Vector3(pose.r,pose.g,pose.b)) > 0.03: moved_vertices += 1
			_check(moved_vertices > int(data.vat_width)*0.1,"baked clip has real deformation: "+clip_name)
			var mat: ShaderMaterial = catalog.farmer_material(1,renderer.TEAM_COLORS[1],lod)
			_check(mat.get_shader_parameter("animation_texture") == catalog.FARMER_TEXTURES[lod],"material uses correct LOD VAT")
			_check(mat.get_shader_parameter("idle_clip").y > 1,"idle has animation instead of a static rest frame")
			_check(mat.get_shader_parameter("use_albedo") == (lod == 0),"texture at LOD0, palette at distant LODs")
		for player in renderer.TEAM_COLORS:
			var team_mat: ShaderMaterial = catalog.farmer_material(player,renderer.TEAM_COLORS[player],lod)
			_check(team_mat.get_shader_parameter("team_color") == renderer.TEAM_COLORS[player],"correct owner color for player %d LOD %d" % [player,lod])
		var tool_ids := {}
		for tag in uv:
			if tag.x < -0.5: tool_ids[int(round(-tag.x))] = true
		_check(tool_ids.has(3) and tool_ids.has(4) and tool_ids.has(5) and tool_ids.has(7) and tool_ids.has(8) and tool_ids.has(9) and tool_ids.has(10) and tool_ids.has(11) and tool_ids.has(12) and ((tool_ids.has(1) and tool_ids.has(2)) if lod == 0 else (not tool_ids.has(1) and not tool_ids.has(2))),"attachment UV tags do not overlap albedo UVs")
		print("FARMER_ASSET lod=%d triangles=%d gpu_vertices=%d min_y=%f max_y=%f" % [lod, indices.size()/3, vertices.size(), min_y, max_y])
	# Buffer stride, pivot, swap removal and growth must retain instance attributes.
	var buffer = preload("res://nodes/UnitRenderBuffer.cs").new()
	buffer.configure(0.0, true)
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_custom_data = true
	mm.mesh = catalog.farmer_meshes[0]
	mm.instance_count = 8
	buffer.set_target(0,Vector3(2,0,3),0,Vector3.ONE,true)
	buffer.set_visual(0,101,1,2)
	buffer.set_target(1,Vector3(5,0,6),PI/2,Vector3.ONE,true)
	buffer.set_visual(1,102,2,0)
	buffer.render(mm,2,1.0)
	_check(mm.buffer.size() == 128, "16 float stride")
	_check(mm.get_instance_transform(0).origin.is_equal_approx(Vector3(2,0,3)), "no capsule offset on farmer")
	_check(mm.get_instance_custom_data(0).b == 1 and mm.get_instance_custom_data(0).a == 2, "activity/tool packing")
	buffer.begin_tick(2)
	buffer.set_target(0,Vector3(2.08,0,3),0,Vector3.ONE,false)
	buffer.render(mm,2,1.0)
	_check(mm.get_instance_custom_data(0).r > 0.9, "walking from authoritative displacement")
	buffer.set_running(0,true)
	buffer.render(mm,2,1.0)
	_check(mm.get_instance_custom_data(0).r < -0.9,"empty farmer selects run even below old speed threshold")
	buffer.set_running(0,false)
	buffer.render(mm,2,1.0)
	_check(mm.get_instance_custom_data(0).r > 0.9,"loaded farmer switches back to walk")
	buffer.begin_tick(2)
	buffer.render(mm,2,1.0)
	_check(mm.get_instance_custom_data(0).r == 0, "stationary tick stops walking")
	buffer.remove_swap(0,1)
	buffer.render(mm,1,1.0)
	_check(mm.get_instance_custom_data(0).b == 2 and mm.get_instance_transform(0).origin.x == 5, "swap retains pose and animation")
	renderer._ensure_multimesh_capacity(mm,9)
	_check(mm.buffer.size() == mm.instance_count * 16 and mm.get_instance_custom_data(0).b == 2, "growth retains 16-float records")
	SimulationManager.initialize_game({"debug_units_per_player":0})
	var farmer: int = SimulationManager.debug_spawn_unit("villager",1,Vector3.ZERO)
	var soldier: int = SimulationManager.debug_spawn_unit("man_at_arms",1,Vector3(3,0,0))
	await _ticks(3)
	var fb: Dictionary = renderer._batches[renderer._slots[farmer].key]
	var sb: Dictionary = renderer._batches[renderer._slots[soldier].key]
	_check(fb.mm.use_custom_data and not sb.mm.use_custom_data, "farmer only; capsule fallback remains")
	_check(is_zero_approx(fb.mm.get_instance_transform(0).origin.y), "runtime grounding")
	_check(is_equal_approx(sb.mm.get_instance_transform(0).origin.y,0.875*1.12), "soldier capsule offset preserved")
	SimulationManager.submit_command("move",{"player_id":1,"unit_ids":[farmer],"destination":Vector3(4,0,0)})
	await _ticks(5)
	_check(fb.mm.get_instance_custom_data(0).r < 0, "registry stages empty farmer as running")
	var forward: Vector3 = fb.mm.get_instance_transform(0).basis.z
	_check(forward.x > 0.9, "+Z model faces movement +X")
	SimulationManager.submit_command("stop",{"player_id":1,"unit_ids":[farmer]})
	await _ticks(3)
	_check(fb.mm.get_instance_custom_data(0).r == 0, "stop clears motion")
	for distance in [18.0,70.0,140.0]:
		$Camera3D.position = Vector3(0,sin(deg_to_rad(50))*distance,cos(deg_to_rad(50))*distance)
		$Camera3D.look_at(Vector3.ZERO)
		await get_tree().process_frame
		renderer._update_farmer_lod()
		print("FARMER_LOD distance=%s level=%s render_size=%s" % [distance,renderer._farmer_lod,get_viewport().get_texture().get_size()])
		var mat: ShaderMaterial = fb.mmi.material_override
		_check(mat.get_shader_parameter("animation_texture") == catalog.FARMER_TEXTURES[renderer._farmer_lod],"LOD switch changes matching VAT material")
	_check(renderer._farmer_lod == 2,"far zoom selects lowest LOD")
	SimulationManager.set_game_speed(0)
	await get_tree().process_frame
	var clock: float = renderer._crowd_time
	await get_tree().process_frame
	await get_tree().process_frame
	_check(is_equal_approx(clock,renderer._crowd_time),"pause freezes shader clock")
	SimulationManager.set_game_speed(1)
	print("FARMER_CHECK " + ("FAIL" if _failed else "PASS"))
	get_tree().quit(1 if _failed else 0)

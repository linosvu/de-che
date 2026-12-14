extends Node3D
## Isolated preview: the two types share one mesh per LOD and two materials.
const SOURCES = [
	preload("res://assets/resources/minerals/ore_cluster_lod0.glb"),
	preload("res://assets/resources/minerals/ore_cluster_lod1.glb"),
	preload("res://assets/resources/minerals/ore_cluster_lod2.glb"),
]
const STONE = preload("res://assets/resources/minerals/stone.tres")
const GOLD = preload("res://assets/resources/minerals/gold.tres")
var _meshes: Array[Mesh] = []
var _batches: Array[MultiMeshInstance3D] = []
var _lod := 0
var _title: Label

func _find_mesh(node: Node) -> MeshInstance3D:
	if node is MeshInstance3D:
		return node
	for child in node.get_children():
		var found := _find_mesh(child)
		if found != null:
			return found
	return null

func _ready() -> void:
	var validation: Array[Dictionary] = []
	for packed: PackedScene in SOURCES:
		var root := packed.instantiate()
		var instance := _find_mesh(root)
		assert(instance != null)
		var mesh: Mesh = instance.mesh
		assert(mesh.get_surface_count() == 1)
		var arrays := mesh.surface_get_arrays(0)
		var colors: PackedColorArray = arrays[Mesh.ARRAY_COLOR]
		assert(not colors.is_empty())
		var has_rock := false
		var has_ore := false
		for color in colors:
			has_rock = has_rock or color.a < 0.01
			has_ore = has_ore or color.a > 0.99
		assert(has_rock and has_ore)
		validation.append({"vertices": arrays[Mesh.ARRAY_VERTEX].size(), "ore_mask_preserved": true})
		_meshes.append(mesh)
		root.free()
	var uniforms := STONE.shader.get_shader_uniform_list()
	assert(uniforms.any(func(info: Dictionary) -> bool: return info.name == "gold_amount"))
	for index in range(2):
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		mm.mesh = _meshes[0]
		mm.instance_count = 1
		mm.set_instance_transform(0, Transform3D(Basis.IDENTITY, Vector3(-2.3 if index == 0 else 2.3, 0, 0)))
		var batch := MultiMeshInstance3D.new()
		batch.multimesh = mm
		batch.material_override = STONE if index == 0 else GOLD
		add_child(batch)
		_batches.append(batch)
	var world := WorldEnvironment.new()
	world.environment = Environment.new()
	world.environment.background_mode = Environment.BG_COLOR
	world.environment.background_color = Color(0.12,0.13,0.14)
	world.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	world.environment.ambient_light_color = Color(0.8,0.83,0.9)
	world.environment.ambient_light_energy = 0.65
	world.environment.tonemap_mode = Environment.TONE_MAPPER_AGX
	add_child(world)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50,-30,0)
	sun.light_energy = 1.15
	sun.shadow_enabled = true
	add_child(sun)
	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(18,14)
	ground.mesh = plane
	var ground_material := StandardMaterial3D.new()
	ground_material.albedo_color = Color(0.21,0.23,0.18)
	ground_material.roughness = 1.0
	ground.material_override = ground_material
	ground.position.y = -0.015
	add_child(ground)
	var camera := Camera3D.new()
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = 10.5
	camera.position = Vector3(6,7,11)
	add_child(camera)
	camera.look_at(Vector3(0,1,0))
	camera.current = true
	var overlay := CanvasLayer.new()
	add_child(overlay)
	_title = Label.new()
	_title.position = Vector2(24,20)
	_title.add_theme_font_size_override("font_size",22)
	overlay.add_child(_title)
	_set_lod(0)
	print("MINERAL_IMPORT_CHECK ", JSON.stringify({"lods":validation,"shader_uniforms":uniforms.size(),"shared_mesh":true}))
	if "--validate" in OS.get_cmdline_user_args():
		for frame in range(8):
			await get_tree().process_frame
		for argument in OS.get_cmdline_user_args():
			if argument.begins_with("--capture="):
				await RenderingServer.frame_post_draw
				var result := get_viewport().get_texture().get_image().save_png(argument.trim_prefix("--capture="))
				assert(result == OK)
				print("MINERAL_GPU_CAPTURE_OK")
		get_tree().quit()

func _set_lod(level: int) -> void:
	_lod = clampi(level,0,2)
	for batch in _batches:
		batch.multimesh.mesh = _meshes[_lod]
	_title.text = "STONE                         GOLD\nLOD %d  |  Keys 1 / 2 / 3" % _lod

func _unhandled_key_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo:
		match event.keycode:
			KEY_1: _set_lod(0)
			KEY_2: _set_lod(1)
			KEY_3: _set_lod(2)

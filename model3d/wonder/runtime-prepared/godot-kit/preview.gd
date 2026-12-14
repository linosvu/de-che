extends Node3D

const SOURCES = [
	preload("res://assets/buildings/wonder/wonder_lod0.glb"),
	preload("res://assets/buildings/wonder/wonder_lod1.glb"),
	preload("res://assets/buildings/wonder/wonder_lod2.glb"),
]
const SHADER = preload("res://assets/buildings/wonder/wonder.gdshader")
const COUNTS = [2664,2152,812]
var _meshes: Array[Mesh] = []
var _wonder: MeshInstance3D
var _material: ShaderMaterial
var _title: Label
var _lod := 0
var _red := false
var _camera: Camera3D

func _find_mesh(node: Node) -> MeshInstance3D:
	if node is MeshInstance3D: return node
	for child in node.get_children():
		var found := _find_mesh(child)
		if found != null: return found
	return null

func _ready() -> void:
	var checks: Array[Dictionary] = []
	for lod in range(3):
		var root: Node = SOURCES[lod].instantiate()
		var instance := _find_mesh(root)
		assert(instance != null)
		var mesh: Mesh = instance.mesh
		assert(mesh.get_surface_count() == 1)
		var arrays := mesh.surface_get_arrays(0)
		var colors: PackedColorArray = arrays[Mesh.ARRAY_COLOR]
		var indices: PackedInt32Array = arrays[Mesh.ARRAY_INDEX]
		var team := false
		var fixed_color := false
		for color in colors:
			team = team or color.a > .99
			fixed_color = fixed_color or color.a < .01
		assert(team and fixed_color and indices.size()/3 == COUNTS[lod])
		checks.append({"lod":lod,"triangles":indices.size()/3,"vertices":arrays[Mesh.ARRAY_VERTEX].size(),"team_mask":true})
		_meshes.append(mesh)
		root.free()
	_material = ShaderMaterial.new()
	_material.shader = SHADER
	_material.set_shader_parameter("team_color",Color(.15,.38,.85))
	_wonder = MeshInstance3D.new()
	_wonder.mesh = _meshes[0]
	_wonder.material_override = _material
	add_child(_wonder)
	var world := WorldEnvironment.new()
	world.environment = Environment.new()
	world.environment.background_mode = Environment.BG_COLOR
	world.environment.background_color = Color(.10,.12,.15)
	world.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	world.environment.ambient_light_color = Color(.85,.86,.9)
	world.environment.ambient_light_energy = .65
	world.environment.tonemap_mode = Environment.TONE_MAPPER_AGX
	add_child(world)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-45,-35,0)
	sun.light_energy = 1.2
	sun.shadow_enabled = true
	add_child(sun)
	var floor_mesh := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(25,25)
	floor_mesh.mesh = plane
	floor_mesh.position.y = -.02
	var floor_mat := StandardMaterial3D.new()
	floor_mat.albedo_color = Color(.24,.27,.18)
	floor_mat.roughness = 1
	floor_mesh.material_override = floor_mat
	add_child(floor_mesh)
	_camera = Camera3D.new()
	_camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	_camera.size = 15.0
	_camera.position = Vector3(13,13,19)
	add_child(_camera)
	_camera.look_at(Vector3(0,4.1,0))
	_camera.current = true
	var layer := CanvasLayer.new()
	add_child(layer)
	_title = Label.new()
	_title.position = Vector2(22,20)
	_title.add_theme_font_size_override("font_size",20)
	layer.add_child(_title)
	_update_title()
	assert(SHADER.get_shader_uniform_list().any(func(info: Dictionary) -> bool: return info.name == "team_color"))
	print("WONDER_IMPORT_CHECK ",JSON.stringify(checks))
	if "--validate" in OS.get_cmdline_user_args():
		for frame in range(8): await get_tree().process_frame
		for argument in OS.get_cmdline_user_args():
			if argument.begins_with("--capture-dir="):
				var folder := argument.trim_prefix("--capture-dir=")
				for lod in range(3):
					_lod = lod
					_wonder.mesh = _meshes[lod]
					_update_title()
					await get_tree().process_frame
					await RenderingServer.frame_post_draw
					assert(get_viewport().get_texture().get_image().save_png(folder.path_join("wonder_godot_lod%d.png" % lod)) == OK)
				_material.set_shader_parameter("team_color",Color(.82,.12,.07))
				_wonder.mesh = _meshes[0]
				_lod = 0
				_red = true
				_update_title()
				await get_tree().process_frame
				await RenderingServer.frame_post_draw
				assert(get_viewport().get_texture().get_image().save_png(folder.path_join("wonder_godot_team_red.png")) == OK)
				print("WONDER_GPU_CAPTURES_OK")
		get_tree().quit()

func _update_title() -> void:
	_title.text = "WONDER | LOD %d | %d triangles\n1 / 2 / 3: LOD     T: team color" % [_lod,COUNTS[_lod]]

func _unhandled_key_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo:
		match event.keycode:
			KEY_1: _lod = 0
			KEY_2: _lod = 1
			KEY_3: _lod = 2
			KEY_T:
				_red = not _red
				_material.set_shader_parameter("team_color",Color(.82,.12,.07) if _red else Color(.15,.38,.85))
		_wonder.mesh = _meshes[_lod]
		_update_title()

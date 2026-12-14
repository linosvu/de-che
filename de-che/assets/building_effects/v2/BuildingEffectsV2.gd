extends Node3D
## Version 2: actual rotor geometry, shared LOD splits and a small smoke emitter.
const HUB := Vector3(0,2.05,.83)
static var splits: Dictionary = {}
var kind := ""
var rotor: MeshInstance3D
var smoke: CPUParticles3D
var active := false

static func split_mesh(mesh: Mesh) -> Array:
	if splits.has(mesh): return splits[mesh]
	var tools := [SurfaceTool.new(),SurfaceTool.new()]
	for tool in tools: tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	var a := mesh.surface_get_arrays(0)
	var vertices: PackedVector3Array = a[Mesh.ARRAY_VERTEX]
	var indices: PackedInt32Array = a[Mesh.ARRAY_INDEX]
	for face in range(0,indices.size(),3):
		var moving := true
		for j in 3:
			var p := vertices[indices[face+j]]
			moving = moving and p.z>.75 and p.y>.25
		var tool: SurfaceTool = tools[1 if moving else 0]
		for j in 3:
			var i := indices[face+j]
			tool.set_normal(a[Mesh.ARRAY_NORMAL][i])
			tool.set_color(a[Mesh.ARRAY_COLOR][i])
			tool.add_vertex(vertices[i]-(HUB if moving else Vector3.ZERO))
	var result := []
	for tool in tools:
		tool.index()
		result.append(tool.commit())
	splits[mesh] = result
	return result

func configure(building_kind: String) -> void:
	kind=building_kind
	if kind=="mill":
		rotor=MeshInstance3D.new()
		rotor.name="RotorV2"
		rotor.position=HUB
		add_child(rotor)
	else:
		smoke=CPUParticles3D.new()
		smoke.name="ChimneySmokeV2"
		smoke.position=Vector3(-.9,3.03,-1.54)
		smoke.amount=12
		smoke.lifetime=3.5
		smoke.preprocess=0
		smoke.direction=Vector3.UP
		smoke.spread=12
		smoke.gravity=Vector3(.04,.06,0)
		smoke.initial_velocity_min=.45
		smoke.initial_velocity_max=.7
		smoke.scale_amount_min=.45
		smoke.scale_amount_max=.8
		var curve:=Curve.new()
		curve.add_point(Vector2(0,.25))
		curve.add_point(Vector2(1,1.6))
		smoke.scale_amount_curve=curve
		var gradient:=Gradient.new()
		gradient.set_color(0,Color(.32,.34,.36,.0))
		gradient.add_point(.15,Color(.37,.39,.4,.38))
		gradient.set_color(1,Color(.48,.5,.52,0))
		smoke.color_ramp=gradient
		var quad:=QuadMesh.new()
		quad.size=Vector2.ONE
		smoke.mesh=quad
		var material:=ShaderMaterial.new()
		material.shader=preload("res://assets/building_effects/v2/smoke_v2.gdshader")
		smoke.material_override=material
		smoke.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		smoke.visibility_aabb=AABB(Vector3(-3,0,-3),Vector3(6,7,6))
		add_child(smoke)

func apply(body: MeshInstance3D, source: Mesh, completed: bool) -> void:
	active=completed
	if rotor!=null:
		var parts:=split_mesh(source)
		body.mesh=parts[0]
		rotor.mesh=parts[1]
		rotor.material_override=body.material_override
		rotor.visible=completed
		# Construction uses the intact static version until complete.
		if not completed: body.mesh=source
	if smoke!=null:
		smoke.emitting=completed
		if not completed: smoke.restart()

func _process(delta: float) -> void:
	var speed: float=SimulationManager.game_speed_multiplier
	if rotor!=null and active:
		rotor.rotation.z=fposmod(rotor.rotation.z+delta*speed*.55,TAU)
	if smoke!=null:
		smoke.speed_scale=speed
		var camera:=get_viewport().get_camera_3d()
		var near:=camera!=null and camera.global_position.distance_to(global_position)<100
		smoke.visible=active and near
		smoke.emitting=active and near

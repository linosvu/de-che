extends Node

const Buffer = preload("res://nodes/UnitRenderBuffer.cs")
var _failed := false

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error("RENDER_CHECK FAIL: " + message)
		_failed = true

func _ready() -> void:
	if DisplayServer.get_name() == "headless":
		printerr("RENDER_CHECK requires a rendering device; dummy MultiMesh does not retain buffer data")
		get_tree().quit(2)
		return
	var buffer = Buffer.new()
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = CapsuleMesh.new()
	mm.instance_count = 8
	mm.visible_instance_count = 2
	var scale := Vector3(2, 3, 4)
	var start := Vector3(-3, 2, 7)
	var finish := Vector3(9, 4, -5)
	var facing := 1.1
	buffer.set_target(0, start, facing, scale, true)
	buffer.set_target(1, Vector3(1, 0, 2), 0.0, Vector3.ONE, true)
	buffer.render(mm, 2, 1.0)
	var expected := Transform3D(Basis.from_euler(Vector3(0, facing, 0)).scaled(scale), start + Vector3(0, 0.875 * scale.y, 0))
	_check(mm.get_instance_transform(0).is_equal_approx(expected), "matrix order, facing and nonuniform scale")
	buffer.begin_tick(2)
	buffer.set_target(0, finish, facing, scale, false)
	buffer.render(mm, 2, 0.25)
	expected.origin = start.lerp(finish, 0.25) + Vector3(0, 0.875 * scale.y, 0)
	_check(mm.get_instance_transform(0).is_equal_approx(expected), "snapshot interpolation")
	buffer.remove_swap(0, 1)
	mm.visible_instance_count = 1
	buffer.render(mm, 1, 1.0)
	_check(mm.get_instance_transform(0).origin.is_equal_approx(Vector3(1, 0.875, 2)), "swap removal")
	mm.instance_count = 16
	mm.visible_instance_count = 1
	buffer.render(mm, 1, 1.0)
	_check(mm.get_instance_transform(0).origin.is_equal_approx(Vector3(1, 0.875, 2)), "capacity growth preserves live slots")
	var renderer = preload("res://nodes/WorldRenderer.gd").new()
	var resource_mm := MultiMesh.new()
	resource_mm.transform_format = MultiMesh.TRANSFORM_3D
	resource_mm.mesh = SphereMesh.new()
	resource_mm.instance_count = 2
	resource_mm.visible_instance_count = 1
	var resource_transform := Transform3D(Basis.IDENTITY.scaled(Vector3(2, 3, 4)), Vector3(7, 8, 9))
	resource_mm.set_instance_transform(0, resource_transform)
	renderer._ensure_multimesh_capacity(resource_mm, 17)
	_check(resource_mm.get_instance_transform(0).is_equal_approx(resource_transform), "resource capacity growth preserves transforms")
	renderer.free()
	var minimap = preload("res://ui/hud/MinimapDisplay.gd").new()
	minimap.size = Vector2(200, 200)
	var rig := Node3D.new()
	minimap._rig = rig
	for yaw in [0.0, 0.7, 1.57, 3.14]:
		rig.rotation.y = yaw
		var world := Vector3(10, 0, -20)
		var local: Vector2 = minimap._world_to_map(world)
		_check(minimap._map_to_world(local).is_equal_approx(world), "minimap projection roundtrip yaw=%s" % yaw)
		var axes: Array = minimap._screen_axes()
		var right: Vector2 = axes[0]
		var up: Vector2 = axes[1]
		var ratio: float = minimap._scale() * minimap._half() * 2.0 / 512.0
		var x_axis := Vector2(right.x, -up.x) * ratio
		var y_axis := Vector2(right.y, -up.y) * ratio
		var transform := Transform2D(x_axis, y_axis, minimap._center() - (x_axis + y_axis) * 256.0)
		var pixel: Vector2 = Vector2.ONE * 256.0 + Vector2(world.x, world.z) * (512.0 / (minimap._half() * 2.0))
		_check((transform * pixel).is_equal_approx(local), "cached resource texture alignment yaw=%s" % yaw)
	rig.free()
	minimap.free()
	print("RENDER_CHECK " + ("FAIL" if _failed else "PASS"))
	get_tree().quit(1 if _failed else 0)

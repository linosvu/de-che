extends Node3D
## Một sân trống để quan sát model bằng các điều khiển trong trận.

func _ready() -> void:
	HubFlow.apply_render_quality()
	_apply_scene_quality()
	HubFlow.render_quality_changed.connect(_apply_scene_quality)
	SimulationManager.initialize_game({"debug_units_per_player": 0})
	SimulationManager.debug_set_stockpile(1, 0, 0, 0, 0)
	SimulationManager.debug_spawn_resource("wood", Vector3(2, 0, 0), 10000, 1.0, 1.0)
	SimulationManager.debug_spawn_unit("villager", 1, Vector3(-2, 0, 0))
	$CameraRig.teleport_to(Vector3.ZERO)
	$CameraRig._distance = 22.0
	$CameraRig._target_distance = 22.0
	$CameraRig._apply_camera_transform()

func _apply_scene_quality() -> void:
	$Sun.shadow_enabled = HubFlow.quality > 0
	$Sun.directional_shadow_max_distance = 70.0 if HubFlow.quality == 1 else 100.0

func _input(event: InputEvent) -> void:
	if not (event is InputEventKey and event.pressed and not event.echo):
		return
	if event.keycode == KEY_R:
		get_viewport().set_input_as_handled()
		get_tree().reload_current_scene()
	elif event.keycode in [KEY_0, KEY_1, KEY_2, KEY_3]:
		var level: int = -1 if event.keycode == KEY_0 else event.keycode - KEY_1
		$WorldRenderer.model_lod_override = level
		$WorldRenderer._update_farmer_lod()
		$WorldRenderer._update_static_lods()
		$Controls/Label.text = "LOD: %s  |  1–3: chọn LOD  |  0: tự động  |  R: đặt lại" % ("tự động" if level < 0 else str(level))
		get_viewport().set_input_as_handled()

extends RefCounted

static func present(host: Node, result: Dictionary) -> void:
	if host.get_node_or_null("MatchResultLayer") != null:
		return
	var layer := CanvasLayer.new()
	layer.name = "MatchResultLayer"
	layer.layer = 30
	host.add_child(layer)

	var host_ui := Control.new()
	layer.add_child(host_ui)
	preload("res://ui/menus/MenuLayout.gd").fill(host_ui)

	var dim := ColorRect.new()
	dim.color = Color(0, 0, 0, 0.55)
	dim.mouse_filter = Control.MOUSE_FILTER_STOP
	host_ui.add_child(dim)
	preload("res://ui/menus/MenuLayout.gd").fill(dim)

	var panel := PanelContainer.new()
	preload("res://ui/menus/MenuLayout.gd").mount_centered(host_ui, panel, Vector2(420, 0))

	var box := VBoxContainer.new()
	box.alignment = BoxContainer.ALIGNMENT_CENTER
	box.add_theme_constant_override("separation", 12)
	panel.add_child(box)

	var winner := int(result.get("winner_id", 0))
	var local_id: int = SimulationManager.local_player_id
	var title := Label.new()
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_font_size_override("font_size", 36)
	title.pivot_offset = Vector2(180, 24)
	title.scale = Vector2.ZERO
	if winner == 0:
		title.text = LocaleService.t("result.draw")
		title.add_theme_color_override("font_color", Color(0.95, 0.92, 0.84))
	elif winner == local_id:
		title.text = LocaleService.t("result.win")
		title.add_theme_color_override("font_color", Color(0.93, 0.82, 0.45))
	else:
		title.text = LocaleService.t("result.lose")
		title.add_theme_color_override("font_color", Color(0.85, 0.28, 0.22))
	box.add_child(title)
	var pop := host.create_tween()
	pop.tween_property(title, "scale", Vector2.ONE, 0.5)

	var detail := Label.new()
	detail.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	detail.modulate.a = 0.0
	var total := int(round(int(result.get("duration_ticks", 0)) * 0.05))
	var who := LocaleService.t("result.draw_detail") if winner == 0 else LocaleService.tf("result.winner_detail", [winner])
	detail.text = LocaleService.tf("result.time", [who, int(total / 60.0), total % 60])
	box.add_child(detail)
	pop.tween_property(detail, "modulate:a", 1.0, 0.3)

	var again := Button.new()
	again.text = LocaleService.t("result.replay")
	again.pressed.connect(func() -> void: host.get_tree().reload_current_scene())
	box.add_child(again)

	var hub := Button.new()
	hub.text = LocaleService.t("result.to_hub")
	hub.pressed.connect(func() -> void:
		SimulationManager.set_game_speed(0.0)
		HubFlow.blocks_play_input = false
		host.get_tree().change_scene_to_file("res://scenes/Hub.tscn"))
	box.add_child(hub)

	var leave := Button.new()
	leave.text = LocaleService.t("result.quit")
	leave.pressed.connect(func() -> void: host.get_tree().quit())
	box.add_child(leave)

	var catcher := _KeySink.new()
	catcher.set_anchors_preset(Control.PRESET_FULL_RECT)
	catcher.mouse_filter = Control.MOUSE_FILTER_IGNORE
	layer.add_child(catcher)


class _KeySink extends Control:
	func _unhandled_input(event: InputEvent) -> void:
		if event is InputEventKey:
			get_viewport().set_input_as_handled()


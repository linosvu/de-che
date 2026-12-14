extends Node
## Run headless: Godot --headless --path de-che res://scenes/benchmark/HudLayoutChecks.tscn

class BuildingSource extends Node:
	var info: Dictionary = {}
	func get_building_info(_id: int) -> Dictionary:
		return info

var _failed := false
var _checks := 0
var _hud
var _viewport: SubViewport
var _baseline: Array[Rect2] = []

func _check(ok: bool, message: String) -> void:
	_checks += 1
	if not ok:
		_failed = true
		push_error("HUD_LAYOUT_CHECK FAIL: " + message)

func _settle() -> void:
	for i in 8:
		await get_tree().process_frame

func _rects() -> Array[Rect2]:
	return [_hud._actions.get_parent().get_global_rect(), _hud._actions.get_global_rect(),
		_hud._selection.get_global_rect(), _hud._minimap.get_global_rect()]

func _stable(state: String) -> void:
	await _settle()
	var current := _rects()
	for i in current.size():
		_check(current[i].is_equal_approx(_baseline[i]), "%s: control %d stays in place (%s -> %s)" % [state, i, _baseline[i], current[i]])
	var viewport := Rect2(Vector2.ZERO, Vector2(_viewport.size))
	_check(viewport.encloses(current[0]), state + ": bottom strip stays inside viewport")
	_check(current[1].end.x <= current[2].position.x and current[2].end.x <= current[3].position.x,
		state + ": controls do not overlap")

func _capture(tag: String, resolution: Vector2i, locale_id: String) -> void:
	if not "--capture-hud" in OS.get_cmdline_user_args() or resolution != Vector2i(1280, 720) or locale_id != "vi":
		return
	await RenderingServer.frame_post_draw
	var path := ProjectSettings.globalize_path("res://../docs/hud-layout-%s.png" % tag)
	_check(_viewport.get_texture().get_image().save_png(path) == OK, "save HUD snapshot " + tag)

func _ready() -> void:
	Engine.max_fps = 0
	_viewport = SubViewport.new()
	_viewport.size = Vector2i(1280, 720)
	_viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	add_child(_viewport)
	_hud = preload("res://ui/hud/HUDLayer.gd").new()
	_viewport.add_child(_hud)
	_hud.setup(null, null, null)
	var panel = _hud._selection
	var actions = _hud._actions
	var source := BuildingSource.new()
	add_child(source)
	var worker := {"unit_id": 1, "unit_type": "villager", "player_id": 1, "current_hp": 25,
		"max_hp": 25, "behavior": "gathering", "damage": 3, "armor": 0, "attack_range": 1.0,
		"speed": 4.0, "carried_amount": 0, "carried_resource_type": "food"}
	for resolution in [Vector2i(800, 600), Vector2i(1280, 720), Vector2i(1920, 1080)]:
		_viewport.size = resolution
		for locale_id in ["vi", "en"]:
			LocaleService.set_locale(locale_id)
			panel.clear_view()
			actions.bind(null, null)
			for child in actions._grid.get_children():
				actions._grid.remove_child(child)
				child.queue_free()
			await _settle()
			_baseline = _rects()
			var context := "%s/%s" % [resolution, locale_id]
			for amount in [0, 10, 0, 9999, 0]:
				worker.carried_amount = amount
				panel.show_unit(worker)
				await _stable(context + ": carry %d" % amount)
				if amount == 10:
					await _capture("carry", resolution, locale_id)
			var carrying_lines: int = panel._detail.get_line_count()
			worker.carried_amount = 10
			panel.show_unit(worker)
			await _settle()
			_check(panel._detail.get_line_count() == carrying_lines, context + ": worker carry line reserves its height")
			var long_name: Dictionary = worker.duplicate()
			long_name.unit_type = "A very long custom unit name that must not widen the control panel"
			panel.show_unit(long_name)
			await _stable(context + ": long unit name")
			for i in 18:
				actions._add("A very long command caption %d" % i, "S", func() -> void: pass)
			await _stable(context + ": 18 commands with long captions")
			actions._scroll.ensure_control_visible(actions._grid.get_child(17))
			await _settle()
			_check(actions._scroll.get_global_rect().encloses(actions._grid.get_child(17).get_global_rect()),
				context + ": last command is reachable by scrolling")
			var building := {"building_id": 10, "building_type": "siege_workshop", "player_id": 1,
				"current_hp": 9999, "max_hp": 10000, "status": "under_construction"}
			for builders in [0, 1, 40, 0]:
				building.builder_count = builders
				panel.show_building(building)
				await _stable(context + ": builders %d" % builders)
			building.status = "complete"
			for queue_size in [0, 1, 10, 0]:
				var queue: Array = []
				for i in queue_size:
					queue.append("heavy_cavalry_archer" if i % 2 else "villager")
				building.construction_queue = queue
				building.active_research = "plate_barding"
				building.research_progress = 0.99
				panel.show_building(building)
				await _stable(context + ": research and queue %d" % queue_size)
				if queue_size == 10:
					panel._scroll.ensure_control_visible(panel._queue)
					panel._queue.ensure_control_visible(panel._queue._slots[9])
					await _settle()
					_check(panel._scroll.get_global_rect().encloses(panel._queue.get_global_rect()), context + ": production row is reachable")
					_check(panel._queue.get_global_rect().encloses(panel._queue._slots[9].get_global_rect()), context + ": tenth slot is reachable")
					_check(panel._queue._slots[9].size.is_equal_approx(Vector2(40, 40)), context + ": localized queue slots keep their size")
					await _capture("queue", resolution, locale_id)
			var units: Array = []
			for kind in ["villager", "militiaman", "spearman", "archer", "skirmisher", "knight", "monk",
				"heavy_cavalry_archer", "scout_cavalry", "battering_ram", "mangonel", "trebuchet"]:
				var unit: Dictionary = worker.duplicate()
				unit.unit_type = kind
				unit.unit_id = units.size() + 1
				units.append(unit)
			panel.show_units(units)
			await _stable(context + ": mixed selection")
			var last_group: Control = panel._multi.get_child(panel._multi.get_child_count() - 1)
			panel._scroll.ensure_control_visible(last_group)
			await _settle()
			_check(panel._scroll.get_global_rect().encloses(last_group.get_global_rect()), context + ": last selected group is reachable")
			await _capture("groups", resolution, locale_id)
			panel.show_resource({"type": "food", "amount": 999999})
			await _stable(context + ": resource")
			_check(panel._scroll.scroll_vertical == 0, context + ": new inspected entity starts at the top")
			panel.clear_view()
			await _stable(context + ": deselect")
			_check(not panel._multi.visible, context + ": deselect hides group controls")
			# refresh() must detach old controls immediately, before the deferred free.
			source.info = {"building_type": "market", "status": "complete"}
			actions.bind(self, source)
			actions.set_selected_building(10)
			actions._stamp = ""
			actions.refresh()
			_check(actions._grid.get_child_count() == 6, context + ": refresh replaces old controls in the same frame")
			await _stable(context + ": market commands")
	print("HUD_LAYOUT_CHECK %s checks=%d" % ["FAIL" if _failed else "PASS", _checks])
	get_tree().quit(1 if _failed else 0)

extends VBoxContainer
## Cảnh báo góc phải trên (dưới ResourceBar). Tối đa 5 dòng, mỗi dòng 5 giây; click nhảy camera.

signal jump_requested(world: Vector3, entity_id: int)

const MAX_VISIBLE := 5
const LIFE_SECONDS := 5.0
const LOW_RESOURCE_COOLDOWN := 30.0
const LOW_RESOURCE_THRESHOLD := 100
const PATH_BLOCKED_COOLDOWN := 4.0
## Cùng một nhà/unit bị đánh: báo lần đầu + nhắc lại sau khoảng này (không spam mỗi phát).
const UNDER_ATTACK_COOLDOWN := 8.0

var _rig: Node3D
var _low_resource_cooldowns: Dictionary = {} # resource_key -> seconds left
var _path_blocked_cooldown := 0.0
var _under_attack_cooldowns: Dictionary = {} # entity_id -> seconds left
var _jumpable: Array[Dictionary] = []


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_theme_constant_override("separation", 4)
	anchor_left = 1.0
	anchor_right = 1.0
	anchor_top = 0.0
	anchor_bottom = 0.0
	offset_left = -280
	offset_right = -8
	offset_top = 78
	offset_bottom = 280
	alignment = BoxContainer.ALIGNMENT_BEGIN


func bind(rig: Node3D) -> void:
	_rig = rig


func _process(delta: float) -> void:
	var now := Time.get_ticks_msec()
	for row in get_children():
		if now >= int(row.get_meta("expires_at", now + 1)):
			remove_child(row)
			row.queue_free()
	if _path_blocked_cooldown > 0.0:
		_path_blocked_cooldown = maxf(0.0, _path_blocked_cooldown - delta)
	for key in _low_resource_cooldowns.keys():
		var left: float = float(_low_resource_cooldowns[key]) - delta
		if left <= 0.0:
			_low_resource_cooldowns.erase(key)
		else:
			_low_resource_cooldowns[key] = left
	for entity_id in _under_attack_cooldowns.keys():
		var remain: float = float(_under_attack_cooldowns[entity_id]) - delta
		if remain <= 0.0:
			_under_attack_cooldowns.erase(entity_id)
		else:
			_under_attack_cooldowns[entity_id] = remain


func process_alerts(alerts: Array) -> void:
	var local: int = SimulationManager.local_player_id
	for alert in alerts:
		if not (alert is Dictionary):
			continue
		var kind := str(alert.get("type", ""))
		var owner := int(alert.get("player_id", -1))
		if owner >= 0 and owner != local and kind != "error":
			continue
		if kind == "path_blocked":
			if _path_blocked_cooldown > 0.0:
				continue
			_path_blocked_cooldown = PATH_BLOCKED_COOLDOWN
		var message := _message_for(alert)
		if message == "":
			continue
		var world: Vector3 = alert.get("world_position", Vector3.ZERO)
		var entity_id := int(alert.get("entity_id", -1))
		if kind == "unit_under_attack" and not _is_destroy_alert(message):
			# Vẫn cập nhật điểm nhảy Space; chỉ chặn toast/SFX trùng trong cooldown.
			if entity_id >= 0 and _under_attack_cooldowns.has(entity_id):
				_enqueue_jump(world, entity_id)
				continue
			if entity_id >= 0:
				_under_attack_cooldowns[entity_id] = UNDER_ATTACK_COOLDOWN
		_push(kind, message, world, entity_id)


func check_stockpile(food: int, wood: int, gold: int, stone: int) -> void:
	_maybe_low("food", food, "hud.alert.low_food")
	_maybe_low("wood", wood, "hud.alert.low_wood")
	_maybe_low("gold", gold, "hud.alert.low_gold")
	_maybe_low("stone", stone, "hud.alert.low_stone")


func jump_next() -> bool:
	while not _jumpable.is_empty():
		var entry: Dictionary = _jumpable.pop_front()
		var pos: Vector3 = entry.get("world_position", Vector3.ZERO)
		if pos == Vector3.ZERO:
			continue
		jump_requested.emit(pos, int(entry.get("entity_id", -1)))
		return true
	return false


func _maybe_low(key: String, amount: int, locale_key: String) -> void:
	if amount >= LOW_RESOURCE_THRESHOLD:
		return
	if _low_resource_cooldowns.has(key):
		return
	_low_resource_cooldowns[key] = LOW_RESOURCE_COOLDOWN
	_push("low_resource", LocaleService.t(locale_key), Vector3.ZERO, -1)


func _is_destroy_alert(message: String) -> bool:
	return message.contains("bị phá") or message.contains("tiêu diệt") \
		or message.to_lower().contains("destroyed") or message.to_lower().contains("killed")


func _enqueue_jump(world: Vector3, entity_id: int) -> void:
	if world == Vector3.ZERO:
		return
	var payload := {"world_position": world, "entity_id": entity_id}
	for i in _jumpable.size():
		if int(_jumpable[i].get("entity_id", -1)) == entity_id:
			_jumpable[i] = payload
			return
	_jumpable.append(payload)
	while _jumpable.size() > 8:
		_jumpable.pop_front()


func _push(kind: String, message: String, world: Vector3, entity_id: int) -> void:
	while get_child_count() >= MAX_VISIBLE:
		var oldest := get_child(0)
		remove_child(oldest)
		oldest.queue_free()
	var row := Button.new()
	row.text = message
	row.alignment = HORIZONTAL_ALIGNMENT_LEFT
	row.custom_minimum_size = Vector2(250, 22)
	row.add_theme_font_size_override("font_size", 12)
	row.add_theme_color_override("font_color", _color(kind))
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.06, 0.07, 0.06, 0.9)
	style.content_margin_left = 10
	style.content_margin_right = 10
	style.content_margin_top = 4
	style.content_margin_bottom = 4
	style.border_color = _color(kind)
	style.set_border_width_all(1)
	row.add_theme_stylebox_override("normal", style)
	row.add_theme_stylebox_override("hover", style)
	row.add_theme_stylebox_override("pressed", style)
	row.mouse_filter = Control.MOUSE_FILTER_STOP
	if world != Vector3.ZERO:
		_enqueue_jump(world, entity_id)
		row.pressed.connect(func() -> void:
			jump_requested.emit(world, entity_id))
	add_child(row)
	_play_cue(kind)
	row.set_meta("expires_at", Time.get_ticks_msec() + int(LIFE_SECONDS * 1000))


func _message_for(alert: Dictionary) -> String:
	var kind := str(alert.get("type", ""))
	var raw := str(alert.get("message", "")).strip_edges()
	match kind:
		"unit_under_attack":
			return raw if raw != "" else LocaleService.t("hud.alert.under_attack")
		"production_complete":
			return raw if raw != "" else LocaleService.t("hud.alert.production")
		"research_complete":
			return raw if raw != "" else LocaleService.t("hud.alert.research")
		"age_advance_complete":
			return raw if raw != "" else LocaleService.t("hud.alert.age")
		"path_blocked":
			return raw if raw != "" else LocaleService.t("hud.alert.path_blocked")
		"building_exit_blocked":
			return raw if raw != "" else LocaleService.t("hud.alert.exit_blocked")
		"error":
			return raw
		"low_resource":
			return raw
		_:
			return raw


func _color(kind: String) -> Color:
	match kind:
		"unit_under_attack":
			return Color(0.95, 0.35, 0.3)
		"production_complete", "research_complete", "age_advance_complete":
			return Color(0.45, 0.9, 0.45)
		"path_blocked":
			return Color(0.95, 0.85, 0.35)
		"building_exit_blocked":
			return Color(0.95, 0.65, 0.3)
		"low_resource":
			return Color(0.95, 0.7, 0.35)
		_:
			return Color(0.9, 0.88, 0.8)


func _play_cue(kind: String) -> void:
	# SFX theo loại sẽ gắn khi có asset; hiện chỉ tôn trọng mute.
	if HubFlow.sfx_volume <= 0 or HubFlow.master_volume <= 0:
		return
	match kind:
		"unit_under_attack", "production_complete", "research_complete", "age_advance_complete", "low_resource":
			pass

extends Control
## Lập ván: cỡ bản đồ, độ khó, nền văn minh, điều kiện thắng, hạt giống.

signal back_pressed
signal start_pressed(params: Dictionary)

const MAP_SIZES := [
	[256, "Tiny"], [320, "Small"], [384, "Medium"], [448, "Large"],
	[512, "Giant"], [1024, "Ludicrous"], [2048, "2048"], [4096, "4096"],
]
const RECOMMENDED_PLAYERS := {256: 2, 320: 3, 384: 4, 448: 6, 512: 8, 1024: 8, 2048: 8, 4096: 8}

var _map: OptionButton
var _players: OptionButton
var _kind: OptionButton
var _terrain: OptionButton
var _terrain_row: HBoxContainer
var _map_id: OptionButton
var _map_id_row: HBoxContainer
var _ai: OptionButton
var _civ: OptionButton
var _seed: LineEdit
var _annihilation: CheckBox
var _wonder: CheckBox
var _relics: CheckBox
var _wonder_row: HBoxContainer
var _relic_row: HBoxContainer
var _wonder_minutes: SpinBox
var _relic_count: SpinBox
var _preview: Label
var _status: Label
var _civs: Array[Dictionary] = []
var _title: Label
var _win_label: Label
var _random: Button
var _start_btn: Button
var _back_btn: Button
var _row_labels: Dictionary = {}
var _pending_map_id := "skirmish"


func _ready() -> void:
	var layout := preload("res://ui/menus/MenuLayout.gd")
	layout.fill(self)
	mouse_filter = Control.MOUSE_FILTER_STOP
	var bg := ColorRect.new()
	bg.color = Color(0.09, 0.11, 0.09)
	add_child(bg)
	layout.fill(bg)

	var frame := PanelContainer.new()
	var frame_style := StyleBoxFlat.new()
	frame_style.bg_color = Color(0.12, 0.14, 0.12, 0.96)
	frame_style.content_margin_left = 20
	frame_style.content_margin_right = 20
	frame_style.content_margin_top = 16
	frame_style.content_margin_bottom = 16
	frame.add_theme_stylebox_override("panel", frame_style)
	layout.mount_centered(self, frame, Vector2(980, 0))

	var scroll := ScrollContainer.new()
	scroll.custom_minimum_size = Vector2(940, 560)
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	frame.add_child(scroll)

	var root := HBoxContainer.new()
	root.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	root.add_theme_constant_override("separation", 24)
	scroll.add_child(root)

	var form := VBoxContainer.new()
	form.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	form.custom_minimum_size = Vector2(620, 0)
	form.add_theme_constant_override("separation", 10)
	root.add_child(form)

	_title = Label.new()
	_title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_title.add_theme_font_size_override("font_size", 40)
	_title.add_theme_color_override("font_color", Color(0.93, 0.82, 0.45))
	form.add_child(_title)

	# 1 ô AoE2 = 2 wu: 256 ≈ Tiny (2 phe) … 512 ≈ Giant (8 phe); 1024+ thử tải.
	_map = OptionButton.new()
	for entry in MAP_SIZES:
		_map.add_item("%s (%d×%d)" % [entry[1], entry[0], entry[0]], entry[0])
	_map.item_selected.connect(func(_i: int) -> void: _sync_players_to_map())
	_row(form, "setup.map_size", _map)

	_players = OptionButton.new()
	for n in range(2, 9):
		_players.add_item(str(n), n)
	_players.select(0)
	_row(form, "setup.players", _players)

	_kind = OptionButton.new()
	_kind.item_selected.connect(func(_i: int) -> void: _sync_size_lock())
	_row(form, "setup.map_kind", _kind)
	_terrain = OptionButton.new()
	for style in ["rivers", "hills", "flat"]:
		_terrain.add_item(LocaleService.t("terrain." + style))
		_terrain.set_item_metadata(_terrain.item_count - 1, style)
	_terrain_row = _row(form, "setup.terrain", _terrain)

	_map_id = OptionButton.new()
	_map_id.item_selected.connect(func(_i: int) -> void: _on_map_id_picked())
	_map_id_row = _row(form, "setup.map_id", _map_id)
	_fill_kind()

	_ai = OptionButton.new()
	_ai.add_item(LocaleService.t("setup.easy"), 0)
	_ai.add_item(LocaleService.t("setup.normal"), 1)
	_ai.add_item(LocaleService.t("setup.hard"), 2)
	_ai.select(1)
	_row(form, "setup.difficulty", _ai)

	_civ = OptionButton.new()
	_civs = HubFlow.civilizations()
	if _civs.is_empty():
		_civ.add_item("Mặc Định", 0)
		_civ.set_item_metadata(0, "default")
	else:
		for i in _civs.size():
			var civ: Dictionary = _civs[i]
			_civ.add_item(str(civ.get("display_name", civ.get("civilization_id", "Mặc Định"))), i)
			_civ.set_item_metadata(i, str(civ.get("civilization_id", "default")))
	_civ.item_selected.connect(func(_i: int) -> void: _fill_preview())
	_row(form, "setup.civ", _civ)

	_win_label = Label.new()
	_win_label.add_theme_font_size_override("font_size", 20)
	form.add_child(_win_label)
	var win := HBoxContainer.new()
	win.add_theme_constant_override("separation", 16)
	form.add_child(win)
	var group := ButtonGroup.new()
	_annihilation = _radio(win, group, "setup.win_annihilation")
	_wonder = _radio(win, group, "setup.win_wonder")
	_relics = _radio(win, group, "setup.win_relics")
	_annihilation.button_pressed = true
	for box in [_annihilation, _wonder, _relics]:
		box.toggled.connect(func(_on: bool) -> void: _sync_extra())

	_wonder_minutes = SpinBox.new()
	_wonder_minutes.min_value = 1
	_wonder_minutes.max_value = 60
	_wonder_minutes.value = 10
	_wonder_row = _row(form, "setup.wonder_minutes", _wonder_minutes)
	_relic_count = SpinBox.new()
	_relic_count.min_value = 1
	_relic_count.max_value = 9
	_relic_count.value = 5
	_relic_row = _row(form, "setup.relic_count", _relic_count)

	var seed_row := HBoxContainer.new()
	seed_row.add_theme_constant_override("separation", 8)
	_seed = LineEdit.new()
	_seed.text = "7"
	_seed.custom_minimum_size = Vector2(160, 0)
	_seed.text_changed.connect(_keep_digits)
	seed_row.add_child(_seed)
	_random = Button.new()
	_random.pressed.connect(func() -> void: _seed.text = str(randi_range(1, 999983)))
	seed_row.add_child(_random)
	_row(form, "setup.seed", seed_row)

	_status = Label.new()
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_status.add_theme_color_override("font_color", Color(0.95, 0.92, 0.84))
	form.add_child(_status)

	var buttons := HBoxContainer.new()
	buttons.add_theme_constant_override("separation", 12)
	form.add_child(buttons)
	_start_btn = _action(buttons, "setup.start", _start)
	_back_btn = _action(buttons, "setup.back", _back)

	var side := PanelContainer.new()
	side.custom_minimum_size = Vector2(260, 180)
	side.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
	var side_style := StyleBoxFlat.new()
	side_style.bg_color = Color(0.16, 0.18, 0.15, 1.0)
	side_style.content_margin_left = 12
	side_style.content_margin_right = 12
	side_style.content_margin_top = 12
	side_style.content_margin_bottom = 12
	side.add_theme_stylebox_override("panel", side_style)
	root.add_child(side)
	_preview = Label.new()
	_preview.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_preview.add_theme_font_size_override("font_size", 18)
	_preview.add_theme_color_override("font_color", Color(0.95, 0.92, 0.84))
	side.add_child(_preview)

	_apply_saved(HubFlow.saved_setup())
	refresh_maps()
	_sync_extra()
	apply_locale()
	_fill_preview()


func apply_locale() -> void:
	for i in _terrain.item_count:
		_terrain.set_item_text(i, LocaleService.t("terrain." + str(_terrain.get_item_metadata(i))))
	_title.text = LocaleService.t("setup.title")
	_win_label.text = LocaleService.t("setup.win")
	_annihilation.text = LocaleService.t("setup.win_annihilation")
	_wonder.text = LocaleService.t("setup.win_wonder")
	_relics.text = LocaleService.t("setup.win_relics")
	_random.text = LocaleService.t("setup.random")
	_fill_kind()
	_start_btn.text = LocaleService.t("setup.start")
	_back_btn.text = LocaleService.t("setup.back")
	for key in _row_labels:
		(_row_labels[key] as Label).text = LocaleService.t(str(key))
	var ai_sel := _ai.selected
	_ai.clear()
	_ai.add_item(LocaleService.t("setup.easy"), 0)
	_ai.add_item(LocaleService.t("setup.normal"), 1)
	_ai.add_item(LocaleService.t("setup.hard"), 2)
	_ai.select(clampi(ai_sel, 0, 2))
	_fill_preview()


## Quét lại res://maps/*.json (gọi khi mở setup sau khi edit map).
func refresh_maps() -> void:
	var keep := _pending_map_id
	if _map_id.item_count > 0 and _map_id.selected >= 0:
		keep = str(_map_id.get_item_text(_map_id.selected))
	_map_id.clear()
	var ids := _list_map_ids()
	for id in ids:
		_map_id.add_item(id)
	if ids.is_empty():
		_status.text = LocaleService.t("setup.map_missing")
	else:
		_select_map_id(keep if keep != "" else "skirmish")
		if _kind.get_selected_id() != 1:
			_status.text = LocaleService.t("setup.map_pick")
	_sync_size_lock()


func _list_map_ids() -> Array[String]:
	var ids: Array[String] = []
	var dir := DirAccess.open("res://maps")
	if dir == null:
		return ids
	dir.list_dir_begin()
	var name := dir.get_next()
	while name != "":
		if not dir.current_is_dir() and name.ends_with(".json"):
			var id := name.get_basename()
			if _valid_map_id(id):
				ids.append(id)
		name = dir.get_next()
	dir.list_dir_end()
	ids.sort()
	return ids


func _valid_map_id(id: String) -> bool:
	if id.is_empty():
		return false
	for i in id.length():
		var ch := id[i]
		var ok := (ch >= "a" and ch <= "z") or (ch >= "A" and ch <= "Z") \
			or (ch >= "0" and ch <= "9") or ch == "_"
		if not ok:
			return false
	return true


func _select_map_id(id: String) -> void:
	for i in _map_id.item_count:
		if _map_id.get_item_text(i) == id:
			_map_id.select(i)
			_pending_map_id = id
			return
	if _map_id.item_count > 0:
		_map_id.select(0)
		_pending_map_id = _map_id.get_item_text(0)


func _selected_map_id() -> String:
	if _map_id == null or _map_id.item_count == 0 or _map_id.selected < 0:
		return _pending_map_id if _pending_map_id != "" else "skirmish"
	return _map_id.get_item_text(_map_id.selected)


func _on_map_id_picked() -> void:
	_pending_map_id = _selected_map_id()
	_sync_size_lock()


func _row(parent: Node, caption_key: String, control: Control) -> HBoxContainer:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	var name_label := Label.new()
	name_label.text = LocaleService.t(caption_key)
	name_label.custom_minimum_size = Vector2(180, 0)
	name_label.add_theme_font_size_override("font_size", 20)
	_row_labels[caption_key] = name_label
	row.add_child(name_label)
	control.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(control)
	parent.add_child(row)
	return row


func _radio(parent: Node, group: ButtonGroup, caption_key: String) -> CheckBox:
	var box := CheckBox.new()
	box.text = LocaleService.t(caption_key)
	box.button_group = group
	box.add_theme_font_size_override("font_size", 20)
	parent.add_child(box)
	return box


func _action(parent: Node, caption_key: String, action: Callable) -> Button:
	var button := Button.new()
	button.text = LocaleService.t(caption_key)
	button.custom_minimum_size = Vector2(0, 44)
	button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	button.add_theme_font_size_override("font_size", 20)
	button.pressed.connect(action)
	parent.add_child(button)
	return button


func _fill_kind() -> void:
	var selected := _kind.selected
	_kind.clear()
	_kind.add_item(LocaleService.t("setup.map_sample"), 0)
	_kind.add_item(LocaleService.t("setup.map_random"), 1)
	_kind.select(1 if selected == 1 else 0)
	_sync_size_lock()


func _sample_size() -> int:
	return _map_file_size(_selected_map_id())


func _map_file_size(map_id: String) -> int:
	var path := "res://maps/%s.json" % map_id
	if not FileAccess.file_exists(path):
		path = "res://maps/skirmish.json"
	var parsed: Variant = JSON.parse_string(FileAccess.get_file_as_string(path))
	if parsed is Dictionary:
		var size: Variant = (parsed as Dictionary).get("size", {})
		if size is Dictionary:
			return int((size as Dictionary).get("x", 512))
	return 512


func _map_file_players(map_id: String) -> int:
	var path := "res://maps/%s.json" % map_id
	if not FileAccess.file_exists(path):
		return 2
	var parsed: Variant = JSON.parse_string(FileAccess.get_file_as_string(path))
	if parsed is Dictionary:
		var players: Variant = (parsed as Dictionary).get("players", [])
		if players is Array:
			return clampi((players as Array).size(), 2, 8)
	return 2


func _sync_size_lock() -> void:
	if _kind == null or _map == null or _players == null:
		return
	var random_map := _kind.get_selected_id() == 1
	if _terrain_row != null:
		_terrain_row.visible = random_map
	_map.disabled = not random_map
	_players.disabled = not random_map
	if _map_id_row != null:
		_map_id_row.visible = not random_map
	if random_map:
		return
	var sample := _sample_size()
	_select_id(_map, sample)
	_select_id(_players, _map_file_players(_selected_map_id()))


# Đổi cỡ map thì gợi ý số phe theo AoE2 (tiny 2 … giant 8); người chơi vẫn chỉnh tay được sau đó.
func _sync_players_to_map() -> void:
	_select_id(_players, int(RECOMMENDED_PLAYERS.get(_map.get_selected_id(), 2)))


func _select_id(button: OptionButton, id: int) -> void:
	for i in button.item_count:
		if button.get_item_id(i) == id:
			button.select(i)
			return


func _sync_extra() -> void:
	_wonder_row.visible = _wonder.button_pressed
	_relic_row.visible = _relics.button_pressed


func _keep_digits(next: String) -> void:
	var digits := ""
	for ch in next:
		if ch >= "0" and ch <= "9":
			digits += ch
	if digits != next:
		_seed.text = digits
		_seed.caret_column = digits.length()


func _fill_preview() -> void:
	var civ := _selected_civ()
	var name := str(civ.get("display_name", "Mặc Định"))
	var gather_raw: Variant = civ.get("gather_multiplier", 1.0)
	var gather := float(gather_raw.get("food", 1.0)) if gather_raw is Dictionary else float(gather_raw)
	var research := float(civ.get("research_cost_multiplier", 1.0))
	var building := float(civ.get("building_cost_multiplier", 1.0))
	_preview.text = LocaleService.tf("setup.civ_preview", [name, gather, research, building])


func _selected_civ() -> Dictionary:
	var index := _civ.selected
	if index >= 0 and index < _civs.size():
		return _civs[index]
	return {"display_name": "Mặc Định", "civilization_id": "default"}


func _apply_saved(saved: Dictionary) -> void:
	if saved.is_empty():
		return
	_pending_map_id = str(saved.get("map_id", "skirmish"))
	_select_id(_map, int(saved.get("map_size", 256)))
	_select_id(_players, clampi(int(saved.get("players", 2)), 2, 8))
	_kind.select(1 if str(saved.get("map_kind", "sample")) == "random" else 0)
	_sync_size_lock()
	var ai := str(saved.get("ai_difficulty", "normal"))
	_ai.select(0 if ai == "easy" else 2 if ai == "hard" else 1)
	var civ_id := str(saved.get("civilization_id", "default"))
	for i in _civ.item_count:
		if str(_civ.get_item_metadata(i)) == civ_id:
			_civ.select(i)
	var win := str(saved.get("win_mode", "annihilation"))
	if win == "wonder":
		_wonder.button_pressed = true
	elif win == "relics":
		_relics.button_pressed = true
	else:
		_annihilation.button_pressed = true
	_wonder_minutes.value = float(saved.get("wonder_minutes", 10))
	_relic_count.value = float(saved.get("relic_count", 5))
	_seed.text = str(int(saved.get("map_seed", 7)))
	for i in _terrain.item_count:
		if str(_terrain.get_item_metadata(i)) == str(saved.get("map_terrain", "rivers")):
			_terrain.select(i)


func _start() -> void:
	var params := _current_params()
	if str(params.get("map_kind", "")) != "random":
		var map_id := str(params.get("map_id", ""))
		if map_id == "" or not FileAccess.file_exists("res://maps/%s.json" % map_id):
			_status.text = LocaleService.t("setup.map_missing")
			return
	HubFlow.persist_setup(params)
	HubFlow.remember_match(params)
	_status.text = ""
	start_pressed.emit(params)


func _unhandled_input(event: InputEvent) -> void:
	if not visible or not (event is InputEventKey):
		return
	var key := event as InputEventKey
	if key.pressed and not key.echo and key.keycode == KEY_ESCAPE:
		_back()
		get_viewport().set_input_as_handled()


func _back() -> void:
	HubFlow.persist_setup(_current_params())
	back_pressed.emit()


func _current_params() -> Dictionary:
	var win := "annihilation"
	if _wonder.button_pressed:
		win = "wonder"
	elif _relics.button_pressed:
		win = "relics"
	var ai := "normal"
	if _ai.selected == 0:
		ai = "easy"
	elif _ai.selected == 2:
		ai = "hard"
	var civ_id := str(_civ.get_item_metadata(_civ.selected))
	var random_map := _kind.get_selected_id() == 1
	var map_id := _selected_map_id()
	var params := {
		"map_size": _map.get_selected_id() if random_map else _sample_size(),
		"map_kind": "random" if random_map else "sample",
		"players": _players.get_selected_id() if random_map else _map_file_players(map_id),
		"map_seed": int(_seed.text) if _seed.text != "" else 7,
		"map_terrain": str(_terrain.get_item_metadata(_terrain.selected)),
		"ai_difficulty": ai,
		"civilization_id": civ_id,
		"opponent_civilization_id": civ_id,
		"win_mode": win,
		"wonder_minutes": int(_wonder_minutes.value),
		"relic_count": int(_relic_count.value),
	}
	if not random_map:
		params["map_id"] = map_id
	return params

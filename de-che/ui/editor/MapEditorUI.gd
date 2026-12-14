extends Control
## Native editor shell. Owns reusable controls/layout, never edits map data.
signal action_requested(action: String, value: Variant)
signal tool_selected(tool: String)

const W = preload("res://ui/editor/EditorWidgets.gd")
const Palette = preload("res://ui/editor/EditorTheme.gd")
var fields: Dictionary = {}
var canvas: SubViewportContainer
var world_view: SubViewport
var sidebar: PanelContainer
var header: PanelContainer
var footer: PanelContainer
var tabs: TabContainer
var _tool_buttons: Dictionary = {}
var _player_section: Control
var _brush_section: Control
var _river_section: Control
var _tool_river_slot: VBoxContainer
var _map_river_slot: VBoxContainer
var _active_tool := ""
var _tool_scroll: ScrollContainer
var _tool_title: Label
var _tool_hint: Label
var _saved: Label
var _summary: Label
var _brand: Label
var _undo: Button
var _resize_river: Button
var _file_dialog: FileDialog
var _confirm: ConfirmationDialog
var _dirty := false

func build(map_sizes: Array) -> void:
	theme = Palette.create()
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var background := ColorRect.new()
	background.color = Palette.BACKGROUND
	background.mouse_filter = Control.MOUSE_FILTER_IGNORE
	background.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(background)
	var layout := W.column(self, 0)
	layout.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_build_header(layout)
	var body := W.row(layout, 1)
	body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	sidebar = PanelContainer.new()
	sidebar.custom_minimum_size.x = 286
	sidebar.add_theme_stylebox_override("panel", Palette.box(Palette.PANEL, 0))
	body.add_child(sidebar)
	tabs = TabContainer.new()
	sidebar.add_child(tabs)
	var tools := VBoxContainer.new()
	tools.name = "Công cụ"
	tabs.add_child(tools)
	var tool_content := W.scroll_column(tools)
	_tool_scroll = tool_content.get_parent().get_parent()
	_build_tools(tool_content)
	var map_tab := VBoxContainer.new()
	map_tab.name = "Bản đồ"
	tabs.add_child(map_tab)
	_build_map_settings(W.scroll_column(map_tab), map_sizes)
	tabs.tab_changed.connect(func(_index: int) -> void: _sync_context())
	var center := W.column(body, 0)
	center.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_build_canvas_toolbar(center)
	canvas = SubViewportContainer.new()
	canvas.name = "MapCanvas"
	canvas.stretch = true
	canvas.custom_minimum_size = Vector2(240, 160)
	canvas.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	canvas.size_flags_vertical = Control.SIZE_EXPAND_FILL
	canvas.mouse_filter = Control.MOUSE_FILTER_STOP
	center.add_child(canvas)
	world_view = SubViewport.new()
	world_view.name = "MapWorld"
	world_view.size = Vector2i(800, 600)
	world_view.own_world_3d = true
	world_view.handle_input_locally = true
	world_view.render_target_update_mode = SubViewport.UPDATE_WHEN_VISIBLE
	canvas.add_child(world_view)
	_build_footer(layout)
	_file_dialog = FileDialog.new()
	_file_dialog.title = "Mở bản đồ"
	_file_dialog.access = FileDialog.ACCESS_RESOURCES
	_file_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE
	_file_dialog.filters = PackedStringArray(["*.json ; Bản đồ"])
	_file_dialog.current_dir = "res://maps"
	_file_dialog.file_selected.connect(_request_open_path)
	add_child(_file_dialog)
	_confirm = ConfirmationDialog.new()
	add_child(_confirm)
	resized.connect(_responsive)
	_sync_context()
	_responsive()

func _build_header(parent: Node) -> void:
	header = PanelContainer.new()
	header.custom_minimum_size.y = 54
	header.add_theme_stylebox_override("panel", Palette.box(Palette.PANEL, 8))
	parent.add_child(header)
	var line := W.row(header, 10)
	_brand = W.label(line, "MAP EDITOR", false, 13)
	_brand.add_theme_color_override("font_color", Palette.ACCENT)
	var name_edit := LineEdit.new()
	name_edit.placeholder_text = "Tên bản đồ"
	name_edit.text = "draft"
	name_edit.max_length = 64
	name_edit.custom_minimum_size.x = 140
	name_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	line.add_child(name_edit)
	fields["map_id"] = name_edit
	_saved = W.label(line, "Đã lưu", true, 12)
	_saved.custom_minimum_size.x = 62
	for entry in [["Mở", "open", "Ctrl+O"], ["Lưu", "save", "Ctrl+S"]]:
		var action: String = entry[1]
		var button := W.action(line, entry[0], func() -> void: action_requested.emit(action, null), "primary" if action == "save" else "default")
		button.size_flags_horizontal = Control.SIZE_FILL
		button.custom_minimum_size.x = 64
		button.tooltip_text = entry[2]
	var more := MenuButton.new()
	more.text = "Tác vụ"
	more.custom_minimum_size = Vector2(88, 34)
	line.add_child(more)
	var menu := more.get_popup()
	menu.add_item("Kiểm tra bản đồ", 0)
	menu.add_item("Phím tắt", 1)
	menu.add_separator()
	menu.add_item("Xóa toàn bộ đối tượng…", 2)
	menu.add_item("Về Hub", 3)
	menu.id_pressed.connect(func(id: int) -> void:
		match id:
			0: action_requested.emit("validate", null)
			1: show_shortcuts()
			2: _ask_clear()
			3: _ask_leave()
	)

func _build_tools(parent: Node) -> void:
	var palette := W.section(parent, "Đối tượng")
	var grid := GridContainer.new()
	grid.columns = 2
	grid.add_theme_constant_override("h_separation", 6)
	grid.add_theme_constant_override("v_separation", 6)
	palette.add_child(grid)
	for entry in [["town_center", "Nhà chính   1"], ["wood", "Gỗ   2"], ["food", "Thức ăn   3"], ["gold", "Vàng   4"], ["stone", "Đá   5"], ["relic", "Thánh tích   6"]]:
		_add_tool(grid, entry[0], entry[1])
	_add_tool(palette, "erase", "Xóa đối tượng   X")
	var water := W.section(parent, "Đường thủy")
	var water_line := W.row(water, 6)
	_add_tool(water_line, "river", "Vẽ sông")
	_add_tool(water_line, "ford", "Bãi cạn")
	_add_tool(water, "river_erase", "Xóa nét sông")
	W.divider(parent)
	_player_section = W.section(parent, "Quyền sở hữu")
	var player := OptionButton.new()
	for slot in range(1, 9): player.add_item("Phe %d" % slot, slot)
	W.field(_player_section, "Phe", player)
	fields["player"] = player
	_brush_section = W.section(parent, "Thiết lập cọ")
	var brush_line := W.row(_brush_section)
	W.label(brush_line, "Số lượng / độ phủ", true, 13).size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var brush_value := W.label(brush_line, "1", false, 14)
	fields["brush_label"] = brush_value
	var slider := HSlider.new()
	slider.min_value = 1
	slider.max_value = 1000
	slider.step = 1
	slider.value = 1
	slider.custom_minimum_size.y = 24
	_brush_section.add_child(slider)
	fields["brush_slider"] = slider
	var presets := W.row(_brush_section, 6)
	for amount in [1, 25, 100]:
		W.action(presets, str(amount), func() -> void: slider.value = amount)
	_tool_river_slot = W.column(parent, 0)
	_river_section = W.section(_tool_river_slot, "Thiết lập sông")
	var width := W.number(4, 200, 64, 2)
	W.field(_river_section, "Độ rộng", width)
	fields["river_width"] = width
	var list := OptionButton.new()
	list.clip_text = true
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_river_section.add_child(list)
	fields["river_list"] = list
	_resize_river = W.action(_river_section, "Áp dụng độ rộng cho nét chọn", func() -> void: action_requested.emit("resize_river", null))
	_undo = W.action(_river_section, "Hoàn tác sông   Ctrl+Z", func() -> void: action_requested.emit("undo", null))
	_undo.tooltip_text = "Khôi phục sông và tài nguyên. Lịch sử sông đặt lại khi sửa đối tượng hoặc cỡ bản đồ."

func _add_tool(parent: Node, id: String, caption: String) -> void:
	var button := W.action(parent, caption, func() -> void: tool_selected.emit(id))
	button.toggle_mode = true
	_tool_buttons[id] = button

func _build_map_settings(parent: Node, map_sizes: Array) -> void:
	var settings := W.section(parent, "Thiết lập bản đồ")
	var sizes := OptionButton.new()
	for size in map_sizes: sizes.add_item("%d × %d" % [size, size], size)
	W.field(settings, "Kích thước", sizes)
	fields["size"] = sizes
	var terrain := OptionButton.new()
	for entry in [["flat", "Đồng bằng"], ["hills", "Đồi thấp"], ["rivers", "Đồi và sông"]]:
		terrain.add_item(entry[1])
		terrain.set_item_metadata(terrain.item_count - 1, entry[0])
	W.field(settings, "Địa hình", terrain)
	fields["terrain"] = terrain
	terrain.tooltip_text = "Preset thay cả đồi và sông. Đồng bằng/Đồi thấp bỏ sông hiện tại; Ctrl+Z để hoàn tác. Có thể vẽ thêm sông sau đó."
	W.divider(parent)
	_map_river_slot = W.column(parent, 0)
	var generation := W.section(parent, "Sinh sông", "Thử hạt giống khác để thay hướng và khúc uốn.")
	var seed := W.number(0, 999983, 7)
	var winding := W.number(0.3, 2.5, 1, 0.1)
	W.field(generation, "Hạt giống", seed)
	W.field(generation, "Độ uốn", winding)
	fields["river_seed"] = seed
	fields["river_winding"] = winding
	W.action(generation, "Sinh sông theo thiết lập", func() -> void: action_requested.emit("generate", false), "primary")
	W.action(generation, "Thử ngẫu nhiên", func() -> void: action_requested.emit("generate", true))
	W.action(generation, "Xóa hết sông", func() -> void: action_requested.emit("clear_rivers", null), "danger")
	W.divider(parent)
	_summary = W.label(parent, "", true, 12)
	_summary.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART

func _build_canvas_toolbar(parent: Node) -> void:
	var panel := PanelContainer.new()
	panel.custom_minimum_size.y = 48
	panel.add_theme_stylebox_override("panel", Palette.box(Palette.BACKGROUND, 8))
	parent.add_child(panel)
	var line := W.row(panel, 6)
	var title_stack := W.column(line, 1)
	title_stack.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_tool_title = W.label(title_stack, "Nhà chính", false, 14)
	_tool_title.clip_text = true
	_tool_hint = W.label(title_stack, "", true, 11)
	_tool_hint.clip_text = true
	for entry in [["−", "zoom_out"], ["+", "zoom_in"], ["Vừa khung   F", "fit"]]:
		var action: String = entry[1]
		var button := W.action(line, entry[0], func() -> void: action_requested.emit(action, null))
		button.size_flags_horizontal = Control.SIZE_FILL
		button.custom_minimum_size.x = 32 if action != "fit" else 96
	var zoom := W.label(line, "100%", true, 12)
	zoom.custom_minimum_size.x = 45
	zoom.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	fields["zoom"] = zoom

func _build_footer(parent: Node) -> void:
	footer = PanelContainer.new()
	footer.custom_minimum_size.y = 30
	footer.add_theme_stylebox_override("panel", Palette.box(Palette.PANEL, 6))
	parent.add_child(footer)
	var line := W.row(footer, 16)
	var status := W.label(line, "Sẵn sàng", false, 12)
	status.mouse_filter = Control.MOUSE_FILTER_PASS
	status.clip_text = true
	status.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	status.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	status.mouse_entered.connect(func() -> void: status.tooltip_text = status.text)
	fields["status"] = status
	var coords := W.label(line, "X: —   Z: —", true, 12)
	coords.custom_minimum_size.x = 132
	coords.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	fields["coords"] = coords

func select_tool(tool: String) -> void:
	if tool == _active_tool: return
	_active_tool = tool
	for id in _tool_buttons: (_tool_buttons[id] as Button).set_pressed_no_signal(id == tool)
	var hints := {
		"town_center": ["Đặt Nhà chính", "Click để đặt • Chọn phe ở bảng bên trái"],
		"erase": ["Xóa đối tượng", "Click để xóa trong vùng cọ"],
		"river": ["Vẽ sông", "Giữ và kéo chuột trái • Esc hủy nét • Chuột phải xóa nét"],
		"ford": ["Vẽ bãi cạn", "Vẽ ngang sông để tạo lối cho quân đi qua"],
		"river_erase": ["Xóa nét sông", "Click vào nét cần xóa • Ctrl+Z hoàn tác"],
	}
	var text: Array = hints.get(tool, ["Đặt " + str(_tool_buttons[tool].text).split("   ")[0].to_lower(), "Click để đặt • Chuột phải xóa • Cuộn để zoom"])
	_tool_title.text = text[0]
	_tool_hint.text = text[1]
	_tool_hint.tooltip_text = text[1]
	_sync_context()

func _sync_context() -> void:
	if _river_section == null or _map_river_slot == null: return
	var map_mode := tabs.current_tab == 1
	var host: Node = _map_river_slot if map_mode else _tool_river_slot
	if _river_section.get_parent() != host: _river_section.reparent(host, false)
	_river_section.visible = map_mode or _active_tool in ["river", "ford", "river_erase"]
	_player_section.visible = not map_mode and _active_tool == "town_center"
	_brush_section.visible = not map_mode and _active_tool in ["wood", "food", "gold", "stone", "relic", "erase"]
	if not map_mode: _reveal_tool_settings.call_deferred()

func _reveal_tool_settings() -> void:
	if tabs.current_tab != 0: return
	var section: Control = _river_section if _active_tool in ["river", "ford", "river_erase"] else _player_section if _active_tool == "town_center" else _brush_section
	if section.is_visible_in_tree(): _tool_scroll.ensure_control_visible(section)

func sync_rivers(count: int, can_undo: bool) -> void:
	_undo.disabled = not can_undo
	_resize_river.disabled = count == 0 or int(fields.river_list.selected) <= 0

func set_summary(size: int, objects: int, buildings: int, players: int) -> void:
	_summary.text = "%d × %d\n%d tài nguyên · %d công trình · %d phe" % [size, size, objects, buildings, players]

func set_dirty(value: bool) -> void:
	_dirty = value
	_saved.text = "Chưa lưu" if value else "Đã lưu"
	_saved.add_theme_color_override("font_color", Palette.ACCENT if value else Palette.MUTED)

func open_map_dialog() -> void:
	_file_dialog.popup_centered_ratio(0.75)

func _request_open_path(path: String) -> void:
	if not _dirty:
		action_requested.emit("open_path", path)
		return
	_confirm.title = "Mở bản đồ khác?"
	_confirm.dialog_text = "Bản đồ đang sửa có thay đổi chưa lưu.\nMở %s sẽ bỏ các thay đổi này." % path.get_file()
	_show_confirmation("open_path", path)

func _ask_clear() -> void:
	_confirm.title = "Xóa đối tượng?"
	_confirm.dialog_text = "Xóa Nhà chính và tài nguyên của bản đồ đang mở.\nĐịa hình và sông được giữ lại."
	_show_confirmation("clear")

func _ask_leave() -> void:
	if not _dirty:
		action_requested.emit("hub", null)
		return
	_confirm.title = "Rời bản đồ chưa lưu?"
	_confirm.dialog_text = "Bản đồ có thay đổi chưa lưu.\nLưu trước khi rời nếu bạn muốn giữ thay đổi."
	_show_confirmation("hub")

func _show_confirmation(action: String, value: Variant = null) -> void:
	for connection in _confirm.confirmed.get_connections(): _confirm.confirmed.disconnect(connection.callable)
	_confirm.confirmed.connect(func() -> void: action_requested.emit(action, value), CONNECT_ONE_SHOT)
	_confirm.popup_centered(Vector2i(400, 170))

func show_shortcuts() -> void:
	var dialog := AcceptDialog.new()
	dialog.title = "Phím tắt Map Editor"
	dialog.dialog_text = "1–6: chọn đối tượng • X/Delete: cọ xóa\nCtrl+S: lưu • Ctrl+O: mở • Ctrl+Z: hoàn tác sông\nCuộn: zoom • Kéo chuột giữa: di chuyển bản đồ\nF/Home: vừa khung • Esc: hủy nét / bỏ focus"
	dialog.confirmed.connect(dialog.queue_free)
	dialog.canceled.connect(dialog.queue_free)
	add_child(dialog)
	dialog.popup_centered(Vector2i(520, 220))

func show_validation(errors: Array) -> void:
	var dialog := AcceptDialog.new()
	dialog.title = "Cần sửa %d lỗi trên bản đồ" % errors.size()
	var messages := RichTextLabel.new()
	messages.custom_minimum_size = Vector2(480, 280)
	messages.bbcode_enabled = false
	var lines := PackedStringArray()
	for index in mini(errors.size(), 200): lines.append("%d. %s" % [index + 1, str(errors[index])])
	messages.text = "\n\n".join(lines)
	dialog.add_child(messages)
	dialog.confirmed.connect(dialog.queue_free)
	dialog.canceled.connect(dialog.queue_free)
	add_child(dialog)
	dialog.popup_centered(Vector2i(520, 350))

func _responsive() -> void:
	if _brand != null: _brand.visible = size.x >= 1024
	if sidebar != null: sidebar.custom_minimum_size.x = 270 if size.x < 1000 else 286

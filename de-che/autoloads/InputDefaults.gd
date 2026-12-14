extends Node
## Khai báo phím mặc định (interface-contract mục 7) nếu project chưa có action đó.
## InputRemapper (ux-ui) sẽ ghi đè từ user://keybindings.cfg sau bước này.

const KEYS := {
	&"camera_pan_left": [KEY_LEFT],
	&"camera_pan_right": [KEY_RIGHT],
	&"camera_pan_up": [KEY_UP],
	&"camera_pan_down": [KEY_DOWN],
	&"camera_tilt_up": [KEY_PAGEUP],
	&"camera_tilt_down": [KEY_PAGEDOWN],
	&"camera_reset": [KEY_HOME],
	&"game_stop": [KEY_S],
	&"game_hold": [KEY_H],
	&"game_pause": [KEY_P],
	&"game_event_jump": [KEY_SPACE],
	&"game_toggle_map": [KEY_TAB],
	# Q/E: formation_line/scatter vẫn khai báo để remap; GameInputHandler ưu tiên game_q/game_e.
	&"game_formation_line": [KEY_Q],
	&"game_formation_box": [KEY_W],
	&"game_formation_scatter": [KEY_E],
	&"game_q": [KEY_Q],
	&"game_e": [KEY_E],
	&"game_select_all": [KEY_QUOTELEFT],
	&"game_attack_move": [KEY_F],
	&"game_alt_info": [KEY_ALT],
	&"game_quick_save": [KEY_F5],
	&"game_quick_load": [KEY_F9],
	&"game_train_villager": [KEY_T],
	&"game_train_militia": [KEY_Y],
	&"game_train_spearman": [KEY_G],
	&"game_train_archer": [KEY_U],
	&"game_train_scout": [KEY_D],
	# K trước đây đụng sword+knight; I/J đang research — sword giữ K, knight lấy PERIOD (ram → BACKSLASH).
	&"game_train_sword": [KEY_K],
	&"game_train_knight": [KEY_PERIOD],
	&"game_train_cavalry_archer": [KEY_SLASH],
	&"game_train_ram": [KEY_BACKSLASH],
	&"game_train_trebuchet": [KEY_BRACKETRIGHT],

	&"game_advance_age": [KEY_A],
	&"game_research_wheelbarrow": [KEY_X],
	&"game_research_gold": [KEY_V],
	&"game_research_mine": [KEY_O],
	&"game_research_lumber": [KEY_J],
	&"game_research_sword": [KEY_I],
	&"game_build_house": [KEY_B],
	&"game_build_barracks": [KEY_N],
	# F dành attack-move; COMMA = workshop — farm không gán phím (submenu sau).
	&"game_build_farm": [],
	&"game_build_mill": [KEY_8],
	&"game_build_lumber": [KEY_L],

	&"game_build_mine": [KEY_M],
	&"game_build_range": [KEY_C],
	&"game_build_stable": [KEY_Z],
	&"game_build_tower": [KEY_MINUS],
	&"game_build_blacksmith": [KEY_EQUAL],
	&"game_build_market": [KEY_9],
	&"game_build_workshop": [KEY_COMMA],


	&"game_build_castle": [KEY_SEMICOLON],
	&"game_build_monastery": [KEY_APOSTROPHE],
	&"game_build_university": [KEY_BRACKETLEFT],
	&"game_build_wonder": [KEY_0],
	&"game_patrol": [KEY_R],
}

const MOUSE := {
	&"game_select": MOUSE_BUTTON_LEFT,
	&"game_command": MOUSE_BUTTON_RIGHT,
}


func _enter_tree() -> void:
	for action: StringName in KEYS:
		if InputMap.has_action(action):
			continue
		InputMap.add_action(action)
		for keycode: Key in KEYS[action]:
			if keycode == KEY_NONE:
				continue
			var ev := InputEventKey.new()
			ev.physical_keycode = keycode
			InputMap.action_add_event(action, ev)
	for action: StringName in MOUSE:
		if InputMap.has_action(action):
			continue
		InputMap.add_action(action)
		var ev := InputEventMouseButton.new()
		ev.button_index = MOUSE[action]
		InputMap.action_add_event(action, ev)


## Ghi lại đúng phím gốc, kể cả action đã bị gán lại.
func reset_to_defaults() -> void:
	for action: StringName in KEYS:
		_replace_keys(action, KEYS[action])
	for action: StringName in MOUSE:
		_replace_mouse(action, MOUSE[action])


func _replace_keys(action: StringName, keys: Array) -> void:
	if not InputMap.has_action(action):
		InputMap.add_action(action)
	for ev in InputMap.action_get_events(action):
		InputMap.action_erase_event(action, ev)
	for keycode: Key in keys:
		if keycode == KEY_NONE:
			continue
		var ev := InputEventKey.new()
		ev.physical_keycode = keycode
		InputMap.action_add_event(action, ev)


func _replace_mouse(action: StringName, button: int) -> void:
	if not InputMap.has_action(action):
		InputMap.add_action(action)
	for ev in InputMap.action_get_events(action):
		InputMap.action_erase_event(action, ev)
	var ev := InputEventMouseButton.new()
	ev.button_index = button
	InputMap.action_add_event(action, ev)

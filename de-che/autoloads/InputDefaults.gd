extends Node
## Khai báo phím mặc định (interface-contract mục 7) nếu project chưa có action đó.
## InputRemapper (ux-ui) sẽ ghi đè từ user://keybindings.cfg sau bước này.

const KEYS := {
	&"camera_pan_left": [KEY_LEFT],
	&"camera_pan_right": [KEY_RIGHT],
	&"camera_pan_up": [KEY_UP],
	&"camera_pan_down": [KEY_DOWN],
	&"game_stop": [KEY_S],
	&"game_hold": [KEY_H],
	&"game_pause": [KEY_P],
	&"game_event_jump": [KEY_SPACE],
	&"game_formation_line": [KEY_Q],
	&"game_formation_box": [KEY_W],
	&"game_formation_scatter": [KEY_E],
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

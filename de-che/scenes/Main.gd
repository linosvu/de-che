extends Node3D
## M0 smoke test: khởi tạo game, ra lệnh move cho phe 1 qua dictionary, kiểm tra unit tới nơi.
## Chạy headless thì tự thoát với mã 0 (đạt) hoặc 1 (lỗi).

const SMOKE_TICKS := 200
const DESTINATION := Vector3(10, 0, 0)

@onready var _renderer := $WorldRenderer


func _ready() -> void:
	SimulationManager.tick_completed.connect(_on_tick)
	SimulationManager.initialize_game({
		"map_size": 512,
		"map_seed": 1,
		"ai_difficulty": "normal",
		"civilization_id": "default",
		"opponent_civilization_id": "default",
		"win_mode": "annihilation",
	})
	SimulationManager.submit_command("move", {
		"player_id": SimulationManager.local_player_id,
		"unit_ids": [1, 2, 3],
		"destination": DESTINATION,
	})


func _on_tick(diff) -> void:
	if diff.game_result is Dictionary:
		preload("res://nodes/MatchResult.gd").present(self, diff.game_result)
	if diff.tick == 1:
		print("SMOKE tick=1 updated_units=%d" % diff.updated_units.size())
	if diff.tick < SMOKE_TICKS or DisplayServer.get_name() != "headless":
		return
	var ok := _check_arrived()
	print("SMOKE %s tick=%d rendered_units=%d max_tick_ms=%.3f" % [
		"PASS" if ok else "FAIL", diff.tick, _renderer.unit_count(), SimulationManager.max_tick_ms])
	get_tree().quit(0 if ok else 1)


func _check_arrived() -> bool:
	for id in [1, 2, 3]:
		var node: Node3D = _renderer.get_node_or_null("Unit_%d" % id)
		# Lệnh nhóm chia mỗi unit một slot trong bán kính 4 wu quanh đích (game-core Req 3.5).
		if node == null or _renderer.get_unit_info(id).get("behavior", "") != "idle" \
				or Vector2(node.position.x, node.position.z).distance_to(Vector2(DESTINATION.x, DESTINATION.z)) > 4.0:
			return false
	return true

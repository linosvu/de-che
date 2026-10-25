extends Node
## Danh sách unit đang chọn của người chơi local. Chỉ giữ id; dữ liệu unit lấy từ diff.
## Tối đa 40 unit (game-core requirement 13.6): khi vượt, giữ unit HP cao nhất.

signal selection_changed(unit_ids: PackedInt32Array)

const MAX_SELECTION := 40

var selected_unit_ids := PackedInt32Array()


func _ready() -> void:
	SimulationManager.tick_completed.connect(_on_tick_completed)
	SimulationManager.game_initialized.connect(clear)


func has_selection() -> bool:
	return not selected_unit_ids.is_empty()


func is_selected(unit_id: int) -> bool:
	return selected_unit_ids.has(unit_id)


func clear() -> void:
	_apply(PackedInt32Array())


func select_single(unit_id: int) -> void:
	_apply(PackedInt32Array([unit_id]))


func toggle(unit_id: int) -> void:
	var ids := selected_unit_ids.duplicate()
	var index := ids.find(unit_id)
	if index >= 0:
		ids.remove_at(index)
	elif ids.size() < MAX_SELECTION:
		ids.append(unit_id)
	_apply(ids)


## candidates: Array[Dictionary] với "unit_id" và "current_hp".
func select_many(candidates: Array, additive: bool) -> void:
	var pool: Dictionary = {}
	if additive:
		for id in selected_unit_ids:
			pool[id] = INF   # giữ lựa chọn cũ trước khi cắt theo HP
	for c: Dictionary in candidates:
		if not pool.has(c["unit_id"]):
			pool[c["unit_id"]] = float(c["current_hp"])
	var ids: Array = pool.keys()
	ids.sort_custom(func(a, b): return pool[a] > pool[b] or (pool[a] == pool[b] and a < b))
	_apply(PackedInt32Array(ids.slice(0, MAX_SELECTION)))


func _apply(ids: PackedInt32Array) -> void:
	if ids == selected_unit_ids:
		return
	selected_unit_ids = ids
	selection_changed.emit(selected_unit_ids)


func _on_tick_completed(diff) -> void:
	var removed: Array = diff.removed_unit_ids
	if removed.is_empty() or selected_unit_ids.is_empty():
		return
	var ids := PackedInt32Array()
	for id in selected_unit_ids:
		if not removed.has(id):
			ids.append(id)
	_apply(ids)

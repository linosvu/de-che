extends Node
## Danh sách unit đang chọn của người chơi local. Chỉ giữ id; dữ liệu unit lấy từ diff.
## Tối đa 40 unit (game-core requirement 13.6): khi vượt, giữ unit HP cao nhất.

signal selection_changed(unit_ids: PackedInt32Array)
signal groups_changed

const MAX_SELECTION := 40
const GROUP_COUNT := 9
const DOUBLE_TAP_MSEC := 300
const FLASH_SEC := 0.2

var selected_unit_ids := PackedInt32Array()
var _groups: Array[PackedInt32Array] = []
var _last_slot := -1
var _last_recall_msec := 0
var _flash_slot := -1
var _flash_until := 0.0


func _ready() -> void:
	for _i in GROUP_COUNT:
		_groups.append(PackedInt32Array())
	SimulationManager.tick_completed.connect(_on_tick_completed)
	SimulationManager.game_initialized.connect(_on_new_match)


func has_selection() -> bool:
	return not selected_unit_ids.is_empty()


func is_selected(unit_id: int) -> bool:
	return selected_unit_ids.has(unit_id)


func clear() -> void:
	_apply(PackedInt32Array())


func group_count(slot: int) -> int:
	if slot < 0 or slot >= GROUP_COUNT:
		return 0
	return _groups[slot].size()


func group_ids(slot: int) -> PackedInt32Array:
	if slot < 0 or slot >= GROUP_COUNT:
		return PackedInt32Array()
	return _groups[slot].duplicate()


func assign_group(slot: int) -> bool:
	if slot < 0 or slot >= GROUP_COUNT or selected_unit_ids.is_empty():
		return false
	_groups[slot] = selected_unit_ids.duplicate()
	_flash_slot = slot
	_flash_until = _now() + FLASH_SEC
	groups_changed.emit()
	return true


## Chọn lại nhóm. Trả true khi đây là lần bấm thứ hai trong 0.3 giây.
func recall(slot: int) -> bool:
	if slot < 0 or slot >= GROUP_COUNT or _groups[slot].is_empty():
		return false
	var now := Time.get_ticks_msec()
	var double := slot == _last_slot and now - _last_recall_msec <= DOUBLE_TAP_MSEC
	_last_recall_msec = now
	_last_slot = slot
	_apply(_groups[slot].duplicate())
	return double


func flashing(slot: int) -> bool:
	return slot == _flash_slot and _now() <= _flash_until


func export_groups() -> String:
	var parts: PackedStringArray = []
	for slot in GROUP_COUNT:
		if _groups[slot].is_empty():
			continue
		var nums: PackedStringArray = []
		for id in _groups[slot]:
			nums.append(str(id))
		parts.append("%d:%s" % [slot + 1, ",".join(nums)])
	return ";".join(parts)


func restore_groups(encoded: String) -> void:
	for slot in GROUP_COUNT:
		_groups[slot] = PackedInt32Array()
	for part in encoded.split(";", false):
		var bits := part.split(":")
		if bits.size() != 2:
			continue
		var slot := int(bits[0]) - 1
		if slot < 0 or slot >= GROUP_COUNT:
			continue
		var ids := PackedInt32Array()
		for token in bits[1].split(",", false):
			var id := int(token)
			if id > 0:
				ids.append(id)
		_groups[slot] = ids
	groups_changed.emit()


func _on_new_match() -> void:
	clear()
	for slot in GROUP_COUNT:
		_groups[slot] = PackedInt32Array()
	_last_slot = -1
	_flash_slot = -1
	groups_changed.emit()


func _now() -> float:
	return Time.get_ticks_msec() / 1000.0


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
	if removed.is_empty():
		return
	if not selected_unit_ids.is_empty():
		var ids := PackedInt32Array()
		for id in selected_unit_ids:
			if not removed.has(id):
				ids.append(id)
		_apply(ids)
	var changed := false
	for slot in GROUP_COUNT:
		if _groups[slot].is_empty():
			continue
		var kept := PackedInt32Array()
		for id in _groups[slot]:
			if not removed.has(id):
				kept.append(id)
		if kept.size() != _groups[slot].size():
			_groups[slot] = kept
			changed = true
	if changed:
		groups_changed.emit()

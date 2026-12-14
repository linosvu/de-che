extends Node
## Gói ngôn ngữ. Mặc định tiếng Việt ở res://data/locale/.
## Thêm file JSON cùng dạng vào user://locale/ để người chơi nạp gói riêng.

signal locale_changed(locale_id: String)

const BUILTIN_DIR := "res://data/locale"
const USER_DIR := "user://locale"
const DEFAULT_LOCALE := "vi"

var locale_id := DEFAULT_LOCALE
var _packs: Dictionary = {} # id -> {id, display_name, strings}
var _strings: Dictionary = {}


func _enter_tree() -> void:
	reload_packs()
	_apply(locale_id, false)


func reload_packs() -> void:
	_packs.clear()
	_scan_dir(BUILTIN_DIR)
	_ensure_user_dir()
	_scan_dir(USER_DIR)
	if not _packs.has(DEFAULT_LOCALE):
		_packs[DEFAULT_LOCALE] = {
			"id": DEFAULT_LOCALE,
			"display_name": "Tiếng Việt",
			"strings": {},
		}


func available() -> Array[Dictionary]:
	var list: Array[Dictionary] = []
	var ids: Array = _packs.keys()
	ids.sort()
	# Tiếng Việt lên đầu.
	if ids.has(DEFAULT_LOCALE):
		ids.erase(DEFAULT_LOCALE)
		ids.insert(0, DEFAULT_LOCALE)
	for id in ids:
		var pack: Dictionary = _packs[id]
		list.append({
			"id": str(pack.get("id", id)),
			"display_name": str(pack.get("display_name", id)),
		})
	return list


func set_locale(next_id: String) -> void:
	_apply(next_id, true)


func t(key: String, fallback: String = "") -> String:
	if _strings.has(key):
		return str(_strings[key])
	var base: Dictionary = _packs.get(DEFAULT_LOCALE, {}).get("strings", {})
	if base is Dictionary and base.has(key):
		return str(base[key])
	if fallback != "":
		return fallback
	return key


func tf(key: String, args: Array = [], fallback: String = "") -> String:
	var template := t(key, fallback)
	if args.is_empty():
		return template
	return template % args


func action_label(action: StringName) -> String:
	return t("action.%s" % String(action), String(action))


func _apply(next_id: String, emit_change: bool) -> void:
	if not _packs.has(next_id):
		next_id = DEFAULT_LOCALE if _packs.has(DEFAULT_LOCALE) else (str(_packs.keys()[0]) if not _packs.is_empty() else DEFAULT_LOCALE)
	locale_id = next_id
	var pack: Dictionary = _packs.get(locale_id, {})
	var strings: Variant = pack.get("strings", {})
	_strings = strings if strings is Dictionary else {}
	if emit_change:
		locale_changed.emit(locale_id)


func _ensure_user_dir() -> void:
	if DirAccess.dir_exists_absolute(USER_DIR):
		return
	DirAccess.make_dir_recursive_absolute(USER_DIR)
	var readme := FileAccess.open("%s/README.txt" % USER_DIR, FileAccess.WRITE)
	if readme != null:
		readme.store_string("Đặt file gói ngôn ngữ .json vào thư mục này.\nMẫu: res://data/locale/vi.json\nCần trường id, display_name và strings.\n")
		readme.close()


func _scan_dir(path: String) -> void:
	var dir := DirAccess.open(path)
	if dir == null:
		return
	dir.list_dir_begin()
	var file_name := dir.get_next()
	while file_name != "":
		if not dir.current_is_dir() and file_name.ends_with(".json"):
			_load_pack("%s/%s" % [path, file_name])
		file_name = dir.get_next()
	dir.list_dir_end()


func _load_pack(path: String) -> void:
	var raw := FileAccess.get_file_as_string(path)
	var parsed: Variant = JSON.parse_string(raw)
	if not (parsed is Dictionary):
		push_warning("Locale pack hỏng: %s" % path)
		return
	var pack: Dictionary = parsed
	var id := str(pack.get("id", path.get_file().get_basename()))
	if id == "":
		return
	var strings: Variant = pack.get("strings", {})
	_packs[id] = {
		"id": id,
		"display_name": str(pack.get("display_name", id)),
		"strings": strings if strings is Dictionary else {},
		"path": path,
	}

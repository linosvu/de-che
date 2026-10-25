# Tài Liệu Thiết Kế: ux-ui

## Overview

**ux-ui** là toàn bộ hệ thống giao diện người dùng (UI) và trải nghiệm người dùng (UX) của game RTS 3D, xây dựng hoàn toàn trên **Godot 4** bằng **GDScript** và hệ thống `CanvasLayer` + `Control` nodes.

### Mục tiêu thiết kế

- **Tách biệt hoàn toàn khỏi simulation**: UI chỉ đọc `SimulationDiffProxy` qua signal `tick_completed`; không truy cập trực tiếp `WorldSimulation`. Lệnh là `submit_command(command_type, args)` theo `../interface-contract.md`.
- **Reactive architecture**: Mọi thay đổi trên màn hình đều được kích hoạt bởi sự kiện — signal từ `SimulationManager` hoặc input người dùng.
- **Performance-first rendering**: Dirty flag pattern cho Minimap, button pool cho ActionBar — tránh re-instantiate nodes mỗi frame.
- **Khả năng mở rộng**: State machine rõ ràng cho UI flow; mỗi màn hình là một Node độc lập có thể load/unload mà không ảnh hưởng màn hình khác.
- **Accessibility**: UI_Scale tự động theo viewport, font ≥14px tại 720p, contrast ≥4.5:1.

### Tech Stack

| Layer | Ngôn ngữ | Vai trò |
|---|---|---|
| UI / HUD | GDScript | CanvasLayer, Control nodes, input handling, signal subscriptions |
| Simulation Bridge | C# (SimulationManager) | Phát `tick_completed(SimulationDiffProxy)`, nhận `submit_command(String, Dictionary)` |
| Testing | GdUnit4 (GDScript) + GUT | Unit tests, scene tests, property-based tests |
| Config Persistence | Godot `ConfigFile` | Settings, keybindings, last game setup options |
| UI Scale | GDScript `_notification(NOTIFICATION_RESIZED)` | Tự động tính và áp dụng UI_Scale |

---

## Architecture

### Phân tầng CanvasLayer

```
Viewport (game 3D world)
│
├── HUD_Layer (CanvasLayer, layer=1)       ← Luôn hiển thị khi đang chơi
│   ├── ResourceBar
│   ├── AgeDisplay
│   ├── GameSpeedControl
│   ├── Clock
│   ├── Minimap
│   ├── SelectionPanel
│   ├── ActionBar
│   ├── AlertSystem
│   └── UnitGroupIcons
│
├── Overlay_Layer (CanvasLayer, layer=2)   ← Overlay tương tác
│   ├── DragSelectionRect
│   ├── PlacementPreviewIndicator (2D HUD ring)
│   └── Tooltip
│
├── Menu_Layer (CanvasLayer, layer=3)      ← Menu / màn hình full
│   ├── MainMenu
│   ├── GameSetupScreen
│   ├── PauseMenu
│   ├── SettingsScreen
│   ├── SaveLoadScreen
│   └── GameResultScreen
│
└── Popup_Layer (CanvasLayer, layer=4)     ← Dialog + panel nổi
    ├── ConfirmationDialog
    └── TechTreeUI
```

> **Lý do phân tầng**: layer cao hơn luôn render đè lên layer thấp hơn. Dialog (layer=4) phải đè cả Menu (layer=3) để ngăn input leakthrough. PlacementPreview và Tooltip ở layer=2 đảm bảo hiển thị trên HUD nhưng dưới Menu.

### Nguyên tắc Signal Flow

```mermaid
flowchart LR
    SM[SimulationManager\nC# Node] -->|tick_completed\nSimulationDiffProxy| HUD[HUD_Layer\nGDScript]
    HUD -->|submit_command\nString + Dictionary| SM
    Input[Player Input\nMouse / Keyboard] --> HUD
    Input --> OL[Overlay_Layer]
    OL -->|submit_command| SM
    HUD -->|open_menu\nclose_menu| ML[Menu_Layer]
    ML -->|submit_command| SM
```

**Quy tắc bất biến:**
1. UI **không bao giờ** gọi `WorldSimulation` trực tiếp.
2. UI **không bao giờ** đọc `UnitState` từ `SimulationManager.GetCurrentSnapshot()` ngoài lúc load game.
3. Mọi lệnh game đều đi qua `SimulationManager.submit_command(command_type: String, args: Dictionary)`. GDScript không tạo C# record.

### UI State Machine

```mermaid
stateDiagram-v2
    [*] --> MainMenu : game khởi động

    MainMenu --> GameSetup : nhấn "Ván Game Mới"
    MainMenu --> SaveLoad_Load : nhấn "Tải Game"
    MainMenu --> Settings_From_Main : nhấn "Cài Đặt"
    MainMenu --> [*] : nhấn "Thoát" + xác nhận

    GameSetup --> MainMenu : nhấn "Quay Lại"
    GameSetup --> InGame : nhấn "Bắt Đầu"

    InGame --> Paused : nhấn Escape
    InGame --> GameOver : SimulationDiffProxy.GameResult != null

    Paused --> InGame : nhấn "Tiếp Tục" / Escape
    Paused --> SaveLoad_Save : nhấn "Lưu Game"
    Paused --> SaveLoad_Load : nhấn "Tải Game"
    Paused --> Settings_From_Pause : nhấn "Cài Đặt"
    Paused --> MainMenu : nhấn "Thoát ra Main Menu" + xác nhận

    SaveLoad_Save --> Paused : nhấn "Quay Lại" / Escape
    SaveLoad_Load --> Paused : nhấn "Quay Lại" / Escape
    SaveLoad_Load --> InGame : nhấn slot để load
    SaveLoad_Load --> MainMenu : (từ Main Menu) nhấn "Quay Lại"

    Settings_From_Main --> MainMenu : nhấn "Quay Lại"
    Settings_From_Pause --> Paused : nhấn "Quay Lại"

    GameOver --> GameSetup : nhấn "Chơi Lại"
    GameOver --> MainMenu : nhấn "Về Main Menu"
    GameOver --> [*] : nhấn "Thoát"
```

### UIStateManager (Singleton / Autoload)

```gdscript
class_name UIStateManager extends Node

enum UIState {
    MAIN_MENU,
    GAME_SETUP,
    IN_GAME,
    PAUSED,
    SAVE_LOAD_SAVE,
    SAVE_LOAD_LOAD,
    SETTINGS,
    GAME_OVER
}

var current_state: UIState = UIState.MAIN_MENU
var previous_state: UIState = UIState.MAIN_MENU
var _speed_before_pause: float = 1.0

signal state_changed(old_state: UIState, new_state: UIState)

func transition_to(new_state: UIState) -> void:
    # Validate transition; nếu không hợp lệ thì push_error
    if not _is_valid_transition(current_state, new_state):
        push_error("Invalid UI transition: %s -> %s" % [current_state, new_state])
        return
    previous_state = current_state
    current_state = new_state
    state_changed.emit(previous_state, current_state)

func _is_valid_transition(from: UIState, to: UIState) -> bool:
    # Bảng chuyển trạng thái hợp lệ
    const VALID: Dictionary = {
        UIState.MAIN_MENU:      [UIState.GAME_SETUP, UIState.SAVE_LOAD_LOAD, UIState.SETTINGS],
        UIState.GAME_SETUP:     [UIState.MAIN_MENU, UIState.IN_GAME],
        UIState.IN_GAME:        [UIState.PAUSED, UIState.GAME_OVER],
        UIState.PAUSED:         [UIState.IN_GAME, UIState.SAVE_LOAD_SAVE, UIState.SAVE_LOAD_LOAD,
                                 UIState.SETTINGS, UIState.MAIN_MENU],
        UIState.SAVE_LOAD_SAVE: [UIState.PAUSED],
        UIState.SAVE_LOAD_LOAD: [UIState.IN_GAME, UIState.PAUSED, UIState.MAIN_MENU],
        UIState.SETTINGS:       [UIState.MAIN_MENU, UIState.PAUSED],
        UIState.GAME_OVER:      [UIState.GAME_SETUP, UIState.MAIN_MENU],
    }
    return to in VALID.get(from, [])
```

---

## Components and Interfaces

### HUD_Layer

Root node cho toàn bộ HUD in-game. Subscribe vào `SimulationManager.tick_completed` khi `_ready()` và phân phát diff đến các child components.

```gdscript
class_name HUDLayer extends CanvasLayer

@onready var resource_bar: ResourceBar = $ResourceBar
@onready var minimap: MinimapDisplay = $Minimap
@onready var selection_panel: SelectionPanel = $SelectionPanel
@onready var action_bar: ActionBar = $ActionBar
@onready var alert_system: AlertSystem = $AlertSystem
@onready var age_display: AgeDisplay = $AgeDisplay
@onready var game_speed_control: GameSpeedControl = $GameSpeedControl
@onready var clock: GameClock = $Clock
@onready var unit_group_icons: UnitGroupIcons = $UnitGroupIcons

var _simulation_manager: SimulationManager

func initialize(sim_manager: SimulationManager) -> void:
    _simulation_manager = sim_manager
    _simulation_manager.tick_completed.connect(_on_tick_completed)
    UIStateManager.state_changed.connect(_on_state_changed)

func _on_tick_completed(diff: SimulationDiffProxy) -> void:
    resource_bar.update_from_diff(diff)
    minimap.update_from_diff(diff)
    selection_panel.update_from_diff(diff)
    action_bar.update_from_diff(diff)
    alert_system.process_alerts(diff.alerts)
    age_display.update_from_diff(diff)
    game_speed_control.sync_state(diff)
    unit_group_icons.remove_dead_units(diff.removed_unit_ids)

func submit_command(command_type: String, args: Dictionary) -> void:
    _simulation_manager.submit_command(command_type, args)
```

### ResourceBar

```gdscript
class_name ResourceBar extends HBoxContainer

@onready var labels: Dictionary = {
    "food":   $FoodLabel,
    "wood":   $WoodLabel,
    "gold":   $GoldLabel,
    "stone":  $StoneLabel,
    "pop":    $PopLabel,
}

const MAX_STOCKPILE := 99_999

func update_from_diff(diff: SimulationDiffProxy) -> void:
    var player_id: int = _simulation_manager.local_player_id
    if not diff.updated_stockpiles.has(player_id):
        return
    var s: Dictionary = diff.updated_stockpiles[player_id]
    _set_resource_label(labels["food"],  int(s["food"]),  MAX_STOCKPILE)
    _set_resource_label(labels["wood"],  int(s["wood"]),  MAX_STOCKPILE)
    _set_resource_label(labels["gold"],  int(s["gold"]),  MAX_STOCKPILE)
    _set_resource_label(labels["stone"], int(s["stone"]), MAX_STOCKPILE)
    _set_pop_label(int(s["current_population"]), int(s["population_cap"]))

func _set_resource_label(label: Label, value: int, max_val: int) -> void:
    label.text = str(value)
    label.add_theme_color_override("font_color",
        Color.YELLOW if value >= max_val else Color.WHITE)

func _set_pop_label(current: int, cap: int) -> void:
    labels["pop"].text = "%d/%d" % [current, cap]
    if current >= cap:
        labels["pop"].add_theme_color_override("font_color", Color.RED)
    elif current >= cap * 0.8:
        labels["pop"].add_theme_color_override("font_color", Color.YELLOW)
    else:
        labels["pop"].add_theme_color_override("font_color", Color.WHITE)
```

### MinimapDisplay

Minimap sử dụng một `SubViewport` riêng để render top-down; đồng thời vẽ markers bằng `draw_*` trên `Control` overlay.

```gdscript
class_name MinimapDisplay extends Control

@onready var viewport_texture: TextureRect = $SubViewportContainer/SubViewport/MinimapCamera
@onready var marker_canvas: Control = $MarkerCanvas  # chỉ vẽ markers
@onready var fog_overlay: ColorRect = $FogOverlay
@onready var camera_frame: Panel = $CameraFrame

var _dirty: bool = false
var _cached_diff: SimulationDiffProxy

func update_from_diff(diff: SimulationDiffProxy) -> void:
    # Dirty flag: chỉ redraw nếu có thay đổi vị trí
    if not diff.updated_units.is_empty() or not diff.updated_buildings.is_empty() \
       or not diff.updated_fog_states.is_empty():
        _cached_diff = diff
        _dirty = true

func _process(_delta: float) -> void:
    if _dirty:
        marker_canvas.queue_redraw()
        _dirty = false

func _on_marker_canvas_draw() -> void:
    if _cached_diff == null:
        return
    # Vẽ unit markers
    for unit in _cached_diff.updated_units:
        var screen_pos := _world_to_minimap(unit.position)
        var color := Color.BLUE if unit.player_id == 1 else Color.RED
        marker_canvas.draw_circle(screen_pos, 2.0, color)
    # Vẽ building markers (lớn hơn 2px so với unit)
    for building in _cached_diff.updated_buildings:
        var screen_pos := _world_to_minimap(building.position)
        var color := Color.BLUE if building.player_id == 1 else Color.RED
        marker_canvas.draw_rect(Rect2(screen_pos - Vector2(3, 3), Vector2(6, 6)), color)

func _world_to_minimap(world_pos: Vector3) -> Vector2:
    # MAP_SIZE là hằng số từ game config (ví dụ 2048 wu)
    const MAP_SIZE := 2048.0
    return Vector2(
        (world_pos.x / MAP_SIZE) * size.x,
        (world_pos.z / MAP_SIZE) * size.y
    )

func _gui_input(event: InputEvent) -> void:
    if event is InputEventMouseButton:
        var world_pos := _minimap_to_world(event.position)
        if event.button_index == MOUSE_BUTTON_LEFT:
            CameraController.teleport_to(world_pos)
        elif event.button_index == MOUSE_BUTTON_RIGHT:
            if SelectionPanel.has_selection():
                HUDLayer.submit_command("move", {
                    "player_id": SimulationManager.local_player_id,
                    "unit_ids": SelectionPanel.selected_unit_ids,
                    "destination": world_pos,
                })
```

### SelectionPanel

State machine nội bộ với 4 trạng thái: `NONE`, `SINGLE_UNIT`, `MULTI_UNIT`, `SINGLE_BUILDING`.

```gdscript
class_name SelectionPanel extends PanelContainer

enum PanelState { NONE, SINGLE_UNIT, MULTI_UNIT, SINGLE_BUILDING }

var _state: PanelState = PanelState.NONE
var selected_unit_ids: Array[int] = []

@onready var single_unit_view: SingleUnitView = $SingleUnitView
@onready var multi_unit_view: MultiUnitView   = $MultiUnitView
@onready var building_view: BuildingView      = $BuildingView

func set_selection(units: Array[UnitState], buildings: Array[BuildingState]) -> void:
    if units.size() == 0 and buildings.size() == 0:
        _transition_to(PanelState.NONE)
    elif units.size() == 1 and buildings.size() == 0:
        _transition_to(PanelState.SINGLE_UNIT)
        single_unit_view.display(units[0])
    elif units.size() > 1:
        _transition_to(PanelState.MULTI_UNIT)
        multi_unit_view.display(units)
    elif buildings.size() == 1:
        _transition_to(PanelState.SINGLE_BUILDING)
        building_view.display(buildings[0])
    selected_unit_ids = units.map(func(u): return u.unit_id)

func _transition_to(new_state: PanelState) -> void:
    single_unit_view.visible = (new_state == PanelState.SINGLE_UNIT)
    multi_unit_view.visible  = (new_state == PanelState.MULTI_UNIT)
    building_view.visible    = (new_state == PanelState.SINGLE_BUILDING)
    _state = new_state

func has_selection() -> bool:
    return _state != PanelState.NONE

func update_from_diff(diff: SimulationDiffProxy) -> void:
    # Cập nhật HP, progress nếu entity đang chọn xuất hiện trong diff
    match _state:
        PanelState.SINGLE_UNIT:
            for u in diff.updated_units:
                if u.unit_id in selected_unit_ids:
                    single_unit_view.update_hp(u)
        PanelState.SINGLE_BUILDING:
            for b in diff.updated_buildings:
                building_view.update_production_progress(b)
        PanelState.MULTI_UNIT:
            multi_unit_view.update_hp_bars(diff.updated_units)
```

### ActionBar — Button Pool Pattern

Thay vì `queue_free()` + `instantiate()` mỗi khi selection thay đổi, ActionBar duy trì pool 15 buttons và ẩn/hiện theo cần thiết.

```gdscript
class_name ActionBar extends GridContainer

const MAX_BUTTONS := 15
var _button_pool: Array[ActionButton] = []
var _action_defs: Array[ActionDef] = []

func _ready() -> void:
    columns = 5
    # Khởi tạo pool 15 buttons
    for i in MAX_BUTTONS:
        var btn := preload("res://ui/ActionButton.tscn").instantiate() as ActionButton
        btn.action_pressed.connect(_on_action_pressed)
        add_child(btn)
        _button_pool.append(btn)
    _clear_all()

func display_actions(actions: Array[ActionDef]) -> void:
    _action_defs = actions
    _clear_all()
    for i in min(actions.size(), MAX_BUTTONS):
        var btn := _button_pool[i]
        btn.setup(actions[i])
        btn.visible = true

func _clear_all() -> void:
    for btn in _button_pool:
        btn.visible = false

func _on_action_pressed(action_def: ActionDef) -> void:
    if action_def.available:
        HUDLayer.submit_command(action_def.command_type, action_def.build_args())
    else:
        TooltipSystem.show_unavailability_reason(action_def.unavailable_reason)

# ActionButton nhận ActionDef và tự cập nhật icon, hotkey, modulate
class ActionButton extends Button:
    signal action_pressed(def: ActionDef)
    var _def: ActionDef
    func setup(def: ActionDef) -> void:
        _def = def
        icon = def.icon
        modulate.a = 0.5 if not def.available else 1.0
        tooltip_text = def.tooltip_short
    func _pressed() -> void:
        action_pressed.emit(_def)
```

### AlertSystem

`VBoxContainer` với timer tự động xóa mỗi thông báo sau 5 giây. Giới hạn 5 thông báo tối đa.

```gdscript
class_name AlertSystem extends VBoxContainer

const MAX_ALERTS := 5
const ALERT_DURATION := 5.0

var _active_alerts: Array[AlertEntry] = []
var _low_resource_cooldowns: Dictionary = {}  # resource_type -> time_remaining

func process_alerts(alerts: Array[AlertEvent]) -> void:
    for alert in alerts:
        _spawn_alert(alert)

func _spawn_alert(event: AlertEvent) -> void:
    # Throttle LowResource: tối đa 1 lần/30 giây mỗi loại
    if event.type == AlertEvent.Type.LOW_RESOURCE:
        var key := str(event.resource_type)
        if _low_resource_cooldowns.get(key, 0.0) > 0.0:
            return
        _low_resource_cooldowns[key] = 30.0

    # Giới hạn 5 thông báo
    if _active_alerts.size() >= MAX_ALERTS:
        var oldest := _active_alerts.pop_front()
        oldest.node.queue_free()

    var entry := AlertEntry.new(event)
    add_child(entry.node)
    entry.node.clicked.connect(func(): _on_alert_clicked(event))
    _active_alerts.append(entry)
    # Auto-remove sau 5 giây
    get_tree().create_timer(ALERT_DURATION).timeout.connect(func():
        _active_alerts.erase(entry)
        if is_instance_valid(entry.node):
            entry.node.queue_free()
    )

func _process(delta: float) -> void:
    for key in _low_resource_cooldowns:
        _low_resource_cooldowns[key] = max(0.0, _low_resource_cooldowns[key] - delta)

func _on_alert_clicked(event: AlertEvent) -> void:
    if event.world_position != Vector3.ZERO:
        CameraController.teleport_to(event.world_position)
```

### TooltipSystem (Singleton)

```gdscript
class_name TooltipSystem extends CanvasLayer

@onready var panel: PanelContainer = $TooltipPanel
@onready var content: VBoxContainer = $TooltipPanel/Content

var _hover_timer: float = 0.0
var _target: Variant = null
const SHOW_DELAY := 0.5

func _process(delta: float) -> void:
    if _target != null:
        _hover_timer += delta
        if _hover_timer >= SHOW_DELAY:
            _show_for(_target)

func request_tooltip(target: Variant) -> void:
    _target = target
    _hover_timer = 0.0

func hide_tooltip() -> void:
    _target = null
    _hover_timer = 0.0
    panel.visible = false

func _show_for(target: Variant) -> void:
    # Fog check: không hiển thị enemy entity bị fog
    if target is UnitState or target is BuildingState:
        var fog_status := FogQueryBus.get_fog_status(target.position)
        if fog_status != FogStatus.VISIBLE:
            return
    _populate_content(target)
    _reposition_panel()
    panel.visible = true

func _reposition_panel() -> void:
    var mouse := get_viewport().get_mouse_position()
    var vp_size := get_viewport().get_visible_rect().size
    var p_size := panel.size
    # Default: bên phải và trên con trỏ
    var pos := mouse + Vector2(12, -p_size.y - 12)
    if pos.x + p_size.x > vp_size.x:
        pos.x = mouse.x - p_size.x - 12  # lật sang trái
    if pos.y < 0:
        pos.y = mouse.y + 12             # lật xuống dưới
    panel.position = pos
```

### TechTreeUI

Sử dụng `GraphEdit` của Godot 4 (built-in) để render DAG. Mỗi Research là một `GraphNode`.

```gdscript
class_name TechTreeUI extends Control

@onready var graph: GraphEdit = $GraphEdit

func _ready() -> void:
    # Tắt editing — chỉ dùng GraphEdit để display
    graph.right_disconnects = false

func populate(tech_tree: TechTreeState, research_defs: Array[ResearchDef]) -> void:
    graph.clear_connections()
    for child in graph.get_children():
        child.queue_free()
    # Sắp xếp nodes theo Age (trái → phải, column = Age index)
    for def in research_defs:
        var node := TechNode.new(def, tech_tree)
        node.position_offset = Vector2(def.age_index * 220, def.row_index * 120)
        graph.add_child(node)
    # Vẽ edges (prerequisites)
    for def in research_defs:
        for prereq_id in def.prerequisite_ids:
            graph.connect_node(prereq_id, 0, def.research_id, 0)
```

### PlacementPreviewIndicator

```gdscript
class_name PlacementPreviewIndicator extends Node3D

var _ghost_mesh: MeshInstance3D
var _interaction_ring: MeshInstance3D

const VALID_COLOR   := Color(0.2, 1.0, 0.2, 0.6)
const INVALID_COLOR := Color(1.0, 0.2, 0.2, 0.6)

func start_placement(building_type: String) -> void:
    # Tạo ghost mesh từ building mesh data
    _ghost_mesh = _build_ghost(building_type)
    _interaction_ring = _build_ring(2.0)  # Interaction_Radius = 2.0 wu
    set_process(true)
    set_process_input(true)

func _process(_delta: float) -> void:
    # Cập nhật vị trí theo mouse → terrain raycast mỗi frame
    var world_pos := _raycast_terrain()
    if world_pos != null:
        global_position = world_pos
        var valid := _check_placement_valid(world_pos)
        _set_color(VALID_COLOR if valid else INVALID_COLOR)

func _check_placement_valid(pos: Vector3) -> bool:
    return PlacementValidator.is_valid(pos, _current_building_type, SimulationManager.local_player_id)
```

### UIScaleManager (Autoload)

```gdscript
class_name UIScaleManager extends Node

var current_scale: float = 1.0
signal scale_changed(new_scale: float)

func _ready() -> void:
    get_viewport().size_changed.connect(_recalculate)
    _recalculate()

func _recalculate() -> void:
    var vp := get_viewport().get_visible_rect().size
    current_scale = min(vp.x / 1920.0, vp.y / 1080.0)
    scale_changed.emit(current_scale)

# Các Control node tự subscribe và apply
# Ví dụ trong ResourceBar._ready():
#   UIScaleManager.scale_changed.connect(func(s): self.scale = Vector2(s, s))
```

### Input Handling

```gdscript
# InputMap actions được khai báo trong Project Settings
# UI actions (không remappable):
#   ui_accept, ui_cancel, ui_focus_next, ui_focus_prev
# Game actions (remappable, lưu vào ConfigFile):
#   game_pause         → P
#   game_event_jump    → Space
#   game_select        → Left Mouse
#   game_command       → Right Mouse
#   game_formation_line → Q
#   game_formation_box  → W
#   game_formation_scatter → E
#   game_build         → B
#   game_repair        → R
#   game_tech_tree     → T
#   game_group_[1-9]   → 1..9
#   game_assign_group_[1-9] → Ctrl+1..9
#   camera_pan_*       → Arrow keys (không WASD; xem interface-contract mục 7)
#   game_stop          → S
#   game_hold          → H

class_name InputRemapper extends Node

const CONFIG_PATH := "user://keybindings.cfg"
var _config := ConfigFile.new()

func load_bindings() -> void:
    if _config.load(CONFIG_PATH) != OK:
        return  # dùng default nếu file không tồn tại
    for action in InputMap.get_actions():
        if action.begins_with("game_"):
            var key_str: String = _config.get_value("bindings", action, "")
            if key_str != "":
                InputMap.action_erase_events(action)
                var ev := InputEventKey.new()
                ev.physical_keycode = OS.find_keycode_from_string(key_str)
                InputMap.action_add_event(action, ev)

func save_bindings() -> void:
    for action in InputMap.get_actions():
        if action.begins_with("game_"):
            var events := InputMap.action_get_events(action)
            if not events.is_empty():
                _config.set_value("bindings", action,
                    OS.get_keycode_string(events[0].physical_keycode))
    _config.save(CONFIG_PATH)

func remap_action(action: String, new_event: InputEvent) -> bool:
    # Kiểm tra conflict
    for other_action in InputMap.get_actions():
        if other_action != action and other_action.begins_with("game_"):
            if InputMap.action_has_event(other_action, new_event):
                return false  # conflict
    InputMap.action_erase_events(action)
    InputMap.action_add_event(action, new_event)
    return true
```

### Mouse Picking 3D

```gdscript
# Trong GameInputHandler (Node trong World3D scene)
class_name GameInputHandler extends Node

func _unhandled_input(event: InputEvent) -> void:
    if event is InputEventMouseButton and event.pressed:
        var camera := get_viewport().get_camera_3d()
        var ray_origin := camera.project_ray_origin(event.position)
        var ray_dir    := camera.project_ray_normal(event.position)

        var query := PhysicsRayQueryParameters3D.create(
            ray_origin,
            ray_origin + ray_dir * 1000.0
        )
        query.collision_mask = 0b111  # layer 1=Units, 2=Buildings, 3=Terrain
        var result := get_world_3d().direct_space_state.intersect_ray(query)

        if result.is_empty():
            return

        var collider := result.collider
        if event.button_index == MOUSE_BUTTON_LEFT:
            SelectionManager.handle_left_click(collider, event.shift_pressed)
        elif event.button_index == MOUSE_BUTTON_RIGHT:
            ContextCommandProcessor.handle_right_click(collider, result.position,
                                                       SelectionPanel.selected_unit_ids)
```

---

## Data Models

### UIState (GDScript — lưu vào Snapshot)

```gdscript
class_name UIState extends Resource

# 9 slot nhóm unit
var unit_groups: Array[Array] = []  # Array[Array[int]] — unit_ids per slot

# Tốc độ game hiện tại
var game_speed_multiplier: float = 1.0

# Tiến trình nâng Age nếu đang diễn ra
var age_advance_in_progress: bool = false
var age_advance_progress: float = 0.0  # 0.0–1.0

func _init() -> void:
    unit_groups.resize(9)
    for i in 9:
        unit_groups[i] = []

func to_dict() -> Dictionary:
    return {
        "unit_groups": unit_groups,
        "game_speed_multiplier": game_speed_multiplier,
        "age_advance_in_progress": age_advance_in_progress,
        "age_advance_progress": age_advance_progress,
    }

static func from_dict(d: Dictionary) -> UIState:
    var s := UIState.new()
    s.unit_groups            = d.get("unit_groups", s.unit_groups)
    s.game_speed_multiplier  = d.get("game_speed_multiplier", 1.0)
    s.age_advance_in_progress = d.get("age_advance_in_progress", false)
    s.age_advance_progress   = d.get("age_advance_progress", 0.0)
    return s
```

### ActionDef (GDScript)

```gdscript
class_name ActionDef extends RefCounted

var action_id: String
var icon: Texture2D
var hotkey: String
var tooltip_short: String
var tooltip_long: String
var resource_cost: Dictionary  # {"food": 50, "wood": 30, ...}
var available: bool
var unavailable_reason: String

var command_type: String

func build_args() -> Dictionary:
    return {}
```

### UnitGroupSlot (GDScript — runtime, không serialize vào WorldSnapshot)

```gdscript
class_name UnitGroupSlots extends Node

var slots: Array[Array] = []  # 9 slots, mỗi slot = Array[int] unit_ids

func _ready() -> void:
    slots.resize(9)
    for i in 9:
        slots[i] = []

func assign(slot_index: int, unit_ids: Array[int]) -> void:
    slots[slot_index] = unit_ids.duplicate()

func remove_dead(removed_ids: Array[int]) -> void:
    for i in 9:
        slots[i] = slots[i].filter(func(id): return id not in removed_ids)

func get_slot(slot_index: int) -> Array[int]:
    return slots[slot_index]
```

### SaveSlotData (hiển thị trong SaveLoadScreen)

```gdscript
class_name SaveSlotData extends RefCounted

var slot_index: int           # 0–9 thủ công, 10 = autosave
var display_name: String
var save_datetime: String     # "YYYY-MM-DD HH:MM:SS"
var playtime_seconds: int
var thumbnail: Texture2D      # 128×72 screenshot
var is_empty: bool
```

---

## Cấu Trúc File `res://`

```
res://
├── autoloads/
│   ├── UIStateManager.gd          ← Singleton: UI state machine
│   ├── UIScaleManager.gd          ← Singleton: viewport scale
│   ├── TooltipSystem.gd           ← Singleton: tooltip display
│   └── InputRemapper.gd           ← Singleton: keybinding config
│
├── ui/
│   ├── hud/
│   │   ├── HUDLayer.tscn + .gd
│   │   ├── ResourceBar.tscn + .gd
│   │   ├── Minimap.tscn + .gd
│   │   ├── SelectionPanel/
│   │   │   ├── SelectionPanel.tscn + .gd
│   │   │   ├── SingleUnitView.tscn + .gd
│   │   │   ├── MultiUnitView.tscn + .gd
│   │   │   └── BuildingView.tscn + .gd
│   │   ├── ActionBar.tscn + .gd
│   │   ├── ActionButton.tscn + .gd
│   │   ├── AlertSystem.tscn + .gd
│   │   ├── AgeDisplay.tscn + .gd
│   │   ├── GameSpeedControl.tscn + .gd
│   │   ├── GameClock.tscn + .gd
│   │   └── UnitGroupIcons.tscn + .gd
│   │
│   ├── overlay/
│   │   ├── OverlayLayer.tscn + .gd
│   │   ├── DragSelectionRect.tscn + .gd
│   │   └── TooltipPanel.tscn + .gd
│   │
│   ├── menus/
│   │   ├── MenuLayer.tscn + .gd
│   │   ├── MainMenu.tscn + .gd
│   │   ├── GameSetupScreen.tscn + .gd
│   │   ├── PauseMenu.tscn + .gd
│   │   ├── SettingsScreen.tscn + .gd
│   │   ├── SaveLoadScreen.tscn + .gd
│   │   └── GameResultScreen.tscn + .gd
│   │
│   ├── popups/
│   │   ├── PopupLayer.tscn + .gd
│   │   ├── ConfirmationDialog.tscn + .gd
│   │   └── TechTreeUI.tscn + .gd
│   │
│   └── components/
│       ├── HPBar.tscn + .gd           ← Reusable HP bar
│       ├── ResourceCostDisplay.tscn + .gd
│       ├── TechNode.tscn + .gd        ← Node trong TechTreeUI
│       └── AlertEntry.tscn + .gd
│
├── nodes/
│   └── world/
│       ├── PlacementPreviewIndicator.tscn + .gd
│       └── GameInputHandler.gd
│
├── models/
│   ├── UIState.gd
│   ├── ActionDef.gd
│   ├── SaveSlotData.gd
│   └── UnitGroupSlots.gd
│
├── data/
│   └── default_keybindings.cfg    ← Giá trị mặc định keybind
│
└── tests/
    └── ui/
        ├── test_resource_bar.gd
        ├── test_ui_state_machine.gd
        ├── test_tooltip_fog.gd
        ├── test_ui_scale.gd
        ├── test_ui_state_serialization.gd
        └── test_placement_validation.gd
```

---

## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system — essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

### Property 1: Resource display cap indicator

*For any* loại tài nguyên trong Stockpile, khi giá trị tài nguyên đó đạt 99,999, label hiển thị trên Resource_Bar SHALL có `font_color == Color.YELLOW`; với giá trị bất kỳ nhỏ hơn 99,999, label SHALL có `font_color != Color.YELLOW`.

**Validates: Requirements 1.4**

### Property 2: Minimap không hiển thị enemy marker trong vùng fog

*For any* `UnitState` thuộc enemy player (player_id != 1) với `FogStatus` là `Unseen` hoặc `Explored`, sau khi `MinimapDisplay.update_from_diff()` được gọi với diff chứa unit đó, `marker_canvas` SHALL không vẽ bất kỳ pixel nào tại vị trí minimap tương ứng.

**Validates: Requirements 2.3**

### Property 3: SelectionPanel single unit render đầy đủ fields

*For any* `UnitState` hợp lệ, sau khi `SelectionPanel.set_selection([unit], [])` được gọi, `SingleUnitView` SHALL hiển thị: tên loại unit, giá trị HP hiện tại/tối đa, thanh HP với màu sắc đúng theo ngưỡng (xanh/>50%, vàng/25–50%, đỏ/<25%), và trạng thái hành động hiện tại (Behavior).

**Validates: Requirements 3.1**

### Property 4: Multi-selection panel đúng số lượng icons

*For any* mảng 2–40 `UnitState`, sau khi `SelectionPanel.set_selection(units, [])` được gọi, số icon hiển thị trong `MultiUnitView` SHALL bằng đúng số phần tử trong mảng đó.

**Validates: Requirements 4.1**

### Property 5: Unavailable action button modulate

*For any* `ActionDef` với `available == false`, sau khi `ActionBar.display_actions()` hiển thị button tương ứng, `button.modulate.a` SHALL bằng `0.5`.

**Validates: Requirements 5.7**

### Property 6: Pause–unpause khôi phục tốc độ ban đầu

*For any* tốc độ game `v` trong tập `{0.5, 1.0, 1.5, 2.0}`, sau khi `UIStateManager` nhận `game_pause` (chuyển sang Pause/0x) rồi nhận `game_pause` lần nữa (toggle unpause), `GameSpeedControl` SHALL gửi `SetGameSpeedCommand` với multiplier == `v`.

**Validates: Requirements 9.3**

### Property 7: Tooltip không hiển thị thông tin entity bị fog

*For any* `UnitState` hoặc `BuildingState` của đối thủ (player_id != 1) mà `FogStatus != VISIBLE`, gọi `TooltipSystem._show_for(entity)` SHALL không render bất kỳ nội dung nào trong `TooltipPanel` (panel SHALL remain hidden).

**Validates: Requirements 10.7**

### Property 8: Placement Preview màu đỏ khi điều kiện không hợp lệ

*For any* tập hợp điều kiện placement trong đó ít nhất một điều kiện không hợp lệ (terrain slope > 15°, overlap với entity, hoặc stockpile thiếu tài nguyên), `PlacementPreviewIndicator` SHALL hiển thị ghost mesh với color == `INVALID_COLOR` (đỏ, alpha 0.6).

**Validates: Requirements 11.3**

### Property 9: UIState serialization round-trip

*For any* `UIState` hợp lệ (unit_groups là mảng 9 phần tử Array[int], game_speed_multiplier ∈ {0.0, 0.5, 1.0, 1.5, 2.0}), gọi `UIState.from_dict(state.to_dict())` SHALL trả về object có giá trị tất cả các trường bằng object ban đầu.

**Validates: Requirements 23.3**

### Property 10: UI_Scale tính đúng theo viewport

*For any* kích thước viewport `(w, h)` trong khoảng `[1280, 3840] × [720, 2160]`, `UIScaleManager.current_scale` SHALL bằng `min(w / 1920.0, h / 1080.0)` (sai số tuyệt đối ≤ 1e-6).

**Validates: Requirements 21.1**

### Property 11: Tổng diện tích HUD không vượt 20% viewport

*For any* kích thước viewport được hỗ trợ, tổng diện tích pixel của tất cả phần tử HUD visible (ResourceBar + Minimap + SelectionPanel + ActionBar + AlertSystem) SHALL ≤ `0.2 × viewport_width × viewport_height`.

**Validates: Requirements 21.2**

### Property 12: UIState machine không có transition không hợp lệ

*For any* cặp trạng thái `(from, to)` không nằm trong bảng `VALID_TRANSITIONS` của `UIStateManager`, gọi `UIStateManager.transition_to(to)` SHALL giữ nguyên `current_state == from` và không phát signal `state_changed`.

**Validates: Requirements 15.1, 15.2, 16.3, 17.1, 17.2**

---

## Error Handling

### Phân loại lỗi và chiến lược xử lý

| Tình huống lỗi | Component | Chiến lược |
|---|---|---|
| `SimulationDiffProxy` null trong signal | HUD_Layer | Guard clause, bỏ qua tick, log warning |
| Unit trong group đã bị xóa (removed_unit_ids) | UnitGroupSlots | Lọc tự động sau mỗi tick, không crash |
| ConfigFile bị hỏng khi load Settings | InputRemapper | Fallback về default, ghi log, không crash |
| Load game thất bại (checksum sai) | SaveLoadScreen | Hiển thị dialog lỗi cụ thể, không crash |
| Transition UI state không hợp lệ | UIStateManager | `push_error()`, giữ nguyên state hiện tại |
| Tooltip target không còn tồn tại | TooltipSystem | `is_instance_valid()` check trước khi render |
| GraphEdit TechTree không đủ bộ nhớ | TechTreeUI | Cap tại 100 research nodes, log warning |
| Placement raycast không trúng terrain | PlacementPreviewIndicator | Ẩn preview, chờ raycast tiếp theo |
| `submit_command` khi SimulationManager null | HUD_Layer | Guard check + push_error |

### Error propagation

Lỗi trong GDScript UI **không được** crash game. Mọi lỗi phải:
1. Được log bằng `push_error()` hoặc `push_warning()` (hiện trong Godot debugger).
2. Trả về trạng thái an toàn (giữ nguyên UI hiện tại nếu transition thất bại).
3. Không phát signal lỗi sang `SimulationManager`.

---

## Testing Strategy

### Dual Testing Approach

**Unit Tests (GdUnit4 — GDScript)**

Tập trung vào:
- `ResourceBar._set_resource_label()`: màu sắc đúng theo giá trị
- `SelectionPanel.set_selection()`: state machine chuyển đúng view
- `AlertSystem._spawn_alert()`: throttle LowResource, giới hạn 5
- `UIStateManager.transition_to()`: validate transition table
- `TooltipSystem._show_for()`: fog check
- `UIScaleManager._recalculate()`: công thức scale
- `UIState.to_dict() / from_dict()`: round-trip
- `InputRemapper.remap_action()`: conflict detection

**Property-Based Tests (GdUnit4 property test hoặc GUT fuzz)**

Mỗi property test chạy tối thiểu **100 iterations** với inputs được generate ngẫu nhiên.

```gdscript
# Ví dụ: Property 10 — UI_Scale
# Feature: ux-ui, Property 10: UI_Scale tính đúng theo viewport
func test_ui_scale_formula() -> void:
    for _i in 100:
        var w := randi_range(1280, 3840)
        var h := randi_range(720, 2160)
        UIScaleManager._recalculate_for_size(Vector2(w, h))
        var expected := min(w / 1920.0, h / 1080.0)
        assert_float(UIScaleManager.current_scale).is_equal_approx(expected, 1e-6)
```

```gdscript
# Ví dụ: Property 9 — UIState round-trip
# Feature: ux-ui, Property 9: UIState serialization round-trip
func test_ui_state_round_trip() -> void:
    for _i in 100:
        var original := _gen_random_ui_state()
        var restored := UIState.from_dict(original.to_dict())
        assert_array(restored.unit_groups).is_equal(original.unit_groups)
        assert_float(restored.game_speed_multiplier).is_equal(original.game_speed_multiplier)
        assert_bool(restored.age_advance_in_progress).is_equal(original.age_advance_in_progress)
```

### Property Test Tagging Format

```
# Feature: ux-ui, Property {N}: {property_text}
```

### Test Coverage Map

| Property | File test | Thư viện |
|---|---|---|
| 1 — Resource cap color | `test_resource_bar.gd` | GdUnit4 |
| 2 — Minimap fog filter | `test_minimap.gd` | GdUnit4 |
| 3 — SingleUnit render fields | `test_selection_panel.gd` | GdUnit4 |
| 4 — MultiSelect icon count | `test_selection_panel.gd` | GdUnit4 |
| 5 — Unavailable button alpha | `test_action_bar.gd` | GdUnit4 |
| 6 — Pause round-trip speed | `test_game_speed_control.gd` | GdUnit4 |
| 7 — Tooltip fog check | `test_tooltip_fog.gd` | GdUnit4 |
| 8 — Placement invalid color | `test_placement_validation.gd` | GdUnit4 |
| 9 — UIState round-trip | `test_ui_state_serialization.gd` | GdUnit4 fuzz |
| 10 — UI_Scale formula | `test_ui_scale.gd` | GdUnit4 fuzz |
| 11 — HUD area budget | `test_ui_scale.gd` | GdUnit4 fuzz |
| 12 — State machine transitions | `test_ui_state_machine.gd` | GdUnit4 |

### Unit Test Focus (GdUnit4)

Unit tests tập trung vào:
- Main Menu: 4 nút đúng thứ tự, navigation bằng keyboard
- Game Setup: ghi nhớ tùy chọn với ConfigFile
- Pause Menu: Escape toggle pause/unpause
- Settings: conflict detection khi remap, save/load cycle
- Save/Load: disabled Autosave slot khi đang Save mode
- Alert throttle: LowResource không spam quá 1 lần/30s
- Construction Queue: hủy slot đầu trả 50%, hủy slot khác trả 100%
- Formation submenu: Box disabled khi < 4 units

# Implementation Plan: ux-ui

## Overview

Implement the complete UI/UX system for the 3D RTS game in Godot 4 (GDScript). The plan follows a bottom-up dependency order: infrastructure autoloads first, then HUD core, then selection/action widgets, then minimap, then overlay/input, then menus — with property-based and unit tests running in parallel throughout. All communication with the simulation layer goes exclusively through `SimulationManager.submit_command(command_type, args)` and the `tick_completed(SimulationDiffProxy)` signal. Field names and command types are defined in `../interface-contract.md`. This spec owns camera, selection, unit groups, and the minimap. game-core does not implement them again.

---

## Tasks

- [ ] 1. Phase 1 — Infrastructure Autoloads
  - [ ] 1.1 Implement UIStateManager autoload
    - Create `res://autoloads/UIStateManager.gd` as an Autoload singleton
    - Define `UIState` enum with all 8 states: `MAIN_MENU`, `GAME_SETUP`, `IN_GAME`, `PAUSED`, `SAVE_LOAD_SAVE`, `SAVE_LOAD_LOAD`, `SETTINGS`, `GAME_OVER`
    - Implement `transition_to(new_state)` with the full `VALID_TRANSITIONS` dictionary; call `push_error()` and abort on invalid transitions
    - Emit `state_changed(old_state, new_state)` signal only when transition succeeds
    - Store `previous_state` and `_speed_before_pause` fields
    - Register in Project Settings → Autoload
    - _Requirements: 15.1, 16.3, 17.1, 17.2_

  - [ ]* 1.2 Write property test for UIStateManager — invalid transitions
    - **Property 12: UIState machine rejects invalid transitions**
    - For every `(from, to)` pair not in `VALID_TRANSITIONS`, assert `current_state` unchanged and `state_changed` not emitted
    - Min 100 iterations with randomly sampled invalid pairs
    - **Validates: Requirements 15.1, 15.2, 16.3, 17.1, 17.2**

  - [ ] 1.3 Implement UIScaleManager autoload
    - Create `res://autoloads/UIScaleManager.gd` as an Autoload singleton
    - Connect to `get_viewport().size_changed` in `_ready()`
    - Implement `_recalculate()`: `current_scale = min(vp.x / 1920.0, vp.y / 1080.0)`
    - Expose helper `_recalculate_for_size(size: Vector2)` for testability
    - Emit `scale_changed(new_scale: float)` signal after each recalculation
    - Register in Project Settings → Autoload
    - _Requirements: 21.1, 21.5_

  - [ ]* 1.4 Write property test for UIScaleManager — scale formula
    - **Property 10: UI_Scale formula is correct for all supported viewport sizes**
    - For random `(w, h)` in `[1280, 3840] × [720, 2160]`, assert `current_scale == min(w/1920.0, h/1080.0)` within 1e-6
    - Min 100 iterations
    - **Validates: Requirements 21.1**

  - [ ] 1.5 Implement InputRemapper autoload
    - Create `res://autoloads/InputRemapper.gd` as an Autoload singleton
    - Declare all `game_*` and `camera_*` InputMap actions in Project Settings with default bindings per design doc
    - Implement `load_bindings()` from `user://keybindings.cfg` via `ConfigFile`; fallback to defaults silently if file missing or malformed
    - Implement `save_bindings()` serialising all `game_*` actions to ConfigFile
    - Implement `remap_action(action, new_event) -> bool`: check for conflicts across all `game_*` actions; return `false` on conflict without applying change
    - Register in Project Settings → Autoload
    - _Requirements: 18.4, 18.5, 18.6_

  - [ ] 1.6 Implement TooltipSystem autoload
    - Create `res://autoloads/TooltipSystem.gd` as an Autoload singleton on its own `CanvasLayer` (layer = 2)
    - Implement `request_tooltip(target)`, `hide_tooltip()`, 0.5 s hover delay via `_process(delta)`
    - In `_show_for(target)`: check `is_instance_valid(target)`; for `UnitState`/`BuildingState` check `FogQueryBus.get_fog_status()` — abort if not `VISIBLE`
    - Implement `_reposition_panel()`: default top-right of cursor; flip left if overflows right edge; flip down if overflows top edge
    - Implement `show_unavailability_reason(reason: String)` convenience method used by ActionBar
    - Register in Project Settings → Autoload
    - _Requirements: 10.1, 10.5, 10.6, 10.7_

  - [ ]* 1.7 Write property test for TooltipSystem — fog check
    - **Property 7: Tooltip hidden for fog-obscured enemy entities**
    - For any enemy `UnitState`/`BuildingState` with `FogStatus != VISIBLE`, assert `TooltipPanel.visible == false` after `_show_for()`
    - Min 100 iterations with randomised fog states
    - **Validates: Requirements 10.7**

- [ ] 2. Phase 2 — HUD Core
  - [ ] 2.1 Scaffold HUD_Layer CanvasLayer and SimulationManager bridge
    - Create `res://ui/hud/HUDLayer.tscn` + `HUDLayer.gd` extending `CanvasLayer` (layer = 1)
    - Implement `initialize(sim_manager: SimulationManager)`: connect `tick_completed` signal and `UIStateManager.state_changed`
    - Implement `_on_tick_completed(diff: SimulationDiffProxy)`: fan out diff to all child components (guard against null diff)
    - Implement `submit_command(command_type: String, args: Dictionary)`: guard against null `_simulation_manager`, call `push_error()` if null
    - Implement `_on_state_changed()`: show/hide HUD_Layer based on `IN_GAME` vs other states
    - _Requirements: 1.2, 9.2, 21.5_

  - [ ] 2.2 Implement ResourceBar
    - Create `res://ui/hud/ResourceBar.tscn` + `ResourceBar.gd` extending `HBoxContainer`
    - Add icon + label pairs for Food, Wood, Gold, Stone (icons ≥ 20×20 px at 720p), plus population label `[current]/[cap]`
    - Implement `update_from_diff(diff)`: early-return if `diff.updated_stockpiles` has no entry for `SimulationManager.local_player_id`
    - Color thresholds: resource at 99 999 → `Color.YELLOW`; population at cap → `Color.RED`; population ≥ 80% cap → `Color.YELLOW`; otherwise `Color.WHITE`
    - Subscribe to `UIScaleManager.scale_changed` in `_ready()` and apply `self.scale`
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.5, 1.6, 1.7_

  - [ ]* 2.3 Write property test for ResourceBar — cap color indicator
    - **Property 1: Resource label turns yellow exactly at 99 999**
    - For random resource values: assert `font_color == YELLOW` iff `value == 99_999`, else `font_color != YELLOW`
    - Min 100 iterations
    - **Validates: Requirements 1.4**

  - [ ] 2.4 Implement AgeDisplay
    - Create `res://ui/hud/AgeDisplay.tscn` + `AgeDisplay.gd`
    - Read the local player's entry in `diff.player_age_updates` (`player_id == local_player_id`)
    - Enable/disable "Advance Age" button based on `advance_available`; show the countdown from `advance_progress` while `advance_in_progress` is true
    - Confirming the button sends `submit_command("advance_age", { "player_id": local_player_id })`
    - Hide button entirely when at max age (Đế Chế); show crown icon instead
    - Tooltip on button: list required conditions with ✓/✗ markers
    - _Requirements: 8.1, 8.2, 8.3, 8.4, 8.5, 8.6_

  - [ ] 2.5 Implement GameSpeedControl and GameClock
    - Create `res://ui/hud/GameSpeedControl.tscn` + `GameSpeedControl.gd`
    - Five buttons: Pause (0x), 0.5x, 1x (default active), 1.5x, 2x — highlight active with distinct background
    - `sync_state(diff)`: update active button from `diff.game_speed_multiplier`
    - Handle `game_pause` InputMap action in `_unhandled_input()`: toggle between 0x and `_speed_before_pause`
    - Store `_speed_before_pause` before issuing pause; restore it on unpause
    - Create `GameClock` label: update wall-clock elapsed using `_process(delta)` (not tick-driven), format `HH:MM:SS`
    - Show large semi-transparent pause icon at screen centre when paused
    - _Requirements: 9.1, 9.2, 9.3, 9.4, 9.5_

  - [ ]* 2.6 Write property test for GameSpeedControl — pause round-trip
    - **Property 6: Unpause restores pre-pause speed**
    - For each speed `v` in `{0.5, 1.0, 1.5, 2.0}`: pause then unpause, assert `SetGameSpeedCommand.multiplier == v`
    - **Validates: Requirements 9.3**

  - [ ] 2.7 Implement AlertSystem
    - Create `res://ui/hud/AlertSystem.tscn` + `AlertSystem.gd` extending `VBoxContainer`
    - `process_alerts(alerts)`: spawn one `AlertEntry` per `AlertEvent`
    - Throttle `LOW_RESOURCE` alerts: at most 1 per resource type per 30 s using `_low_resource_cooldowns` dictionary; decrement in `_process(delta)`
    - Cap at 5 simultaneous entries; pop oldest when limit exceeded
    - Each entry auto-removes after 5 s via `get_tree().create_timer(5.0)`
    - Clicking entry with `world_position != Vector3.ZERO` calls `CameraController.teleport_to()`
    - Play distinct audio cues per alert type (Attack / Production / LowResource); respect SFX mute setting
    - _Requirements: 7.1, 7.2, 7.3, 7.4, 7.5, 7.6, 7.7_

  - [ ] 2.8 Checkpoint — HUD Core
    - Ensure all Phase 1 and Phase 2 tests pass; verify HUD_Layer responds correctly to a mock `SimulationDiff` in the Godot editor; ask the user if questions arise.

- [ ] 3. Phase 3 — Selection & Actions
  - [ ] 3.1 Implement SelectionPanel state machine
    - Create `res://ui/hud/SelectionPanel/SelectionPanel.tscn` + `SelectionPanel.gd` extending `PanelContainer`
    - Define `PanelState` enum: `NONE`, `SINGLE_UNIT`, `MULTI_UNIT`, `SINGLE_BUILDING`
    - Implement `set_selection(units, buildings)`: transition to correct state, show/hide child views
    - Implement `update_from_diff(diff)`: forward HP/progress updates to active child view only
    - Expose `has_selection() -> bool` and `selected_unit_ids: Array[int]`
    - Panel height ≤ 25% viewport height
    - _Requirements: 3.1, 3.4, 3.5, 3.6_

  - [ ] 3.2 Implement SingleUnitView
    - Create `res://ui/hud/SelectionPanel/SingleUnitView.tscn` + `.gd`
    - Display avatar, unit type name, HP bar (green >50%, yellow 25–50%, red <25%), HP `[cur]/[max]`, current behavior label
    - Show Damage / Armor / Attack_Range / Cooldown when unit has attack capability
    - Show carried-resource icon + count when unit is a Gatherer carrying resources
    - Implement `update_hp(unit: UnitState)` for tick-driven updates
    - _Requirements: 3.1, 3.2, 3.3_

  - [ ]* 3.3 Write property test for SingleUnitView — all fields rendered
    - **Property 3: SingleUnitView renders all required fields for any valid UnitState**
    - Assert: avatar visible, name label non-empty, HP bar color correct per threshold, behavior label non-empty
    - Min 100 iterations with randomised `UnitState`
    - **Validates: Requirements 3.1**

  - [ ] 3.4 Implement MultiUnitView
    - Create `res://ui/hud/SelectionPanel/MultiUnitView.tscn` + `.gd`
    - Display icon grid (icons ≥ 32×32 px at 720p) with per-icon HP bar; group icons by unit type, show type count beside first icon of each type
    - Left-click icon → `SelectionPanel.set_selection([single_unit], [])` while preserving full selection
    - Double-click icon → same as left-click + camera teleport to unit's WorldPosition
    - Show "40/[total]" overflow notice when selection > 40
    - Implement `update_hp_bars(updated_units)` for tick-driven HP refresh
    - _Requirements: 4.1, 4.2, 4.3, 4.4, 4.5_

  - [ ]* 3.5 Write property test for MultiUnitView — icon count matches selection size
    - **Property 4: MultiUnitView shows exactly N icons for N selected units**
    - For random arrays of 2–40 `UnitState`, assert visible icon count == array size
    - Min 100 iterations
    - **Validates: Requirements 4.1**

  - [ ] 3.6 Implement BuildingView and ConstructionQueueUI
    - Create `res://ui/hud/SelectionPanel/BuildingView.tscn` + `.gd`
    - Complete-state building: avatar, name, HP bar
    - Embed `ConstructionQueueUI`: 10 icon slots in a horizontal row; slot 0 shows a semi-circular progress arc driven by `production_progress` on that building's dictionary in `diff.updated_buildings`
    - Right-click slot 0 → cancel (50% refund via `CancelProductionCommand`)
    - Right-click slot 1–9 → cancel (100% refund), shift remaining items left
    - Show "Queue full (10/10)" in AlertSystem when queue is at cap and player tries to enqueue
    - Hover on slot → Tooltip with unit/research name and original resource cost
    - Under-construction building: avatar, name, build-progress bar, Villager count
    - _Requirements: 3.4, 3.5, 6.1, 6.2, 6.3, 6.4, 6.5, 6.6_

  - [ ] 3.7 Implement ActionBar with button pool
    - Create `res://ui/hud/ActionBar.tscn` + `ActionBar.gd` extending `GridContainer`; columns = 5
    - Pre-instantiate pool of 15 `ActionButton` nodes in `_ready()`; all hidden initially
    - `display_actions(actions: Array[ActionDef])`: show only needed buttons from pool, hide the rest
    - `ActionButton.setup(def: ActionDef)`: set icon, `modulate.a = 0.5` when `!def.available`, show hotkey label in corner
    - On press: if available → `HUDLayer.submit_command(def.command_type, def.build_args())`; else → `TooltipSystem.show_unavailability_reason()`
    - Hover 0.5 s → Tooltip with name, hotkey, cost, short description
    - Keyboard: handle all `game_*` hotkeys mapped to action slots via InputMap
    - Escape in Build submenu → restore parent action list
    - _Requirements: 5.1, 5.2, 5.3, 5.4, 5.5, 5.6, 5.7, 5.8_

  - [ ]* 3.8 Write property test for ActionBar — unavailable button alpha
    - **Property 5: Unavailable ActionDef renders button at alpha 0.5**
    - For any `ActionDef` with `available == false`, after `display_actions()`, assert `button.modulate.a == 0.5`
    - Min 100 iterations with random availability flags
    - **Validates: Requirements 5.7**

  - [ ] 3.9 Implement FormationSelectionUI in ActionBar
    - Add Formation button to ActionBar when ≥ 2 units selected; icon reflects current formation type
    - On click, open submenu with 3 options: Line (Q), Box (W), Scatter (E), each with illustration icon
    - Selecting an option closes submenu, updates Formation button icon, sends `SetFormationCommand`
    - Disable Box option (alpha 50%, tooltip) when fewer than 4 units selected
    - Hide Formation button entirely when fewer than 2 units selected
    - Escape in Formation submenu → close without changing formation
    - Persist chosen formation when units are added/removed from selection
    - _Requirements: 22.1, 22.2, 22.3, 22.4, 22.5, 22.6_

  - [ ] 3.10 Implement UnitGroupSystem
    - Create `res://ui/hud/UnitGroupIcons.tscn` + `UnitGroupIcons.gd`; also `res://models/UnitGroupSlots.gd`
    - `UnitGroupSlots`: 9 slots, each `Array[int]` of unit_ids; `assign(slot, ids)`, `remove_dead(removed_ids)`, `get_slot(i)`
    - Handle `game_assign_group_[1-9]` (Ctrl+1–9): save current selection to slot, flash icon 0.2 s to confirm
    - Handle `game_group_[1-9]` (1–9): recall slot → update SelectionPanel; no camera move
    - Double-tap [1–9] within 0.3 s → teleport camera to average WorldPosition of group
    - Show icon per non-empty slot on left edge of screen with slot number and unit count
    - Auto-remove dead units from slots via `remove_dead_units(diff.removed_unit_ids)` each tick
    - Double-click unit in 3D world → select all same-type units in current camera frustum
    - _Requirements: 13.1, 13.2, 13.3, 13.4, 13.5, 13.6, 13.7_

  - [ ] 3.11 Checkpoint — Selection & Actions
    - Ensure all Phase 3 tests pass; manually verify ActionBar button pool recycles correctly and unit group recall works end-to-end; ask the user if questions arise.

- [ ] 4. Phase 4 — Minimap
  - [ ] 4.1 Implement MinimapDisplay — SubViewport and marker canvas
    - Create `res://ui/hud/Minimap.tscn` + `MinimapDisplay.gd` extending `Control`; size 200–300 px configurable in Settings
    - `SubViewportContainer` → `SubViewport` → `MinimapCamera` (top-down orthographic)
    - `MarkerCanvas` Control overlay using `draw_circle` (units, 2 px) and `draw_rect` (buildings, 6×6 px): blue for player 1, red for enemy
    - `FogOverlay` `ColorRect` applied as overlay; unseen = full black, explored = 60% dark, visible = clear
    - Dirty-flag pattern: set `_dirty = true` in `update_from_diff(diff)` only when `updated_units`, `updated_buildings`, or `updated_fog_states` non-empty; call `marker_canvas.queue_redraw()` in `_process()` when dirty
    - Enemy markers must be filtered out for `Unseen`/`Explored` fog zones
    - _Requirements: 2.1, 2.2, 2.3, 2.4_

  - [ ]* 4.2 Write property test for MinimapDisplay — fog filters enemy markers
    - **Property 2: No enemy marker pixel drawn for unseen/explored fog zones**
    - For any enemy `UnitState` with `FogStatus` in `{Unseen, Explored}`, after `update_from_diff()`, assert no draw call targets the corresponding minimap pixel
    - Min 100 iterations with randomised unit positions and fog states
    - **Validates: Requirements 2.3**

  - [ ] 4.3 Implement Minimap camera frame indicator
    - Compute camera frustum corners in world space from `CameraController` each tick
    - Project frustum corners to minimap pixel space using `_world_to_minimap()`
    - Draw white semi-transparent rectangle via `draw_rect()` on `MarkerCanvas`
    - Update position and size every frame via `_process()` when camera moves
    - _Requirements: 2.7_

  - [ ] 4.4 Implement Minimap click/drag input handling
    - Override `_gui_input(event: InputEvent)` in `MinimapDisplay`
    - Left mouse press/drag → `CameraController.teleport_to(_minimap_to_world(event.position))`; drag must update continuously, not just on release
    - Right mouse press → if `SelectionPanel.has_selection()`, send `MoveCommand` with mapped WorldPosition
    - `_minimap_to_world()` inverse of `_world_to_minimap()` using MAP_SIZE constant
    - _Requirements: 2.5, 2.6, 2.8_

- [ ] 5. Phase 5 — Overlay & Input
  - [ ] 5.1 Implement DragSelectionRect
    - Create `res://ui/overlay/DragSelectionRect.tscn` + `.gd` on `Overlay_Layer` (CanvasLayer layer = 2)
    - Track `mouse_button_pressed` start position; draw semi-transparent green rectangle via `draw_rect()` in `_draw()`
    - On release: project 2D rect to 3D frustum, call `SelectionManager.handle_drag_select(frustum)` to get unit list (≤ 40 units)
    - Wire result to `SelectionPanel.set_selection()`
    - _Requirements: 13.1_

  - [ ] 5.2 Implement PlacementPreviewIndicator
    - Create `res://nodes/world/PlacementPreviewIndicator.tscn` + `.gd` extending `Node3D`
    - `start_placement(building_type)`: instantiate ghost `MeshInstance3D` from building data + `_interaction_ring` (radius 2.0 wu)
    - `_process()`: raycast terrain each frame via `PhysicsRayQueryParameters3D` (layer 3 = terrain); update `global_position`
    - `_check_placement_valid()`: call `PlacementValidator.is_valid(pos, type, player_id)`. The autoload returns false when the terrain check fails or `CanAfford` fails. Do not pass a stockpile object.
    - Apply `VALID_COLOR = Color(0.2, 1.0, 0.2, 0.6)` or `INVALID_COLOR = Color(1.0, 0.2, 0.2, 0.6)` to ghost mesh material
    - Hide preview (not disable process) when raycast misses terrain
    - Stop placement on Escape without sending command
    - Left click on valid position → send `BuildCommand`, stop placement
    - _Requirements: 11.1, 11.2, 11.3, 11.4, 11.5, 11.6_

  - [ ]* 5.3 Write property test for PlacementPreviewIndicator — invalid conditions → red
    - **Property 8: Ghost mesh shows INVALID_COLOR when any placement condition fails**
    - For any combination of (slope > 15°, overlap exists, insufficient resources), assert `ghost_mesh.material.albedo_color == INVALID_COLOR`
    - Min 100 iterations with randomised invalid condition subsets
    - **Validates: Requirements 11.3**

  - [ ] 5.4 Implement 3D mouse picking (GameInputHandler)
    - Create `res://nodes/world/GameInputHandler.gd` extending `Node`; add to World3D scene
    - `_unhandled_input()`: on mouse press, build `PhysicsRayQueryParameters3D` from camera ray; `collision_mask = 0b111` (layers: 1=Units, 2=Buildings, 3=Terrain)
    - Left click → `SelectionManager.handle_left_click(collider, event.shift_pressed)`
    - Right click → `ContextCommandProcessor.handle_right_click(collider, hit_position, selected_ids)`
    - _Requirements: 14.1, 14.2, 14.3, 14.4, 14.5, 14.6_

  - [ ] 5.5 Implement context-sensitive right-click dispatch (ContextCommandProcessor)
    - Create `res://nodes/world/ContextCommandProcessor.gd`
    - Dispatch logic:
      - No selection → no-op
      - Target is terrain → `MoveCommand`
      - Target is enemy unit/building in VISIBLE fog → `AttackCommand`
      - Target is enemy unit/building in EXPLORED fog → `MoveCommand` (not attack)
      - Target is Resource node + Gatherer selected → gather move command
      - Target is friendly building under construction + Villager selected → build assist command
    - _Requirements: 14.1, 14.2, 14.3, 14.4, 14.5, 14.6_

  - [ ] 5.6 Implement TechTreeUI
    - Create `res://ui/popups/TechTreeUI.tscn` + `TechTreeUI.gd` on `Popup_Layer` (CanvasLayer layer = 4)
    - Use `GraphEdit` (read-only: `right_disconnects = false`) to render DAG
    - `populate(tech_tree, research_defs)`: clear and recreate `TechNode` children; position nodes at `(age_index * 220, row_index * 120)`; call `connect_node()` for each prerequisite edge; cap at 100 nodes with `push_warning()`
    - `TechNode` colors: Researched = gold, Available = white, Unavailable = gray, In-progress = blinking border
    - Hover on node → Tooltip: name, effect description, cost, time, prerequisites with ✓/✗
    - Click available node → send `ResearchCommand`, close UI
    - Click unavailable node → highlight unmet prerequisites with red border
    - Support pan (middle mouse drag) and zoom (scroll) within 50%–150% range
    - Open/close via hotkey T and Escape; returns focus to gameplay
    - _Requirements: 12.1, 12.2, 12.3, 12.4, 12.5, 12.6, 12.7_

  - [ ] 5.7 Checkpoint — Overlay & Input
    - Ensure all Phase 4 and Phase 5 tests pass; verify placement preview colour flips correctly; ask the user if questions arise.

- [ ] 6. Phase 6 — Menus
  - [ ] 6.1 Implement MainMenu
    - Create `res://ui/menus/MainMenu.tscn` + `MainMenu.gd`
    - Four buttons in order: "Ván Game Mới", "Tải Game", "Cài Đặt", "Thoát"; logo at top, version label at bottom-right
    - Navigation: arrow keys up/down move focus, Enter confirms, Tab/Shift+Tab also moves focus
    - "Ván Game Mới" → `UIStateManager.transition_to(GAME_SETUP)` with 0.3 s fade-in animation (`Tween`)
    - "Tải Game" → transition to `SAVE_LOAD_LOAD`
    - "Cài Đặt" → transition to `SETTINGS`
    - "Thoát" → `ConfirmationDialog` → `get_tree().quit()`
    - _Requirements: 15.1, 15.2, 15.3, 15.4, 15.5, 15.6_

  - [ ] 6.2 Implement GameSetupScreen
    - Create `res://ui/menus/GameSetupScreen.tscn` + `GameSetupScreen.gd`
    - Controls: Map Size dropdown (4 options), AI Difficulty dropdown (3 options), Civilization dropdown (from data config), Win Condition radio (3 options), Map Seed text field + "Random" button
    - Conditionally show: Wonder hold-time field when "Wonder Race" selected; Relic count spinner (1–9) when "Relics" selected
    - Right panel: Civilization preview — name, short description, bonus list; updates on dropdown change
    - "Start" → collect all params → `SimulationManager.initialize_game(params)` where `params` is the dictionary in interface-contract mục 4 → `UIStateManager.transition_to(IN_GAME)` in 0.5 s
    - "Back" → `UIStateManager.transition_to(MAIN_MENU)` with fade
    - Persist last-used options via `ConfigFile` at `user://game_setup.cfg`; auto-fill on `_ready()`
    - _Requirements: 16.1, 16.2, 16.3, 16.4, 16.5, 16.6_

  - [ ] 6.3 Implement PauseMenu
    - Create `res://ui/menus/PauseMenu.tscn` + `PauseMenu.gd`
    - Semi-transparent overlay rendered over HUD; five buttons: "Tiếp Tục", "Lưu Game", "Tải Game", "Cài Đặt", "Thoát ra Main Menu"
    - On open: send `SetGameSpeedCommand(0.0)`, store pre-pause speed in `UIStateManager._speed_before_pause`
    - "Tiếp Tục" / Escape → send `SetGameSpeedCommand(_speed_before_pause)`, close menu → `IN_GAME`
    - "Lưu Game" → transition to `SAVE_LOAD_SAVE` while staying paused
    - "Tải Game" → transition to `SAVE_LOAD_LOAD`
    - "Cài Đặt" → transition to `SETTINGS`
    - "Thoát" → ConfirmationDialog ("Unsaved progress will be lost") → reset sim → `MAIN_MENU`
    - _Requirements: 17.1, 17.2, 17.3, 17.4, 17.5_

  - [ ] 6.4 Implement SettingsScreen
    - Create `res://ui/menus/SettingsScreen.tscn` + `SettingsScreen.gd`
    - Three `TabContainer` tabs: "Đồ Họa", "Âm Thanh", "Điều Khiển"
    - Graphics tab: Resolution dropdown (populated via `DisplayServer.get_screen_size()` variants), quality dropdown (4 levels), Fullscreen toggle
    - Audio tab: Master / Music / SFX `HSlider` (0–100, step 5); show % label beside each
    - Controls tab: scrollable list of all `game_*` actions; each row shows action name + current key; click row → "Listening for key…" state → next `InputEventKey` remaps via `InputRemapper.remap_action()`
    - Conflict detected → ConfirmationDialog "Overwrite [other action]?" with Overwrite / Cancel
    - "Save" button → write via `ConfigFile`, apply resolution/fullscreen via `DisplayServer` calls, call `InputRemapper.save_bindings()`
    - "Reset to Defaults" → ConfirmationDialog → reload `data/default_keybindings.cfg`, reset sliders/dropdowns
    - "Back" → ConfirmationDialog if unsaved changes, else close
    - Tabs switching preserves unsaved values
    - Full keyboard navigation (Tab/Shift+Tab, Enter, Escape)
    - _Requirements: 18.1, 18.2, 18.3, 18.4, 18.5, 18.6, 18.7, 18.8_

  - [ ] 6.5 Implement SaveLoadScreen
    - Create `res://ui/menus/SaveLoadScreen.tscn` + `SaveLoadScreen.gd`
    - Display 11 slots vertically: Slots 1–10 + Autosave; each shows Thumbnail 128×72 (or "Empty" placeholder), slot name, save datetime, total playtime
    - Save mode: click occupied slot → ConfirmationDialog "Overwrite?" → `SimulationManager.SaveToFile()` → refresh slot display
    - Load mode: click occupied slot → `SimulationManager.LoadFromFile()` → `UIStateManager.transition_to(IN_GAME)`; on error → dialog with slot name + error detail (no crash)
    - Autosave slot disabled (greyed) in Save mode
    - Hover occupied slot → animate thumbnail scale 128×72 → 256×144 in 0.2 s via `Tween`
    - Escape / "Back" → return to caller (MainMenu or PauseMenu) via `UIStateManager.transition_to(previous_state)`
    - _Requirements: 19.1, 19.2, 19.3, 19.4, 19.5, 19.6, 19.7_

  - [ ] 6.6 Implement GameResultScreen
    - Create `res://ui/menus/GameResultScreen.tscn` + `GameResultScreen.gd`
    - Triggered by `diff.game_result != null` in HUD_Layer → `UIStateManager.transition_to(GAME_OVER)`
    - Title: "CHIẾN THẮNG!" (yellow) or "THẤT BẠI!" (red); winner name; total playtime
    - Entrance animation: title scales 0 → 1 in 0.5 s (`Tween`), then stats panel fades in over 0.3 s
    - Stats table: units created, units lost, resources gathered per type, highest Age reached, research completed
    - Three buttons: "Chơi Lại" → `GAME_SETUP` with same config; "Về Main Menu" → reset sim → `MAIN_MENU`; "Thoát" → `get_tree().quit()`
    - _Requirements: 20.1, 20.2, 20.3, 20.4, 20.5, 20.6_

  - [ ] 6.7 Checkpoint — Menus
    - Ensure all menu transitions follow the UIStateManager state machine; verify ConfigFile persistence for GameSetup and Keybindings; ask the user if questions arise.

- [ ] 7. Phase 7 — Data Models and Serialization
  - [ ] 7.1 Implement UIState resource and serialization
    - Create `res://models/UIState.gd` extending `Resource`
    - Fields: `unit_groups: Array[Array]` (9 elements), `game_speed_multiplier: float`, `age_advance_in_progress: bool`, `age_advance_progress: float`
    - Implement `to_dict() -> Dictionary` and `static from_dict(d: Dictionary) -> UIState`
    - `from_dict()` must handle missing keys gracefully by falling back to defaults (empty groups, speed 1.0)
    - Integrate with Save/Load: HUD_Layer provides `get_ui_state() -> UIState` and applies `apply_ui_state(state: UIState)` on load
    - _Requirements: 23.1, 23.2, 23.3, 23.4_

  - [ ]* 7.2 Write property test for UIState — serialization round-trip
    - **Property 9: UIState.from_dict(state.to_dict()) returns identical UIState**
    - Generate random valid UIState: random unit_id arrays per slot, random speed ∈ `{0.0, 0.5, 1.0, 1.5, 2.0}`, random age advance state
    - Assert all fields equal after round-trip
    - Min 100 iterations
    - **Validates: Requirements 23.3**

  - [ ] 7.3 Implement ActionDef and SaveSlotData models
    - Create `res://models/ActionDef.gd` extending `RefCounted` with all fields from design doc; `command_type: String` and `build_args() -> Dictionary`
    - Create `res://models/SaveSlotData.gd` with `slot_index`, `display_name`, `save_datetime`, `playtime_seconds`, `thumbnail: Texture2D`, `is_empty: bool`
    - _Requirements: 5.1, 19.1_

- [ ] 8. Phase 8 — HUD Area Budget Test
  - [ ]* 8.1 Write property test for HUD — total area ≤ 20% viewport
    - **Property 11: Sum of visible HUD element areas ≤ 20% of viewport**
    - For random supported viewport sizes `[1280, 3840] × [720, 2160]`, compute pixel area of all visible HUD `Control` nodes (ResourceBar, Minimap, SelectionPanel, ActionBar, AlertSystem), assert sum ≤ `0.2 × w × h`
    - Min 100 iterations
    - **Validates: Requirements 21.2**

- [ ] 9. Final Checkpoint
  - Ensure all tests pass across all phases
  - Verify UIStateManager rejects every invalid transition under property test
  - Confirm all autoloads register correctly in Project Settings
  - Ask the user if questions arise before considering implementation complete.

---

## Notes

- Tasks marked with `*` are optional and can be skipped for a faster MVP. Core implementation tasks must all be completed.
- All UI commands must route through `HUDLayer.submit_command(command_type, args)` → `SimulationManager.submit_command(command_type, args)`. GDScript must not construct a C# command record. Direct access to `WorldSimulation` or `GetCurrentSnapshot()` (except during game load) is forbidden.
- Property tests use GdUnit4 fuzz/property API and run a minimum of 100 iterations each.
- Unit tests use GdUnit4 scene tests; all test files live under `res://tests/ui/`.
- Checkpoints (tasks 2.8, 3.11, 5.7, 6.7) are validation gates — do not proceed to the next phase until they pass.
- `PlacementPreviewIndicator` runs in the World3D scene tree, not on a CanvasLayer; keep it separate from HUD_Layer.
- The `UnitGroupSlots` model is runtime-only and is NOT serialised directly into `WorldSnapshot`; it is reconstructed from `UIState.unit_groups` on load.

---

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1", "1.3", "1.5", "1.6"] },
    { "id": 1, "tasks": ["1.2", "1.4", "1.7"] },
    { "id": 2, "tasks": ["2.1", "7.3"] },
    { "id": 3, "tasks": ["2.2", "2.4", "2.5", "2.7", "7.1"] },
    { "id": 4, "tasks": ["2.3", "2.6", "7.2"] },
    { "id": 5, "tasks": ["3.1", "4.1", "6.1"] },
    { "id": 6, "tasks": ["3.2", "3.4", "3.6", "3.7", "4.2", "4.3", "6.2", "6.3", "6.4"] },
    { "id": 7, "tasks": ["3.3", "3.5", "3.8", "3.9", "3.10", "4.4", "6.5", "6.6"] },
    { "id": 8, "tasks": ["5.1", "5.2", "5.4", "5.5", "5.6"] },
    { "id": 9, "tasks": ["5.3", "8.1"] }
  ]
}
```

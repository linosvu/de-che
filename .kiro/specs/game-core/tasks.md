# Implementation Plan: game-core

## Overview

Implement the core gameplay systems of a 3D RTS game (Age of Empires 2-inspired) on Godot 4 using C# for deterministic simulation and GDScript for the bridge/rendering layer. Tasks are ordered by dependency across sequential phases. Camera, selection, minimap, and input are owned by `ux-ui`; the Phase 7 entries in this file are cross-spec checkpoints only. Testing runs throughout.

---

## Tasks

### Phase 1 — Foundation

- [x] 1. Set up Godot 4 project structure, solution files, and C# assembly
  - Create `res://` directory tree as defined in design: `core/simulation/`, `core/systems/`, `core/models/`, `core/commands/`, `core/ai/`, `core/persistence/`, `nodes/`, `ui/`, `data/`, `assets/`, `scenes/`, `tests/`
  - Add `.csproj` for C# assembly with .NET 8 target; add CsCheck NuGet reference
  - Add GdUnit4 addon reference in `project.godot`
  - Create placeholder `.gitkeep` files so all directories are tracked
  - _Requirements: 1 (all)_

- [x] 2. Implement core data models
  - [x] 2.1 Implement `UnitState`, `BuildingState`, `ResourceNodeState`, `Stockpile`, `ResourceCost` records in `core/models/`
    - Exact fields and types as specified in design document
    - Include all enums: `UnitBehavior`, `ArmorClass`, `FormationType`, `BuildingStatus`, `ResourceType`, `Age`, `FogStatus`
    - _Requirements: 1.7, 3, 4, 5, 6, 7_
  - [x]* 2.2 Write unit tests for data model construction and default values
    - Verify that default field values match design specification
    - _Requirements: 1.7_

- [x] 3. Implement `TickSystem`
  - [x] 3.1 Implement `TickSystem.cs` with `CurrentTick` counter (starts at 0), `GameSpeedMultiplier`, and `TryAdvance(deltaSeconds)` logic
    - Tick fires every `50ms ÷ GameSpeedMultiplier ± 2ms`
    - `SetGameSpeed` rejects values outside `{0.0, 0.5, 1.0, 1.5, 2.0}` and logs a warning; keeps previous value
    - When multiplier is 0.0, `TryAdvance` returns false without advancing tick
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.5, 1.6_
  - [x]* 3.2 Write property test for `TickSystem` — Property 2: Game speed multiplier validation
    - **Property 2: Game Speed Multiplier only accepts valid values**
    - **Validates: Requirements 1.4, 1.5**
    - _File: `tests/simulation/TickSystemTests.cs`_

- [x] 4. Implement `WorldSimulation` shell and `IGameCommand` interface
  - [x] 4.1 Implement `WorldSimulation.cs` with dictionaries for Units, Buildings, Resources, Stockpiles, TechTrees, FogStates, WinConfig
    - Implement `ProcessTick(commands)` stub that iterates all registered sub-systems in the order defined in the tick sequence diagram
    - Entity removal within same tick when HP ≤ 0 or resource depleted
    - _Requirements: 1.7, 1.8_
  - [x] 4.2 Implement all `IGameCommand` record types in `core/commands/`
    - `MoveCommand`, `AttackCommand`, `GatherCommand`, `BuildCommand`, `RepairCommand`, `PatrolCommand`, `StopCommand`, `HoldPositionCommand`, `ProduceUnitCommand`, `ResearchCommand`, `AdvanceAgeCommand`, `SetFormationCommand`, `SetGameSpeedCommand`, `CancelProductionCommand`
    - _Requirements: 12.1 (AI uses same API as player)_
  - [x] 4.3 Add patrol and repair behavior on the records from task 4.2
    - `PatrolCommand` carries at least 2 waypoints; rejected with no behavior change if fewer than 2 provided
    - `RepairCommand` targets a Complete building with CurrentHp < MaxHp
    - _Requirements: 3.7, 8.10_

- [x] 5. Implement `DataRegistry` — JSON config loader
  - Load and parse `data/units/*.json`, `data/buildings/*.json`, `data/tech_tree.json` at startup
  - Provide typed accessors: `GetUnitConfig(string type)`, `GetBuildingConfig(string type)`, `GetResearchConfig(string id)`
  - Create stub JSON files for `villager.json`, `militiaman.json`, `spearman.json`, `archer.json`, `town_center.json`, `barracks.json`, `house.json`
  - Schema là schema chung ở `interface-contract.md` mục 6 (stats và art trong cùng một file)
  - _Requirements: 3.4, 4.5, 8.9, 9.5, 10 (all), 11 (all)_

- [x] 6. Implement `SimulationManager` C# Node and wire to Godot Main scene
  - [x] 6.1 Implement `SimulationManager.cs` as a Godot C# Node with `[Signal] TickCompleted(SimulationDiffProxy)`, `InitializeGame(Dictionary)`, `SubmitCommand(string, Dictionary)`, `SubmitCommand(IGameCommand)`, `GetCurrentSnapshot()`, `SetGameSpeed()`, `SaveToFile()`, `LoadFromFile()`, `IsPlacementValid()`, `CanAfford()`, `LocalPlayerId`
    - Connect `TickSystem.TryAdvance()` to Godot `_Process()` callback
    - _Requirements: 1.1, 1.3_
  - [x] 6.2 Create `Main.tscn` scene tree with `SimulationManager` node, `World3D` placeholder, `HUD` placeholder
    - _Requirements: 1 (architecture)_
  - [x] 6.3 Implement `SimulationDiffProxy.cs` — GodotObject wrapper for C#→GDScript marshaling
    - Create `res://nodes/SimulationDiffProxy.cs` extending `GodotObject`
    - Expose all `SimulationDiff` fields as Godot-compatible types: `UpdatedUnits` / `UpdatedBuildings` / `UpdatedResources` (Array of Dictionary), `RemovedUnitIds` / `RemovedBuildingIds` / `RemovedResourceIds` (Array of int), `UpdatedStockpiles` / `UpdatedFogStates` / `GameResult` (Dictionary), `PlayerAgeUpdates` / `Alerts` (Array of Dictionary), `Tick` (int), `GameSpeedMultiplier` (float)
    - Implement static factory `From(SimulationDiff diff)` that populates all fields
    - Update `SimulationManager` `[Signal]` declaration to use `SimulationDiffProxy` instead of raw `SimulationDiff`
    - _Requirements: 1 (C#↔GDScript interop)_

- [x] 7. Checkpoint — Foundation complete
  - Ensure `TickSystem` advances correctly at 20 tick/s (speed 1×), game speed commands work, `WorldSimulation.ProcessTick()` runs without errors, all commands instantiate correctly.
  - Before starting Phase 3, run the 500-unit rendering spike in `interface-contract.md` mục 9 and record the FPS. If it is under 30, LOD2 uses MultiMesh before task 13.

---

### Phase 2 — Map & Terrain

- [ ] 8. Set up Terrain3D + NavigationMesh
  - [ ] 8.1 Install Terrain3D plugin, create `World3D/Terrain` node with `NavigationRegion3D` child in `Main.tscn`
    - Configure terrain size to support 512–2048 world units (multiples of 512)
    - HeightMap Y range 0.0–50.0, resolution ≥ 1 sample/4 wu
    - _Requirements: 2.1, 2.5_
  - [ ] 8.2 Implement `TerrainTypeMap` — encode each surface region to one of 7 `Terrain_Type` values via Terrain3D material layers
    - `Đất_Bằng`, `Rừng`, `Nước_Nông`, `Nước_Sâu`, `Đồi`, `Đá`, `Đầm_Lầy`
    - Mark `Nước_Sâu` and `Đá` as non-navigable so NavigationMesh bake excludes them
    - _Requirements: 2.2, 2.3_
  - [x] 8.3 Attach `NavigationObstacle3D` to building/resource placeholders for dynamic avoidance
    - `WorldRenderer` adds `NavigationObstacle3D` when spawning building/resource nodes (placeholder scenes; dedicated `.tscn` shells come from art-pipeline)
    - Obstacle frees with the node when destroyed/depleted
    - This replaces any runtime rebake approach — do NOT call `NavigationRegion3D.bake_navigation_mesh()` at runtime for individual entity changes
    - _Requirements: 2.3 (units avoid buildings and resource nodes dynamically)_

- [ ] 9. Implement map generation and Resource node placement
  - [x] 9.1 Implement `MapGenerator.cs` — deterministic flat map from 32-bit signed seed (heightmap/Terrain3D deferred; same seed → identical layout)
    - Same seed + same game version → identical resource/building layout
    - _Requirements: 2.9_
  - [x] 9.2 Implement `ResourceNodePlacer.cs` — place resource clusters and nodes
    - Campaign/scenario: fixed cluster positions from config (`maps/*.json`)
    - Skirmish/multiplayer: cluster positions derived from map seed
    - Place starting + mid clusters per player (Arabia-lite hybrid); each tree is its own node; gold/stone one node per cluster with AOE-like amounts; total ≤ `MaxNodesFor(size, players)`
    - Ghi kết quả ra đúng schema `res://maps/<id>.json` ở design.md, mục "Bản đồ độc lập". Không spawn thẳng vào `WorldSimulation`
    - _Requirements: 2.7, 2.8_

- [ ] 9.3 Bản đồ độc lập — file JSON, editor thủ công, game tải khi mở ván
  - Kỹ thuật nằm ở `game-core/design.md`, mục "Bản đồ độc lập". Làm trên mặt phẳng hiện tại, không chờ Terrain3D. Đồi là trường thêm vào cùng `format` sau này
  - [x] 9.3.1 `MapLoader` trong `core/map/`: đọc `res://maps/<id>.json`, trả dữ liệu thuần, từ chối file thiếu nhà chính, chồng footprint, ra ngoài `size`, hoặc `type` không có trong data. Test cùng file cho cùng trạng thái mở ván
    - _Requirements: 2.7_
  - [x] 9.3.2 `initialize_game` nhận `map_id` và spawn dân, nhà, kho bằng API sẵn có. Scene nướng navmesh theo `size` của file trước khi chơi
    - _Requirements: 2.7_
  - [x] 9.3.3 `scenes/tools/MapEditor.tscn`: đặt và xóa nhà chính, gỗ, hươu, vàng, đá trên lưới 1 wu, lưu và mở lại cùng file. Editor không chạy tick
    - _Requirements: 2.7_
  - [x] 9.3.4 Một bản đồ mẫu chơi được từ file, thay cho cụm tài nguyên đặt tay trong sân chơi
    - _Requirements: 2.7, 2.8_

- [ ] 10. Implement `FogOfWarSystem` (C#)
  - [ ] 10.1 Implement `FogOfWarSystem.cs` `ComputeForPlayer()` — compute per-pixel `FogStatus` array (Unseen/Explored/Visible) from unit and building LOS radii
    - Resolution = 1 pixel per 4 wu; LOS comes from unit/building config and falls back to 6.0 wu only when absent
    - Initialize all pixels to `Unseen` at game start, then open Visible for starting units/buildings
    - Pixels covered by no current LOS transition from Visible → Explored
    - _Requirements: 2.10, 2.11, 2.12, 2.14_
  - [ ] 10.2 Implement `HasLineOfSight()` 3D raycast occlusion check in `FogOfWarSystem.cs`
    - If terrain between observer and target has Y > observerY + 2.0 wu → blocked
    - Apply to both LOS fog reveal and unit visibility
    - _Requirements: 2.13, 2.15_

- [ ] 11. Implement `FogOfWarOverlay` (GDScript)
  - Implement `nodes/fog/FogOfWarOverlay.gd` — update `FogTexture` (render texture on `SubViewport`) from `FogOfWarState` data each tick
  - Three visual states: Visible = 100% brightness, Explored = 40% brightness, Unseen = 0% (black)
  - Hide enemy `UnitNode3D` and `BuildingNode3D` meshes in Explored/Unseen regions
  - _Requirements: 2.10, 2.13_

- [ ] 12. Checkpoint — Map & Terrain complete
  - Terrain renders in 3D, NavigationMesh baked correctly (Nước_Sâu/Đá excluded), fog initializes to black, starting units reveal Visible circle, explored areas dim to 40%.

---

### Phase 3 — Units

- [ ] 13. Implement `UnitNode3D` scene and `WorldRenderer`
  - [ ] 13.1 Create `UnitNode3D.tscn` as `Node3D` with children: `MeshInstance3D`, `AnimationPlayer`, `PickArea` (`Area3D` with `CollisionShape3D`/CapsuleShape3D), `SelectionIndicator`
    - Do not add NavigationAgent3D, DetectionRange, or AttackRange. WorldRenderer sets position from the simulation diff.
    - Animation states: Idle, Walk, Attack, Die — cosmetic only
    - _Requirements: 3 (all)_
  - [ ] 13.2 Implement `nodes/WorldRenderer.gd` with `apply_diff(diff)`, `spawn_unit()`, `despawn_unit()`, `spawn_building()`, `despawn_building()`, `update_fog_texture()`
    - Connect to `SimulationManager.tick_completed` signal
    - _Requirements: 1 (rendering architecture)_
  - [ ] 13.3 Create `FogQueryBus.gd` autoload singleton
    - File path: `res://autoloads/FogQueryBus.gd`
    - Implement `update(fog_states: Dictionary)` — called by `WorldRenderer` each tick with `diff.updated_fog_states`; stores pixel data keyed by player_id
    - Implement `get_fog_status(world_pos: Vector3, player_id: int) -> int` — returns 0 (Unseen), 1 (Explored), or 2 (Visible) by mapping world position to pixel index
    - Implement `is_visible(world_pos: Vector3, player_id: int) -> bool` — convenience wrapper
    - Register in `project.godot` autoloads; `UnitNode3D` and `BuildingNode3D` call `FogQueryBus.get_fog_status()` to decide whether to show their mesh
    - _Requirements: 2.10, 2.13_
  - [ ] 13.4 Create `PlacementValidator.gd` autoload singleton
    - File path: `res://autoloads/PlacementValidator.gd`
    - Implement `is_valid(world_pos: Vector3, building_type: String, player_id: int) -> bool` — true only when `SimulationManager.IsPlacementValid()` and `CanAfford()` both return true
    - Add `public bool IsPlacementValid(Vector3 position, string buildingType, int playerId)` method to `SimulationManager.cs` — checks Terrain_Type ∈ {Đất_Bằng, Đồi}, slope ≤ 15°, no overlap with existing entities
    - Register `PlacementValidator` in `project.godot` autoloads; placement preview GDScript calls `PlacementValidator.is_valid()` each frame
    - _Requirements: 8.1, 8.2_

- [ ] 14. Implement `Pathfinder` system
  - [x] 14.1 Implement `IPathService` and `nodes/GodotNavigationPathService` (NavigationServer3D). `Pathfinder` in `core/` only calls the interface and stores the waypoint list on the unit
    - Path must be computed within 100ms wall-clock per unit
    - _Requirements: 3.1, 3.2_
  - [ ] 14.2 Implement `FindNearestReachable()` fallback — min XZ distance to destination, tiebreak X asc then Z asc
    - If path fully blocked, notify player "destination unreachable" via `SimulationDiff.Alerts`
    - _Requirements: 2.4, 3.3_
  - [ ] 14.3 Implement group move dispatch — assign each unit a unique offset destination within 4.0 wu radius of target; overflow units keep original destination
    - Cancel current path immediately on new move command (same tick)
    - _Requirements: 3.5, 3.6_
  - [ ] 14.4 Implement Patrol behavior in `WorldSimulation.ProcessMovement()`
    - On `PatrolCommand`: validate ≥ 2 waypoints; if fewer, reject and leave unit behavior unchanged (Req 3.9)
    - Store waypoint list and current waypoint index on `UnitState`; unit moves to each waypoint in order, wraps back to index 0 after the last (Req 3.7)
    - While patrolling: auto-attack nearest enemy in `Attack_Range` using the same target-selection priority as normal auto-attack; resume patrol to next waypoint when no targets remain (Req 3.8)
    - When a patrolling unit receives `MoveCommand`, `AttackCommand`, or a stop command: cancel patrol immediately in the same tick and execute the new command (Req 3.10)
    - Add `Patrolling` value to `UnitBehavior` enum; store `SimVec3[] PatrolWaypoints` and `int PatrolWaypointIndex` on `UnitState`
    - _Requirements: 3.7, 3.8, 3.9, 3.10_

- [x] 15. Implement `CombatSystem`
  - [x] 15.1 Implement `CombatSystem.cs` `CalcDamage()` — `max(1, (Damage + Bonus_vs_ArmorClass) - Armor)` for all 5 armor classes (Infantry, Cavalry, Siege, Building, Warship)
    - Support `DamageBonus` per armor class from data config (0–999)
    - _Requirements: 4.2, 4.8_
  - [x] 15.2 Implement `CalcHeightBonus()` — deltaY = attackerY − targetY; >10.0 → ×1.5, >5.0 → ×1.25, ≤5.0 → ×1.0
    - _Requirements: 2.6_
  - [x] 15.3 Implement auto-attack logic in `WorldSimulation.ProcessCombat()`
    - Auto-attack nearest enemy within `Attack_Range` (1 tick after detection), tiebreak by lowest `Unit_ID`
    - Skip if unit is in `HoldPosition` behavior
    - Apply `Cooldown` (0.1–60.0s per config); unit deals no damage during cooldown
    - Ranged units (Archer, Trebuchet): measure Attack_Range as 3D distance + raycast LOS check
    - On target death or out-of-range: pick new nearest target after 1 tick; if none, set behavior to Idle
    - Remove unit from WorldSimulation same tick HP ≤ 0
    - _Requirements: 4.1, 4.3, 4.4, 4.5, 4.6, 4.7_
  - [x]* 15.4 Write property test for `CombatSystem` — Property 3: Damage formula
    - **Property 3: CalcDamage always returns max(1, (Damage + Bonus) - Armor)**
    - **Validates: Requirements 4.2, 4.8**
    - _File: `tests/simulation/CombatSystemTests.cs`_
  - [x]* 15.5 Write property test for `CombatSystem` — Property 4: Height bonus
    - **Property 4: CalcHeightBonus returns correct multiplier for all deltaY ranges**
    - **Validates: Requirements 2.6**
    - _File: `tests/simulation/CombatSystemTests.cs`_

- [ ] 16. Implement `FormationSystem`
  - [ ] 16.1 Implement `Pathfinder.ComputeFormationOffsets()` — compute per-unit `Vector3` destination offsets for Line, Box, Scatter formations
    - Highest-Speed unit is anchor (center position)
    - Snap each destination Y to NavigationMesh surface at XZ
    - Maintain XZ spacing = 2.0 wu ± 0.5 wu between adjacent units
    - Minimum unit counts: Line/Scatter ≥ 2, Box ≥ 4; if below minimum, skip formation and move independently
    - _Requirements: 5.1, 5.2, 5.3, 5.4_
  - [ ] 16.2 Implement formation gap-filling — when a unit in formation is destroyed, recalculate offsets for remaining units within 3 ticks
    - If a unit's assigned destination is terrain-blocked, find nearest free NavigationMesh position within 4.0 wu XZ
    - _Requirements: 5.5, 5.6_
  - [ ]* 16.3 Write property test for `FormationSystem` — Property 11: Formation spacing
    - **Property 11: Adjacent units in valid formation maintain 2.0 wu XZ spacing ± 0.5 wu**
    - **Validates: Requirements 5.4**
    - _File: `tests/simulation/FormationTests.cs`_

- [ ] 17. Implement Tick Determinism
  - [ ] 17.1 Audit `WorldSimulation.ProcessTick()` to ensure all sub-system calls are deterministic: no `System.Random`, no `DateTime.Now`, no hash-order iteration (use sorted collections or explicit ordering)
    - _Requirements: 1.9_
  - [ ]* 17.2 Write property test for `TickSystem` — Property 1: Determinism
    - **Property 1: Two independent WorldSimulation instances with same initial state and commands produce identical state after N ticks**
    - **Validates: Requirements 1.9**
    - _File: `tests/simulation/TickSystemTests.cs`_

- [ ] 18. Checkpoint — Units complete
  - Units spawn, navigate terrain via NavigationMesh, auto-attack enemies, form formations, and simulation runs deterministically with correct combat math.

---

### Phase 4 — Economy

- [ ] 19. Implement `ResourceSystem`
  - [x] 19.1 Implement `ResourceSystem.cs` `ProcessGathering()` — auto-gather if 3D distance ≤ Interaction_Radius (2.0 wu); rate from data config (resources/tick)
    - After carrying 10 units, move to nearest storage building (XZ distance) and deposit
    - If no valid storage building exists, stop at current position and wait
    - On deposit: clamp stockpile at 99,999; excess is lost
    - On resource node depleted (amount = 0): remove node next tick; gatherer deposits partial carry
    - _Requirements: 6.3, 6.4, 6.5, 6.6, 6.7_
  - [x] 19.2 Implement `TrySpend()` static method — reject spend if any resource type is insufficient; return reason string
    - Stockpile query must complete within 1ms
    - _Requirements: 6.8, 6.9_
  - [x] 19.3 Implement `AddToStockpile()` static method — `Math.Min(current + amount, 99_999)`
    - _Requirements: 6.2, 6.6_
  - [x]* 19.4 Write property test for `ResourceSystem` — Property 5: Stockpile cap
    - **Property 5: AddToStockpile never exceeds 99,999 regardless of amount added**
    - **Validates: Requirements 6.2, 6.6**
    - _File: `tests/simulation/StockpileTests.cs`_
  - [x]* 19.5 Write property test for `ResourceSystem` — Property 9: Spend rejection
    - **Property 9: TrySpend returns false and leaves stockpile unchanged when cost > current for any resource type**
    - **Validates: Requirements 6.8**
    - _File: `tests/simulation/StockpileTests.cs`_
  - [x] 19.6 Implement `PopulationSystem.cs`
    - Implement `ComputePopCap(IEnumerable<BuildingState> buildings, int playerId) -> int` — sum population capacity of all Complete buildings for the player; Town Center: 10, House: 5, Castle: 20; cap total at 200 (Req 7.1, 7.3)
    - Implement `ComputeCurrentPop(IEnumerable<UnitState> units, int playerId) -> int` — count living units for the player (Req 7.2)
    - Implement `CanProduceUnit(Stockpile stockpile, IEnumerable<BuildingState> buildings, int playerId, string unitType, out string reason) -> bool` — returns false with message "Dân số đã đạt giới hạn (X/Y)" when CurrentPop ≥ PopCap (Req 7.4)
    - Call `PopulationSystem.ComputePopCap()` and `ComputeCurrentPop()` each tick and write results into `Stockpile.PopulationCap` / `Stockpile.CurrentPopulation`; update these fields in `SimulationDiff` via `UpdatedStockpiles`
    - When a building providing population is destroyed and new PopCap < CurrentPop: do NOT destroy existing units; only block new production until PopCap > CurrentPop again (Req 7.7)
    - Expose `CurrentPopulation` and `PopulationCap` in `Stockpile` record (already defined in design) so HUD can display "X / Y" (Req 7.8)
    - Wire `ProductionQueueSystem` to call `CanProduceUnit()` before queuing any unit; reject with player-visible message if over cap (Req 7.4)
    - _Requirements: 7 (all)_

- [ ] 20. Implement `BuildingNode3D` scene and placement preview
  - [ ] 20.1 Create `BuildingNode3D.tscn` scene: `StaticBody3D → MeshInstance3D, AnimationPlayer, CollisionShape3D, NavigationObstacle3D, ConstructionQueueUI`
    - Interaction range is computed in C# from the nearest footprint edge; do not add a `ProductionRange` sphere
    - Animation states: UnderConstruction, Complete
    - _Requirements: 8 (all)_
  - [x] 20.2 Implement `PlacementSystem.cs` — validate building placement: Terrain_Type ∈ {Đất_Bằng, Đồi} with slope ≤ 15°, no overlap with existing units/buildings/resources
    - Visual preview via GDScript: snap to terrain surface at cursor WorldPosition, tint green (valid) or red (invalid)
    - On confirm: deduct resource cost from Stockpile immediately
    - _Requirements: 8.1, 8.2, 8.3_

- [x] 21. Implement `ConstructionSystem`
  - [x] 21.1 Implement `ConstructionSystem.cs` `ProcessConstruction()` — when Villager within 2.0 wu of building, transition to `UnderConstruction`, HP starts at 1 and increases over time per config
    - Multi-villager acceleration: `rate_base × (1 + 0.5 × N_extra)`, capped at 5 villagers total (max 3× base rate)
    - When HP reaches max → transition to `Complete`
    - _Requirements: 8.4, 8.5, 8.6_
  - [x] 21.2 Implement construction interruption handling
    - Building HP → 0 while under construction: remove building, refund 50% resource cost
    - Villager destroyed during construction: building holds HP, transitions to waiting state
    - _Requirements: 8.7, 8.8_
  - [x] 21.3 Implement repair logic in `ConstructionSystem.cs`
    - On `RepairCommand`: assign the specified Villager to repair the target building; building must be in `Complete` status with `CurrentHp < MaxHp`
    - While Villager is within `Interaction_Radius` (2.0 wu) of the building: increase HP each tick at 50% of the building's base construction rate (from data config) (Req 8.10)
    - When HP reaches `MaxHp`: stop repair automatically and transition Villager to `Idle` in the same tick (Req 8.11)
    - Buildings do NOT self-repair passively — HP increases only while an assigned Villager is within range (Req 8.12)
    - _Requirements: 8.10, 8.11, 8.12_

- [x] 22. Implement `ProductionQueue` (Construction_Queue)
  - [x] 22.1 Implement `ProductionQueueSystem.cs` `ProcessProduction()` — max 10 items per building, deduct resources on enqueue, start production next tick when queue was empty
    - On completion: spawn unit at `ExitOffset` WorldPosition, auto-start next queue item
    - Cancel unstarted item: refund 100%; cancel in-progress: refund 50%
    - _Requirements: 9.1, 9.2, 9.3, 9.4, 9.5, 9.6, 9.7_
  - [x] 22.2 Implement exit-blocking logic — if exit WorldPosition blocked: wait up to 10 ticks, then search nearest free NavigationMesh position within 6.0 wu; if still blocked after 10 ticks, halt queue and alert player
    - _Requirements: 9.8, 9.9_
  - [x]* 22.3 Write property test for `ProductionQueue` — Property 10: Queue capacity
    - **Property 10: ConstructionQueue never exceeds 10 items; 11th enqueue is rejected**
    - **Validates: Requirements 9.1**
    - _File: `tests/simulation/ProductionQueueTests.cs`_

- [ ] 23. Checkpoint — Economy complete
  - Villagers gather resources, deposit to storage, buildings are placed/constructed, production queues produce units correctly, all resource transactions enforce limits.

---

### Phase 5 — Progression

- [ ] 24. Implement `TechTreeSystem`
  - [x] 24.1 Implement `TechTreeSystem.cs` with DAG structure loaded from `data/tech_tree.json`
    - `CanResearch()` — check prerequisites (all completed) + resource availability; return missing prereqs and resource deficit
    - `ApplyResearch()` — apply effect to all existing and future units/buildings of that player within 1 tick
    - Block second Research enqueue while one is in progress at same building
    - Cancel research: refund 50%
    - _Requirements: 10.2, 10.5, 10.6, 10.7, 10.8_
  - [x] 24.2 Implement `CanAdvanceAge()` and age-up progression
    - Age transitions: Bronze→Feudal (Town Center + 500 Food), Feudal→Castle (2 Feudal buildings + 800 Food + 200 Gold), Castle→Imperial (3 Castle buildings + 1000 Food + 800 Gold)
    - Age-up takes 60s real-time at speed 1×; Hard AI reduces wait by 20%
    - On completion: unlock all units, buildings, research in new age
    - Tech tree state saved to Snapshot
    - _Requirements: 10.1, 10.3, 10.4, 10.9_
  - [ ] 24.3 Implement `CivilizationSystem.cs`
    - Load all `data/civilizations/*.json` files at startup in `DataRegistry`; each file defines bonus modifiers: gather rate multiplier (0.5–2.0), research cost reduction (0–50%), unit stat deltas (Damage, Armor, Speed — absolute or percent), building cost reduction (0–30%) (Req 11.1)
    - At tick 0: apply the selected Civilization's bonuses to all starting units and buildings of that player; log a warning and assign the first alphabetical Civilization if none selected (Req 11.2, 11.5)
    - Whenever a new unit is spawned: apply the owning player's Civilization bonuses immediately (Req 11.3)
    - When a Research effect is applied: apply Civilization bonus first, then Research bonus on top to ensure correct stacking (Req 11.4)
    - Store the chosen Civilization ID per player in `Snapshot` so bonuses are restored on load (Req 11.6)
    - _Requirements: 11 (all)_
  - [ ] 24.4 Create stub civilization JSON data files
    - Create `data/civilizations/default.json` — all bonus fields set to neutral values (gather multiplier 1.0, research discount 0%, no unit stat deltas, building discount 0%)
    - Create `data/civilizations/vietnam.json`, `mongolia.json`, `byzantine.json`, `japan.json` with the bonuses defined in `game-design/game-design-document.md` section 8, limited to fields in interface-contract mục 6. Do not add `franks.json`. Bonuses that target Monk, fishing ships, or naval are omitted.
    - _Requirements: 11.1_

- [ ] 25. Implement `WinConditionSystem`
  - [ ] 25.1 Implement `WinConditionSystem.cs` `CheckWinCondition()` — evaluated every tick
    - Annihilation: player wins when all enemy Town Centers AND Villagers are destroyed
    - Wonder Race: player wins if Wonder HP > 0 continuously for 600s (speed 1×); if owner eliminated, stop timer and destroy Wonder
    - Relics: player wins if controlling configured Relic count (1–9) for 600s (speed 1×)
    - Lose condition: all own Town Centers + Villagers destroyed → player eliminated immediately
    - On win/lose: stop simulation within 1 tick; emit `GameResult` in `SimulationDiff`
    - _Requirements: 14.1, 14.2, 14.3, 14.4, 14.5, 14.6_
  - [x] 25.2 Create result screen GDScript — display winner name, total game time, "Play Again" / "Exit" buttons when `GameResult` received
    - _Requirements: 14.3_

- [ ] 26. Checkpoint — Progression complete
  - Tech tree researches apply correctly, age-up unlocks new content, win/lose conditions trigger and display result screen.

---

### Phase 6 — AI

- [ ] 27. Implement `AIController`
  - [x] 27.1 Implement `AIController.cs` `DecideActions()` — submits commands via `IGameCommand` API only, no direct WorldSimulation access
    - Decision interval: Easy = every 10 ticks, Normal/Hard = every 5 ticks
    - CPU budget: ≤ 10ms per decision cycle
    - _Requirements: 12.1, 12.7_
  - [ ] 27.2 Implement economic AI behavior
    - While Gatherer : total population < 40% (Bronze or Feudal age), prioritize producing Gatherers over military in next decision cycle
    - When resources + buildings available, issue age-up command within 3 decision cycles before any military training (Hard AI: age-up wait −20%)
    - _Requirements: 12.3, 12.4_
  - [ ] 27.3 Implement military AI behavior
    - Defend: when enemy detected within 120.0 wu of AI Town Center, dispatch nearest military unit within 3 ticks
    - Attack: every 3 real-time minutes from game start or last attack, launch attack wave with ≥ 5 military units
    - _Requirements: 12.5, 12.6_
  - [x] 27.4 Implement AI error isolation — wrap decision logic in try/catch; on exception: log to `SimulationDiff.Alerts`, skip cycle, game continues
    - _Requirements: 12.8_

- [ ] 28. Checkpoint — AI complete
  - AI opponent builds economy, advances ages, defends territory, and attacks player; errors in AI do not crash the game.

---

### Phase 7 — Camera & Input

Owned by `ux-ui` (tasks phase 4 and 5, plus camera controller). Do not implement these systems in game-core.

- [ ] 29. Camera movement, zoom, and yaw — see `ux-ui` and requirement 13.1–13.4
- [ ] 30. Selection, groups, and Space event-jump — see `ux-ui` requirement 13 and interface-contract mục 7. Single press of 1–9 does not move the camera. Pause is `P`, not Space.
- [ ] 31. Checkpoint — confirmed by the ux-ui checkpoints, not by a second implementation here

---

### Phase 8 — Save / Load

- [ ] 32. Implement `SaveSystem`
  - [x] 32.1 Implement `SaveSystem.cs` `Save()` — serialize `WorldSnapshot` to JSON (valid, parseable by standard JSON parsers)
    - All fields written including defaults (zero, empty string, Vector3.ZERO)
    - Vector3 precision: 4 decimal places
    - Complete within 2s for ≤ 500 units + 200 buildings
    - _Requirements: 15.1, 15.2, 15.4, 16.1, 16.2, 16.4_
  - [x] 32.2 Implement `ComputeChecksum()` — SHA-256 of full Snapshot content; stored in `WorldSnapshot.Checksum` header field
    - _Requirements: 16.5_
  - [ ] 32.3 Implement save slot management — 10 manual slots + 1 autosave slot; each slot stores name, datetime, 128×72 thumbnail screenshot
    - Autosave fires every 5 real-time minutes from last save/autosave; overwrites autosave slot only
    - Validate save path and write permissions; on failure: display descriptive error, do not crash
    - _Requirements: 15.2, 15.3, 15.8, 15.9_
  - [x] 32.4 Implement autosave timer in `SimulationManager._Process()`
    - Track elapsed wall-clock time since last save or autosave using a `float _autosaveTimer` field incremented in `_Process(delta)`
    - When `_autosaveTimer` reaches 300 seconds (5 minutes): emit `[Signal] AutosaveRequested` signal and reset the timer
    - `HUDLayer` (GDScript) connects to `AutosaveRequested` and calls `SimulationManager.SaveToFile()` targeting the dedicated autosave slot
    - Timer resets to 0 on any manual save so autosave does not fire within 5 minutes of a manual save
    - _Requirements: 15.9_

- [ ] 33. Implement `LoadSystem`
  - [x] 33.1 Implement `LoadSystem.cs` `Load()` — deserialize JSON Snapshot, verify SHA-256 checksum; on mismatch or missing required fields: reject and display specific error (checksum mismatch / missing field name), do not crash
    - _Requirements: 15.7, 16.2_
  - [x] 33.2 Implement `WorldSimulation` restore from `WorldSnapshot` — full state restoration within 5s; resume from saved tick with all AI state and in-progress actions restored
    - _Requirements: 15.5, 15.6_
  - [x]* 33.3 Write property test for `SaveSystem` — Property 6: Serialization round-trip
    - **Property 6: serialize → deserialize → serialize produces byte-for-byte identical output**
    - **Validates: Requirements 16.2, 16.3**
    - _File: `tests/simulation/SerializationTests.cs`_
  - [x]* 33.4 Write property test for `SaveSystem` — Property 7: Default fields always written
    - **Property 7: JSON output contains all fields including those with default/zero values**
    - **Validates: Requirements 16.4**
    - _File: `tests/simulation/SerializationTests.cs`_
  - [x]* 33.5 Write property test for `SaveSystem` — Property 8: Checksum integrity
    - **Property 8: Any single-byte modification to Snapshot content produces a different checksum**
    - **Validates: Requirements 15.7, 16.5**
    - _File: `tests/simulation/SerializationTests.cs`_

- [ ] 34. Checkpoint — Save/Load complete
  - Game saves to JSON with checksum, loads and resumes from exact tick, autosave fires correctly, corrupted files are rejected with descriptive errors.

---

### Phase 9 — Testing (runs in parallel with all phases)

- [ ] 35. Set up CsCheck and GdUnit4 test harnesses
  - [ ] 35.1 Create `tests/simulation/` directory, add `*.Tests.csproj` referencing CsCheck and the simulation assembly
    - Add helper `GenWorldSnapshot()` generator for property tests
    - _Requirements: (testing infrastructure)_
  - [ ] 35.2 Create `tests/unit/` directory with GdUnit4 test runner configuration
    - _Requirements: (testing infrastructure)_

- [ ] 36. Write GdUnit4 integration tests (GDScript)
  - [ ]* 36.1 Camera, selection, and minimap input tests live in `ux-ui` (`tests/ui/`), not here
    - _Requirements: 13 (behavior contract only)_
  - [ ]* 36.2 Write fog visual tests — FogTexture updates when units move, explored areas dim correctly
    - _File: `tests/unit/test_fog_visual.gd`_
    - _Requirements: 2.10, 2.11, 2.12_
  - [ ]* 36.3 Write SimulationManager ↔ WorldRenderer signal flow tests
    - Verify `tick_completed` signal triggers `apply_diff()` with correct data
    - _Requirements: 1 (architecture)_
  - [ ]* 36.4 Write HUD tests — stockpile display, queue countdown, alert overlay
    - _Requirements: 6.9, 9.3, 9.9_

- [ ] 37. Final checkpoint — All tests pass
  - All CsCheck property tests pass (minimum 100 iterations each). All GdUnit4 tests pass. Game runs at ≥30 FPS with 500 units + 200 buildings on a 2048×2048 map.

---

## Notes

- Tasks marked with `*` are optional and can be skipped for a faster MVP
- Each task references specific requirements for full traceability
- Property tests validate universal correctness properties; unit tests validate specific examples and edge cases
- Phases 7 (camera and input) is implemented in `ux-ui`, not here. Phase 9 (testing) runs in parallel with Phases 2–5
- C# code under `core/` has zero Godot dependency — pathfinding is behind `IPathService`. The Godot adapter lives in `nodes/`
- All errors in C# simulation must be channeled through `SimulationDiff.Alerts`, never thrown to Godot main thread

### v1 Scope Decisions

- **Naval units / Warship**: `ArmorClass.Warship` is retained in the enum to avoid a breaking change, but no unit in v1 uses this armor class. Full naval combat (ships, water movement, naval combat system) is **out-of-scope for v1** and belongs in a separate spec.
- **Wall / Gate**: Building placement, construction, and attack logic for walls and gates are **out-of-scope for v1**. They can be added as a future Building type without changing core systems.
- **Monk / conversion**: outside v1. Relic pickup is requirement 19: any unit can carry a relic to a Monastery.
- **Building attacks, Farm, static Deer, Trebuchet deploy, Wonder**: in v1. Requirements 17, 18, 19, and combat criterion 4.9.
- **Garrisoning**: The ability to garrison units inside buildings is **out-of-scope for v1**. The `BuildingState` schema does not include a garrison list; this can be added in a future spec.
- **Scout unit**: Scout Cavalry is `data/units/scout_cavalry.json`. No separate system.

---

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1", "35.1", "35.2"] },
    { "id": 1, "tasks": ["2.1", "3.1", "4.1", "4.2", "5"] },
    { "id": 2, "tasks": ["2.2", "3.2", "4.3", "6.1", "6.2"] },
    { "id": 3, "tasks": ["6.3", "8.1", "8.2", "9.1", "9.2", "9.3", "10.1"] },
    { "id": 4, "tasks": ["8.3", "10.2", "11"] },
    { "id": 5, "tasks": ["13.1", "13.2", "14.1", "19.1", "19.2", "19.3"] },
    { "id": 6, "tasks": ["13.3", "13.4", "14.2", "14.3", "15.1", "15.2", "20.1", "20.2"] },
    { "id": 7, "tasks": ["14.4", "15.3", "16.1", "21.1", "21.2", "22.1", "19.4", "19.5", "15.4", "15.5"] },
    { "id": 8, "tasks": ["16.2", "17.1", "21.3", "22.2", "22.3", "16.3", "36.2"] },
    { "id": 9, "tasks": ["17.2", "19.6", "24.1", "36.3", "36.4"] },
    { "id": 10, "tasks": ["24.2", "24.3", "25.1"] },
    { "id": 11, "tasks": ["24.4", "25.2", "27.1"] },
    { "id": 12, "tasks": ["27.2", "27.3", "27.4"] },
    { "id": 13, "tasks": ["32.1", "32.2"] },
    { "id": 14, "tasks": ["32.3", "32.4", "33.1"] },
    { "id": 15, "tasks": ["33.2", "33.3", "33.4", "33.5"] }
  ]
}
```

# Tài Liệu Thiết Kế: game-core

> Hợp đồng với UI và art: `../interface-contract.md`. Mọi `Vector3` trong thư mục `core/` dưới đây là `SimVec3` (không reference Godot). `Godot.Vector3` chỉ xuất hiện trong `nodes/` và `SimulationDiffProxy`.

## Overview

**game-core** là tập hợp hệ thống gameplay cốt lõi của một game Chiến Lược Thời Gian Thực (RTS) 3D lấy cảm hứng từ Age of Empires 2, xây dựng trên **Godot 4** với ngôn ngữ **C#** (simulation) và **GDScript** (visual, UI, camera).

### Mục tiêu thiết kế

- **Determinism**: Cùng seed + cùng input + cùng waypoint đã lưu → cùng kết quả simulation trong một process. Test dùng `IPathService` giả.
- **Tách biệt simulation / rendering**: C# simulation trong `core/` không reference Godot. Sau mỗi tick, kết quả được sync sang visual nodes. Node không được ghi đè vị trí bằng physics hay root motion.
- **Khả năng mở rộng**: Kiến trúc ECS-lite cho phép thêm Unit type, Building type, Research mà không sửa core logic.
- **Hiệu năng**: 500 Unit + 200 Building trên map 2048×2048 world units phải chạy ổn định ≥30 FPS. Trước Phase 3 phải chạy spike ở interface-contract mục 9. Nếu một `Node3D` cộng `AnimationPlayer` cho mỗi unit không đạt 30 FPS, LOD2 chuyển sang MultiMesh trước khi hoàn thiện `UnitNode3D`.

### Tech Stack

| Layer | Ngôn ngữ | Vai trò |
|---|---|---|
| Simulation | C# (.NET 8) | Game logic, combat, pathfinding data, tick system, AI |
| Visual/UI | GDScript | Scene tree, animation, camera, HUD, minimap |
| Testing | GdUnit4 (GDScript) + CsCheck (C#) | Unit test + property-based test |
| Assets | Blender → `.glb` | Mesh, animation, baked via Godot import |
| Terrain | Terrain3D plugin | Heightmap mesh, material layers |

---

## Architecture

### Nguyên tắc tách biệt Simulation ↔ Rendering

```
┌─────────────────────────────────────────────────────────┐
│                    C# Simulation Layer                  │
│  TickSystem → WorldSimulation → [Units, Buildings,      │
│  Resources, Stockpiles, TechTree, AIController,         │
│  FogOfWar data, WinCondition]                           │
└────────────────────┬────────────────────────────────────┘
                     │  SimulationEvent[] (sau mỗi tick)
                     ▼
┌─────────────────────────────────────────────────────────┐
│               GDScript Visual Layer (Godot scene)       │
│  WorldRenderer → [UnitNode3D, BuildingNode3D,           │
│  TerrainNode, FogOverlay, CameraController, HUD]        │
└─────────────────────────────────────────────────────────┘
```

Sau mỗi tick C# phát ra một `SimulationSnapshot` (diff từ tick trước). GDScript `WorldRenderer` đọc diff và cập nhật nodes tương ứng.

### Bản đồ độc lập

Bản đồ chơi là một file dữ liệu, không phải scene trận và không phải state trong `WorldSimulation`. Công cụ làm bản đồ và thuật toán sinh bản đồ chỉ ghi file. Khi mở ván, game tải file đó rồi spawn dân, nhà và tài nguyên bằng API sẵn có. Renderer dựng hình từ diff của tick, không đọc file bản đồ.

File nằm ở `res://maps/<id>.json`. `format` tăng khi schema đổi. Bản đầu dùng mặt phẳng, `y = 0`. Đồi sau này là thêm trường độ cao trong cùng file, không mở một đường tải thứ hai.

```json
{
  "format": 1,
  "id": "song_hong",
  "size": { "x": 256, "z": 256 },
  "players": [
    {
      "slot": 1,
      "start": { "x": -40, "y": 0, "z": -20 },
      "villagers": 3,
      "stockpile": { "food": 200, "wood": 200, "gold": 100, "stone": 0 }
    }
  ],
  "buildings": [
    { "type": "town_center", "player": 1, "x": -40, "y": 0, "z": -20 }
  ],
  "resources": [
    { "type": "wood", "x": -52, "y": 0, "z": -8, "amount": 400, "footprint": [1, 1] }
  ]
}
```

`buildings[].type` là `building_type` trong `data/buildings/`. `resources[].type` là `food`, `wood`, `gold` hoặc `stone`. `players[].start` là chỗ đứng của dân mở ván, sát nhà chính của phe đó.

`MapLoader` nằm trong `core/`, không tham chiếu Godot, và là hàm thuần của nội dung file. `initialize_game` nhận `map_id` và spawn từ kết quả của loader. Trước khi chơi, scene nướng navmesh theo `size`.

Editor là `scenes/tools/MapEditor.tscn`. Scene này không chạy `TickSystem`. Nó giữ một bản nháp, đặt và xóa món trên mặt đất, rồi ghi lại đúng file JSON. Lưới dính 1 wu.

Loader từ chối file khi một phe không có đúng một `town_center`, khi các footprint chồng nhau, khi một điểm nằm ngoài `size`, hoặc khi `type` không có trong data. Cùng nội dung file thì trạng thái mở ván giống nhau.

`MapGenerator` (task 9.1) ghi cùng schema này. Seed không spawn thẳng vào thế giới.

### Scene Tree Godot 4 (Node3D Hierarchy)

```
Main (Node)
├── SimulationManager (Node)          ← C# — chạy tick loop
│   ├── WorldSimulation (C# class)
│   ├── TickSystem (C# class)
│   └── AIController[] (C# class)
│
├── World3D (Node3D)
│   ├── Terrain (Terrain3D plugin)    ← heightmap terrain
│   │   └── NavigationRegion3D       ← bake NavigationMesh trên terrain
│   ├── ResourceNodes (Node3D)
│   │   └── ResourceNode3D[]         ← Area3D + MeshInstance3D + NavigationObstacle3D [D-1]
│   ├── Units (Node3D)
│   │   └── UnitNode3D[]             ← Node3D hiển thị (xem chi tiết)
│   └── Buildings (Node3D)
│       └── BuildingNode3D[]         ← StaticBody3D (xem chi tiết)
│
├── FogOfWarOverlay (SubViewport)     ← render FogTexture
│   └── FogCamera (Camera3D)         ← top-down ortho
│
├── MinimapViewport (SubViewport)     ← minimap render
│   └── MinimapCamera (Camera3D)     ← top-down ortho
│
├── GameCamera (Node3D)               ← RTS camera controller
│   ├── CameraAnchor (Node3D)         ← focal point, di chuyển trên XZ
│   └── SpringArm3D                  ← arm length = zoom (10–80 wu)
│       └── Camera3D                 ← pitch 45–60°, yaw 360°
│
└── HUD (CanvasLayer)
    ├── SelectionPanel (Control)
    ├── MinimapDisplay (TextureRect)  ← hiển thị MinimapViewport
    ├── ResourceBar (Control)
    ├── ConstructionQueue (Control)
    └── AlertOverlay (Control)
```

#### UnitNode3D (Node3D)

> **Ownership**: `UnitNode3D.gd` thuộc `game-core` tại `res://nodes/UnitNode3D.gd`. Art-pipeline chỉ provide `.glb` assets và `.tscn` shell (mesh + animation); game-core gắn logic và collision vào scene đó.

```
UnitNode3D (Node3D)
├── MeshInstance3D                   ← .glb mesh từ Blender (art-pipeline)
├── AnimationPlayer                  ← states: Idle, Walk, Attack, Die (cosmetic)
├── PickArea (Area3D)                ← chỉ để mouse-pick, không đẩy vị trí
│   └── CollisionShape3D (CapsuleShape3D)
└── SelectionIndicator (MeshInstance3D)  ← ring highlight khi selected
```

Không có `NavigationAgent3D`, `DetectionRange`, `AttackRange`. Vị trí do `WorldRenderer` gán từ `UnitState.Position`.

#### BuildingNode3D (StaticBody3D)

```
BuildingNode3D (StaticBody3D)
├── MeshInstance3D                   ← .glb mesh từ Blender
├── AnimationPlayer                  ← states: UnderConstruction, Complete
├── CollisionShape3D                 ← BoxShape3D theo collision_size, cũng là footprint pick
├── NavigationObstacle3D             ← [D-1] cập nhật navigation động, không rebake NavigationMesh
└── ConstructionQueueUI (Node)       ← hiển thị hàng đợi
```

`Interaction_Radius` là margin ngoài footprint, tính trong C#. Không có Area3D `ProductionRange` để quyết định Villager có xây được hay không.

> **[D-1] NavigationObstacle3D**: Khi Building được đặt hoặc phá hủy, `NavigationObstacle3D` tự động cập nhật avoidance tại runtime mà không cần rebake toàn bộ NavigationMesh. Tương tự, `ResourceNode3D` cũng gắn `NavigationObstacle3D` để units tránh va chạm khi resource node xuất hiện/biến mất.

### Luồng Tick Chính

```mermaid
sequenceDiagram
    participant T as TickSystem (C#)
    participant W as WorldSimulation (C#)
    participant AI as AIController (C#)
    participant R as WorldRenderer (GDScript)

    loop Mỗi tick (50ms ÷ GameSpeedMult)
        T->>W: Tick(commands[])
        W->>W: ProcessMovement()
        W->>W: ProcessCombat()
        W->>W: ProcessGathering()
        W->>W: ProcessProduction()
        W->>W: ProcessFogOfWar()
        W->>W: CheckWinCondition()
        AI->>W: SubmitCommands() [mỗi 5 tick]
        W-->>T: SimulationDiff
        T-->>R: EmitSignal("tick_completed", diff)
        R->>R: ApplyDiff(diff)
        R->>R: UpdateFogTexture()
        R->>R: UpdateAnimations()
    end
```

### Luồng Fog of War

```mermaid
flowchart LR
    A[Unit positions + LOS radii] --> B[FogOfWarSystem C#]
    B -->|per-pixel state array| C[FogTexture update GDScript]
    C --> D[SubViewport render]
    D -->|texture sampler| E[Terrain shader]
    E --> F[Screen: bright/dim/black]
    B -->|raycast 3D occlusion| B
```

---

## C# ↔ GDScript Interop

### Vấn đề marshaling

Godot 4 signal chỉ marshal được các kiểu Godot-native: `int`, `float`, `bool`, `String`, `Vector3`, `Array`, `Dictionary`, và các class extends `GodotObject`. **C# `record` và class thuần .NET không thể truyền qua signal.**

`SimulationDiff` là C# record — nếu truyền trực tiếp qua signal sẽ gây lỗi hoặc GDScript không thể access properties.

### Giải pháp: SimulationDiffProxy

Tạo `SimulationDiffProxy` extends `GodotObject` (Godot 4 managed object). Class này wrap data từ `SimulationDiff` sang các kiểu Godot-compatible và expose qua `[Export]` hoặc property.

```csharp
// res://nodes/SimulationDiffProxy.cs
public partial class SimulationDiffProxy : GodotObject
{
    // --- Metadata ---
    public int Tick { get; private set; }
    public float GameSpeedMultiplier { get; private set; }

    // --- Units ---
    // Array of Dictionary: mỗi entry là UnitState fields dưới dạng key-value Godot-compatible
    public Godot.Collections.Array<Godot.Collections.Dictionary> UpdatedUnits { get; private set; } = new();
    public Godot.Collections.Array<int> RemovedUnitIds { get; private set; } = new();

    // --- Buildings ---
    public Godot.Collections.Array<Godot.Collections.Dictionary> UpdatedBuildings { get; private set; } = new();
    public Godot.Collections.Array<int> RemovedBuildingIds { get; private set; } = new();

    // --- Resources ---
    public Godot.Collections.Array<Godot.Collections.Dictionary> UpdatedResources { get; private set; } = new();
    public Godot.Collections.Array<int> RemovedResourceIds { get; private set; } = new();

    // --- Stockpiles (bao gồm CurrentPopulation / PopulationCap) ---
    // Dictionary key = PlayerId (int), value = Dictionary{food, wood, gold, stone, current_pop, pop_cap}
    public Godot.Collections.Dictionary UpdatedStockpiles { get; private set; } = new();

    // --- Fog ---
    // Dictionary key = PlayerId (int), value = PackedByteArray của FogOfWarState.PixelData
    public Godot.Collections.Dictionary UpdatedFogStates { get; private set; } = new();

    // --- Age ---
    // Array of Dictionary: {player_id, current_age, advance_available, advance_in_progress, advance_progress}
    public Godot.Collections.Array<Godot.Collections.Dictionary> PlayerAgeUpdates { get; private set; } = new();

    // --- Game result ---
    // null = game chưa kết thúc; Dictionary{winner_id, duration_ticks} nếu kết thúc
    public Godot.Collections.Dictionary? GameResult { get; private set; }

    // --- Alerts ---
    // Array of Dictionary: {type, world_pos, resource_type, entity_id, message}
    public Godot.Collections.Array<Godot.Collections.Dictionary> Alerts { get; private set; } = new();

    // Factory: tạo proxy từ SimulationDiff thuần C#
    public static SimulationDiffProxy From(SimulationDiff diff) { /* ... */ }
}
```

**Quy tắc mapping các kiểu:**

| C# type | Godot-compatible type trong Proxy |
|---|---|
| `Vector3` | `Vector3` (native) |
| `enum` | `int` (cast) |
| `string` | `string` |
| `bool` | `bool` |
| `List<T>` | `Godot.Collections.Array<T>` hoặc `Array<Dictionary>` |
| `Dictionary<K,V>` | `Godot.Collections.Dictionary` |
| `float` | `float` |
| `byte[]` | `byte[]` / `PackedByteArray` |

### Signal declaration (SimulationManager)

```csharp
// Signal dùng SimulationDiffProxy thay vì SimulationDiff thuần C#
[Signal] public delegate void TickCompletedEventHandler(SimulationDiffProxy diff);
```

### GDScript nhận proxy

```gdscript
# WorldRenderer.gd
func _ready() -> void:
    SimulationManager.tick_completed.connect(_on_tick_completed)

func _on_tick_completed(diff: SimulationDiffProxy) -> void:
    apply_diff(diff)

func apply_diff(diff: SimulationDiffProxy) -> void:
    for unit_data in diff.updated_units:
        _update_unit_node(unit_data)
    for unit_id in diff.removed_unit_ids:
        despawn_unit(unit_id)
    # ... tương tự cho buildings, resources, fog
    FogQueryBus.update(diff.updated_fog_states)
```

---

## Components and Interfaces

### SimulationManager (C# Node)

Cầu nối giữa Godot scene và C# simulation. Xử lý:
- Nhận input từ GDScript (player commands)
- Chạy `TickSystem.Advance()`
- Phát signal `tick_completed(SimulationDiffProxy)` cho GDScript

```csharp
// Interface công khai của SimulationManager
public partial class SimulationManager : Node
{
    // [A-3] Signal dùng SimulationDiffProxy (extends GodotObject) — marshal được qua Godot signal
    [Signal] public delegate void TickCompletedEventHandler(SimulationDiffProxy diff);

    public int LocalPlayerId { get; private set; }

    public void InitializeGame(Godot.Collections.Dictionary startParams);
    public void SubmitCommand(string commandType, Godot.Collections.Dictionary args);
    public void SubmitCommand(IGameCommand command); // AI và test
    public WorldSnapshot GetCurrentSnapshot();
    public void SetGameSpeed(float multiplier);  // {0.0, 0.5, 1.0, 1.5, 2.0}
    public void SaveToFile(string path, bool useBinary = false);
    public void LoadFromFile(string path);
    // Địa hình, độ dốc, chồng lấn. Không kiểm tra tài nguyên.
    public bool IsPlacementValid(Vector3 position, string buildingType, int playerId);
    public bool CanAfford(int playerId, string buildingType);
}
```

### TickSystem (C#)

```csharp
public class TickSystem
{
    public int CurrentTick { get; private set; }   // bắt đầu từ 0
    public float GameSpeedMultiplier { get; private set; }

    // Trả về true nếu tick đã chạy, false nếu paused
    public bool TryAdvance(double deltaSeconds, out SimulationDiff diff);
    public bool SetGameSpeed(float multiplier);  // từ chối nếu ngoài {0,0.5,1,1.5,2}
}
```

### WorldSimulation (C#)

Chứa toàn bộ trạng thái game. Là pure data + logic, không có Godot dependency.

```csharp
public class WorldSimulation
{
    public Dictionary<int, UnitState> Units { get; }
    public Dictionary<int, BuildingState> Buildings { get; }
    public Dictionary<int, ResourceNodeState> Resources { get; }
    public Dictionary<int, Stockpile> Stockpiles { get; }
    public Dictionary<int, TechTreeState> TechTrees { get; }
    public FogOfWarState[] FogStates { get; }   // per player
    public WinConditionConfig WinConfig { get; }

    public SimulationDiff ProcessTick(IEnumerable<IGameCommand> commands);
}
```

### IGameCommand (C# interface)

Tất cả lệnh player/AI đều implement interface này để đảm bảo AI không bypass API:

```csharp
public interface IGameCommand
{
    int PlayerId { get; }
    int TargetEntityId { get; }  // -1 nếu không áp dụng
}

// Các command cụ thể:
public record MoveCommand(int PlayerId, int[] UnitIds, Vector3 Destination) : IGameCommand;
public record AttackCommand(int PlayerId, int[] UnitIds, int TargetId) : IGameCommand;
public record BuildCommand(int PlayerId, int VillagerId, string BuildingType, Vector3 Position) : IGameCommand;
public record ProduceUnitCommand(int PlayerId, int BuildingId, string UnitType) : IGameCommand;
public record ResearchCommand(int PlayerId, int BuildingId, string ResearchId) : IGameCommand;
public record SetFormationCommand(int PlayerId, int[] UnitIds, FormationType Formation) : IGameCommand;
public record SetGameSpeedCommand(int PlayerId, float Multiplier) : IGameCommand;
public record CancelProductionCommand(int PlayerId, int BuildingId, int QueueIndex) : IGameCommand;
public record GatherCommand(int PlayerId, int[] UnitIds, int ResourceId) : IGameCommand;
public record RepairCommand(int PlayerId, int VillagerId, int BuildingId) : IGameCommand;
public record PatrolCommand(int PlayerId, int[] UnitIds, SimVec3[] Waypoints) : IGameCommand;
public record StopCommand(int PlayerId, int[] UnitIds) : IGameCommand;
public record HoldPositionCommand(int PlayerId, int[] UnitIds) : IGameCommand;
public record AdvanceAgeCommand(int PlayerId) : IGameCommand;
```

Tên `commandType` mà GDScript gửi, và shape của `args`, nằm ở interface-contract mục 4. `SimulationManager.SubmitCommand(string, Dictionary)` map sang các record này.

### Pathfinder (C# + Godot NavigationServer3D)

```csharp
public interface IPathService
{
    SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float agentRadius);
    SimVec3 FindNearestReachable(SimVec3 blockedDestination, float searchRadius = 4.0f);
    bool IsWalkable(SimVec3 position);
    float SampleHeight(float x, float z);
}

public class Pathfinder
{
    private readonly IPathService _paths;

    // Tính một lần khi nhận lệnh, rồi lưu waypoint lên UnitState
    public SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float agentRadius) =>
        _paths.ComputePath(from, to, agentRadius);

    public SimVec3 FindNearestReachable(SimVec3 blockedDestination, float searchRadius = 4.0f) =>
        _paths.FindNearestReachable(blockedDestination, searchRadius);

    public SimVec3[] ComputeFormationOffsets(SimVec3 center, int[] unitIds, FormationType type);
}
```

### CombatSystem (C#)

```csharp
public static class CombatSystem
{
    // Req 4.2 + 4.8: sát thương thực = max(1, (Damage + Bonus_vs_ArmorClass) - Armor)
    public static int CalcDamage(UnitStats attacker, UnitStats defender);

    // Req 2.6: height bonus (deltaY > 5wu → +25%, > 10wu → +50%)
    public static float CalcHeightBonus(float attackerY, float targetY);

    // Chọn mục tiêu ưu tiên: khoảng cách 3D nhỏ nhất, tiebreak Unit_ID nhỏ nhất
    public static int? SelectTarget(UnitState attacker, IEnumerable<UnitState> candidates);
}
```

### ResourceSystem (C#)

```csharp
public class ResourceSystem
{
    public const int MaxStockpile = 99_999;

    // Req 6.3: auto-gather nếu distance3D <= Interaction_Radius
    public void ProcessGathering(WorldSimulation world);

    // Req 6.6: clamp at 99999, dư bị mất
    public static int AddToStockpile(int current, int amount) =>
        Math.Min(current + amount, MaxStockpile);

    // Req 6.8: từ chối chi tiêu nếu không đủ
    public static bool TrySpend(Stockpile stockpile, ResourceCost cost, out string? reason);
}
```

### TechTreeSystem (C#)

```csharp
public class TechTreeSystem
{
    // Kiểm tra prerequisites + tài nguyên; trả về lỗi nếu chưa đủ
    public bool CanResearch(TechTreeState state, Stockpile stockpile, string researchId,
        out List<string> missingPrereqs, out ResourceCost missing);

    // Áp dụng effect của research lên tất cả unit/building trong cùng 1 tick
    public void ApplyResearch(WorldSimulation world, int playerId, string researchId);

    // Kiểm tra điều kiện nâng Age
    public bool CanAdvanceAge(Age current, Stockpile stockpile,
        IEnumerable<BuildingState> buildings, out string reason);
}
```

### FogOfWarSystem (C#)

```csharp
public class FogOfWarSystem
{
    // Trả về array trạng thái pixel (Unseen/Explored/Visible) cho mỗi player
    public FogOfWarState ComputeForPlayer(
        int playerId,
        IEnumerable<UnitState> units,
        IEnumerable<BuildingState> buildings,
        TerrainData terrain,
        float fogResolutionUnitsPerPixel = 4.0f);  // 1 pixel / 4 wu

    // Raycast 3D occlusion check (Req 2.15)
    public bool HasLineOfSight(Vector3 observer, Vector3 target, TerrainData terrain,
        float occlusionThreshold = 2.0f);
}
```

### AIController (C#)

```csharp
public class AIController
{
    public AiDifficulty Difficulty { get; }  // Easy/Normal/Hard

    // Chu kỳ quyết định: Easy=10tick, Normal/Hard=5tick
    public IEnumerable<IGameCommand> DecideActions(WorldSimulation world, int playerId,
        int currentTick);
}

public enum AiDifficulty { Easy, Normal, Hard }
```

### SaveSystem / LoadSystem (C#)

```csharp
public class SaveSystem
{
    // Req 14.1-14.5: JSON hoặc binary, checksum SHA-256
    public void Save(WorldSnapshot snapshot, string path, bool useBinary = false);
    public WorldSnapshot Load(string path);
    public string ComputeChecksum(WorldSnapshot snapshot);  // SHA-256
}
```

### CameraController (GDScript)

```gdscript
class_name CameraController extends Node3D

# Req 13.1: 4 phương thức di chuyển
func _process_keyboard_input(delta: float) -> void
func _process_edge_scroll(delta: float) -> void
func _process_middle_drag(delta: float) -> void
func teleport_to(world_pos: Vector3) -> void  # minimap click

# Req 13.2: pitch 45-60°, yaw 360°
func _process_yaw_rotation(delta: float) -> void

# Req 13.4: zoom thay đổi spring arm length [10, 80], step 5
func _process_zoom(scroll_delta: float) -> void

# Req 13.6: frustum-based selection
func get_units_in_selection_rect(screen_rect: Rect2) -> Array[UnitNode3D]
```

### WorldRenderer (GDScript)

```gdscript
class_name WorldRenderer extends Node3D

# Áp dụng SimulationDiff vào scene tree
func apply_diff(diff: SimulationDiffProxy) -> void   # [A-3] nhận proxy thay vì C# record

# Tạo / xóa UnitNode3D, BuildingNode3D động
func spawn_unit(state: Dictionary) -> UnitNode3D
func despawn_unit(unit_id: int) -> void
func spawn_building(state: Dictionary) -> BuildingNode3D
func despawn_building(building_id: int) -> void

# Cập nhật FogTexture từ FogOfWarState (C# data qua proxy)
# [B-4] Gọi FogQueryBus.update() mỗi tick thay vì update texture trực tiếp
func update_fog_texture(fog_state: FogOfWarState) -> void
```

### FogQueryBus (GDScript autoload) [B-4]

Autoload singleton wrap `FogOfWarState` data. Cho phép bất kỳ GDScript node nào query trạng thái fog mà không cần giữ reference đến `WorldRenderer` hay truy cập C# trực tiếp.

```gdscript
# res://autoloads/FogQueryBus.gd
extends Node

# Gọi bởi WorldRenderer sau mỗi tick khi diff có UpdatedFogStates
func update(fog_states: Dictionary) -> void  # key = player_id, value = PackedByteArray pixel data

# Query trạng thái fog tại world position cho player cụ thể
# Trả về: 0 = Unseen, 1 = Explored, 2 = Visible
func get_fog_status(world_pos: Vector3, player_id: int) -> int

# Tiện ích: kiểm tra một vị trí có thể nhìn thấy không
func is_visible(world_pos: Vector3, player_id: int) -> bool
```

**Luồng update:**
1. `SimulationManager` phát `tick_completed(proxy)` 
2. `WorldRenderer._on_tick_completed(proxy)` → gọi `FogQueryBus.update(proxy.updated_fog_states)`
3. Bất kỳ node nào (BuildingNode3D, UnitNode3D) gọi `FogQueryBus.get_fog_status(pos, player_id)` để quyết định có render không

### PlacementValidator (GDScript autoload) [B-5]

Autoload singleton wrap `SimulationManager.IsPlacementValid()` C# method. Dùng bởi placement preview GDScript để tô màu xanh/đỏ mà không cần GDScript node giữ reference trực tiếp đến SimulationManager.

```gdscript
# res://autoloads/PlacementValidator.gd
extends Node

var _sim_manager: SimulationManager  # set trong _ready() via get_node()

func _ready() -> void:
    _sim_manager = get_node("/root/Main/SimulationManager")

# Wrap SimulationManager.IsPlacementValid(Vector3, string, int) → bool
func is_valid(world_pos: Vector3, building_type: String, player_id: int) -> bool:
    if _sim_manager == null:
        return false
    return _sim_manager.IsPlacementValid(world_pos, building_type, player_id) \
        and _sim_manager.CanAfford(player_id, building_type)
```

**Sử dụng trong placement preview:**
```gdscript
# BuildingPlacementPreview.gd
func _process(delta: float) -> void:
    var pos = _get_terrain_position_at_cursor()
    var valid = PlacementValidator.is_valid(pos, building_type, local_player_id)
    _set_preview_color(Color.GREEN if valid else Color.RED)
```

### PopulationSystem (C#) [A-1]

```csharp
public class PopulationSystem
{
    // Tính tổng PopulationCap từ tất cả Buildings ở trạng thái Complete của một Player
    // Town Center: 10, House: 5, Castle: 20, trần 200
    public static int ComputePopCap(IEnumerable<BuildingState> buildings, int playerId);

    // Tính CurrentPopulation = tổng số Unit đang sống của Player
    public static int ComputeCurrentPop(IEnumerable<UnitState> units, int playerId);

    // Kiểm tra trước khi thêm Unit vào Construction_Queue (Req 8.2)
    // Trả về false nếu CurrentPopulation + queue_pending >= PopulationCap
    public static bool CanProduceUnit(Stockpile stockpile, IEnumerable<BuildingState> buildings,
        int playerId, string unitType, out string reason);
}
```

---

## Data Models

`SimVec3` là tọa độ trong `core/`. Proxy đổi nó sang `Godot.Vector3` khi sang GDScript.

```csharp
public readonly record struct SimVec3(float X, float Y, float Z);
```

### UnitState (C#)

```csharp
public record UnitState
{
    public int UnitId { get; init; }
    public int PlayerId { get; init; }
    public string UnitType { get; init; } = "";

    // Vị trí 3D (Req: WorldPosition = Vector3)
    public Vector3 Position { get; init; }
    public Vector3 TargetPosition { get; init; }
    public UnitFacing Facing { get; init; }

    // Stats (từ data config, có thể bị modify bởi Research)
    public int MaxHp { get; init; }
    public int CurrentHp { get; init; }
    public int Damage { get; init; }
    public int Armor { get; init; }
    public float AttackRange { get; init; }     // world units
    public float Speed { get; init; }           // 2.0–15.0 wu/s
    public float Cooldown { get; init; }        // giây
    public float LineOfSight { get; init; }     // world units, default 20.0
    public ArmorClass ArmorClass { get; init; } // Bộ Binh / Kỵ Binh / Công Trình / Tàu Chiến
    public Dictionary<ArmorClass, int> DamageBonus { get; init; } = new();

    // Trạng thái
    public UnitBehavior Behavior { get; init; } // Idle, Moving, Attacking, Gathering, HoldPosition
    public int? AttackTargetId { get; init; }
    public float CooldownRemaining { get; init; } // giây còn lại
    public int? GatheringResourceId { get; init; }
    public int CarriedAmount { get; init; }      // 0 đến carry_capacity trong data config
    public ResourceType? CarriedResourceType { get; init; }
    public FormationType? CurrentFormation { get; init; }
    public int? FormationGroupId { get; init; }
}

public enum UnitBehavior { Idle, Moving, Attacking, Gathering, HoldPosition, Patrolling, Dead }
public enum ArmorClass { Infantry, Cavalry, Siege, Building, Warship }
public enum FormationType { Line, Box, Scatter }
```

### BuildingState (C#)

```csharp
public record BuildingState
{
    public int BuildingId { get; init; }
    public int PlayerId { get; init; }
    public string BuildingType { get; init; } = "";

    public Vector3 Position { get; init; }      // snap xuống terrain surface
    public float RotationY { get; init; }       // radian

    public int MaxHp { get; init; }
    public int CurrentHp { get; init; }
    public int Armor { get; init; }
    public float LineOfSight { get; init; }

    public BuildingStatus Status { get; init; } // Placing, UnderConstruction, Complete, Destroyed
    public List<int> AssignedVillagerIds { get; init; } = new();

    // Production
    public List<ProductionQueueItem> ConstructionQueue { get; init; } = new();
    public float ProductionProgress { get; init; }  // 0.0–1.0

    // Exit point (Req 8.5)
    public Vector3 ExitOffset { get; init; }   // offset từ tâm Building
    public int ExitBlockedTicks { get; init; } // đếm tick bị chặn (Req 8.8)
}

public enum BuildingStatus { Placing, UnderConstruction, Complete, Destroyed }

public record ProductionQueueItem(string EntityType, float TimeRemaining, ResourceCost Cost);
```

### ResourceNodeState (C#)

```csharp
public record ResourceNodeState
{
    public int ResourceId { get; init; }
    public ResourceType Type { get; init; }  // Food, Wood, Gold, Stone
    public Vector3 Position { get; init; }
    public int Amount { get; init; }         // >= 0; khi = 0 → xóa tick tiếp theo
}

public enum ResourceType { Food, Wood, Gold, Stone }
```

### Stockpile (C#)

```csharp
public record Stockpile
{
    public int PlayerId { get; init; }
    // Giá trị từ 0 đến 99,999 mỗi loại (Req 6.2)
    public int Food { get; init; }
    public int Wood { get; init; }
    public int Gold { get; init; }
    public int Stone { get; init; }
    // Population tracking — cap tính từ tổng Buildings đang hoạt động
    public int CurrentPopulation { get; init; }  // tổng Unit đang sống của Player
    public int PopulationCap { get; init; }      // tổng cap từ tất cả Buildings (Town Center, House, ...)
}

public record ResourceCost(int Food = 0, int Wood = 0, int Gold = 0, int Stone = 0);
```

### TechTreeState (C#)

```csharp
public record TechTreeState
{
    public int PlayerId { get; init; }
    public Age CurrentAge { get; init; }    // Bronze, Feudal, Castle, Imperial
    public HashSet<string> CompletedResearch { get; init; } = new();
    public string? InProgressResearchId { get; init; }
    public float ResearchProgress { get; init; }  // 0.0–1.0
    public bool IsAdvancingAge { get; init; }
    public float AgeAdvanceProgress { get; init; }
}

public enum Age { Bronze, Feudal, Castle, Imperial }
```

### FogOfWarState (C#)

```csharp
public record FogOfWarState
{
    public int PlayerId { get; init; }
    public int MapWidthPixels { get; init; }
    public int MapHeightPixels { get; init; }
    // FogPixel per-pixel: 0=Unseen, 1=Explored, 2=Visible
    public byte[] PixelData { get; init; } = Array.Empty<byte>();
}

public enum FogStatus : byte { Unseen = 0, Explored = 1, Visible = 2 }
```

### WorldSnapshot (C#) — dùng cho Save/Load

```csharp
public record WorldSnapshot
{
    public int TickNumber { get; init; }
    public float GameSpeedMultiplier { get; init; }
    public List<UnitState> Units { get; init; } = new();
    public List<BuildingState> Buildings { get; init; } = new();
    public List<ResourceNodeState> Resources { get; init; } = new();
    public List<Stockpile> Stockpiles { get; init; } = new();
    public List<TechTreeState> TechTrees { get; init; } = new();
    public List<FogOfWarState> FogStates { get; init; } = new();
    public WinConditionConfig WinConfig { get; init; } = new();
    public string Checksum { get; init; } = "";  // SHA-256 (Req 16.5)
}

public record WinConditionConfig(
    WinMode Mode,           // Annihilation, Wonder, Relics
    int RelicCount = 0,     // chỉ dùng nếu Mode = Relics
    float WonderDuration = 600f  // giây, chỉ dùng nếu Mode = Wonder
);

public enum WinMode { Annihilation, Wonder, Relics }
```

### AlertEvent (C#)

```csharp
// [D-3] Định nghĩa đầy đủ AlertEvent để HUD và Camera (Req 13.9) có đủ thông tin xử lý
public record AlertEvent
{
    public AlertEventType Type { get; init; }
    public Vector3 WorldPosition { get; init; }  // vị trí sự kiện trong 3D world
    public ResourceType? ResourceType { get; init; }  // null nếu không liên quan tài nguyên
    public int EntityId { get; init; }           // UnitId hoặc BuildingId liên quan, -1 nếu không có
    public string Message { get; init; } = "";   // thông điệp hiển thị lên HUD/AlertOverlay
}

public enum AlertEventType
{
    UnitUnderAttack,        // Req 13.9: ưu tiên 1 khi Space pressed
    ProductionComplete,     // Req 13.9: ưu tiên 2
    LowResource,            // cảnh báo tài nguyên sắp hết
    PathBlocked,            // Pathfinder không tìm được đường
    BuildingExitBlocked,    // Req 8.9: lối ra Building bị chặn
    AgeAdvanceComplete,     // nâng Age hoàn thành
}
```

---

### SimulationDiff (C# → GDScript)

```csharp
public record SimulationDiff
{
    public int Tick { get; init; }
    public float GameSpeedMultiplier { get; init; }   // [A-2] tốc độ hiện tại để GDScript sync animation speed
    public List<UnitState> UpdatedUnits { get; init; } = new();
    public List<int> RemovedUnitIds { get; init; } = new();
    public List<BuildingState> UpdatedBuildings { get; init; } = new();
    public List<int> RemovedBuildingIds { get; init; } = new();
    public List<ResourceNodeState> UpdatedResources { get; init; } = new();
    public List<int> RemovedResourceIds { get; init; } = new();
    public List<Stockpile> UpdatedStockpiles { get; init; } = new();    // bao gồm CurrentPopulation/PopulationCap
    public List<FogOfWarState> UpdatedFogStates { get; init; } = new();
    public List<PlayerAgeUpdate> PlayerAgeUpdates { get; init; } = new(); // [A-2] trạng thái Age mỗi player
    public GameResult? GameResult { get; init; }  // null nếu game chưa kết thúc
    public List<AlertEvent> Alerts { get; init; } = new();  // thông báo cho HUD
}

// [A-2] Trạng thái Age của một Player trong mỗi diff — HUD cần để hiển thị progress bar nâng Age
public record PlayerAgeUpdate
{
    public int PlayerId { get; init; }
    public Age CurrentAge { get; init; }
    public bool AdvanceAvailable { get; init; }     // đủ điều kiện nâng Age chưa
    public bool AdvanceInProgress { get; init; }    // đang trong quá trình nâng Age
    public float AdvanceProgress { get; init; }     // 0.0–1.0, chỉ có nghĩa khi AdvanceInProgress = true
}
```

---

## Cấu Trúc File `res://`

```
res://
├── addons/
│   └── terrain_3d/              ← Terrain3D plugin
├── core/                        ← C# simulation (không Godot dependency)
│   ├── simulation/
│   │   ├── WorldSimulation.cs
│   │   ├── TickSystem.cs
│   │   ├── SimulationDiff.cs
│   │   └── WorldSnapshot.cs
│   ├── systems/
│   │   ├── CombatSystem.cs
│   │   ├── ResourceSystem.cs
│   │   ├── FogOfWarSystem.cs
│   │   ├── TechTreeSystem.cs
│   │   ├── Pathfinder.cs
│   │   ├── PopulationSystem.cs          ← [A-1] tính pop cap từ buildings, kiểm tra trước queue
│   │   └── WinConditionSystem.cs
│   ├── models/
│   │   ├── UnitState.cs
│   │   ├── BuildingState.cs
│   │   ├── ResourceNodeState.cs
│   │   ├── Stockpile.cs
│   │   ├── TechTreeState.cs
│   │   ├── FogOfWarState.cs
│   │   └── WinConditionConfig.cs
│   ├── commands/
│   │   ├── IGameCommand.cs
│   │   ├── MoveCommand.cs
│   │   ├── AttackCommand.cs
│   │   ├── BuildCommand.cs
│   │   └── ...
│   ├── ai/
│   │   └── AIController.cs
│   ├── persistence/
│   │   ├── SaveSystem.cs
│   │   └── LoadSystem.cs
│   └── map/
│       └── MapLoader.cs             ← đọc res://maps/<id>.json, không tham chiếu Godot
│
├── nodes/                       ← GDScript Godot nodes
│   ├── SimulationManager.cs     ← C# Node, cầu nối
│   ├── SimulationDiffProxy.cs   ← [A-3] C# GodotObject wrap SimulationDiff để marshal qua signal
│   ├── WorldRenderer.gd
│   ├── UnitNode3D.gd
│   ├── BuildingNode3D.gd
│   ├── ResourceNode3D.gd
│   ├── camera/
│   │   └── CameraController.gd
│   ├── fog/
│   │   └── FogOfWarOverlay.gd
│   └── minimap/
│       └── MinimapController.gd
│
├── autoloads/                   ← GDScript autoload singletons
│   ├── FogQueryBus.gd           ← [B-4] wrap FogOfWarState, expose get_fog_status()
│   └── PlacementValidator.gd    ← [B-5] wrap SimulationManager.IsPlacementValid()
│
├── ui/
│   ├── HUD.gd
│   ├── SelectionPanel.gd
│   ├── ConstructionQueueUI.gd
│   └── AlertOverlay.gd
│
├── maps/                        ← bản đồ chơi, một file JSON một ván xếp sẵn
│   └── song_hong.json
│
├── data/                        ← JSON config (unit stats, building costs)
│   ├── units/
│   │   ├── villager.json
│   │   ├── militiaman.json
│   │   └── archer.json
│   ├── buildings/
│   │   ├── town_center.json
│   │   └── barracks.json
│   └── tech_tree.json
│
├── assets/
│   ├── units/                   ← .glb từ Blender
│   ├── buildings/
│   └── terrain/
│       └── heightmaps/
│
├── scenes/
│   ├── Main.tscn
│   ├── tools/
│   │   └── MapEditor.tscn       ← editor thủ công, ghi maps/<id>.json, không chạy tick
│   ├── units/
│   │   ├── UnitNode3D.tscn
│   │   └── ...
│   └── buildings/
│       └── BuildingNode3D.tscn
│
└── tests/
    ├── unit/                    ← GdUnit4 tests
    │   ├── test_camera.gd
    │   └── test_fog_visual.gd
    └── simulation/              ← CsCheck property tests
        ├── TickSystemTests.cs
        ├── CombatSystemTests.cs
        ├── StockpileTests.cs
        └── SerializationTests.cs
```

---

## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system — essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

### Property 1: Determinism của Tick System

*For any* WorldSimulation với trạng thái ban đầu S₀ và chuỗi lệnh C₁…Cₙ, chạy simulation qua n tick trên hai instance độc lập SHALL tạo ra trạng thái cuối S_n giống hệt nhau (entity list, attributes, Tick_Counter).

**Validates: Requirements 1.9**

### Property 2: Game Speed Multiplier chỉ chấp nhận giá trị hợp lệ

*For any* giá trị `v` không thuộc tập {0.0, 0.5, 1.0, 1.5, 2.0}, gọi `SetGameSpeed(v)` SHALL giữ nguyên `GameSpeedMultiplier` hiện tại và không thay đổi tick interval.

**Validates: Requirements 1.4, 1.5**

### Property 3: Tính đúng của công thức sát thương

*For any* cặp attacker/defender hợp lệ, `CalcDamage` SHALL trả về `max(1, (Damage + Bonus_vs_ArmorClass) - Armor)`, đảm bảo kết quả luôn ≥ 1.

**Validates: Requirements 4.2, 4.8**

### Property 4: Height bonus sát thương

*For any* cặp vị trí attacker và target, nếu `deltaY = attackerY - targetY`:
- `deltaY > 10.0` → damage multiplier = 1.5
- `5.0 < deltaY ≤ 10.0` → damage multiplier = 1.25
- `deltaY ≤ 5.0` → damage multiplier = 1.0

**Validates: Requirements 2.6**

### Property 5: Stockpile không vượt giới hạn 99,999

*For any* thao tác cộng tài nguyên vào Stockpile, kết quả SHALL không bao giờ vượt quá 99,999 bất kể lượng cộng thêm là bao nhiêu.

**Validates: Requirements 6.2, 6.6**

### Property 6: Serialization round-trip

*For any* WorldSnapshot hợp lệ, thực hiện serialize → deserialize → serialize lại SHALL tạo ra byte sequence giống hệt nhau (idempotent serialization).

**Validates: Requirements 16.2, 16.3**

### Property 7: Default fields luôn được ghi vào file

*For any* WorldSnapshot có trường với giá trị mặc định (0, "", Vector3.ZERO), kết quả JSON sau serialize SHALL chứa trường đó với giá trị tương ứng, không bị bỏ qua.

**Validates: Requirements 16.4**

### Property 8: Checksum phát hiện file bị hỏng

*For any* WorldSnapshot hợp lệ đã lưu, nếu bất kỳ byte nào trong nội dung Snapshot bị thay đổi, `ComputeChecksum` SHALL trả về giá trị khác với checksum đã lưu trong header.

**Validates: Requirements 15.7, 16.5**

### Property 9: Stockpile từ chối chi tiêu vượt quá số dư

*For any* thao tác chi tiêu với `cost > current_amount` cho bất kỳ loại tài nguyên nào, `TrySpend` SHALL trả về `false` và không thay đổi giá trị Stockpile.

**Validates: Requirements 6.8**

### Property 10: Construction Queue giới hạn 10 mục

*For any* Building, số lượng mục trong `ConstructionQueue` SHALL không bao giờ vượt quá 10; lệnh thêm thứ 11 SHALL bị từ chối.

**Validates: Requirements 9.1**

### Property 11: Formation duy trì khoảng cách XZ

*For any* nhóm Unit được phân công đội hình hợp lệ (≥2 unit cho Line/Scatter, ≥4 unit cho Box), khoảng cách XZ giữa hai Unit liền kề trong đội hình SHALL bằng 2.0 world units ± 0.5 world units.

**Validates: Requirements 5.4**

---

## Error Handling

### Phân loại lỗi và chiến lược xử lý

| Tình huống lỗi | Hệ thống | Chiến lược |
|---|---|---|
| Game speed ngoài tập hợp lệ | TickSystem | Giữ nguyên giá trị cũ, log cảnh báo |
| Path không tìm được (Pathfinder) | Pathfinder | Fallback đến vị trí gần nhất, thông báo Player |
| Stockpile không đủ để thêm vào queue | ResourceSystem | Từ chối, hiển thị thiếu bao nhiêu |
| Building bị chặn lối ra 10 tick | BuildingState | Dừng hàng đợi, hiển thị cảnh báo |
| AI lỗi trong chu kỳ quyết định | AIController | Log lỗi, bỏ qua tick, game không crash |
| File lưu bị hỏng (checksum sai) | LoadSystem | Từ chối load, thông báo lý do cụ thể |
| Đường dẫn lưu không hợp lệ / thiếu quyền | SaveSystem | Thông báo lỗi mô tả, không crash |
| Research chưa đủ điều kiện | TechTreeSystem | Từ chối, hiển thị danh sách prerequisite thiếu |
| Unit ngoài vùng đi được | IPathService | Snap về vị trí gần nhất trên mesh |

### Error propagation

Lỗi trong C# simulation **không được** throw exception lên Godot main thread. Mọi lỗi phải được:
1. Ghi vào `SimulationDiff.Alerts` (loại `AlertType.Error`)
2. Log qua `GD.PrintErr()` (khi trong Godot context) hoặc `Console.Error`
3. Trả về trạng thái an toàn (không thay đổi state nếu lỗi)

---

## Testing Strategy

### Dual Testing Approach

Game-core sử dụng hai tầng kiểm thử bổ sung cho nhau:

**Unit / Integration Tests (GdUnit4 — GDScript)**
- Test visual layer: camera movement, fog texture update, unit animation triggers
- Test integration: SimulationManager ↔ WorldRenderer signal flow
- Test edge cases UI: selection panel, queue display

**Property-Based Tests (CsCheck — C#)**
- Test simulation logic thuần túy (không Godot dependency)
- Mỗi property test chạy tối thiểu **100 iterations**
- Mỗi test được tag với property tương ứng trong design

### CsCheck Property Test Configuration

```csharp
// Ví dụ: Property 6 — Serialization round-trip
// Feature: game-core, Property 6: serialization round-trip
[Fact]
public void Property6_SerializationRoundTrip()
{
    Gen.Select(GenWorldSnapshot())
       .Sample(snapshot =>
       {
           var json1 = SaveSystem.SerializeToJson(snapshot);
           var loaded = SaveSystem.DeserializeFromJson(json1);
           var json2 = SaveSystem.SerializeToJson(loaded);
           Assert.Equal(json1, json2);
       }, iter: 100);
}
```

### Property Test Tagging Format

```
// Feature: game-core, Property {N}: {property_text}
```

### Test Coverage Map

| Property | File test | Thư viện |
|---|---|---|
| 1 — Determinism | `TickSystemTests.cs` | CsCheck |
| 2 — GameSpeed validation | `TickSystemTests.cs` | CsCheck |
| 3 — Combat formula | `CombatSystemTests.cs` | CsCheck |
| 4 — Height bonus | `CombatSystemTests.cs` | CsCheck |
| 5 — Stockpile cap | `StockpileTests.cs` | CsCheck |
| 6 — Serialization round-trip | `SerializationTests.cs` | CsCheck |
| 7 — Default fields in JSON | `SerializationTests.cs` | CsCheck |
| 8 — Checksum integrity | `SerializationTests.cs` | CsCheck |
| 9 — Stockpile spend rejection | `StockpileTests.cs` | CsCheck |
| 10 — Queue capacity | `ProductionQueueTests.cs` | CsCheck |
| 11 — Formation spacing | `FormationTests.cs` | CsCheck |

### Unit Test Focus (GdUnit4)

Unit tests tập trung vào:
- Luồng camera: pan, zoom, yaw, edge scroll, frustum selection
- FogTexture update khi unit di chuyển
- Minimap click → camera teleport
- Signal flow: `tick_completed` → WorldRenderer apply_diff
- HUD: hiển thị đúng stockpile values, queue countdown

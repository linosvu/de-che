# Hợp Đồng Interface — RTS 3D

> **Phiên bản:** 1.0
> **Vai trò:** Nguồn chuẩn duy nhất cho ranh giới giữa `game-core`, `ux-ui` và `art-pipeline`.
> Khi một spec khác mâu thuẫn với file này, **file này thắng**. Sửa spec kia cho khớp, không sửa file này để hợp thức hóa mâu thuẫn cũ.

---

## 1. Ai sở hữu cái gì

| Hạng mục | Chủ sở hữu | Ghi chú |
|---|---|---|
| Trạng thái thế giới (vị trí, HP, tài nguyên, sản xuất, fog data, thắng/thua, AI) | `game-core` (C#) | Nguồn sự thật duy nhất |
| Lệnh người chơi và lệnh AI | `game-core` định nghĩa; `ux-ui` chỉ gửi | Cùng một tập lệnh |
| Camera, chọn đơn vị, nhóm Ctrl+số, minimap, HUD, menu, placement preview, tech tree UI | `ux-ui` | `game-core` không triển khai lại Phase 7 |
| Validator, naming, budget, scene shell, file `.glb` | `art-pipeline` | Không chứa gameplay |
| Số liệu unit/building/civ, điều kiện thắng, trụ cột thiết kế | `game-design/` | Phải khớp schema ở §6 |

## 2. Simulation là nguồn sự thật cho vị trí

`WorldSimulation` là nơi duy nhất ghi `Position`, HP, hàng đợi, kho, fog data.

- Node 3D **không** gọi `move_and_slide()`, **không** đọc root motion, **không** dùng `NavigationAgent3D` để đổi vị trí gameplay.
- `WorldRenderer` nội suy `global_position` của node về `Position` mà simulation vừa phát. Lệch quá 2 wu thì snap, không nội suy tiếp.
- `anim_walk` là clip đứng tại chỗ. `bone_root` không dịch chuyển. Tốc độ chân do `UnitState.Speed` quyết định.
- `DetectionRange` và `AttackRange` (Area3D) **không** nằm trong scene bắt buộc và **không** được dùng để chọn mục tiêu. Tầm đánh và tầm nhìn là phép đo khoảng cách trong C#.
- Unit scene dùng `PickArea` (`Area3D`) với `CollisionShape3D` con chỉ để ray-pick chuột. Shape không đẩy unit và không quyết định gameplay.
- Sát thương do `CombatSystem` áp trong tick, theo cooldown trong data. Impact frame của `anim_attack` chỉ được phát VFX. Nó không gây damage và không emit tín hiệu gameplay.

Pathfinding đi qua interface, để test C# không cần Godot:

```csharp
public interface IPathService
{
    SimVec3[]? ComputePath(SimVec3 from, SimVec3 to, float agentRadius);
    SimVec3 FindNearestReachable(SimVec3 destination, float searchRadius);
    bool IsWalkable(SimVec3 position);
    float SampleHeight(float x, float z);
}
```

- `core/` không reference Godot. Tọa độ trong `core/` là `SimVec3` (struct `float X, Y, Z`).
- `nodes/GodotNavigationPathService` cài `IPathService` bằng `NavigationServer3D` trên `NavigationRegion3D` của terrain. Inject lúc tạo `WorldSimulation`.
- Khi một lệnh di chuyển được nhận, waypoint được tính **một lần** và lưu trên `UnitState`. Các tick sau chỉ đi dọc waypoint đó. Không hỏi lại NavigationServer mỗi tick.
- Test property dùng `IPathService` giả (đường thẳng hoặc lưới). Determinism v1 là trong cùng process với cùng stub. Không hứa lockstep đa máy cho đến khi waypoint được ghi vào snapshot — và snapshot **phải** ghi waypoint đang đi.

`NavigationObstacle3D` trên building và resource node vẫn bật khi thực thể xuất hiện, tắt khi bị xóa. Không rebake NavigationMesh vì từng entity.

## 3. Tỷ lệ thế giới

- 1 world unit = 1 mét. Villager cao 1.75 wu.
- Fog: **1 pixel / 4 wu** (map 2048 wu → texture 512×512). Không dùng 16 wu/pixel.
- `line_of_sight` lấy từ JSON của unit/building. Nếu thiếu trường, fallback **6.0 wu**, không phải 20.
- Khoảng cách tương tác (thu thập, xây, sửa, nộp kho, nhặt relic) đo từ vị trí unit tới **điểm gần nhất trên footprint XZ**, không đo tới tâm. `interaction_radius` (mặc định 2.0) là khoảng cách thêm **bên ngoài** cạnh footprint.
- Một map có tối đa **400** resource node. Rừng là cluster; mỗi cây là một node. "1–20" áp cho **cluster mỗi loại tài nguyên mỗi người chơi**, không áp cho từng cái cây.
- Đầm lầy vẫn đi được, tốc độ ×0.7. `Nước_Sâu` và `Đá` không có polygon nav.

## 4. API SimulationManager

GDScript không được `new` C# record. Mọi lệnh từ UI đi qua dictionary.

```csharp
public partial class SimulationManager : Node
{
    public int LocalPlayerId { get; private set; } = 1;

    [Signal] public delegate void TickCompletedEventHandler(SimulationDiffProxy diff);
    [Signal] public delegate void AutosaveRequestedEventHandler();
    [Signal] public delegate void GameInitializedEventHandler(); // sau mỗi InitializeGame; renderer/selection xóa trận cũ

    public void InitializeGame(Godot.Collections.Dictionary startParams);
    public void SubmitCommand(string commandType, Godot.Collections.Dictionary args);
    public void SubmitCommand(IGameCommand command); // AI và test C#
    public WorldSnapshot GetCurrentSnapshot();
    public void SetGameSpeed(float multiplier);
    public void SaveToFile(string path, bool useBinary = false);
    public void LoadFromFile(string path);
    public bool IsPlacementValid(Vector3 position, string buildingType, int playerId);
    public bool CanAfford(int playerId, string buildingType);
}
```

**Tên thật trong code.** Godot không đổi tên C# khi GDScript gọi sang, nên mọi thành viên GDScript dùng được viết snake_case ngay trong C#: `local_player_id`, `initialize_game`, `submit_command`, `set_game_speed`, signal `tick_completed`, `autosave_requested`. Bảng trên giữ tên PascalCase cho dễ đọc. `SubmitCommand(IGameCommand)` giữ PascalCase vì chỉ C# gọi. `SimulationManager` là autoload (`res://nodes/SimulationManager.cs`). `SimulationDiffProxy` kế thừa `RefCounted` để tự giải phóng mỗi tick. Project target .NET 10.

`InitializeGame` nhận: `map_size` (512/1024/1536/2048), `map_seed` (int), `ai_difficulty` (`easy|normal|hard`), `civilization_id` (string), `opponent_civilization_id`, `win_mode` (`annihilation|wonder|relics`), `relic_count` (1–9), `wonder_hold_seconds` (mặc định 600), `path_service` (`navigation|straight`, mặc định `straight` cho tới khi có terrain thật). Với `navigation`, scene phải bake navmesh và chờ `NavigationServer3D.map_changed` **trước** khi gọi.

Thành viên chỉ dành cho debug/test (không dùng trong UI chính): `debug_units_per_player`, `debug_unit_spacing` trong `startParams`; `debug_spawn_unit(unit_type, player_id, position) -> int`; `get_unit_position(unit_id) -> Vector3` (vị trí authoritative); `debug_unit_state(unit_id) -> Dictionary` (waypoint, stuck_ticks); `path_requests`; số đo tick `avg/max_tick_ms`, `avg/max_emit_ms`.

**Di chuyển nhóm (M2).** `WorldSimulation` không tự tính đường. Nó nhận `IMovementAlgorithm` và mỗi tick chỉ chuyển lệnh thành directive, rồi ghi kết quả vào state. `DefaultMovementAlgorithm` là thuật toán đang dùng; `SimulationManager` inject nó cùng `IPathService`. Constructor `WorldSimulation(IPathService)` vẫn tạo thuật toán mặc định này.

Lệnh `move` nhiều unit tính **một** tuyến chung: `ComputePath` từ trọng tâm nhóm tới điểm click. Mỗi unit giữ một làn lệch so với tuyến đó, lấy theo vị trí tương đối lúc ra lệnh. Dải làn co lại ở chỗ hẹp và trượt sang phía thoáng khi gặp vật cản nhỏ, nên cả nhóm qua cùng một khe thay vì mỗi unit tự tìm đường vòng. Đích chia mỗi unit một slot trên lưới tam giác bán kính 4 wu (khoảng cách slot = 2 × bán kính va chạm lớn nhất + 0,05). Slot phải đi được và không có unit đứng yên của nhóm khác.

Va chạm xử lý mềm trong từng tick: unit đang đi đẩy nhau và đẩy unit đứng yên sang ngang, không bị kéo ngược hướng đi. Unit `HoldPosition` không bị đẩy. Tốc độ cả nhóm bằng unit chậm nhất.

Mỗi lệnh phát tối đa **một** alert `PathBlocked` khi điểm cuối tuyến không tới gần điểm click, gồm cả đích nằm trong vùng bị bao quanh. Unit không tiến được 0,25 wu thì tăng bộ đếm kẹt. Sau 1 s, unit kẹt tính lại đường từ chỗ đứng; sau 2 s tính lại lần nữa. Unit chỉ về `Idle` khi còn cách slot trong 0,75 wu. Quá 5 s không tiến được thì dừng tại chỗ và phát `PathBlocked`. `compute_state_hash()` trả hash authoritative để test đối chiếu hai lần chạy.

`IsPlacementValid` chỉ xét địa hình (`Đất_Bằng` hoặc `Đồi`), độ dốc ≤ 15°, và không chồng entity. **Không** nhận stockpile. UI tô đỏ khi `IsPlacementValid` sai **hoặc** `CanAfford` sai.

`PlacementValidator.is_valid(world_pos, building_type, player_id) -> bool` gọi cả hai hàm trên.

### Lệnh

`commandType` là snake_case. `args` luôn có `player_id`.

| commandType | args ngoài player_id | Record C# |
|---|---|---|
| `move` | `unit_ids: int[]`, `destination: Vector3` | `MoveCommand` |
| `attack` | `unit_ids`, `target_id` | `AttackCommand` |
| `gather` | `unit_ids`, `resource_id` | `GatherCommand` |
| `build` | `villager_id`, `building_type`, `position` | `BuildCommand` |
| `repair` | `villager_id`, `building_id` | `RepairCommand` |
| `patrol` | `unit_ids`, `waypoints` (≥ 2 Vector3) | `PatrolCommand` |
| `stop` | `unit_ids` | `StopCommand` |
| `hold_position` | `unit_ids` | `HoldPositionCommand` |
| `produce_unit` | `building_id`, `unit_type` | `ProduceUnitCommand` |
| `research` | `building_id`, `research_id` | `ResearchCommand` |
| `advance_age` | (không thêm) | `AdvanceAgeCommand` |
| `cancel_production` | `building_id`, `queue_index` | `CancelProductionCommand` |
| `set_formation` | `unit_ids`, `formation` (`line\|box\|scatter`) | `SetFormationCommand` |
| `set_game_speed` | `multiplier` | `SetGameSpeedCommand` |

Lệnh lạ: không đổi state, thêm alert `Error`.

Trebuchet không có lệnh riêng. `attack` vào công trình khiến nó mất thời gian triển khai (`deploy_time` trong JSON, mặc định 5 giây ở tốc độ 1×) trước phát đạn đầu. `move` hoặc `stop` gấp máy lại và hủy phát đang nạp.

## 5. SimulationDiffProxy

Signal `tick_completed` truyền `SimulationDiffProxy` (kế thừa `RefCounted`), không truyền record C#. GDScript thấy tên snake_case.

| Field GDScript | Kiểu | Ý nghĩa |
|---|---|---|
| `tick` | int | |
| `game_speed_multiplier` | float | |
| `updated_units` | Array[Dictionary] | Unit mới xuất hiện hoặc đổi state khác vị trí/hướng (HP, behavior, carry…) |
| `moved_unit_ids` | PackedInt32Array | Unit chỉ đổi vị trí/hướng trong tick. Không trùng với `updated_units` |
| `moved_positions` | PackedVector3Array | Cùng chỉ số với `moved_unit_ids` |
| `moved_facings` | PackedFloat32Array | Góc Y (radian), cùng chỉ số với `moved_unit_ids` |
| `removed_unit_ids` | Array[int] | |
| `updated_buildings` | Array[Dictionary] | |
| `removed_building_ids` | Array[int] | |
| `updated_resources` | Array[Dictionary] | |
| `removed_resource_ids` | Array[int] | |
| `updated_stockpiles` | Dictionary | key = `player_id` (int). Value: `food`, `wood`, `gold`, `stone`, `current_population`, `population_cap` |
| `updated_fog_states` | Dictionary | key = `player_id`, value = `PackedByteArray` (0 unseen, 1 explored, 2 visible) |
| `player_age_updates` | Array[Dictionary] | `player_id`, `current_age` (0–3), `advance_available`, `advance_in_progress`, `advance_progress` (0–1) |
| `game_result` | Dictionary hoặc null | `winner_id`, `duration_ticks` |
| `alerts` | Array[Dictionary] | `type`, `world_position`, `resource_type`, `entity_id`, `message` |

Không có `diff.player_age`, `diff.age_advance_available`, `diff.production_progress`, và không đọc `updated_stockpiles[0]`.

- Kho của người chơi: `diff.updated_stockpiles[SimulationManager.local_player_id]`.
- Age: phần tử trong `player_age_updates` có `player_id` trùng local player.
- Tiến độ sản xuất: trường `production_progress` (0–1) **trên dictionary của building**, cùng `construction_queue` (tối đa 10) và `status`.

Lý do tách `moved_*`: benchmark M1 (`docs/performance-baseline.md`) đo 9,8 ms/tick khi dựng Dictionary cho 500 unit đang đi. Renderer phải xử lý cả hai nguồn: Dictionary đầy đủ trong `updated_units` và ba mảng packed.

Dictionary unit tối thiểu: `unit_id`, `player_id`, `unit_type`, `position`, `current_hp`, `max_hp`, `behavior`, `damage`, `armor`, `attack_range`, `cooldown`, `carried_amount`, `carried_resource_type`.

## 6. Schema JSON dùng chung

Một file cho mỗi loại. `DataRegistry` (gameplay) và `JsonSchemaRule` (validator) đọc **cùng các trường bắt buộc** dưới đây. Không tách file stats và file art.

### `res://data/units/<id>.json`

Bắt buộc: `unit_type`, `display_name`, `age` (`bronze|feudal|castle|imperial`), `armor_class` (`infantry|cavalry|siege|building|warship`), `max_hp`, `damage`, `armor`, `attack_range`, `speed`, `cooldown`, `line_of_sight`, `damage_bonus` (object, key là armor class, value int 0–999), `cost` (`food/wood/gold/stone`), `train_time`, `population` (int, villager = 1), `carry_capacity` (0 nếu không thu thập; villager = 10), `can_attack`, `is_gatherer`, `collision_radius`, `collision_height`, `icon`, `glb_paths` (`lod0/lod1/lod2`), `scene_path`, `animations`.

`animations` là object: mỗi clip có `fps`, `loop`, và với `anim_attack` thì có `impact_frame` (int ≥ 1). `anim_walk` không có root motion.

Id file khớp GDD, không dùng tên `swordsman`:

`villager`, `militiaman`, `spearman`, `archer`, `man_at_arms`, `scout_cavalry`, `crossbowman`, `knight`, `long_swordsman`, `heavy_cav_archer`, `battering_ram`, `champion`, `paladin`, `trebuchet`.

Stub đầu tiên chỉ cần `villager`, `militiaman`, `spearman`, `archer`.

Armor class của chính unit (không phải cột "mạnh với"):

| Unit | armor_class |
|---|---|
| Villager, Militiaman, Spearman, Archer, Crossbowman, Man-at-Arms, Long Swordsman, Champion | `infantry` |
| Scout, Knight, Paladin, Heavy Cavalry Archer | `cavalry` |
| Battering Ram, Trebuchet | `siege` |
| Mọi công trình | `building` |
| `warship` | Có trong enum, không có unit ở v1 |

Spearman `damage_bonus.cavalry = 12`. Bộ binh `damage_bonus.siege = 2`. Scout `damage_bonus` đối với villager không dùng armor class riêng; dùng bonus theo `unit_type == villager` giá trị +2, ghi trong JSON trường `damage_bonus_vs_unit_type`.

`carry_capacity` là sức chứa. Wheelbarrow và Hand Cart sửa sức chứa này, không hard-code 10 trong system.

Trebuchet thêm `deploy_time` (giây). Công trình bắn (mục 8) không nằm trong file unit.

### `res://data/buildings/<id>.json`

Bắt buộc: `building_type`, `display_name`, `age`, `max_hp`, `armor`, `line_of_sight`, `cost`, `build_time`, `size_class` (`small|medium|large`), `footprint` (`{"x","z"}` theo wu), `collision_size` (`{"x","y","z"}`), `interaction_radius` (mặc định 2.0, là margin ngoài footprint), `population_cap` (0 nếu không cấp dân), `drop_off` (array resource type nhận nộp, rỗng nếu không phải kho), `trains` (array unit id), `researches` (array research id), `icon`, `glb_path`, `scene_path`, `exit_offset` (`{"x","y","z"}`).

Nếu công trình bắn, thêm `attack`: `{ "damage", "range", "cooldown" }`. Không có khóa này thì không bắn.

`population_cap`: Town Center 10, House 5, Castle 20, còn lại 0. Trần người chơi là 200.

Size class: small ≤ 1500 tris (House, Mill, Lumber Camp, Mining Camp); medium ≤ 3000 (Barracks, Archery Range, Stable, Blacksmith, Market, Monastery, Siege Workshop, Watch Tower); large ≤ 6000 (Town Center, Castle, University).

### `res://data/civilizations/<id>.json`

Id v1: `vietnam`, `mongolia`, `byzantine`, `japan`, cộng `default` (mọi hệ số trung tính). Không có `franks`.

Trường: `civilization_id`, `display_name`, `gather_multiplier` (0.5–2.0, theo resource hoặc một số chung), `research_cost_multiplier` (0.5–1.0), `building_cost_multiplier` (0.7–1.0), `unit_modifiers` (array: lọc theo `armor_class` hoặc `unit_type`, rồi `damage_add`, `armor_add`, `speed_multiplier`, `cooldown_multiplier`, `hp_add`, `line_of_sight_add`, `train_time_multiplier`).

Bonus trỏ vào Monk, thuyền đánh cá, hoặc naval **không** được ghi như bonus đang có hiệu lực. Nếu GDD còn nhắc chúng, ghi rõ "ngoài v1".

Thứ tự cộng chỉ số khi có research: civilization trước, research sau.

### `res://data/tech_tree.json`

DAG. Mỗi node: `id`, `age`, `building`, `cost`, `time`, `prerequisites`, `effects`. Effect là data (sửa stat, sửa `carry_capacity`, đổi unit type khi nâng cấp), không phải code riêng từng tech.

## 7. Phím và hành vi chồng chéo

Triển khai nằm ở `ux-ui`. `game-core` requirement 13 chỉ còn là mô tả hành vi camera; task Phase 7 của game-core không làm lại.

| Input | Hành vi |
|---|---|
| `P` (`game_pause`) | Toggle tốc độ 0 và tốc độ trước khi pause |
| `Space` (`game_event_jump`) | Camera tới alert chưa xem. Ưu tiên unit bị tấn công, rồi sản xuất xong |
| `1`–`9` | Chọn lại nhóm, **không** kéo camera |
| `1`–`9` nhấn đúp trong 0.3 giây | Kéo camera tới vị trí trung bình của nhóm |
| `Ctrl+1`–`9` | Ghi nhóm đang chọn |
| Phím mũi tên (`camera_pan_*`) | Pan camera. **Không** dùng WASD để pan |
| Rìa màn hình | Pan camera |
| Kéo chuột giữa | Pan camera |
| `Alt` + kéo chuột giữa | Xoay yaw 360° |
| Lăn chuột | Zoom 10–80 wu, bước 5 |
| `Q` / `W` / `E` | Đội hình Line / Box / Scatter |
| `S` (`game_stop`) | Lệnh `stop` cho unit đang chọn |
| `H` (`game_hold`) | Lệnh `hold_position` cho unit đang chọn |
| Chuột trái / kéo | Chọn / chọn bằng khung, tối đa 40 unit (HP cao nhất) |
| `Shift` + chuột trái | Thêm/bớt khỏi lựa chọn |
| Chuột phải | Lệnh theo ngữ cảnh; xuống đất là `move` |

## 8. Hệ thống gameplay bổ sung (v1, thuộc game-core)

Những mục này có trong GDD nhưng trước đây không có requirement. Chúng **nằm trong v1**.

**Công trình bắn.** Town Center, Watch Tower, Castle dùng cùng công thức damage và height bonus như unit, với `attack` trong JSON building. Mục tiêu: kẻ địch gần nhất trong tầm, tie-break id nhỏ hơn. Không đuổi ra ngoài tầm.

**Farm.** Building đồng thời là nguồn Food không cạn (`amount` âm nghĩa là vô hạn). Tốc độ lấy từ JSON. Không có Farm thì không có nguồn Food bền.

**Deer.** Một resource node Food tĩnh. Hươu bỏ chạy và lợn rừng **ngoài v1**.

**Wonder.** Building đặc biệt. Giữ HP > 0 liên tục đủ `wonder_hold_seconds` thì thắng. Chủ bị loại thì hủy Wonder và dừng đồng hồ.

**Relic.** Entity trên map, không phải unit. Unit đứng trong `interaction_radius` của relic thì nhặt. Nộp vào Monastery (footprint) thì người chơi đó giữ relic. Không có Monk, không có conversion.

**Ngoài v1, không thêm requirement:** naval và `warship`, tường/cổng, Monk, garrison, thuyền cá.

## 9. Spike hiệu năng trước khi làm unit thật

Trước Phase 3 của game-core, phải có một scene thử: 500 placeholder có animation trên map Terrain3D, cộng một lần query nav từ C# sang GDScript.

- Nếu dưới 30 FPS: LOD2 chuyển sang MultiMesh (hoặc cách vẽ hàng loạt tương đương) **trước** khi viết `UnitNode3D` một node cho mỗi unit.
- Simulation vẫn một `UnitState` cho mỗi unit. Chỉ lớp vẽ được phép gộp.

## 10. Việc không được làm

- Hai schema JSON cho cùng một unit.
- UI `new` một C# record.
- Area3D quyết định ai bị đánh.
- Root motion quyết định unit đứng ở đâu.
- Copy số requirement cũ sau khi dân số và civilization được chèn thành requirement 7 và 11. Bảng dưới đây là số **hiện tại** của `game-core/requirements.md`.

| Số | Nội dung |
|---|---|
| 1 | Tick và world simulation |
| 2 | Map, địa hình, fog |
| 3 | Di chuyển |
| 4 | Chiến đấu |
| 5 | Đội hình |
| 6 | Tài nguyên |
| 7 | Dân số |
| 8 | Đặt và xây công trình |
| 9 | Hàng đợi sản xuất |
| 10 | Tech tree và Age |
| 11 | Civilization |
| 12 | AI |
| 13 | Camera (hành vi; code thuộc ux-ui) |
| 14 | Thắng / thua |
| 15 | Save / load |
| 16 | Serialization snapshot |
| 17 | Công trình bắn |
| 18 | Farm, deer, sức chứa |
| 19 | Wonder và Relic |

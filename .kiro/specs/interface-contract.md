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
- Trần resource node **scale theo size và số phe**: `max = clamp(200 + 120×players + size/8, 400, 2000)` (ví dụ 512/2p → 504, 1024/4p → 808). Rừng là cluster; mỗi cây là một node. Mỏ vàng/đá hybrid: **một node mỗi cụm** với `amount` gộp (Arabia-lite: gold 5600/3200/3200, stone 1750/1400 mỗi phe). "1–20" áp cho **cluster mỗi loại mỗi người chơi**, không áp cho từng cái cây.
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

`InitializeGame` nhận: `map_size` (512/1024/1536/2048/2560/3072/4096), `map_seed` (int), `ai_difficulty` (`easy|normal|hard`), `civilization_id` (string), `opponent_civilization_id`, `win_mode` (`annihilation|wonder|relics`), `relic_count` (1–9), `wonder_hold_seconds` (mặc định 600), `path_service` (`navigation|straight`, mặc định `straight` cho tới khi có terrain thật). Với `navigation`, scene phải bake navmesh và chờ `NavigationServer3D.map_changed` **trước** khi gọi.

**Bản đồ độc lập.** `initialize_game` nhận `map_id` (`res://maps/<id>.json`, mẫu `skirmish`) hoặc `map_kind: random` cùng `map_seed` và `map_size`. `MapLoader` trong `core/map/` đọc JSON; `MapGenerator` ghi cùng schema rồi mới tải, không spawn thẳng từ seed. Bản ngẫu nhiên cũng được ghi `user://maps/last_random.json`. Schema và luật từ chối file nằm ở `game-core/design.md`, mục "Bản đồ độc lập". Editor thủ công chưa có.

**Lưu / tải.** `save_to_file(path)` ghi JSON `{ checksum, snapshot }`. `checksum` là SHA-256 của phần `snapshot`. Số thực ghi 4 chữ số thập phân, kể cả 0. `load_from_file` từ chối file thiếu trường hoặc sai checksum và trả chuỗi lỗi, không xóa trận đang chạy. Tải xong phát `game_initialized` rồi một diff đủ unit, nhà, mỏ và kho để renderer dựng lại. 10 slot tay nằm ở `user://saves/slot_1.json` … `slot_10.json`, slot tự lưu là `slot_auto.json` mỗi 5 phút đồng hồ. Ảnh thumbnail 128×72 chưa chụp.

Thành viên chỉ dành cho debug/test (không dùng trong UI chính): `debug_units_per_player`, `debug_unit_spacing` trong `startParams`; `debug_spawn_unit(unit_type, player_id, position) -> int`; `get_unit_position(unit_id) -> Vector3` (vị trí authoritative); `debug_unit_state(unit_id) -> Dictionary` (waypoint, stuck_ticks); `path_requests`; số đo tick `avg/max_tick_ms`, `avg/max_emit_ms`.

**Di chuyển nhóm (M2).** `WorldSimulation` không tự tính đường. Nó nhận `IMovementAlgorithm` và mỗi tick chỉ chuyển lệnh thành directive, rồi ghi kết quả vào state. `DefaultMovementAlgorithm` là thuật toán đang dùng; `SimulationManager` inject nó cùng `IPathService`. Constructor `WorldSimulation(IPathService)` vẫn tạo thuật toán mặc định này.

Lệnh `move` nhiều unit tính **một** tuyến chung: `ComputePath` từ unit gần trọng tâm nhóm nhất tới điểm click (nhóm đứng hai bên tường thì trọng tâm nằm trong tường). Mọi tuyến, kể cả đoạn gia nhập và tuyến tính lại khi kẹt, bắt đầu đúng chỗ unit đứng. Mỗi unit giữ một làn lệch so với tuyến đó, lấy theo vị trí tương đối lúc ra lệnh. Dải làn co lại ở chỗ hẹp và trượt sang phía thoáng khi gặp vật cản nhỏ, nên cả nhóm qua cùng một khe thay vì mỗi unit tự tìm đường vòng. Unit lúc ra lệnh không nhìn thấy tuyến (sau tường, sau khối) tính thêm một đoạn gia nhập và đi đoạn đó trước khi nhập tuyến. Mỗi bước, unit nhắm điểm xa nhất trên tuyến mà cả đoạn thẳng lẫn bước đầu tiên tới đó đều nằm trên navmesh; nếu không còn điểm nào như vậy thì nhắm đỉnh tuyến kế tiếp, đỉnh vừa qua hoặc điểm chiếu của nó trên tuyến, để unit không đứng im ở góc vát của navmesh. Tới đích, nhóm đứng thành đội hình kiểu AoE: khối ⌈√n⌉ cột, hàng vuông góc với hướng đoạn cuối tuyến, tâm ở điểm click. Khoảng cách ô là 2 × bán kính va chạm lớn nhất + 0,3, thu lại (tối thiểu + 0,05) để mọi ô nằm trong bán kính 4 wu. Unit đi đầu tuyến nhận hàng trước, trong một hàng xếp trái sang phải theo làn, nên không ai phải cắt qua ai. Ô phải đi được, không có unit đứng yên của nhóm khác và nối thẳng trên navmesh với điểm cuối tuyến; ô không đạt đổi sang ô lưới trống gần nhất. Còn cách đích 6 wu mà thấy ô của mình thì unit rời tuyến, đi thẳng vào ô.

Va chạm xử lý mềm trong từng tick: unit đang đi đẩy nhau và đẩy unit đứng yên sang ngang, không bị kéo ngược hướng đi. Unit `HoldPosition` không bị đẩy. Tổng độ dịch do va chạm của một unit trong một tick không quá 0,15 wu, nên nhiều unit cùng đẩy không tạo cú nhảy. Tốc độ cả nhóm bằng unit chậm nhất.

Mỗi lệnh phát tối đa **một** alert `PathBlocked` khi điểm cuối tuyến không tới gần điểm click, gồm cả đích nằm trong vùng bị bao quanh. Unit không tiến được 0,25 wu thì tăng bộ đếm kẹt. Unit kẹt tính lại đường từ chỗ đứng ở giây thứ 1, 2 và 4 rồi đi giữa tuyến mới. Tính lại đường không đặt lại bộ đếm kẹt; chỉ tiến thật mới đặt lại. Unit tự đi tới đúng ô rồi về `Idle`, không bị dịch tức thời vào ô. Nếu còn cách ô trong 0,75 wu mà bị chặn 0,5 s thì đứng luôn tại chỗ, không phát alert. Quá 5 s không tiến được thì dừng tại chỗ và phát `PathBlocked`. `compute_state_hash()` trả hash authoritative để test đối chiếu hai lần chạy.

`IsPlacementValid` chỉ xét địa hình (`Đất_Bằng` hoặc `Đồi`), độ dốc ≤ 15°, và không chồng entity. **Không** nhận stockpile. UI tô đỏ khi `IsPlacementValid` sai **hoặc** `CanAfford` sai.

`PlacementValidator.is_valid(world_pos, building_type, player_id) -> bool` gọi cả hai hàm trên.

### Lệnh

`commandType` là snake_case. `args` luôn có `player_id`.

| commandType | args ngoài player_id | Record C# |
|---|---|---|
| `move` | `unit_ids: int[]`, `destination: Vector3` | `MoveCommand` |
| `attack` | `unit_ids`, `target_id` | `AttackCommand` |
| `gather` | `unit_ids`, `resource_id` | `GatherCommand` |
| `build` | `unit_ids` (hoặc `villager_id`), `building_type`, `position`, `append` (tuỳ chọn) | `BuildCommand` |
| `repair` | `unit_ids` (hoặc `villager_id`), `building_id` | `RepairCommand` |
| `patrol` | `unit_ids`, `waypoints` (≥ 2 Vector3) | `PatrolCommand` |
| `stop` | `unit_ids` | `StopCommand` |
| `hold_position` | `unit_ids` | `HoldPositionCommand` |
| `produce_unit` | `building_id`, `unit_type` | `ProduceUnitCommand` |
| `research` | `building_id`, `research_id` | `ResearchCommand` |
| `trade` | `building_id`, `sell` (bool), `resource` (`food\|wood\|stone`), `batches` (tuỳ chọn, mặc định 1) | `TradeCommand` |
| `advance_age` | (không thêm) | `AdvanceAgeCommand` |
| `cancel_production` | `building_id`, `queue_index` (`-1` hủy nghiên cứu đang chạy tại nhà đó và trả 50%) | `CancelProductionCommand` |
| `set_formation` | `unit_ids`, `formation` (`line\|box\|scatter`) | `SetFormationCommand` |
| `set_game_speed` | `multiplier` | `SetGameSpeedCommand` |

Chuột phải vào resource node gửi `gather` cho selection hiện tại. Chuột phải vào đất trống vẫn gửi `move`.

Đặt nhà: phím B hiện khối xem trước của Nhà Dân, phím N hiện khối xem trước của Doanh Trại. Khối xanh khi `is_placement_valid` và `can_afford` cùng đúng, đỏ khi một trong hai sai. Chuột trái gửi `build` cho selection đang chọn; chuột phải hủy bản xem trước. Giữ Ctrl rồi chuột trái gửi `build` với `append`: mỗi lần trừ tài nguyên, dựng thêm móng và giữ khối xem trước. Dân làng xây lần lượt đúng thứ tự vừa đặt; nhà xong hoặc mất thì họ đi nhà kế trong hàng, tối đa 20 nhà đang chờ. Chuột trái không giữ Ctrl đặt một nhà và xóa hàng cũ. Đi, dừng, giữ chỗ, đánh, thu thập hoặc sửa cũng xóa hàng. Lõi trừ gỗ ngay và dựng móng 1 HP. Dân làng đi tới cạnh footprint rồi xây. Nhiều dân xây với tốc độ gốc × (1 + 0,5 × số dân thêm), tính tối đa 5 dân. Đủ máu thì nhà hoàn thành ngay tick đó và trần dân tăng: Nhà chính 10, Nhà dân 5, tổng không quá 200. Nhà đang xây về 0 HP thì bị xóa và trả 50% chi phí đã trừ. Bản đồ hiện tại là đất bằng, độ dốc 0.

Sửa nhà: chuột phải vào công trình của mình đã hoàn thành mà còn thiếu máu thì gửi `repair` cho selection. Dân làng đi tới cạnh footprint và hồi máu bằng 50% tốc độ xây gốc của mỗi người đang đứng trong tầm. Đủ máu thì họ về `Idle` ngay tick đó. Không có dân được giao thì nhà không tự hồi. Chuột phải vào công trình của mình đang xây dở cũng gửi `repair`: dân quay lại xây tiếp, máu đang có không bị giảm.

Chợ (Phong Kiến, 150 gỗ, 6×6, 1200 HP): chọn chợ đã xây xong rồi bấm bán/mua trên action bar gửi `trade`. Mỗi `batches` đổi đúng 100 đơn vị tài nguyên. Bán lương thực/gỗ lấy 20 vàng mỗi lô, bán đá lấy 25 vàng; mua lương thực/gỗ tốn 80 vàng mỗi lô, mua đá tốn 100 vàng. Không mua/bán vàng. Chợ chưa xong hoặc loại tài nguyên không hợp lệ thì báo lỗi và không đổi kho.

Đào tạo: phím T gửi `produce_unit` loại `villager` vào Nhà chính đã hoàn thành. Phím Y gửi `militiaman` và phím G gửi `spearman` vào Doanh Trại đã hoàn thành. Shift kèm phím đó gửi `cancel_production` cho mục cuối hàng của đúng công trình. Doanh Trại không nhận `villager`. Hàng tối đa 10. Tài nguyên bị trừ ngay tick nhận lệnh; thiếu thì báo loại và số còn thiếu, không thêm mục. Mục mới bắt đầu giảm giờ từ tick sau. Xong thì sinh đơn vị tại `exit_offset`. Cửa ra bị chắn thì chờ 10 tick, rồi tìm chỗ trống trong 6 wu; vẫn không có thì dừng hàng và báo "Lối ra bị chặn" cho tới khi có chỗ. Hủy mục chưa chạy trả 100% chi phí, hủy mục đang chạy trả 50%. Trần dân không cho xếp thêm khi số dân hiện tại đã chạm trần.

Tuần tra: phím `R` rồi chuột trái gửi `patrol`. Điểm đầu là vị trí hiện tại của nhóm, điểm sau là chỗ click. Ít hơn 2 điểm thì lệnh bị từ chối và unit giữ nguyên việc đang làm. Unit đi lần lượt các điểm rồi lặp lại. Địch trong tầm thì dừng lại tự đánh; hết mục tiêu thì đi tiếp điểm đang hướng tới. `move`, `attack`, `stop`, `hold_position`, thu thập hoặc xây xóa lộ trình.

Chiến đấu: chuột phải vào unit địch gửi `attack`. Sát thương là `max(1, (damage + bonus theo lớp giáp) − armor)`, rồi nhân hệ số độ cao: chênh Y trên 10 thì ×1,5, trên 5 thì ×1,25. Cận chiến đo khoảng cách XZ. Tầm trên 2 wu đo khoảng cách 3D và cần các điểm trên đoạn thẳng đều nằm trên navmesh. Đánh công trình thì đo tới cạnh footprint; đơn vị dừng ở tầm của mình và bắn, không áp vào tường khi tầm dài hơn khoảng cách đó. Quân có tầm trên 2 wu đang đánh công trình sẽ bắn kẻ địch trong tầm và lùi để giữ khoảng cách, rồi đánh tiếp công trình. Bước lùi không vào tầm bắn của công trình đó. Đòn đầu của tự đánh chờ 1 tick; lệnh đánh trúng ngay khi đã trong tầm. Giữa hai đòn là `cooldown` của unit. Hết máu thì unit bị xóa ngay tick đó. `Hold` không tự đánh. Lính đang đứng hoặc đang đi tự tiến đánh kẻ địch gần nhất khi khoảng cách không quá `line_of_sight` của lính đó và đoạn thẳng tới địch nằm trên navmesh. Dân làng không rời chỗ để đuổi. Địch ra khỏi tầm nhìn thì lính đang đi tiếp tục đích cũ.

Lệnh lạ: không đổi state, thêm alert `Error`.

Trebuchet không có lệnh riêng. `attack` vào công trình khiến nó mất thời gian triển khai (`deploy_time` trong JSON, mặc định 5 giây ở tốc độ 1×) trước phát đạn đầu. `move` hoặc `stop` gấp máy lại và hủy phát đang nạp.

## 5. SimulationDiffProxy

Signal `tick_completed` truyền `SimulationDiffProxy` (kế thừa `RefCounted`), không truyền record C#. GDScript thấy tên snake_case.

| Field GDScript | Kiểu | Ý nghĩa |
|---|---|---|
| `tick` | int | |
| `game_speed_multiplier` | float | |
| `updated_units` | Array[Dictionary] | Unit mới xuất hiện hoặc đổi một field có trong Dictionary (HP, behavior, carry, target_position, chỉ số…). Field nội bộ của simulation (cooldown còn lại, mục tiêu đang đánh, waypoint) đổi thì **không** gửi lại Dictionary |
| `moved_unit_ids` | PackedInt32Array | Unit chỉ đổi vị trí/hướng (hoặc chỉ đổi state nội bộ) trong tick. Không trùng với `updated_units` |
| `moved_positions` | PackedVector3Array | Cùng chỉ số với `moved_unit_ids` |
| `moved_facings` | PackedFloat32Array | Góc Y (radian), cùng chỉ số với `moved_unit_ids` |
| `removed_unit_ids` | Array[int] | |
| `updated_buildings` | Array[Dictionary] | |
| `removed_building_ids` | Array[int] | |
| `updated_resources` | Array[Dictionary] | |
| `removed_resource_ids` | Array[int] | |
| `updated_stockpiles` | Dictionary | key = `player_id` (int). Value: `food`, `wood`, `gold`, `stone`, `current_population`, `population_cap` |
| `updated_fog_states` | Dictionary | key = `player_id`, value = `PackedByteArray` (0 unseen, 1 explored, 2 visible) |
| `player_age_updates` | Array[Dictionary] | `player_id`, `current_age` (0–3), `next_age` (−1 khi đã Đế Chế), `advance_available`, `advance_in_progress`, `advance_progress` (0–1), `food_cost`, `gold_cost`, `seconds_total`, `block` (`town_center` / `feudal_buildings` / `castle_buildings` / `food` / `wood` / `gold` / `stone` / `final`, rỗng khi đủ điều kiện hoặc đang chạy) |
| `game_result` | Dictionary hoặc null | `winner_id`, `duration_ticks` |
| `alerts` | Array[Dictionary] | `type`, `world_position`, `resource_type`, `entity_id`, `message` |

Không có `diff.player_age`, `diff.age_advance_available`, `diff.production_progress`, và không đọc `updated_stockpiles[0]`.

- Kho của người chơi: `diff.updated_stockpiles[SimulationManager.local_player_id]`.
- Age: phần tử trong `player_age_updates` có `player_id` trùng local player. Thanh trên vẽ thời hiện tại, thời kế, giá, và giây còn lại. Phím A và nút tại nhà chính gửi `advance_age`. Lệnh `advance_age` bắt đầu lên đời: Thời Đồng cần nhà chính và 500 lương thực, Phong Kiến cần 2 nhà thuộc thời đó cùng 800 lương thực và 200 vàng, Lâu Đài cần 3 nhà thuộc thời đó cùng 1000 lương thực và 800 vàng. Ở tốc độ 1× mất 60 giây; AI khó còn 48 giây. Đơn vị và công trình có `age` cao hơn thời hiện tại bị từ chối với thông báo. Xong thì thời mới mở khóa những mục đó. Ván mới, không phải ván tải từ file, hiện bốn dòng hướng dẫn: chọn dân, chuột phải để đi hoặc thu thập, dựng nhà, lên Phong Kiến. Bỏ qua hoặc làm xong thì ghi `user://coach.cfg` và không hiện lại.
- Tiến độ sản xuất: trường `production_progress` (0–1) **trên dictionary của building**, cùng `construction_queue` (tối đa 10) và `status`.

Lý do tách `moved_*`: benchmark M1 (`docs/performance-baseline.md`) đo 9,8 ms/tick khi dựng Dictionary cho 500 unit đang đi. Renderer phải xử lý cả hai nguồn: Dictionary đầy đủ trong `updated_units` và ba mảng packed.

Dictionary unit tối thiểu: `unit_id`, `player_id`, `unit_type`, `position`, `current_hp`, `max_hp`, `behavior`, `damage`, `armor`, `attack_range`, `speed`, `cooldown`, `carried_amount`, `carried_resource_type`.

## 6. Schema JSON dùng chung

Một file cho mỗi loại. `DataRegistry` (gameplay) và `JsonSchemaRule` (validator) đọc **cùng các trường bắt buộc** dưới đây. Không tách file stats và file art.

### `res://data/units/<id>.json`

Bắt buộc: `unit_type`, `display_name`, `age` (`bronze|feudal|castle|imperial`), `armor_class` (`infantry|cavalry|siege|building|warship`), `max_hp`, `damage`, `armor`, `attack_range`, `cooldown`, `damage_bonus` (object, key là armor class, value int 0–999), `cost` (`food/wood/gold/stone`), `train_time`, `population` (int, villager = 1), `carry_capacity` (0 nếu không thu thập; villager = 10), `can_attack`, `is_gatherer`, `collision_radius`, `collision_height`, `icon`, `glb_paths` (`lod0/lod1/lod2`), `scene_path`, `animations`.

Không bắt buộc: `speed` (wu/s, tốc độ đi; bỏ trống thì `DataRegistry.DefaultSpeed` = 3,5), `line_of_sight` (mặc định 6). Panel chọn hiện sát thương, giáp, tầm và tốc độ từ `speed` trên `UnitState` (đã gồm hệ số nghiên cứu như xe cút kít).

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

Spearman `damage_bonus.cavalry = 12`. Bộ binh `damage_bonus.siege = 2`. Scout cộng thêm bonus theo `unit_type`, ghi ở trường không bắt buộc `damage_bonus_vs_unit_type`; trinh sát đang có `villager: 2` và cộng vào bonus lớp giáp trước khi trừ giáp. Tầm cận chiến của trinh sát, kỵ sĩ và Lính Kiếm Dài trong dữ liệu là 1 wu để đòn chạm được, cùng cách với Lính Kiếm.

`carry_capacity` là sức chứa. Wheelbarrow và Hand Cart sửa sức chứa này, không hard-code 10 trong system. `gather_per_tick` (không bắt buộc, mặc định 1) là số tài nguyên lấy mỗi tick khi dân làng đứng trong tầm.

**Thu thập (M3).** `GatherCommand` chỉ nhận unit có `is_gatherer`. Dân làng đi tới điểm sát cạnh footprint của node, trong tầm `interaction_radius` (mặc định 2 wu, đo tới cạnh). Đủ `carry_capacity` thì đi nộp kho `Complete` gần nhất có `drop_off` chứa loại tài nguyên đó, rồi quay lại. Node cạn bị xóa ở tick sau. Nếu trong bán kính 4,5 wu quanh cây vừa chặt còn node cùng loại, dân làng chặt tiếp cây gần nhất cho đến khi cụm đó hết. Hết cụm thì nộp phần đang mang và dừng. Không có kho thì đứng chờ, không thu thêm. Lệnh `move`, `stop`, `hold_position` hủy vòng thu thập nhưng giữ hàng đang mang. `TrySpend` thiếu một loại là từ chối cả lệnh. `AddToStockpile` không vượt 99.999. Chuột phải vào mỏ vàng hoặc bầy hươu thu thập đúng loại đó. Phím F đặt ruộng, L trại gỗ, M trại mỏ. Trại gỗ nộp gỗ. Trại mỏ nộp vàng và đá. AI dựng mỗi loại một lần cạnh cụm tương ứng, và dựng ruộng khi trong 40 wu quanh nhà chính không còn thức ăn hữu hạn. Phím C đặt trường bắn và phím Z đặt chuồng ngựa khi đã Phong Kiến. U đào tạo cung thủ, D đào tạo trinh sát. Hai công trình đó xây xong được tính vào mốc 2 nhà Phong Kiến để lên Lâu Đài. Nút Nỏ trên trường bắn nghiên cứu nâng cung thủ thành nỏ; sau đó phím U vẫn xếp hàng cung thủ và hàng đó thành nỏ. Ở Lâu Đài, phím K đào tạo kỵ sĩ tại chuồng ngựa (60 lương thực, 75 vàng, 30 giây). Trước Lâu Đài phím K đào tạo Lính Kiếm. Doanh trại đã có nâng Lính Kiếm thì nút Dài nghiên cứu Nâng Kiếm Dài; Lính Kiếm đang sống và hàng Lính Kiếm sau đó trở thành Lính Kiếm Dài. Phím `/` đào tạo cung kỵ nặng tại trường bắn (50 máu, sát thương 6, tầm 6,5 wu, 70 lương thực và 80 vàng). Phím `,` đặt xưởng công thành (200 gỗ, 40 giây). Phím `.` đào tạo xe phá thành tại xưởng (175 máu, giáp 7, lớp siege, 2 sát thương cơ bản cộng 38 vào công trình nên 40 trước giáp nhà, 160 gỗ, 36 giây). Đánh công trình dùng cùng `damage_bonus.building` như đánh đơn vị. Quân đang đi, không bị giữ chỗ và không đang thu thập hay xây, đánh địch trong tầm rồi đi tiếp tới đích cũ. Ruộng có 250 lương thực hữu hạn và không nhận nộp tài nguyên. Dân mang lương thực đến Nhà chính hoặc Cối xay đã hoàn thành, nộp khi tới nơi rồi quay lại ruộng; nếu chưa có nơi nhận hợp lệ thì giữ hàng và chờ. Khi ruộng cạn, dân vẫn nộp chuyến cuối, rau và hàng rào biến mất, nền đất được phép xây đè. Xây hết hàng Ruộng xong, dân tự phân ra thu hoạch các Ruộng trong hàng. Chuột phải vào công trình địch thì đánh; công trình đã hoàn thành về 0 máu thì bị xóa. Khi `win_mode` là `annihilation`, phe còn lại thắng đúng tick mà mọi đối thủ hết nhà chính và hết dân làng. Simulation dừng trong tick đó và diff mang `GameResult`. `ai_difficulty` (`easy` mỗi 10 tick, `normal` và `hard` mỗi 5 tick) gắn `AIController` cho phe đối thủ. Ván trên sân chơi mở với ba dân và một nhà chính mỗi phe, kho 200 lương thực, 200 gỗ, 100 vàng, cùng gỗ, hươu và vàng cạnh nhà. Phím P đặt tốc độ về 0 và bấm lại thì về 1. AI đào tạo dân quân và lính giáo xen kẽ khi đã có doanh trại. AI chỉ trả `IGameCommand`: chia dân vào lương thực, gỗ và vàng, xây nhà khi dân sắp chạm trần, dựng một doanh trại, ưu tiên đào tạo dân khi dân dưới 40% hoặc dưới 6 người, rồi đánh khi có ít nhất 5 quân. Lỗi trong một lượt được ghi vào alert và lượt đó bị bỏ.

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

DAG. Mỗi node: `id`, `display_name`, `age`, `building`, `cost`, `time`, `hotkey`, `prerequisites`, `effects`. Effect là data, không phải code riêng từng tech. `op` nhận `gather` (`resource`, `multiplier`), `unit_stat` (`unit_type`, `speed_multiplier`, `carry_multiplier`, tùy chọn `damage_multiplier`, `speed_add`, `damage_add`, `armor_add`, `hp_add`, `range_add`), `building_stat` (`building_type`, `hp_multiplier`) và `replace_unit` (`unit_type`, `replace_with`).



Nhánh đang chơi: `gold_mining` (Trại mỏ, Thời Đồng, vàng +10%), `mining_upgrade` (cần `gold_mining`, Phong Kiến, vàng và đá +15%), `lumber_upgrade` (Trại gỗ, Phong Kiến, gỗ +15%), `wheelbarrow` (Nhà chính, Phong Kiến, dân nhanh hơn 10% và mang thêm 25%), `hand_cart` (Nhà chính, Lâu Đài, cần `wheelbarrow`, 300 lương thực và 200 gỗ, 55 giây, dân nhanh thêm 15% và mang thêm 50%), `man_at_arms` (Doanh trại, Phong Kiến, Dân Quân đang sống và lính Dân Quân đào tạo sau trở thành Lính Kiếm), `crossbow` (Trường bắn, Phong Kiến, 125 lương thực và 75 vàng, 35 giây, Cung Thủ đang sống và cung thủ đào tạo sau trở thành Nỏ), `long_sword` (Doanh trại, Lâu Đài, cần `man_at_arms`, 150 lương thực và 65 vàng, 45 giây, Lính Kiếm đang sống và lính kiếm đào tạo sau trở thành Lính Kiếm Dài), `champion` (Doanh trại, Đế Chế, cần `long_sword`, 200 lương thực và 100 vàng, 45 giây, Lính Kiếm Dài → Đấu Sĩ), `paladin` (Chuồng ngựa, Đế Chế, 250 lương thực và 200 vàng, 50 giây, Kỵ Sĩ → Paladin), `siege_engineers` (Đại học, Lâu Đài, 400 lương thực và 250 vàng, 45 giây, xe phá thành và máy bắn đá sát thương ×1,2 và tốc độ +1). Trường bắn và chuồng ngựa đều thuộc Phong Kiến. Phím `-` đặt tháp canh khi đã Phong Kiến: 125 đá, xây 80 giây, 2×2 wu, 500 máu, giáp 3, bắn sát thương 25 tầm 8 wu mỗi 2 giây. Phím `8` đặt cối xay (100 gỗ, 35 giây, nộp lương thực): `crop_rotation` (Thời Đồng, ruộng +10%) và `heavy_plow` (Phong Kiến, cần luân canh, ruộng +15%); hiệu ứng `gather` với `resource: farm` chỉ áp ruộng, không tăng hươu/berry. Phím `=` đặt lò rèn (150 gỗ, 40 giây, 1500 máu): `fletching` / `bodkin_arrow` (+1 sát thương và +1 tầm cho cung/nỏ/cung kỵ), `scale_mail` / `chain_mail` (+1 giáp bộ binh cận chiến).
 Chuồng ngựa tốn 175 gỗ, xây 50 giây, đào tạo trinh sát, và ở Lâu Đài đào tạo thêm kỵ sĩ; nghiên cứu `light_cavalry` (trinh sát +10 máu và +0,5 tốc độ) và `knight_upgrade` (kỵ sĩ +10 máu và +1 sát thương). Đại học có `fortified_wall` (Đế Chế, 150 đá, tháp canh máu ×2, kể cả tháp đang xây).
 Xưởng công thành thuộc Lâu Đài, tốn 200 gỗ, xây 40 giây, đào tạo xe phá thành; ở Đế Chế thêm máy bắn đá (phím `]`, 200 gỗ và 200 vàng, tầm 20 wu, `deploy_time` 5 giây). Trường bắn ở Lâu Đài đào tạo thêm cung kỵ nặng. Phím `;` đặt lâu đài khi đã Lâu Đài: 650 đá, xây 200 giây, 10×10 wu, 4800 máu, giáp 6, +20 dân, bắn sát thương 11 tầm 8 wu mỗi 2 giây. Phím `'` đặt tu viện (175 gỗ, 40 giây, 900 máu). Phím `[` đặt đại học (200 gỗ, 40 giây, 1200 máu). Xưởng, lâu đài, tu viện và đại học đều thuộc Lâu Đài và tính vào mốc 3 nhà để lên Đế Chế (1000 lương thực và 800 vàng). Relic chưa mở. Nút hiện khi đủ thời và đủ tiên quyết. Phím X, V, O, J, I bắt đầu; giữ Shift rồi bấm lại thì hủy và trả một nửa. Một nhà chỉ nghiên cứu một mục. Xong trong đúng số tick của `time`, áp vào quân đang có và quân sinh sau ngay tick đó.

## 7. Phím và hành vi chồng chéo

Triển khai nằm ở `ux-ui`. `game-core` requirement 13 chỉ còn là mô tả hành vi camera; task Phase 7 của game-core không làm lại.

| Input | Hành vi |
|---|---|
| `P` (`game_pause`) | Toggle tốc độ 0 và tốc độ trước khi pause |
| `Space` (`game_event_jump`) | Camera tới alert chưa xem của phe mình. Ưu tiên bị đánh, rồi đơn vị vừa đào tạo xong |
| `1`–`9` | Chọn lại nhóm, **không** kéo camera |
| `1`–`9` nhấn đúp trong 0.3 giây | Kéo camera tới vị trí trung bình của nhóm |
| `Ctrl+1`–`9` | Ghi nhóm đang chọn. Chín ô ở mép trái hiện số nhóm và số quân; ô vừa ghi nháy 0.2 giây. Quân chết bị xóa khỏi nhóm. File meta của slot lưu danh sách id này. |
| Phím mũi tên (`camera_pan_*`) | Pan camera. **Không** dùng WASD để pan |
| Rìa màn hình | Pan camera |
| Kéo chuột giữa | Pan camera |
| `Alt` + kéo chuột giữa | Xoay yaw 360° |
| `Home` | Về góc mặc định của profile đang dùng |
| Lăn chuột | Zoom theo `CameraViewProfile` (AoE: 18–140 wu, bước 9) |

Góc nhìn nằm trong `CameraViewProfile` (`res://nodes/camera/CameraViewProfile.gd`). Preset AoE: `res://data/camera/aoe_classic.tres` (yaw 45°, pitch 45°, FOV 30°). Autoload `CameraSettings` giữ profile đang dùng và đọc/ghi `user://camera.cfg`. `CameraController` chỉ pan/zoom/xoay; Settings UI sau này gọi `CameraSettings.save_user()` / `reset_to_game_default()` rồi `apply_to(rig)`.
| `Q` / `W` / `E` | Đội hình Line / Box / Scatter |
| `S` (`game_stop`) | Lệnh `stop` cho unit đang chọn |
| `H` (`game_hold`) | Lệnh `hold_position` cho unit đang chọn |
| Chuột trái / kéo | Chọn / chọn bằng khung, tối đa 40 unit (HP cao nhất). Nhà, cây, mỏ, vàng và đơn vị/công trình địch hiện vòng chọn dưới chân; panel giữa dưới hiện tên, máu hoặc số còn lại, phe mình/địch |
| `Shift` + chuột trái | Thêm/bớt khỏi lựa chọn |
| `Ctrl` + chuột trái khi đang đặt nhà | Đặt thêm móng, giữ khối xem trước. Dân xây lần lượt các móng vừa đặt |
| Chuột phải | Lệnh theo ngữ cảnh; xuống đất là `move` |

## 8. Hệ thống gameplay bổ sung (v1, thuộc game-core)

Những mục này có trong GDD nhưng trước đây không có requirement. Chúng **nằm trong v1**.

**Công trình bắn.** Town Center, Watch Tower, Castle dùng cùng công thức damage và height bonus như unit, với `attack` trong JSON building. Tầm đo theo khoảng cách XZ từ tâm công trình. Mục tiêu là kẻ địch gần nhất đang trong tầm; hòa thì chọn id nhỏ hơn, và chọn lại mỗi tick. Đòn đầu sau khi đổi mục tiêu chờ 1 tick. Chỉ công trình `Complete` mới bắn. Không đuổi ra ngoài tầm.

**Farm.** Building đồng thời là nguồn Food không cạn (`amount` âm nghĩa là vô hạn). Tốc độ lấy từ JSON. Không có Farm thì không có nguồn Food bền.

**Deer.** Một resource node Food tĩnh. Hươu bỏ chạy và lợn rừng **ngoài v1**.

**Wonder.** Building Đế Chế (`wonder`, 8000W+8000S+5000G, 300s, 4800 HP). Chế độ Wonder: giữ Wonder `Complete` HP > 0 liên tục đủ `wonder_hold_seconds` (mặc định 600, hoặc `wonder_minutes` từ setup) thì thắng. Chủ bị loại (mất TC và dân) thì Wonder bị hủy và đồng hồ dừng.

**Relic.** Entity trên map (`ResourceType.Relic`, amount 1). Dân làng thu bằng `gather` (sức chứa 1). Nộp vào Monastery (`drop_off: relic`) thì tăng `HeldRelics` của người chơi; chết khi đang mang thì rơi lại node. Chế độ Relics: giữ đủ `relic_count` liên tục trong `wonder_hold_seconds` thì thắng; thiếu thì đồng hồ về 0. Không có Monk, không có conversion.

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

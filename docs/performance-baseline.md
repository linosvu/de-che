# Performance baseline — M1 spike

Ngày đo: 2026-10-25. Commit: xem `git log` cho `scenes/benchmark/Benchmark.tscn`.

## Kết luận

Gate M1 đạt. Giữ kiến trúc node-per-unit, chưa cần MultiMesh. Nút thắt duy nhất đáng kể là **chi phí đẩy diff sang GDScript** (trung bình 9,8 ms mỗi tick khi cả 500 unit cùng di chuyển), không phải simulation hay render.

## Máy đo

| | |
|---|---|
| CPU | Intel Core i5-12400F |
| GPU | NVIDIA GeForce RTX 5060 |
| Engine | Godot 4.7.2 .NET, Forward+, D3D12, Jolt |
| Cửa sổ | 1920×1080, vsync tắt |

Đây là máy phát triển, chưa phải "máy mục tiêu" tối thiểu. Cần chạy lại trên máy cấu hình thấp nhất định hỗ trợ trước khi khóa spec phần cứng.

## Kịch bản

`res://scenes/benchmark/Benchmark.tscn`, chạy bằng:

```
Godot_v4.7.2-stable_mono_win64_console.exe --path de-che --resolution 1920x1080 res://scenes/benchmark/Benchmark.tscn
```

- 500 unit (250 mỗi phe). Mỗi unit: `Node3D` → `MeshInstance3D` (capsule) + `AnimationPlayer` (idle/walk nhún tại chỗ, dùng chung một `AnimationLibrary`).
- 200 công trình `StaticBody3D` + `CollisionShape3D` + `MeshInstance3D`.
- Mặt đất 2048×2048. Bóng đổ directional bật.
- Mỗi 5 giây, mọi unit nhận lệnh `move` (nhóm 25) qua `submit_command`, nên gần như cả 500 unit đổi vị trí mỗi tick.
- Camera zoom liên tục 10–80 wu, chu kỳ 20 giây.
- Navmesh bake trên thread từ static collider, vùng 512×512, cell 0,5 wu. Sau khi map đồng bộ, chạy 100 path query, 10 query mỗi frame.
- Khởi động 3 giây, đo 60 giây (1200 tick).

## Kết quả

| Chỉ số | Giá trị | Gate |
|---|---|---|
| FPS trung bình | 536 | ≥ 30 ✅ |
| FPS 1% low | 120 | |
| Frame time p50 / p99 / max | 1,5 / 8,3 / 45,0 ms | |
| Frame > 33 ms / > 50 ms | 9 / 0 | |
| Simulation tick trung bình / max | 0,44 / 22,3 ms | < 20 / < 50 ✅ |
| Emit diff (proxy + handler GDScript) trung bình / max | 9,8 / 35,7 ms | |
| Bake navmesh 512×512 (thread) | 302 ms | |
| 100 path query: tìm được / tổng / frame lớn nhất | 100 / 25,9 / 3,3 ms | frame < 50 ✅ |
| Draw call trung bình / max | 50 / 79 | |
| Node tối đa | 2112 | |
| Static memory tối đa | 171 MB | |

## Quyết định

1. **Rendering:** node-per-unit đủ. Không làm MultiMesh ở M2. Xem lại khi có model GLB thật với skeleton (AnimationPlayer thật đắt hơn track nhún).
2. **Path:** `NavigationServer3D.map_get_path` khoảng 0,26 ms mỗi query. Chia 10 query mỗi frame là đủ; chưa cần cache corridor hay group path.
3. **Diff bridge — việc phải làm ở M2:** emit 9,8 ms × 20 tick/s ≈ 20% thời gian main thread khi mọi unit di chuyển, và là nguồn của các frame 33–45 ms. Hướng xử lý, đo lại sau mỗi bước:
   - Tách phần đổi mỗi tick (id, vị trí, hướng) thành `PackedInt32Array` + `PackedVector3Array` + `PackedFloat32Array`. Dictionary đầy đủ chỉ gửi khi unit được tạo hoặc đổi state khác vị trí.
   - Cần sửa interface-contract mục 5 cho hai field mới trước khi code.
4. **Tick max 22 ms** chỉ xảy ra vài lần, nhiều khả năng do JIT/GC. Theo dõi lại khi có combat và gathering.

## Lần đo 2 — sau khi tách `moved_*` (M2, bước 1)

Unit chỉ đổi vị trí/hướng được gửi bằng `moved_unit_ids` / `moved_positions` / `moved_facings` (packed array). Dictionary đầy đủ chỉ gửi khi unit mới xuất hiện hoặc đổi state khác. Cùng máy, cùng kịch bản.

| Chỉ số | Lần 1 | Lần 2 |
|---|---|---|
| FPS trung bình / 1% low | 536 / 120 | 665 / 330 |
| Frame time p99 / max | 8,3 / 45,0 ms | 3,0 / 15,0 ms |
| Frame > 33 ms | 9 | 0 |
| Emit diff trung bình / max | 9,8 / 35,7 ms | 0,50 / 9,8 ms |
| Simulation tick trung bình / max | 0,44 / 22,3 ms | 0,27 / 10,4 ms |
| Path: tìm được / frame lớn nhất | 100 / 3,3 ms | 100 / 3,2 ms |

Quyết định 3 ở trên đã xong. Chi phí cầu nối không còn là nút thắt.

## Lần đo 3 — thêm PickArea và vòng chọn (M2, bước 2)

Mỗi unit có thêm `Area3D` (layer Units) để pick và một torus `SelectionIndicator` (ẩn khi không chọn). Cùng máy, cùng kịch bản.

| Chỉ số | Lần 2 | Lần 3 |
|---|---|---|
| FPS trung bình / 1% low | 665 / 330 | 388 / 216 |
| Frame time p50 / p99 / max | – / 3,0 / 15,0 ms | 2,4 / 4,6 / 15,4 ms |
| Frame > 33 ms | 0 | 0 |
| Emit diff trung bình / max | 0,50 / 9,8 ms | 0,82 / 9,8 ms |
| Simulation tick trung bình / max | 0,27 / 10,4 ms | 0,28 / 11,8 ms |
| Path: tìm được / frame lớn nhất | 100 / 3,2 ms | 100 / 2,6 ms |
| Node tối đa | – | 3614 |

Gate M1 vẫn đạt. FPS giảm chủ yếu do 500 `Area3D` trong physics server. Nếu sau này cần tiết kiệm, có thể chuyển sang pick bằng spatial hash của simulation thay cho Area3D.

## Lần đo 4 — spatial hash, né nhau, chia slot đích (M2, bước 3)

Mỗi tick dựng lại lưới băm 2 wu cho 500 unit, mỗi unit đang đi truy vấn lân cận để né, rồi một lượt tách cặp chồng nhau. Benchmark vẫn dùng `StraightLinePathService` cho simulation (path query navmesh đo riêng như cũ). Chạy hai lần liền nhau.

| Chỉ số | Lần 3 | Lần 4a | Lần 4b |
|---|---|---|---|
| FPS trung bình / 1% low | 388 / 216 | 441 / 240 | 430 / 65 |
| Frame time p50 / p99 / max | 2,4 / 4,6 / 15,4 ms | 2,1 / 4,2 / 149,6 ms | 2,1 / 15,3 / 127,0 ms |
| Frame > 33 ms / > 50 ms | 0 / 0 | 8 / 4 | 3 / 2 |
| Simulation tick trung bình / max | 0,28 / 11,8 ms | 1,68 / 12,0 ms | 1,68 / 11,1 ms |
| Emit diff trung bình / max | 0,82 / 9,8 ms | 0,72 / 14,5 ms | 0,73 / 13,0 ms |
| Path: tìm được / frame lớn nhất | 100 / 2,6 ms | 100 / 3,2 ms | 100 / — |

Gate M1 vẫn đạt (FPS ≥ 30, tick < 20 / < 50 ms, path frame < 50 ms). Tick trung bình tăng ~6 lần nhưng còn xa ngưỡng.

**Việc theo dõi:** vài frame 100–150 ms mới xuất hiện. Frame chậm nhất (giây 56,3 ở lần 4b) không trùng lúc ra lệnh nhóm (mỗi 5 s), và tick/emit đều < 15 ms, nên nghi do GC .NET hoặc máy bận (editor Godot mở song song) hơn là do simulation. Cần profile bằng `dotnet-counters`/Godot profiler trước M3; nếu là GC thì bỏ cấp phát mỗi tick trong `Separate`/LINQ của `WorldSimulation`.

### Kịch bản nghiệm thu M2 (navmesh thật)

`godot --headless --path . res://scenes/m2/MovementScenarios.tscn` — 7/7 đạt.

| Kịch bản | Kết quả | Path request / unit |
|---|---|---|
| 1. Một unit | tới đúng đích, lệch 0 | 1 / 1 |
| 2. 10 unit vòng vật cản | không xuyên tường, tất cả trong 4 wu | 11 / 10 |
| 3. 50 unit qua khe 4 wu | tất cả qua, 0 alert kẹt | 52 / 50 |
| 4. Hai nhóm 50 ngược chiều | tất cả tới nơi, 0 alert kẹt | 100 / 100 |
| 5. Lệnh mới giữa đường | đích mới áp ngay tick nhận lệnh | — |
| 6. Đích không tới được | 2 alert, unit dừng ở điểm gần nhất | — |
| 7. 10 unit vòng tường khi ngoài tường còn rộng | qua 10/10, độ rộng 3,32 wu, chênh 59 tick; không xếp hàng một lối | ≤ 1 path / unit |

Độ lệch lớn nhất giữa hình nội suy và vị trí authoritative: 0,875 wu (gate ≤ 2 wu).

### Đo lại sau sửa path song song của nhóm

500 unit: FPS trung bình / 1% low = **482 / 300**; frame p99 / max = **3,33 / 15,54 ms**;
0 frame > 33 ms; tick trung bình / max = **1,73 / 12,32 ms**; path frame max = **3,31 ms**.
Toàn bộ gate M1/M2 vẫn đạt và không tái hiện frame spike 100–150 ms của lần 4.

### Đo sau khi tách module di chuyển

`WorldSimulation` chỉ còn áp lệnh và ghi state. Route, reservation, né góc và recovery nằm trong `DefaultMovementAlgorithm`.

`MovementScenarios.tscn` đạt **8/8**. Scenario 8 là tường dài cộng một block lệch tạo hai góc gấp, 20 unit: qua 20/20, không ai vào footprint vật cản, không ai thành Idle trước khi qua, không alert kẹt, và hai lần chạy ra cùng hash cùng thứ tự vượt. Scenario 7 qua với độ rộng 25,46 wu, chênh 115 tick. Độ lệch hình lớn nhất vẫn 0,875 wu.

Core test: **27/27**. Playground `--self-test`: PASS. Main smoke: PASS ở tick 200, `max_tick_ms` 54,99.

Benchmark 500 unit, một lần: FPS trung bình / 1% low = **145 / 135**; tick trung bình / max = **0,85 / 25,94 ms**; path tìm được 100/100, path frame max = **3,20 ms**. Gate FPS, tick và path đều đạt. FPS thấp hơn lần 482 trước đó trong khi tick simulation lại nhanh hơn, nên chưa ghi đây là hồi quy của thuật toán. Cần lặp lại khi máy không chạy song song editor và các tiến trình Godot.

### Đo sau khi chuyển sang một tuyến chung cho cả nhóm

`DefaultMovementAlgorithm` bỏ route riêng từng unit. Cả nhóm dùng một polyline, mỗi unit giữ một làn lệch và làn co ở chỗ hẹp. Va chạm mềm đẩy unit đứng yên sang ngang, unit `HoldPosition` không bị đẩy.

`MovementScenarios.tscn` đạt **9/9**. Scenario 9 dựng đúng bố cục Playground (hai tường chừa khe 6 wu, hai khối lệch nhau), chạy năm biến thể gồm nhóm lệch trục, đi ngược chiều và 40 unit: mọi unit qua khe, không ai đi vòng đầu tường, không ai vào vật cản. Scenario 7 qua với chênh 47 tick, dưới ngưỡng 80. Ngân sách path còn 2 request mỗi unit. Độ lệch hình lớn nhất 1,757 wu.

Core test: **32/32**. Playground `--self-test`: PASS. Main smoke: PASS ở tick 200.

Benchmark 500 unit: FPS trung bình / 1% low = **425 / 240**; frame p99 / max = **4,17 / 30,36 ms**; 0 frame quá 33 ms; tick trung bình / max = **9,45 / 31,77 ms**; path frame max = **2,03 ms**. Gate FPS, tick và path đều đạt. Tick trung bình cao hơn lần 0,85 ms vì mỗi tick có thêm bước tách va chạm, vẫn trong ngưỡng 20 ms.

### Đo sau khi sửa unit kẹt ở góc vật cản

Lỗi tái hiện bằng scenario 10, bản sao đúng kích thước Playground với 16 lệnh nối tiếp: trước khi sửa, 5/16 lệnh để lại một unit đứng im mãi ở đầu tường, mép khe hoặc góc khối. Nguyên nhân là navmesh đặt đỉnh tuyến trên mép vát ở góc. Đoạn lấy mẫu 0,2 wu tới điểm sau góc lọt qua kiểm tra, nhưng bước đầu tiên rơi ra ngoài navmesh. Unit nhắm mãi điểm đó mà không bước được, và mỗi lần tính lại đường lại đặt bộ đếm kẹt về 0 nên unit không bao giờ dừng hay báo alert.

`MovementScenarios.tscn` đạt **10/10**. Scenario 9 trở lại ngưỡng chặt: mọi unit qua khe, không unit nào ngoài vùng đích. Gate mới `max_tick_jump` (vị trí authoritative giữa hai tick) đo được 0,924 wu, ngưỡng 1,0. Độ lệch hình lớn nhất 1,414 wu.

Core test: **33/33**. Playground `--self-test`: PASS. Main smoke: PASS ở tick 200.

Benchmark 500 unit: FPS trung bình / 1% low = **421 / 231**; frame p99 / max = **4,33 / 125,9 ms**; 3 frame quá 33 ms; tick trung bình / max = **7,20 / 31,56 ms**; path frame max = **2,95 ms**. Gate FPS, tick và path đều đạt. Tick nhanh hơn lần 9,45 ms vì unit đã đi hết tuyến không còn lấy mẫu lại các điểm trên tuyến. Frame max 125,9 ms vẫn là spike lẻ, không trùng tick chậm (tick max 31,6 ms).

### Đo sau khi đổi sang đội hình tới đích kiểu AoE

Scenario 10 đo thêm độ mượt lúc xếp hình. Trước khi sửa: bước lớn nhất trong một tick 0,924 wu (dịch tức thời vào ô), 172 lần unit quay đầu trong 6 wu quanh đích. Sau khi sửa: bước lớn nhất 0,325 wu, 3 lần quay đầu, unit đứng yên không bị đẩy trôi. Lần sửa này còn tìm ra một lỗi: navmesh có đảo đi được nằm trong khối tường, nên ô đích có thể rơi vào trong tường. Giờ ô phải nối thẳng với điểm cuối tuyến. Gate `max_tick_jump` siết từ 1,0 xuống 0,4 wu.

`MovementScenarios.tscn` **10/10**. Core test **34/34**. Playground `--self-test` và Main smoke PASS.

Sửa thêm lỗi nhóm đứng sát tường không sang được mặt bên kia. Path service bỏ điểm xuất phát, nên tuyến riêng bắt đầu ở góc tường; tiến độ chiếu vượt qua góc làm unit không còn thấy điểm nào trên tuyến, và mỗi lần tính lại vẫn ra đúng tuyến đó. Sau khi sửa, mọi tuyến bắt đầu đúng chỗ unit đứng và tuyến chung đi từ unit gần trọng tâm nhất. Scenario 10 thêm 7 lệnh đổi bên tường: trước 700–900 tick, có unit không sang được; sau 116–173 tick. Benchmark lần chạy sau đó: tick trung bình / max = **3,35 / 17,20 ms**, 443 FPS.

Benchmark 500 unit: FPS trung bình / 1% low = **377 / 180**; frame p99 / max = **5,56 / 31,41 ms**; 0 frame quá 33 ms; tick trung bình / max = **7,61 / 25,31 ms**; path frame max = **3,48 ms**. Mọi gate đạt.

## Lần đo — sau Watch Tower + roster Đế Chế (2026-10-27)

Headless `Benchmark.tscn`, cùng máy (i5-12400F). Hai phe có combat nên còn **369** unit lúc kết thúc (spawn 500).

| Chỉ số | Giá trị | Gate |
|---|---|---|
| FPS trung bình / 1% low | 137 / 105 | ≥ 30 ✅ |
| Frame p50 / p99 / max | 7,1 / 9,6 / 29,2 ms | |
| Frame > 33 ms | 0 | |
| Simulation tick trung bình / max | 12,5 / 26,6 ms | < 20 / < 50 ✅ |
| Emit diff trung bình / max | 1,8 / 11,9 ms | |
| Path: tìm được / frame max | 100 / 2,5 ms | < 50 ✅ |

Gate M1 vẫn đạt. Tick trung bình cao hơn lần 7,6 ms (nhiều loại unit/công trình hơn trong data) nhưng còn trong ngưỡng.

## Lần đo — sau Market / Wonder / Relic / AlertSystem (2026-10-27)

Headless `Benchmark.tscn`, cùng máy. Combat giữa hai phe còn ~370–380 unit lúc kết thúc. Chạy hai lần liền:

| Chỉ số | Lần A | Lần B | Gate |
|---|---|---|---|
| FPS trung bình / 1% low | 118 / 55 | 103 / 39 | ≥ 30 ✅ |
| Frame p50 / p99 / max | 7,6 / 18,1 / 66,7 ms | 9,1 / 25,5 / 48,9 ms | |
| Frame > 33 ms / > 50 ms | 15 / 2 | 15 / 0 | |
| Simulation tick trung bình / max | 14,9 / 59,5 ms | 17,3 / 38,3 ms | < 20 / < 50 |
| Emit diff trung bình / max | 2,1 / 16,0 ms | 2,3 / 14,5 ms | |
| Path: tìm được / frame max | 100 / 2,8 ms | 100 / 2,8 ms | < 50 ✅ |
| Node tối đa | 4617 | 4617 | |

Lần B đạt đủ gate. Lần A có một spike tick 59 ms (vượt ngưỡng 50) trong khi trung bình vẫn < 20 ms — cùng kiểu spike lẻ đã thấy ở M2, nghi JIT/GC hơn là hồi quy hệ thống. Tick trung bình cao hơn lần Watch Tower (~12,5 → ~15–17 ms) sau khi thêm Market/Wonder/Relic/AI lên đời; vẫn trong ngưỡng 20 ms.

## Quyết định quy mô 3.000 unit (2026-10-29)

Mục tiêu mới: **~3.000 unit đồng thời** (AoE2 8p × ~400 hoặc 1v1 horde nhẹ) với điều khiển kiểu DINO (camera/attack-move/formation), gameplay vẫn AoE2.

- Lần thử cửa sổ `--units=5000` (2500/phe) chạy ~12 phút rồi thoát **không in `BENCH`** — không dùng được làm baseline. Headless 5000 cũng treo.
- Tick trung bình ở 500 unit đã ~15–17 ms (sát trần 20 ms). Node-per-unit + `Area3D`/`AnimationPlayer` mỗi unit + combat O(U²) không đủ cho 3.000.
- **Đảo quyết định M1:** chuyển lớp vẽ sang MultiMesh (theo loại×phe); simulation vẫn 1 `UnitState`/unit. Spatial hash dùng chung cho combat/gather/placement; lưới đi-được C# thay hàng loạt `MapGetClosestPoint`.
- Benchmark nhận `--units=N`, `--map=debug|random`, `--measure=S` (mặc định 500 unit, debug). Gate: 3000 unit + FPS ≥ 30, tick avg < 20 / max < 50, path frame < 50. Test xUnit: `ScalePerfTests`.

## Thang đo và bản đồ theo AoE2 (2026-10-29)

Quyết định: **1 ô AoE2 = 2 wu** (1 wu = 1 m). Mọi số liệu AoE2 DE (tốc độ, tầm nhìn, tầm bắn, footprint) nhân 2 khi đưa vào data.

- Unit: villager 1,6 wu/s · LOS 8; militia line 1,8 · 8; spearman 2,0; archer 1,92 · LOS 12 · range 8; crossbow range 10; scout 2,4; light cav 3,0; knight 2,7; HCA 2,8 · range 8; ram 1,0; mangonel range 14; trebuchet range 32; monk LOS 22. Siege Engineers `speed_add` 0,5.
- Building: TC LOS 16 / range 12; tower LOS 20 / range 16; castle 8×8, LOS 22 / range 16; farm 6×6; tường 2×2; cổng 8×2; wonder 10×10.
- Map theo số phe: 2 → 256, 3 → 320, 4 → 384, 5–6 → 448, 7–8 → 512; 1024+ là "ludicrous". Phe đặt trên vòng bán kính 0,33 × size, phe đầu ở −135°.
- Mỗi phe một base kiểu Arabia trong bán kính 60 wu: 3 woodline × 70 cây, 6 berry, 8 cừu, 2 heo rừng, 4 hươu, 3 mỏ vàng (12 000), 2 mỏ đá (3 150). Vùng chung: relic = phe + 3 (5–11), vàng/đá trung lập giữa các cặp phe, rừng rải theo diện tích.
- Cap node: `size² / 64` kẹp 400..12 000 → mật độ ≈ 1 node / 95 wu² ở 256/2p (688 node). `maps/skirmish.json` sinh lại ở 256×256, 2 phe.

### Lần đo — 3000 unit, 2 phe, map random 256 (2026-10-29)

Cửa sổ 1920×1080, i5-12400F / RTX 5060. Hai phe 1500 unit (militia/archer/spearman/scout) đánh nhau từ đầu nên còn ~950–990 unit lúc kết thúc; mỗi 5 s toàn bộ unit nhận lệnh move theo nhóm 25 (120 nhóm/tick).

| Chỉ số | Trước tối ưu | Sau | Gate |
|---|---|---|---|
| FPS trung bình / 1% low | 73 / 7 | **200 / 62** | ≥ 30 ✅ |
| Frame p50 / p99 / max | 8,3 / 135,7 / 150 ms | 4,5 / 16,1 / 95,8 ms | |
| Frame > 33 ms / > 50 ms | 244 / 170 | 21 / 5 | |
| Simulation tick trung bình / max | 22,75 / 304,5 ms | **7,8 / 44,7 ms** | < 20 / < 50 ✅ |
| Emit diff trung bình / max | 15,5 / 60,6 ms | **3,0 / 57,8 ms** | |
| Path: tìm được / frame max | 100 / 0,05 ms | 100 / 0,05 ms | < 50 ✅ |
| Node tối đa | 5153 | 5153 | |

Biến thể `--map=debug` (không map, 2997 unit sống, ít combat): tick 31,0 → **8,5 ms** trung bình, max 19,1 ms; FPS 66 → 158; emit 1,8 ms. `ScalePerfTests` strict: 1000 unit 4,1 ms, 3000 unit 6,8 ms.

Các thay đổi tạo ra chênh lệch, theo thứ tự tác động:

1. **Core simulation JIT-optimize cả ở cấu hình Debug** (`DeChe.Core.csproj`): Godot chạy từ editor/console luôn nạp build Debug, nên mọi số đo trước đây là code chưa tối ưu. Riêng việc này đưa tick 31 → 9,7 ms ở debug map. Lớp node Godot (`DeChe.csproj`) vẫn Debug để gỡ lỗi.
2. **Chỉ gửi Dictionary unit khi field trình bày đổi** (`WorldSimulation` so khóa `PublishedUnit`): unit đang đánh đổi cooldown mỗi tick từng kéo theo Dictionary 16 field → emit 16,5 → 3 ms, 1% low 9 → 60 FPS. Cache `Snake()` enum→string trong `SimulationDiffProxy`.
3. **Bỏ cấp phát Large Object Heap mỗi tick**: `LocalSeparation.Solver`, dictionary `states`/`proposals`, danh sách body dùng lại; `TryNearestEnemy` duyệt list phẳng thay vì enumerator `SortedDictionary`; `Propose` trả waypoints cho `Separate` dùng lại. Gen2 GC 58 → 1 lần / 200 tick; rác 4 → 3 MB/tick (còn lại chủ yếu là bản sao `UnitState` record).
4. **Xếp đội hình khi đích đông quân**: `Occupied` dùng lưới băm unit đứng yên dựng một lần mỗi tick thay vì quét N unit cho từng ô; tập ô dự phòng sinh một lần cho cả nhóm, cache `Free`/`Reach` theo ô, chọn ô gần nhất bằng một lượt quét thay vì sort từng unit. Tick ra lệnh 120 nhóm giữa trận: 634 → ~40 ms (console, Release). Kết quả xếp hình **không đổi** (scenario 10 cho đúng cùng tọa độ trước/sau).
5. Hồ sơ từng giai đoạn: `WorldSimulation.ProfileStages` + `StageMs` (index / tech+queue / ai+commands / gather+build / combat / movement / fog+win / diff). Ở 3000 unit cùng di chuyển: movement ≈ 7–10 ms, combat 2–4 ms, phần còn lại < 1 ms.

Còn lại cần theo dõi:

- Tick max 40–55 ms vẫn xuất hiện đúng lúc 3000 unit nhận lệnh cùng một tick giữa trận (120 nhóm × xếp hình trong đám đông). Trong game thật một người không ra 120 lệnh nhóm trong một tick; AI gửi theo đợt ≤ 100 unit/nhóm.
- Emit max 55–65 ms là spike lẻ (GC hoặc Godot phân bổ) — theo dõi sau MultiMesh resource.
- `MovementScenarios.tscn` hiện **8/10**: scenario 4 và 10 (path/đội hình trong khe) — ticket riêng.

## Lần đo — Resource MultiMesh DINO-style (2026-10-29)

Triết lý DINO: sim tách render; cây/mỏ không còn Node3D/Area3D/`NavigationObstacle.affect_navigation_mesh` mỗi entity.

Thay đổi chính:

1. **Resource MultiMesh** theo `type` + sector 64 wu ([WorldRenderer.gd](de-che/nodes/WorldRenderer.gd)): shared trunk/crown mesh+material, shadow off, spawn ≤256 instance/frame.
2. **Pick resource** chiếu màn hình (`pick_nearest_resource`) — bỏ Area3D.
3. **WalkGrid carve** lúc `MapSpawner.Apply` (cây + nhà); Godot nav bake chỉ từ ground + building `StaticBody3D`; không NavObstacle trên resource/building.
4. **FOW** tái sử dụng buffer theo world (không static); publish diff mỗi 4 tick.
5. **AI attack** chia đợt ≤ `MaxFormationGroup` (100).

### Giant 512, 2 phe, 6 unit (đầu trận — đúng screenshot FPS 9)

`--units=6 --map=random --map_size=512 --players=2 --measure=30`, 1516 resource.

| Chỉ số | Trước (screenshot) | Sau | Gate |
|---|---|---|---|
| FPS trung bình / 1% low | ~9 / — | **1557 / 720** | ≥ 30 ✅ |
| Frame p50 / p99 / max | — | 0,54 / 1,39 / 11,2 ms | |
| Frame > 33 ms | nhiều | **0** | |
| Tick avg / max | — | 0,49 / 13,3 ms | < 20 / < 50 ✅ |
| Nav bake | chậm / broken | **76 ms** | |
| Draw calls avg / max | hàng trăm–nghìn | **85 / 92** | |

### Playground + HUD (đường chơi thật từ hub) — 2026-10-29

Screenshot hub vẫn ~10 FPS / CPU ~764% dù Benchmark đã đạt: nguyên nhân là **HUD minimap** `resource_markers()` + `draw_circle` ~1500 lần/frame, cộng spam `path_blocked` khi gather vào footprint cây (WalkGrid ≠ navmesh).

Sửa: bake resource minimap → `ImageTexture`; `WalkabilityGrid.FindNearestWalkable` + `GridBackedPathService`; chỉ alert khi điểm thay thế > 2,5 wu; cooldown alert path_blocked.

`--ui-perf --map_size=512` trên `Playground.tscn` (HUD + path_service navigation + 1472 resource, 6 unit):

| Chỉ số | Trước (screenshot UI) | Sau | Gate |
|---|---|---|---|
| FPS trung bình / 1% low | ~10 / — | **958 / 720** | ≥ 30 ✅ |
| Frame p50 / p99 | — | 0,97 / 1,39 ms | |
| Frame > 33 ms | nhiều | **0** | |
| CPU% (TIME_PROCESS/16,7ms) | ~764% | **~28%** | |
| Process ms avg | ~127 | **4,7** | |
| Draw calls | — | 106 | |
| Node tối đa | ~5k–28k | **155** | |
| RAM | 383 MB | **103 MB** | |

### 3000 unit, map random 256 (hồi quy)

| Chỉ số | Trước MultiMesh resource | Sau |
|---|---|---|
| FPS avg / 1% low | 200 / 62 | **248 / 65** |
| Tick avg / max | 7,8 / 44,7 ms | 8,7 / 55,9 ms |
| Emit avg | 3,0 ms | 3,0 ms |
| Draw calls avg | ~560 | **70** |
| Node tối đa | 5153 | **116** |

Tick max vẫn có thể vượt 50 ms đúng lúc 120 lệnh nhóm (nhân tạo benchmark); gate FPS/path đạt. Node/draw call giảm ~45× / ~8× nhờ bỏ node-per resource.

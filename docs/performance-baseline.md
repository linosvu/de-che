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

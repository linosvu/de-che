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

# Farmer v1 — dựng lại và tích hợp Deche

Ngày 30/10/2026. Reference: `docs/art/farmer-model-sheet-v1.png`.

## Kết quả

Dựng lại từ đầu bằng mesh đơn giản trong Blender qua MCP. Giữ áo ngà, tóc nâu, quần/giày nâu và vạt xanh hai mặt theo reference; thêm dải vai giúp nhìn màu đội từ góc cao. Model Tripo 5.258 tam giác không bị ghi đè.

Đã xuất và dùng thật cho loại `villager` trong WorldRenderer. Các loại quân khác tiếp tục dùng capsule. Một material/surface cho mỗi LOD; màu bằng vertex color, không texture. Cao đúng 1,75, chân Y0, mặt +Z. Chuyển động đi/làm việc trên GPU; công cụ cuốc/rìu được chọn theo công việc ở LOD0. Không có Skeleton3D/AnimationPlayer theo từng người.

- LOD0: 800 tam giác, 1.496 vertex đã xuất, 84.048 byte; giảm 84,8% tam giác so với nguồn.
- LOD1: 340 tam giác, 660 vertex đã xuất, 37.804 byte.
- LOD2: 220 tam giác, 440 vertex đã xuất, 25.644 byte.
- Topology tác giả: không face degenerate; LOD0/1 có 8 cạnh biên có chủ ý tại hai miếng mắt; LOD2 không cạnh biên. Quần áo/công cụ là các shell riêng trong một mesh.

## Tối ưu và tích hợp

Giữ batch theo loại unit + player và buffer native có sẵn. Chỉ batch farmer tăng từ 12 lên 16 float/instance để gửi tốc độ, phase, hành động và công cụ. Màu đội chỉ đổi vùng UV2 mask; da/áo/tóc giữ màu. Đã xử lý offset capsule riêng, bảo toàn custom data khi swap/growth và cull margin cho tay/công cụ.

LOD chọn theo chiều cao render ở điểm camera nhìn xuống mặt đất, có hysteresis và bù stretch/HiDPI. Import tắt LOD tự sinh và shadow mesh tối giản để giữ UV2 cho chuyển động và bóng. Các mesh/material nạp một lần, không instantiate scene trên mỗi dân.

## Kiểm chứng

- Build DeChe: thành công, 0 warning/error.
- Core regression: 586/586 PASS, không skipped.
- `FarmerVisualChecks`: PASS bằng D3D12 Forward+, xác nhận ba LOD, màu đội trước/sau, kênh rigid part, foot pivot, buffer 16 float, swap/growth, fallback capsule, hướng đi, stop, pause và zoom18/70/140 chọn LOD0/1/2 tại render 1920×1080.
- `PresentationChecks`: PASS.
- `WorkerGameplayChecks`: PASS; gỗ 1.322, thức ăn 1.190, nhà xây xong, UI không dựng lại hàng dân, path_requests 143. Ca gameplay chạy time_scale4 và 144 FPS cap; không dùng FPS của ca đó làm kết luận hiệu năng trận lớn.

## Benchmark A/B

Máy kiểm tra: NVIDIA GeForce RTX 5060, D3D12 Forward+, render **1920×1080**. Cùng fixture, camera140/pitch50/FOV30, 5.000 dân, hai đội, không HUD/tài nguyên/terrain phức tạp. Có ground và directional light bật shadow; số draw/primitives là monitor của engine, không phải GPU timestamp. Ba giây warmup + tám giây đo, chạy các ca tuần tự. 25 dân nhận move, phần lớn dân đứng yên.

- Capsule: avg 1,470 ms; p99 6,382 ms; max 10,336 ms; draw trung bình 4; primitives trung bình 1.800.004; node tối đa 20.
- Farmer LOD tự động (chọn LOD2): avg 1,221 ms; p99 6,010 ms; max 8,249 ms; draw trung bình 4; primitives trung bình 1.100.004; node tối đa 20.
- Farmer ép LOD0 cho cả 5.000: avg 2,208 ms; p99 7,347 ms; max 10,016 ms; draw trung bình 4; primitives trung bình 4.000.004; node tối đa 20.

Trong fixture này farmer xa giảm khoảng 38,9% primitives so với capsule và không tăng số node/draw. Đây là một lượt A/B ngắn, có nhiễu hệ thống; không khẳng định mọi máy hoặc mọi trận giữ cùng FPS. Ép LOD0 tốn hơn, nên LOD là phần bắt buộc của triển khai.

Log: `docs/farmer-bench-capsule.log`, `docs/farmer-bench-farmer.log`, `docs/farmer-bench-lod0.log`, `docs/farmer-check-rendered.log`, `docs/farmer-presentation.log`, `docs/farmer-worker-gameplay.log`. Kiểm tra buffer dùng renderer thật; headless chỉ dùng import vì renderer giả không đọc lại được MultiMesh. Import cuối không còn lỗi trong `docs/farmer-import.log`.

## Bàn giao và giới hạn

- [Nguồn Blender](../../model3d/farmer/farmer_v1.blend), [manifest](../../model3d/farmer/manifest.json), [script dựng/xuất](../../model3d/tools/build_farmer.py).
- [Ảnh cận cảnh trong Godot](farmer-v1/godot-hero.png), [ảnh duyệt tám hướng và LOD](farmer-v1/godot-showcase.png), [ảnh 5.000 dân](farmer-v1/crowd-5000.png).
- [Quy trình dùng lại cho model sau](UNIT_ASSET_PIPELINE.md), được liên kết từ `model3d/README.md`.

Đây là farmer runtime v1 với chuyển động cứng phù hợp camera RTS. Chưa có IK, clip xương riêng idle/carry/death, công cụ đào mỏ, tay nắm chính xác hoặc LOD blending. Work/build/attack dùng động tác tay đơn giản; thời điểm gây sát thương vẫn do simulation quyết định. Không nên dùng model này để quay cận cảnh điện ảnh.

LOD hiện theo zoom chung của batch; chưa sector-cull từng nhóm dân hoặc chọn LOD theo khoảng cách riêng từng unit. Khi phát triển model khác, dùng quy chuẩn chung về màu/scale/pivot/batching, nhưng quyết định shader khớp riêng cho kỵ binh và máy công thành. Nếu cần animation chi tiết hơn, mở rộng qua bake/VAT và benchmark trước khi thay pipeline đám đông hiện tại.

Mốc tiếp theo phù hợp là duyệt mỹ thuật farmer trong game và xây một biến thể công cụ/động tác chuyên biệt, sử dụng chính pipeline này.

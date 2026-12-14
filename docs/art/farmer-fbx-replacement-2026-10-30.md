# Thay farmer bằng FBX cập nhật — 30/10/2026

## Kết quả

Đã thay bộ GLB farmer trong Deche bằng bản chuyển đổi từ `model3d/farmer/tripo_convert_c2efe26b-8094-4e47-bfc5-3871190405b0.fbx`. Giữ nguyên file FBX và `farmer_v2.blend`. Bản runtime trước cùng shader/catalog/renderer/manifest được giữ tại `model3d/farmer/runtime-v1-backup`.

SHA-256 nguồn FBX: `28717482fbd93065eb38790190f5bb6251a515a102eedb6aee218a5f4db2f0e9`. File nguồn 1.284.524 byte, mesh 544 vertex /1.084 tam giác, rig 65 bone,23 vertex group, có action walk/run/chop. Không có UV, vertex color hoặc texture màu trong nguồn.

## Những gì đã triển khai

- Giữ hình khối và ba action của FBX, thêm vertex palette theo farmer hiện tại: áo ngà, tóc/quần/giày nâu, màu đội ở vạt trước/sau và vai. Thêm hai miếng mắt và công cụ cuốc/rìu vào bản runtime. Đây là các bổ sung của bước chuyển đổi, không phải texture có sẵn trong FBX.
- Chuẩn hóa chiều cao thân1,75, chân0, scale1, forward+Z. Sau giảm lưới, chuẩn hóa lại từng LOD để tránh chân chìm/nổi khi zoom.
- Ba LOD: **1.136 /348 /206 tam giác**; vertex xuất **2.422 /878 /532**. LOD0 gồm52 tam giác bổ sung cho mắt/công cụ; LOD1/2 bỏ công cụ. Một surface và một material mỗi mesh.
- Bake vertex animation texture (VAT) trên GPU, gồm cả position và normal; runtime không tạo skeleton hoặc animation node trên từng dân. Clip walk/run/chop của nguồn được dùng thật, thay cho động tác tay/chân cứng trước đó.
- Tổng169 frame bake: rest1, walk48, run24, chop96; nội suy giữa hai frame. Dữ liệu ba texture RGBAH tổng **2.366.000 byte (~2,26 MiB)**, dùng chung cho mọi dân. Không có texture albedo.
- Loại chuyển động ngang của root khỏi bake để simulation giữ quyền điều khiển vị trí. Giữ chuyển động dọc và bù frame có chân dưới mặt đất.
- Giữ MultiMesh/buffer16 float cho dân, capsule12 float cho các loại khác. Catalog cache theo player+LOD, đổi mesh đồng thời đổi đúng texture/material; material mới nhận đúng clock hiện tại để không nhảy phase một frame khi đổi LOD. Cập nhật cull margin cho animation.
- Dùng shader opaque/backface culling, giữ kênh vertex trong shadow pass. Animation clock theo tốc độ game và dừng khi pause.

Shader chọn walk khi dân di chuyển, run khi tốc độ chuẩn hóa>1,25, chop khi đứng làm việc. Không thêm cơ chế sprint hay thay stat. Gather Food hiện cuốc, Wood hiện rìu ở LOD0. Build/attack dùng lại chop vì FBX chưa có clip riêng; damage/timing vẫn do simulation.

## Kiểm chứng

- Godot import và shader D3D12 Forward+ không báo lỗi.
- **FarmerVisualChecks PASS**: vertex/texture alignment, dữ liệu biến dạng của cả ba clip ở cả ba LOD, team mask trước/sau, chân0/chiều cao1,75, texture đúng theo LOD, swap/growth, forward, stop, pause và fallback capsule. Zoom18/70/140 chọn đúng LOD0/1/2 ở render1920×1080.
- **PresentationChecks PASS**: renderer, selection và metadata.
- **WorkerGameplayChecks PASS**: lấy gỗ, thức ăn và xây nhà; gỗ1.322, thức ăn1.190, nhà hoàn thành, UI rebuild0, path_requests143. Ca này time_scale4/FPS cap144 để kiểm tra chức năng, không dùng làm benchmark trận đông.
- Không thay C# hoặc core simulation trong lần thay model này. Không chạy lại toàn bộ core tests chỉ để thay hình học/shader.
- Xác nhận file nguồn FBX và farmer_v2.blend giữ nguyên SHA-256. File `.blend` làm việc mới lưu được đủ cả ba action, không chỉ action cuối đang active.

Log: `docs/farmer-fbx-import.log`, `farmer-fbx-vat-build.log`, `farmer-fbx-check.log`, `farmer-fbx-presentation.log`, `farmer-fbx-worker-gameplay.log`.

## Benchmark 5.000 dân

RTX5060, D3D12 Forward+, render thực1920×1080, shadow bật, hai batch/đội, cùng camera xa. Các ca chạy tuần tự,3 giây warmup+8 giây đo; không HUD/terrain phức tạp/tài nguyên/AI chiến đấu. Frame time là thời gian khung quan sát, không phải GPU timestamp riêng.

- Capsule +simulation: avg **1,532 ms**, p99 **7,170 ms**, max11,775 ms; primitives1.800.004, draw4, node20.
- Farmer mới tự LOD2 +simulation: avg **1,432 ms**, p99 **6,670 ms**, max10,476 ms; primitives1.030.004, draw4, node20. 25 dân nhận lệnh move, phần lớn đứng yên.
- **5.000 walk đồng thời, LOD2, render-only**: avg1,319 ms, p993,101 ms, max5,701 ms; primitives1.030.004, draw4, node20.
- **5.000 walk đồng thời, ép LOD0, render-only**: avg2,874 ms, p994,030 ms, max5,211 ms; primitives5.680.004, draw4, node20.

Ca render-only dùng batch thật nhưng đóng băng mô phỏng và tắt cập nhật transform/buffer sau setup; không dùng tick/emit in trong log của ca đó làm số đo mô phỏng vì chúng chỉ còn phản ánh startup. Các con số này không phải bảo đảm FPS cho mọi trận/máy. Trong fixture đối chứng, farmer mới không tăng số draw/node và giảm khoảng42,8% primitives ở camera xa so với capsule.

Log: `docs/farmer-fbx-bench-capsule.log`, `farmer-fbx-bench-auto.log`, `farmer-fbx-bench-walk-lod2.log`, `farmer-fbx-bench-walk-lod0.log`.

## Bàn giao và tái tạo

- [File Blender có rig và ba action](../../model3d/farmer/farmer_fbx_ready.blend).
- [Manifest bản đang dùng](../../model3d/farmer/manifest.json).
- [Script build từ FBX](../../model3d/tools/build_farmer_fbx.py), rồi chạy `res://tools/build_farmer_vat.gd` bằng Godot để tạo `.res`/metadata.
- [Quy chuẩn cho model tiếp theo](UNIT_ASSET_PIPELINE.md); [quy chuẩn rigid v1 lịch sử](UNIT_ASSET_PIPELINE_RIGID_V1.md).
- [Ảnh cận trong Godot](farmer-fbx/hero.png), [tám hướng và ba LOD](farmer-fbx/directions.png), [5.000 dân](farmer-fbx/crowd-5000.png).

`UnitVisualCatalog` vẫn trỏ các đường dẫn villager_lod0/1/2.glb cũ; nội dung hiện là bản FBX. Khi chạy lại game sẽ nạp bộ mới. Generator v1 đã đổi đầu ra sang `model3d/farmer/legacy-v1-build` để không vô tình ghi đè bản hiện tại.

## Giới hạn còn lại

Nguồn chỉ có walk/run/chop; idle dùng rest pose, chưa có carry/death, clip riêng build/attack hoặc blend giữa các action. Shader nội suy frame trong cùng clip, chưa làm transition blending. Run chỉ hiện khi tốc độ thực vượt ngưỡng. Công cụ bổ sung theo hand bone, chưa phải bộ animation tương tác riêng cho mọi loại tài nguyên. LOD1/2 không có công cụ.

LOD vẫn theo zoom của toàn batch và điểm camera nhìn xuống mặt phẳng, chưa sector-cull từng nhóm dân hoặc chọn LOD theo khoảng cách từng unit. Có thể tiếp tục mở rộng pipeline VAT cho nhiều model, nhưng mỗi model/LOD phải bake đúng mapping riêng, không dùng texture farmer cho mesh khác.

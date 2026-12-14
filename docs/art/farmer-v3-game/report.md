# Farmer prepared-v3 — đã tích hợp vào Deche

Ngày 30/10/2026. Bản đang dùng: `prepared-v3-vat`.

Cập nhật sau tích hợp: đã [sửa cẳng tay trái của walk](../farmer-walkfix/report.md), bake/import lại cả ba LOD; source SHA hiện tại `445aa4e98b47b8faae62e1b6d161f731de5c569a7e6a98c6e8ce806d99cad6f2`. Các số liệu benchmark dưới đây là lần tích hợp trước bản sửa walk; ngân sách mesh và VAT không đổi.

## Hành vi trong game

- Farmer dùng model từ `model3d/farmer/farmer_v3_prepared.blend`, chiều cao 1,75, chân Y0, forward +Z.
- Bốn clip idle/walk/run/chop đã bake vào VAT. Đứng nghỉ có idle thật; di chuyển dùng walk/run theo tốc độ hiện hành; gather/build/attack tiếp tục chọn chop theo hệ thống đang có. Không thay stat, damage hoặc logic simulation.
- Màu đội lấy từ `WorldRenderer.TEAM_COLORS`: 1 xanh dương, 2 đỏ, 3 xanh lá, 4 vàng, 5 xanh ngọc, 6 tím, 7 xám, 8 cam. Vạt trước/sau và vùng vai đổi màu ở cả ba LOD. Phần vải xanh trong albedo cũng được nhận diện để không còn dải xanh gốc ở mép vạt trên đội khác.
- LOD0 giữ texture albedo 1024×1024 có mipmap và hai công cụ cuốc/rìu gắn theo xương bàn tay, ẩn/hiện theo hoạt động. LOD1/2 dùng palette và bỏ công cụ, giữ một surface/material mỗi mesh.
- Tiếp tục MultiMesh + VAT, không tạo Skeleton3D hoặc AnimationPlayer trên từng dân; các unit khác tiếp tục capsule fallback.

## Asset và thay đổi pipeline

- LOD0: 1132 tam giác / 1645 vertex GPU; gồm 1084 tam giác thân và 48 tam giác công cụ.
- LOD1: 346 tam giác / 667 vertex GPU. LOD2: 204 tam giác / 435 vertex GPU.
- VAT dùng chung: 353 frame dữ liệu, gồm rest1/idle184/walk48/run24/chop96, thêm normal ở nửa sau texture. Tổng pixel VAT 4.829.040 byte (~4,61 MiB); đây không phải bộ nhớ nhân lên theo số dân.
- UV0 giữ albedo; U âm là công cụ (-1 cuốc, -2 rìu). UV2.x giữ cột VAT; UV2.y là team mask. Shader và catalog được cập nhật đồng bộ với các kênh này.
- GLB giữ đường dẫn villager_lod0/1/2 đang được renderer dùng; các resource VAT, albedo và FarmerAssetData đã cập nhật. Manifest nguồn và manifest runtime khớp nhau.

## Kiểm chứng

- Import Godot hoàn tất; shader chạy trên D3D12 Forward+ / RTX 5060.
- **FarmerVisualChecks PASS**: ngân sách tam giác, pivot/height, mapping vertex–VAT, bốn clip biến dạng, idle thật, UV công cụ, material/texture theo LOD, đủ tám màu đội, forward, stop/pause, buffer swap/growth và fallback.
- **PresentationChecks PASS**: renderer, selection, metadata và UI liên quan.
- **WorkerGameplayChecks PASS**: lấy gỗ/thức ăn, xây nhà; wood1322, food1190, house=true, UI rebuild0. Fixture này chạy time_scale4 với cap144, không dùng làm benchmark trận đông.
- Đã mở và xem ảnh trong Godot: cận cảnh, tám hướng/ba LOD, tám màu đội trước/sau và cảnh 5000 dân. Dải xanh gốc ở mép vạt đã được sửa sau ảnh kiểm tra đầu tiên.
- Không sửa hoặc lưu lại hai file nguồn Blender. SHA-256 `farmer_v3.blend`: `E76951C4561F1955F3754FCF6FE0D63E56035FDD9B6710E99EC646CFC56CBD25`; prepared: `318077156671B91725240928A49D62D7C3CB20FF228BD8D3FDB1BD6F97463A40`.

## Benchmark 5000 dân chạy animation

RTX5060, D3D12 Forward+, 1920×1080, shadow bật, hai đội, cùng fixture, chạy tuần tự, 3 giây warmup +8 giây đo. Render-only: simulation và cập nhật transform/buffer đã đóng băng sau setup; mọi dân vẫn chạy VAT. Không diễn giải tick/emit startup thành chi phí mô phỏng ổn định.

- Bộ trước, LOD2: avg1,132 ms, p991,449 ms, max3,237 ms; draw4, node20, primitives1.030.004.
- Bộ mới, LOD2: **avg1,100 ms, p991,505 ms**, max3,997 ms; draw4, node20, primitives1.020.004.
- Bộ mới ép LOD0: **avg2,334 ms, p993,165 ms**, max4,156 ms; draw4, node20, primitives5.660.004.

LOD2 giữ mức hiệu năng tương đương trong fixture này; chênh lệch nhỏ không đủ kết luận nhanh hơn. Đây là thời gian khung quan sát, không phải GPU timestamp hoặc bảo đảm FPS cho trận có terrain, HUD, tài nguyên và AI chiến đấu. Log trước chạy trong sandbox có cảnh báo cache/certificate; bản cuối đo với cache Godot tiêu chuẩn, vì vậy so sánh trước/sau chỉ mang tính tham khảo.

Log: `docs/farmer-v3-check.log`, `farmer-v3-presentation.log`, `farmer-v3-worker-gameplay.log`, `farmer-v3-before-bench.log`, `farmer-v3-after-bench.log`, `farmer-v3-bench-lod0.log`, `farmer-v3-import.log`.

## Ảnh

Tám đội, theo thứ tự 1–8 từ trái qua phải; hàng trên/trung là LOD0 trước/sau; hàng dưới dùng LOD1 (bốn đội đầu) và LOD2 (bốn đội sau).

![Tám màu đội](teams.png)

[Cận cảnh và công cụ](hero.png), [tám hướng/ba LOD](directions.png), [5000 dân](crowd-5000.png).

## Tái tạo và khôi phục

1. Trong Blender, chạy `model3d/tools/build_farmer_prepared_v3.py` qua Python Console. Script đọc bản prepared đã lưu trên đĩa, tạo staging ở `model3d/farmer/prepared-v3-runtime-build`, không ghi vào source hoặc game.
2. Sau khi duyệt staging, copy ba `villager_lod*.glb` và `farmer_albedo.jpg` vào `de-che/assets/units/villager`.
3. Chạy Godot `--headless --path D:\APP\GAME1\de-che --script res://tools/build_farmer_vat.gd` rồi editor import. Converter mặc định đọc staging prepared-v3. Copy manifest staging về `model3d/farmer/manifest.json`, chạy lại các scene kiểm tra.
4. Bộ runtime trước đã backup ở `model3d/farmer/runtime-before-prepared-v3`: toàn bộ thư mục villager, catalog, converter và manifest. Khôi phục các phần đó cùng nhau rồi import lại nếu cần rollback.

## Giới hạn còn lại

Chưa có carry/death và clip build/attack riêng; chưa blend giữa các action. Công cụ giữ cách gắn xương của bộ trước, chưa thêm tương tác hai tay chính xác. LOD thấp giảm rõ chi tiết mặt/tay khi phóng gần, nên tiếp tục dùng ngưỡng pixel hiện hành. LOD toàn batch chưa sector-cull. Nhận diện vải xanh phụ thuộc albedo hiện tại, cần duyệt lại nếu thay texture. Không thay core simulation hoặc chạy lại bộ core tests vì lần này chỉ thay asset, shader và catalog.

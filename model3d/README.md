# Model 3D của Deche

## Tường thành — V2 đang dùng (01/11/2026)

Nguồn `stone-wall/v2/stone_wall_v2.blend`, runtime `de-che/assets/buildings/stone_wall/v2`. Module trụ/đoạn nối, ba LOD và ba trạng thái nguyên/hỏng/vụn, tự nối 8 hướng và đầu trụ hoàn thiện. Đã tích hợp nút Tường đá, kéo xây tuyến, chặn đường, nhận sát thương và mở lối khi bị phá. [Hướng dẫn, thông số và ảnh](stone-wall/README.md).

## Relic — đang dùng trong game (01/11/2026)

Nguồn riêng `relic/runtime-prepared/relic_prepared.blend`: hộp bảo vật đồng–vàng, ngọc xanh, bệ đá; ba LOD360/192/96 tam giác, một mesh/material mỗi LOD, vertex color, không texture. Runtime `de-che/assets/resources/relic` dùng MultiMesh theo sector, picking theo hình học và đặt đúng chân. Đã kiểm tra nhặt, nộp tu viện, relic rơi khi người mang chết và reset. [Báo cáo và ảnh](../docs/art/relic-game/report.md).

## Kỳ Quan — đang dùng trong game (01/11/2026)

Nguồn riêng: `wonder/runtime-prepared/wonder_prepared.blend`; runtime `de-che/assets/buildings/wonder`, ba LOD2664/2152/812, một material vertex palette, màu đội và không texture. Đã kiểm tra xây dựng, picking, hư hại, phá hủy, màu đội và LOD trong renderer game. Đồng thời dọn gốc cây/bụi dâu cạn giao với footprint khi đặt móng, giữ MultiMesh theo sector. [Báo cáo và ảnh](../docs/art/wonder-game/report.md).

## Bụi dâu — đang dùng trong game (31/10/2026)

Tài nguyên `food` trước hiển thị “Nai” nay dùng model `food/faceted-v2/primary_berry_faceted_v2.blend`, bản đã tối ưu từ nguồn họ berry. Nguồn người dùng `food/food_before_optimization.blend` giữ nguyên (1.910.608 tam giác, không đưa trực tiếp vào runtime). Bộ runtime `de-che/assets/resources/berry` có ba LOD320/148/78 và ba trạng thái hết quả100/60/30, vertex palette, một material dùng chung, không texture.

Catalog: `StaticVisualCatalog.gd`; WorldRenderer batch theo sector/state, đặt đúng chân và chuyển LOD, dùng hình học thật để click chọn. Giữ nguyên enumfood, lượng tài nguyên/map spawn, tốc độ thu và hành vi mang về. Tên tiếng Việt “Bụi dâu”, tiếng Anh “Berry Bush”; hướng dẫn thu thập cũng đã đổi. [Báo cáo và ảnh](../docs/art/berry-game/report.md).

## Bản đang dùng — chop10 giây (31/10/2026)

Nguồn: `farmer/farmer_v3_chop10s.blend`, action `Chop10s_chop` frame1–241 ở24fps. Dựa trên bản preview đã duyệt, giãn toàn chu kỳ thành10 giây; logic không phụ thuộc đếm nhát chặt. Build hiện hành: `farmer/chop10s-runtime-build`; hai script build (`build_farmer_prepared_v3.py`, Godot `build_farmer_vat.gd`) mặc định trỏ vào bộ này. Nguồn preview5 giây giữ nguyên. Nhịp lấy đầy10 gỗ cơ bản cũng10 giây, không tính di chuyển; tốc độ game vẫn ảnh hưởng thời gian thực. Backup: `farmer/runtime-before-chop10s`.

Xem [báo cáo cập nhật10 giây](../docs/art/farmer-chop10s-report.md). Các mục dưới là lịch sử5 giây, không phải bộ runtime đang dùng.

## Cập nhật 31/10/2026 — chop 5 giây

Nguồn farmer đang dùng là `farmer/farmer_v3_chop5s.blend`: giữ mesh/rig của prepared-v3, retime action Chop5s_chop thành120 khoảng frame ở24fps. Dùng `tools/retime_farmer_chop.py` để tái tạo từ nguồn prepared-v3. Build riêng tại `farmer/chop5s-runtime-build` với `build_farmer_prepared_v3.py` và các biến `FARMER_SOURCE`, `FARMER_BUILD`, `FARMER_ACTION_PREFIX='Chop5s_'`; sau đó chạy `build_farmer_vat.gd -- --build-dir=<absolute-build-dir>` trong Godot. Không chạy build mặc định nguồn cũ để ghi đè bản đang dùng. Backup trước thay animation: `farmer/runtime-before-chop5s`.

Xem [báo cáo sửa nhịp chặt](../docs/art/farmer-chop5s/report.md).

**Nhà chính và cây: đã tích hợp bộ nhẹ vào game.** Nhà chính dùng màu đội và LOD7996/1996/596 tam giác; cây dùng MultiMesh, LOD998/300/80, ba dáng cây và gốc cây36 tam giác. Nguồn làm việc ở `home/runtime-prepared` và `tree/runtime-prepared`; hai GLB nguồn chi tiết giữ nguyên. [Báo cáo tích hợp và ảnh thực tế](../docs/art/static-assets-game/report.md); [báo cáo tạo bộ nhẹ](../docs/art/static-assets-prepared/report.md).

**Farmer đang dùng: prepared-v3 / GPU VAT**, nguồn `farmer/farmer_v3_prepared.blend` với idle/walk/run/chop, texture 1K ở LOD0 và màu theo tám đội ở cả ba LOD.

- Build staging bằng `tools/build_farmer_prepared_v3.py` trong Blender; không sửa nguồn hoặc tự ghi vào project.
- Đầu ra ở `farmer/prepared-v3-runtime-build`: ba GLB, albedo JPG, binary VAT và manifest.
- Sau khi duyệt, copy ba GLB/albedo vào `de-che/assets/units/villager`, chạy Godot `res://tools/build_farmer_vat.gd` để tạo resource/metadata. Đồng bộ `farmer/manifest.json` từ manifest build.
- Backup runtime trước lần thay này: `farmer/runtime-before-prepared-v3`.
- [Báo cáo tích hợp và ảnh trong Godot](../docs/art/farmer-v3-game/report.md); [quy chuẩn](../docs/art/UNIT_ASSET_PIPELINE.md).

## Bộ FBX-v3 trước đó — tài liệu lịch sử

Các đường dẫn và lệnh bên dưới thuộc bộ cũ. Không chạy generator FBX cũ để tái tạo bản prepared-v3; generator đó có thể ghi đè asset đang dùng.

- `farmer/tripo_convert_c2efe26b-8094-4e47-bfc5-3871190405b0.fbx`: nguồn cập nhật, giữ nguyên.
- `farmer/farmer_fbx_ready.blend`: nguồn làm việc có rig, ba action walk/run/chop, palette và bản runtime.
- `farmer/manifest.json`: thông số bản đang dùng; `farmer/fbx-runtime-build`: binary bake và manifest tạo lại.
- `tools/build_farmer_fbx.py`: script chuyển FBX thành ba LOD + dữ liệu animation; runtime dùng các GLB/texture trong `de-che/assets/units/villager`.
- `farmer/runtime-v1-backup`: asset/shader/catalog/renderer v1 để đối chiếu hoặc rollback có chủ đích.
- `farmer/farmer_v1.blend`, `farmer/farmer_v2.blend`, `low-poly human model.glb`: nguồn lịch sử, không bị ghi đè.
- `tools/build_farmer.py`: generator v1 cũ, giờ chỉ ghi GLB vào `farmer/legacy-v1-build` để tránh thay nhầm bản mới.

Trong Blender Python Console:

```python
p = r'D:\APP\GAME1\model3d\tools\build_farmer_fbx.py'
exec(compile(open(p, encoding='utf-8').read(), p, 'exec'), {'__file__': p})
```

Sau đó chạy Godot với `--headless --path D:\APP\GAME1\de-che --script res://tools/build_farmer_vat.gd`, import lại project và chạy FarmerVisualChecks bằng GPU thật. Script sẽ ghi lại các đầu ra farmer; không tự lấy chỉnh sửa tay từ file `.blend`. Lưu bản sửa nguồn thành phiên bản riêng trước khi build lại.

Xem [báo cáo thay thế FBX](../docs/art/farmer-fbx-replacement-2026-10-30.md). Các hướng dẫn rigid v1 được giữ tại [tài liệu lịch sử](../docs/art/UNIT_ASSET_PIPELINE_RIGID_V1.md).

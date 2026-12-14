# Sample2 thay model Dân quân trong game

Đã cài vào `de-che/assets/units/militiaman` ngày 2026-11-01.
Chỉ thay hình ảnh Dân quân (unit_type `militiaman`), giữ chỉ số gameplay.

Nguồn thư viện 14 bộ phận: `../modules-v2/sample2-modular-library.blend`.
Nguồn này giữ nguyên. Runtime lấy ba mesh đã giảm và kiểm tra từ
`../lod-trial/sample2-three-lods.blend`, cùng hình dáng và skinning đã sửa chân.
Màu từng vùng được chuyển từ phân vùng của 14 bộ phận sang các mesh LOD.

- LOD0: 1396 tam giác, 710 cột VAT, 1488 render vertices.
- LOD1: 588 tam giác, 304 cột VAT, 792 render vertices.
- LOD2: 290 tam giác, 155 cột VAT, 544 render vertices.
- Một mesh/surface/material mỗi LOD; tiếp tục dùng GPU VAT và MultiMesh.
- Thân áo/vạt áo mang màu phe; tóc, da, da thuộc và quần giữ màu nền.
- Idle/chạy retarget từ Dân, đi bộ dùng clip sample2 đã sửa chân.
- Đánh cận chiến một tay mới, chu kỳ 2 giây. Hiện là thân quân chưa gắn vũ khí.
- Căn bàn chân từng sample VAT; giữ trọng lượng chân đúng bên từ bản đã sửa.

File Blender editable có rig, palette và bốn action:
`sample2-production-animated.blend`, scene `Sample2_Production`.
Model trong file Blender dùng đơn vị nguồn; GLB/VAT xuất ở chiều cao 1.77m.
Đặt action trên `Sample2_Production_Rig`; bật POSE để xem animation.
Thư viện module gốc là nơi sửa và lắp trang phục; file production là bản ghép
LOD phục vụ xuất game, không thay thế thư viện module.

Script `../build_sample2_production.py`: gọi prepare() rồi bake() trong Blender
sau khi append scene Assembled của modules-v2, scene Sample2_LOD_Trial và
Farmer_v3_Prepared cùng các action Chop10s_idle/run từ nguồn Dân.
Sau khi bake, copy ba GLB vào thư mục asset ở trên, import Godot, rồi chạy:

```powershell
& $env:GODOT_MCP_GODOT_BIN --headless --path D:/APP/GAME1/de-che --script res://tools/build_militia_vat.gd -- --build-dir=D:/APP/GAME1/model3d/sample2/production-v1
```

Xác minh bằng MilitiaVisualChecks.tscn (gameplay thật qua WorldRenderer,
di chuyển/dừng/chạy, tấn công gây sát thương, chọn quân, màu hai phe,
LOD 0/1/2, pause/reset, khớp GLB/VAT, chân khi nội suy và wrap clip).
FarmerVisualChecks.tscn kiểm tra Dân vẫn hoạt động. Cả hai PASS.
Log: docs/sample2-production-check.log và
docs/sample2-production-farmer-regression.log, tính từ thư mục GAME1.
Đây là kiểm tra tính đúng và xem hình; chưa đo FPS quân số lớn.

Bản cũ được giữ nguyên tại `game-before/militiaman` và
`game-before/MilitiaVisualChecks.gd`; `backup-hashes.json` ghi hash lúc sao lưu.
Để khôi phục, copy các file trong thư mục backup militiaman về
`de-che/assets/units/militiaman`, trả lại script kiểm tra từ backup, rồi import
lại Godot. Không cần đổi UnitVisualCatalog hoặc WorldRenderer.

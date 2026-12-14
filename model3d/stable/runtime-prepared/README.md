# Chuồng ngựa runtime v1

Hai ô chuồng mở với cửa thấp, hai ngựa trang trí tĩnh, mái gỗ hai phía,
sân rào thấp, cỏ khô, máng nước; khoảng mở giữa rộng 1,52 m.
Ngựa trang trí là hình học chung của công trình, không phải unit gameplay.
Không thêm animation, AI, collider hoặc node cho chúng.

Footprint 6×6, model khoảng 5,07×4,28×3,14 m, pivot chân.
Không tấm nền vuông, dùng TerrainVisual. Diềm mái đổi màu theo phe.
Một mesh/material opaque mỗi LOD, vertex color; không texture/UV/modifier runtime.

- LOD0: 832 tam giác, 1668 đỉnh render, 59548 byte GLB.
- LOD1: 712 tam giác, 1428 đỉnh render, 51148 byte GLB.
- LOD2: 496 tam giác, 996 đỉnh render, 36024 byte GLB.

LOD xa bỏ giằng/nẹp, chi tiết mắt/dây ngựa, giảm thanh rào và cỏ khô.
Shader/material cache theo phe dùng chung với nhà dân, hỗ trợ xây/hư hại/xoay.
Giữ nguyên thời đại Feudal, giá xây, footprint, nghiên cứu và sản xuất unit.

Blender `stable_prepared.blend`; script `../../tools/build_stable.py`.
Runtime `de-che/assets/buildings/stable/stable_lod0/1/2.glb`.
Đã import lại Blender xác nhận số tam giác/đỉnh/material/mask. Godot
`StableAssetChecks.tscn` xác nhận LOD, màu phe, xây/hư hại, picking, xoay,
lệnh dân xây, sản xuất scout_cavalry và xuất quân ngoài footprint, reset.
Build đạt. Ảnh `docs/stable-game-preview.png`.

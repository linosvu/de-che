# Cối xay runtime v1

Tháp gỗ thuôn tám cạnh, bệ đá, mái chóp thấp, bốn cánh vải chữ X,
bao lương thực và rương. Thiết kế RTS đồng bộ palette công trình hiện tại.
Không nền đất vuông, dùng TerrainVisual có sẵn. Footprint giữ 4×4.
Kích thước khoảng 3,21×2,23×3,48 m, pivot chân. Cánh tĩnh trong bản này.

- LOD0: 800 tam giác, 1544 đỉnh render, 55380 byte.
- LOD1: 484 tam giác, 936 đỉnh render, 34024 byte.
- LOD2: 320 tam giác, 628 đỉnh render, 23184 byte.

Một mesh/material opaque mỗi LOD; không texture, UV, animation/modifier runtime.
LOD xa bỏ khung nhỏ và giảm mặt bao/tháp. Giữ đủ bốn cánh ở mọi LOD.
Nẹp đầu cánh dùng mask màu phe. Shader/material cache chung với nhà dân.
Xây dựng/hư hại, xoay, picking dùng hệ công trình hiện có.

Blender: `mill_prepared.blend`; script `../../tools/build_mill.py`.
Runtime: `de-che/assets/buildings/mill/mill_lod0/1/2.glb`.
Giữ giá, thời gian xây, drop-off food và danh sách nghiên cứu hiện tại.

Đã import lại Blender kiểm tra mask/material/số tam giác. Godot
`MillAssetChecks.tscn` kiểm tra LOD, màu phe, chia sẻ mesh/material, picking,
xây/hư hại, xoay, dân xây hoàn tất, thu hoạch 6 food và nộp cối khi không TC,
cùng reset. Build đạt. Ảnh: `docs/mill-game-preview.png`.

# Trường bắn runtime v1

Chòi gỗ mở với hai mái, hai bia tròn có vòng màu, giá cung, ống tên,
bàn tiếp tế, thùng hàng và rào thấp hai bên sân. Lối giữa/sân trước mở.
Footprint 6×6, model khoảng 5,33×5,03×2,98 m; không nền vuông.

LOD0/1/2: 1016 / 720 / 584 tam giác; 1964 / 1400 / 1148 đỉnh render.
Một mesh/material opaque mỗi LOD, không texture/UV/animation/modifier runtime.
Vòng bia chỉ là mặt màu, không dùng nhiều khối trụ lồng vào nhau.
LOD xa giảm cạnh bia, thanh cung, tên, bỏ biển và thanh rào phụ.
Diềm mái và biển đổi màu phe; dùng cache material với công trình hiện tại.

Blender `archery_range_prepared.blend`; script `../../tools/build_archery_range.py`.
GLB game `de-che/assets/buildings/archery_range/archery_range_lod0/1/2.glb`.
Đã nối StaticVisualCatalog/WorldRenderer và cập nhật glb_path trong dữ liệu.
Giữ nguyên giá xây, thời đại, footprint, unit huấn luyện và nghiên cứu.

Đã export và import lại Blender kiểm tra tam giác/đỉnh/mask/một material.
Ảnh Blender `docs/archery-blender-preview.png`.
Cảnh `ArcheryAssetChecks.tscn` chuẩn bị kiểm tra LOD, màu phe, chọn, xây,
hư hại, xoay và huấn luyện archer. CHƯA chạy Godot import/runtime do hệ thống
duyệt tự động hết hạn mức ở lần kiểm tra trước; không khẳng định gameplay PASS.

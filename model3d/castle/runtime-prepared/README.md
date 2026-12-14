# Lâu đài runtime v1

Thiết kế RTS nguyên bản: tường đá bao sân, bốn tháp góc có lỗ châu mai,
cổng vòm/cửa gỗ, khối nhà chính cao và cờ phe. Giữ palette đá/gỗ/ngói
đồng bộ các công trình hiện tại. Không nền đất vuông, không asset ngoài.

Footprint gameplay 8×8; model 7,46×7,46×7,47 m, pivot chân.
- LOD0: 1308 tam giác, 2598 đỉnh render, 92160 byte GLB.
- LOD1: 1156 tam giác, 2298 đỉnh render, 81648 byte GLB.
- LOD2: 832 tam giác, 1650 đỉnh render, 58968 byte GLB.

Một mesh/material opaque mỗi LOD, không texture/UV/animation/modifier runtime.
LOD xa giảm châu mai, bỏ khe bắn/nẹp/cờ cổng nhỏ; giữ bốn tháp và cờ chính.
Alpha vertex color là mask phe, không transparency. Material cache theo phe
dùng chung với công trình palette, hỗ trợ xây dựng/hư hại/rotation.
Không thay giá, footprint, luật chiến đấu, nghiên cứu hoặc unit sản xuất.
Cửa vòm là chi tiết hình ảnh; collider gameplay vẫn là box công trình hiện tại.

Blender `castle_prepared.blend`; script `../../tools/build_castle.py`.
GLB active `de-che/assets/buildings/castle/castle_lod0/1/2.glb`.
Catalog/renderer/glb_path đã cập nhật. Đã import lại Blender xác nhận
số tam giác/đỉnh, mask, material, kích thước. C# build kiểm tra riêng.

`CastleModelChecks.tscn` chuẩn bị kiểm tra LOD, màu phe, chọn, xây/hư hại,
xoay và sản xuất trebuchet ở Imperial trong fixture, không đổi luật game.
CHƯA chạy Godot import/runtime vì lần duyệt tự động trước bị chặn do hạn mức.
Không khẳng định gameplay PASS. Ảnh Blender `docs/castle-blender-preview.png`.

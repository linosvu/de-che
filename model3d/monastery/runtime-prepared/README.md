# Tu viện runtime v1

Nhà nguyện tường sáng, mái ngói, cửa vòm, tháp chuông mở, chuông kim loại,
biểu tượng thánh giá và sân nhỏ với bệ trang trí. Bệ không sinh relic gameplay.
Một mesh/material opaque mỗi LOD, không texture/UV/animation/modifier runtime.
LOD: 526 / 462 / 330 tam giác; 1042 / 918 / 654 đỉnh render.
Kích thước khoảng 5,22×4,90×4,48 m, trong footprint 6×6, pivot chân.
Không nền đất vuông; cờ vải đổi màu theo phe, mái ngói giữ màu tự nhiên.

Blender `monastery_prepared.blend`; script `../../tools/build_workshop_monastery.py`.
Runtime `de-che/assets/buildings/monastery/monastery_lod0/1/2.glb`.
Catalog/renderer/glb_path đã cập nhật, marker/collider hiển thị theo chiều cao mới.
Giữ nguyên giá, thời đại Castle, sản xuất monk và quy tắc nộp relic.
Đã export/import lại Blender kiểm tra mesh/material/mask, build C# thành công.
`MonasteryAssetChecks.tscn` chuẩn bị kiểm tra LOD, xây, màu phe, picking, sản xuất monk.
CHƯA chạy kiểm tra Godot do lần duyệt tự động trước bị chặn bởi hạn mức sử dụng.
Không khẳng định runtime/gameplay PASS. Ảnh Blender `docs/monastery-blender-preview.png`.

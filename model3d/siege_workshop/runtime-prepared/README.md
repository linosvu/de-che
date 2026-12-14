# Xưởng công thành runtime v1

Nhà xưởng gỗ mở, khung máy bắn đang lắp, bánh xe rời, bàn thợ, búa và gỗ xẻ.
Máy trang trí là phần của mesh công trình, không phải unit, không collider/AI riêng.
Một mesh/material opaque mỗi LOD, không texture/UV/animation/modifier runtime.
LOD: 648 / 576 / 372 tam giác; 1248 / 1128 / 744 đỉnh render.
Kích thước khoảng 4,96×4,88×3,48 m, trong footprint gameplay 6×6, pivot chân.
Không nền đất vuông. Diềm mái/biển đổi màu theo phe.

Blender `siege_workshop_prepared.blend`; script `../../tools/build_workshop_monastery.py`.
Runtime `de-che/assets/buildings/siege_workshop/siege_workshop_lod0/1/2.glb`.
Catalog/renderer và glb_path đã cập nhật; giữ giá, thời đại Castle, unit sản xuất.
Đã export/import lại Blender kiểm tra mesh/material/mask và build C# thành công.
`WorkshopAssetChecks.tscn` chuẩn bị kiểm tra LOD, xây, màu phe, picking, production.
CHƯA chạy kiểm tra Godot do lần duyệt tự động trước bị chặn bởi hạn mức sử dụng.
Không khẳng định runtime/gameplay PASS. Ảnh Blender `docs/siege_workshop-blender-preview.png`.

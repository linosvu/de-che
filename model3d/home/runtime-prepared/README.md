# Nhà chính level 1 — bản nhẹ staging

Giữ nguyên nguồn chi tiết ở `../castle tower 3d model.glb`. Không ghi vào asset Deche.

- Mở `town_center_prepared.blend` để chỉnh hoặc duyệt. LOD0/1/2: **7996 /1996 /596 tam giác**. Các LOD xa và collision guide được ẩn mặc định.
- GLB cùng tên theo LOD; một mesh/surface/material mỗi file. Albedo và normal được bake lại riêng cho từng LOD, kích thước1024/512/256, đã nhúng trong GLB và file Blender.
- `town_center_lodN_team_mask.png` là mask riêng, dữ liệu Non-Color: trắng = màu đội. Khi tích hợp cần shader trộn albedo với màu chủ sở hữu theo mask. GLB tiêu chuẩn vẫn hiển thị màu gốc; chưa có đổi đội tự động trong Godot.
- Cao7,8; rộng khoảng5,30; sâu4,86. Pivot tâm chân, mặt trước Blender-Y / glTF+Z. Phù hợp nằm trong ô8×8, điểm ra quân Z+5 ngoài thân nhà.
- `CollisionProxy_town_center` trong file Blender là guide box8×8×8, không xuất vào visual GLB. Tạo primitive physics shape trong engine theo manifest, không dùng mesh render làm collision.
- Giữ dáng tháp và mái đỏ theo nguồn; không đổi kiến trúc hoặc thêm sân trong lần chuẩn bị này. Cờ/bảng/khiên đã có mask để nhận diện đội.

Xem `../../../docs/art/static-assets-prepared/report.md` và `manifest.json`.

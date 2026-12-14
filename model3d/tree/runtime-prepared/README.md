# Cây thông — bản nhẹ staging

Giữ nguyên nguồn chi tiết ở `../low-poly tree 3d model.glb`. Không ghi vào asset Deche.

- `pine_prepared.blend`: cây gốc, hai biến thể, gốc cây và collision guide. Chỉ cây gốc LOD0 hiện mặc định.
- Cây gốc và mỗi biến thể có ba LOD: **998 /300 /80 tam giác**. File `pine_variant1_lodN.glb` cao/gọn hơn, variant2 thấp/rộng hơn. UV và material chia sẻ với cây gốc theo từng LOD trong file Blender.
- `pine_stump.glb`: gốc cây36 tam giác, một material dùng vertex color, không cần texture riêng.
- Albedo/normal bake lại theo từng LOD, kích thước1024/512/256; nhúng trong GLB và Blender. Có PNG riêng để dùng chung material khi tích hợp các biến thể, tránh nạp trùng texture từ từng GLB.
- Cây gốc cao4,0; hai biến thể cao4,48 và3,52; pivot ở tâm chân, scale object1. LOD2 làm phẳng chân để tránh cảm giác nổi.
- `CollisionProxy_pine` là cylinder guide radius0,4 cao1,0; footprint tài nguyên dự kiến1×1. Không chặn đường theo toàn bộ tán cây.
- LOD80 tam giác chỉ dùng xa; cần chốt ngưỡng chuyển theo pixel và benchmark rừng trong Godot trước khi dùng chính thức.

Xem `../../../docs/art/static-assets-prepared/report.md` và `manifest.json`.

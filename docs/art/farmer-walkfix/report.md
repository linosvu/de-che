# Sửa cẳng tay trái trong walk

Ngày 30/10/2026. Đã sửa trong `model3d/farmer/farmer_v3_prepared.blend` và bake/import lại vào game.

## Phát hiện

Weight của tay trái và phải nằm đúng bên, hierarchy không bị tráo. Nhưng chuyển động cẳng tay trái của walk không khớp hình học/rest pose: khi vung ra sau, bề mặt tay có dấu hiệu khuỷu gập ngược. Phép đo trong mặt phẳng dọc thân, dùng tâm các vùng vertex khuỷu/cổ tay và vị trí vai, cho góc gập ngược tối đa khoảng 15,03°. Đây là phép đo hình học xấp xỉ trên mesh low-poly, không phải góc khớp giải phẫu chính xác.

## Sửa

- Chỉ sửa quaternion của `mixamorig:LeftForeArm` trong `Farmer_v3_walk`.
- Chuyển chuyển động skin của cẳng tay phải sang trái qua phép phản chiếu, bù rest pose và hệ trục parent. Lấy lệch 14 frame, đúng nửa bước của nguồn này (56 khoảng frame chứa hai chu kỳ bước); không lấy nhầm nửa toàn bộ Action là 28 frame.
- Giữ vị trí khuỷu, rig, mesh và weights. Không đổi tốc độ clip hoặc shader. Nguồn v3 gốc vẫn giữ nguyên.
- Sau sửa: góc gập ngược hình học tối đa còn khoảng 0,67°, dưới ngưỡng 1° của phép đo; tay phải giữ nguyên số đo.
- Cập nhật VAT của cả ba LOD cùng manifest/metadata. Ngân sách mesh, số frame, bộ nhớ VAT và tám màu đội không đổi.

## Kiểm chứng

- Đối chiếu toàn bộ dữ liệu F-Curve với backup: chỉ bốn kênh quaternion của LeftForeArm trong walk thay đổi. Idle/run/chop không có thay đổi keyframe/handle/interpolation.
- Đã xem ảnh Blender từ trước, hai bên và nhiều thời điểm walk; xem ảnh runtime Godot ở hai nửa bước.
- `FarmerVisualChecks PASS`: cả bốn clip, vertex–VAT alignment, màu đội, LOD, pivot, pause/stop và fallback.
- Không chạy lại benchmark hoặc core gameplay tests: không thay simulation, shader, vertex budget hay kích thước VAT.

![Walk ở frame 22, hai bên và phía trước](walk-frame22.png)

[Nửa bước còn lại](walk-frame8.png), [số đo trước/sau](correction.json), [đối chiếu phạm vi thay đổi](scope-validation.json).

Backup nguồn: `model3d/farmer/farmer_v3_prepared_before_walkfix.blend`. Backup runtime: `model3d/farmer/runtime-before-walkfix`. Nguồn sau sửa SHA-256: `445aa4e98b47b8faae62e1b6d161f731de5c569a7e6a98c6e8ce806d99cad6f2`.

Blender đang mở bản đã lưu, chọn walk frame8, timeline1–57 để có thể phát kiểm tra trực tiếp. Các phép đo và ảnh tĩnh không thay thế duyệt mọi biến dạng hoặc chuyển tiếp giữa clip khi chơi.

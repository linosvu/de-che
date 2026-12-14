# Sample2 — sửa cấu trúc lần đầu

Nguồn là model sample2 đang mở trong Blender. Bản gốc và clip walk không sửa.
Snapshot ngay trước sửa: sample2-before-fix.blend. Bản mẫu từ lượt phân tích
trước: sample2-original.blend. FBX và ZIP nguồn giữ nguyên.

Kết quả: sample2-repaired.blend, scene Sample2_Structure_Repaired,
mesh Sample2_Body_Repaired. Blender đang mở bản sửa, clip walk frame 1–57.
Rig vẫn 65 xương, action được copy để cô lập scene, không thêm động tác mới.

Trước: 1272 đỉnh, 1411 mặt, 2440 tam giác; 104 cạnh biên, 12 cạnh hơn hai mặt.
Sau: 1271 đỉnh, 1406 mặt, 2518 tam giác; không cạnh biên/cạnh trên hai mặt,
không cạnh/đỉnh rời hoặc mặt diện tích dưới 1e-12.

Đã bỏ 12 mặt thừa quanh vùng eo và đầu, đóng 7 vòng biên, bỏ 12 cạnh còn
rời sau xử lý mặt và một đỉnh không còn dùng. Không gộp đỉnh nào do không có
cặp đạt điều kiện khoảng cách/trọng số. Đã tính lại normal; hướng các mặt
cũ còn lại không cần đảo. Giữ 6 mảnh hình học, không cắt lại cơ thể.
Số tam giác tăng do bổ sung mặt nắp, chưa giảm đa giác.

Đối chiếu với bản gốc:
- Cả 1399 mặt nguồn được giữ lại không đổi UV corner.
- Trọng số của các đỉnh giữ lại không đổi; không đỉnh thiếu trọng số.
- Thử đủ 57 frame walk: vị trí đỉnh sau biến dạng lệch tối đa 2,98e-8 đơn vị
  so với gốc, trong sai số tính toán. Không đổi rig, tỷ lệ hay rest pose.
- Sáu mảnh có thể tích có dấu dương; kiểm tra trực quan nhiều frame.

UV các mặt nắp mới được nội suy từ mép; chưa Smart UV Project hoặc repack,
chưa chứng nhận UV sau vá sẵn sàng để bake/paint texture. Material gốc không
có texture ảnh. Những lớp hình học lồng nhau của quần áo giữ theo thiết kế;
kiểm tra topology này không bảo đảm loại bỏ mọi tự giao nhau trong mọi pose.

Phạm vi hoàn thành: sửa hình học và bảo toàn chuyển động hiện có.
Chưa giảm đa giác/LOD, tách module, thêm màu phe hay cập nhật Godot/game.
Script: repair_sample2.py. Số liệu: repair-report.json.

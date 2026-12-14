# Đánh giá sample2 so với sample1 đã sửa

Phạm vi: phân tích model đang mở qua Blender MCP. Không sửa sample2,
không chạy Smart UV, giảm đa giác, sửa rig hoặc cập nhật game.
Snapshot mẫu đang mở: sample2-original.blend. Pose gốc đã được hoàn nguyên
sau khi tạm chuyển REST để kiểm tra T-pose. Action gắn rig: walk.001,
frame 1–57, 24 fps (khoảng 2,33 giây). Đã xem các frame 1/15/29/43.

Sample2:
- Một mesh, 1272 đỉnh, 1411 polygon, 2440 tam giác sau triangulation.
- 382 mặt tam giác, 1029 mặt tứ giác, không ngon.
- Sáu mảnh liên thông: thân/tay, đầu, quần/chân, hai giày và khóa đai.
- 104 cạnh biên, 12 cạnh có hơn hai mặt; không phát hiện mặt trùng,
  mặt suy biến, cạnh/đỉnh rời trong kiểm tra topology.
- Rig Mixamo 65 xương; Armature modifier trỏ đúng rig; không đỉnh thiếu
  trọng số, tối đa bốn ảnh hưởng, tổng trọng số xấp xỉ một.
- Có UV đã pack trong 0–1, 41 đảo UV; không tam giác UV diện tích bằng 0.
  Tên lớp PackedUVMap không chứng minh đã dùng Smart UV Project.
- Material trắng, không có node ảnh texture trong material hiện tại.

So với sample1 đã sửa:
- Sample1: 884 đỉnh, 1686 tam giác, 20 mảnh, rig 65 xương, không action.
- Sample2 nhiều hơn 44,7% tam giác; đây không phải kết quả benchmark FPS.
- Sample1 đã sạch topology sau sửa; sample2 còn cần xử lý trước khi dùng.
- Sample1 chủ yếu triangulated; sample2 có nhiều quad, thuận lợi hơn khi
  tiếp tục sửa edge flow, đặt seam hoặc xây dựng trang phục/module.
  Nhiều quad không tự đảm bảo biến dạng tốt; cần xem khớp khi gập sâu.
- UV sample1 đã sửa có 73 đảo và nhiều vùng xếp chồng; sample2 có 41 đảo.
  Kiểm tra giao tam giác UV ở dung sai diện tích 1e-8: sample1 2690 cặp,
  sample2 8 cặp. Vùng xếp chồng có thể có chủ đích; số cặp không phải số
  lỗi hay phần trăm coverage. Sample1 gồm UV mặt vá nội suy từ lần sửa.
- Hai rig cùng tên xương và cha/con. Đầu xương nghỉ lệch tối đa khoảng
  0,01994 đơn vị nguồn; không mặc định coi animation là drop-in hoàn hảo.

Đề xuất: chọn sample2 làm nguồn phát triển cho bộ module humanoid lâu dài,
sau khi sửa topology, kiểm tra các vùng gập và chuẩn hóa rig/đường nối.
Giữ sample1 làm đối chứng nhẹ và dự phòng. Nếu cần dùng ngay một mesh đã
sửa sạch và nhẹ hơn thì sample1 hiện thuận lợi hơn. Chưa chốt ngân sách LOD,
chưa chứng nhận sample2 sẵn sàng cho game hoặc bộ module.

Audit số liệu: audit-sample2.json, comparison.json, uv-overlap-check.json.
File uv-layout.png nằm sẵn trong thư mục sample2, đã xem cùng UV thật trong mesh.

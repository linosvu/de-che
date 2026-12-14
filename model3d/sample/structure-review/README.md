# Sample — kiểm tra và sửa cấu trúc

Phạm vi: kiểm tra model sample đang mở qua Blender MCP, sửa hình học và
lưu bản sửa riêng; chưa giảm đa giác, thêm animation, tách module hoặc cập nhật game.

Nguồn trong thư mục sample là FBX tripo_convert_188f7539-36c9-410d-8d7f-68155522eb89.fbx.
Trạng thái Blender lúc nhận: chưa lưu .blend, scene Scene, một mesh, một rig
Mixamo 65 xương, camera và light. Mesh T-pose cao khoảng 1 đơn vị Blender,
886 đỉnh / 1575 tam giác; một material trắng, có UVMap nhưng không texture ảnh
trong shader; chưa có action. Toàn bộ đỉnh có trọng số, tối đa bốn ảnh hưởng,
tổng trọng số xấp xỉ 1. Có 20 mảnh liên thông trong cùng mesh; chưa phải
20 object/module có giao diện nối chuẩn để lắp ráp.

Bản gốc trước sửa: sample-original.blend. FBX/ZIP gốc giữ nguyên.
Bản sửa: sample-repaired.blend, scene Sample_Structure_Repaired.
Blender được để mở bản sửa ở T-pose. Script sửa: repair_sample.py.

Sửa hình học:
- Gộp hai đỉnh gần trùng ở ngưỡng 0,0005 đơn vị, chỉ khi trọng số tương thích.
- Bỏ năm mặt thừa tại vùng cạnh nhiều hơn hai mặt, chủ yếu quanh đầu.
- Đóng 26 vòng biên của các mảnh bằng mặt nắp, giữ nguyên các mảnh rời.
  175 cạnh biên ban đầu không có nghĩa là 175 lỗ; một số là mép hở của
  mảnh áo, tay, giày và phụ kiện.
- Dọn hai cạnh không còn mặt sau xử lý; tính lại normal, một mặt cũ đổi hướng.
- Không decimate, không thay tỷ lệ/pivot, không sửa tên xương hoặc dựng rig mới.
- Giữ UV cũ; UV mặt mới nội suy từ mép. Cần unwrap lại các nắp nếu sau này
  thêm texture chi tiết; hiện material nguồn không có ảnh.

Sau sửa: 884 đỉnh / 1596 mặt / 1686 tam giác. Số tam giác tăng do vá kín.
Kiểm tra: 0 cạnh biên, 0 cạnh trên hai mặt, 0 cạnh/đỉnh rời,
0 mặt diện tích dưới 1e-12; 20 mảnh có thể tích có dấu dương.
Đây là kiểm tra topology, không khẳng định không còn mọi tự giao nhau giữa
các lớp quần áo; các phần lồng nhau tại khớp vẫn được giữ theo thiết kế nguồn.

Rig: vẫn 65 xương, một Armature modifier trỏ đúng rig đã copy, không đỉnh
thiếu trọng số. Thử xoay tạm cẳng tay 55°, cẳng chân 35°, cánh tay 20°:
359 đỉnh chuyển động, kết quả hữu hạn; đã hoàn nguyên pose sau thử.
Đây là smoke check biến dạng, chưa phải nghiệm thu animation hoặc skinning
trong toàn bộ biên độ hoạt động.

Chưa xác nhận sẵn sàng làm bộ module hoặc đưa vào game. Các việc đó chờ
quyết định tiếp theo của người dùng. Chưa chạy Godot vì không đổi game.
Chi tiết máy đọc: repair-report.json, audit-before.json.
Ảnh sau sửa: sample-repaired-preview.png.

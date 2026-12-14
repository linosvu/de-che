# Dân quân — model người dùng, tối ưu v2

Nguồn được lấy trực tiếp từ mesh đang mở trong Blender qua MCP.
Giữ dáng người, áo, giày, khiên và kiếm của model này, không dựng lại model v1.

Nguồn: 564 đỉnh, 688 mặt, 1085 tam giác; 44 cạnh hở và 6 cạnh có hơn
hai mặt chung; không UV, vertex color, rig hay modifier. Material nguồn
không có ảnh texture kết nối. Chiều cao nguồn khoảng 1 m.

Đã lưu source-original.blend trước khi sửa. Bản sửa source-repaired.blend
gộp đỉnh gần trùng ở ngưỡng 0,0016 m nguồn, bỏ ba mặt thừa ở vùng nối lỗi,
đóng tám lỗ và tính lại hướng mặt. Bản sửa có 0 cạnh hở/non-manifold.
Đây là kiểm tra topology; không phải chứng minh toán học không tự giao nhau.

Sau đó chia phần tay/chân, đóng mặt tại đường chia để animation GPU không
phơi lỗ, bỏ mảnh mặt không có thể tích, giảm đa giác từng phần, giữ nếp gấp
bằng normal tách ở góc 45 độ. Chuẩn hóa chiều cao 1,77 m, chân ở z=0
trong Blender cho cả ba LOD. Bổ sung palette vải/da/gỗ/sắt và mask màu phe.

- LOD0: 732 tam giác, 1065 đỉnh render, 61260 byte GLB; giảm 32,5% tam giác so với nguồn.
- LOD1: 418 tam giác, 637 đỉnh render, 37112 byte; giảm 61,5%.
- LOD2: 214 tam giác, 355 đỉnh render, 21224 byte; giảm 80,3%.

Mỗi LOD một mesh/material opaque, không texture hoặc skeleton runtime.
Mesh authoring sau tối ưu đều có 0 cạnh hở/non-manifold.
UV2 giữ ID 0 thân, 1/2 chân, 3 tay khiên, 4 tay kiếm và mask phe.
Chuyển động cứng theo phần đứng/đi/chém; chưa phải rig mềm ở khuỷu/gối.
Đã chỉnh pivot trong militia_vertex.gdshaderinc cho model mới.

File chính: militiaman_optimized.blend. Script: ../../tools/optimize_militiaman_v2.py.
Có thể dựng lại từ source-repaired.blend trong phiên Blender chưa chứa scene kết quả.
Asset active trong game: de-che/assets/units/militiaman/militiaman_lod0/1/2.glb.
Model v1 lưu ở ../runtime-prepared và GLB game cũ lưu trong game-before-v2.

Kiểm tra hoàn tất:
- Nhập lại GLB trong Blender: đúng tam giác, đỉnh, một material, UV2,
  màu, đủ năm ID phần, 0 tam giác suy biến, chân 0 và chiều cao 1,77 m.
- Godot import thành công, không lỗi shader/parse trong log import.
- MilitiaVisualChecks: PASS. Kiểm tra cả ba LOD, màu phe, shadow tags,
  grounding, di chuyển/dừng, pause, chọn, reset và fallback unit khác.
  Lệnh attack thực tế đưa activity đến GPU và gây mất HP cho mục tiêu.
- Hash GLB đang chạy khớp file đã xuất từ Blender.

Ảnh: docs/militia-v2-blender-poses.png (đứng/đi/chém),
docs/militia-v2-game-preview.png. Log: docs/militia-v2-import.log,
docs/militia-v2-check.log. Chỉ số kinh tế, sức mạnh và luật gameplay giữ nguyên.

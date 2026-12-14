# Dân quân — khôi phục hình dáng gốc v4

Làm lại từ `../user-rework-v2/source-original.blend` theo yêu cầu người dùng
sau khi bản giảm đa giác v2/v3 chưa đạt kỳ vọng. Không lấy mesh 732 tam giác
làm nguồn. Scene gốc được mở lại trong Blender và giữ nguyên.

Nguồn: 564 đỉnh / 1085 tam giác / 44 cạnh hở / 6 cạnh nối hơn hai mặt.
Sửa đỉnh gần trùng ở ngưỡng 0,0016 m nguồn, bỏ ba mặt thừa tại cạnh nối lỗi,
vá lỗ, tính lại hướng mặt. Thân giữ liền, không cắt qua áo và khớp.
LOD0 không dùng phép collapse/decimate. LOD xa chỉ dissolve mặt gần phẳng
ở ngưỡng 8 và 18 độ; giữ kiếm/khiên. Đây là bản ưu tiên hình dáng, không
phải bản giảm đa giác mạnh nhất.

LOD0/1/2: 1100 / 1058 / 956 tam giác. Bản authoring có 0 cạnh hở và
0 cạnh non-manifold ở cả ba LOD. Số tam giác gần tăng nhẹ để đóng lỗ.
Normal mượt, tách tại nếp góc 55 độ; một material palette cho mỗi LOD.
Chiều cao 1,77 m, pivot chân. Màu phe ở áo và mặt khiên.

Đối chiếu 564 đỉnh nguồn đã chuẩn hóa với bề mặt LOD0:
- Sai lệch lớn nhất 0,001819 m.
- Sai lệch trung bình 0,0000103 m.
Phép đo này xác nhận vị trí đỉnh nguồn sát bản sửa, không chứng minh mọi
tự giao nhau hoặc mọi vấn đề thẩm mỹ đã được loại bỏ.

File trung tính: `militiaman_optimized.blend`.
File có rig/animation: `animated/militiaman_animated.blend`.
Animation idle/walk/run chuyển từ Dân; attack dựng riêng với kiếm/khiên.
Đã gắn trọng số khung xương vào thân liền và chỉnh khớp theo cơ thể model.
GPU VAT dùng chung theo LOD/phe, không có skeleton/node riêng mỗi quân.
Ba texture VAT tổng khoảng 7,5 MiB chưa nén; lớn hơn bản cắt giảm trước.
Luật tốc độ/sát thương/chi phí unit không thay đổi. Move dùng đi, attack-move
hoặc truy đuổi có lệnh attack dùng chạy. Clip đánh dài 2 giây, khởi động
theo thời điểm vào trạng thái attack; không thay lịch gây sát thương của core.

Đã kiểm tra:
- Model gốc, model trung tính và pose animation trong Blender.
- GLB nhập lại: một mesh/material, giữ chiều cao và dữ liệu VAT; không có
  tam giác diện tích bằng 0 trong mesh Blender nhập lại.
- Godot import: không lỗi shader/parse trong log.
- `MilitiaVisualChecks.tscn`: PASS. VAT rest khớp vertex, đủ bốn clip,
  màu phe, đi/dừng/chạy, attack đến GPU và gây giảm HP, LOD đúng mesh/VAT,
  pause, picking, reset, Dân làng và fallback unit khác.
- `dotnet build`: 0 warning, 0 error.
- Showcase bốn clip ghi 72 frame để kiểm tra trực quan.

Asset đang dùng: `de-che/assets/units/militiaman`.
Bản trước khi thay lưu trong `game-before-v4`; bản Blender đang mở trước
khi làm lại lưu `session-before-v4.blend`; nguồn gốc chưa sửa vẫn giữ ở v2.
Script: `model3d/tools/prepare_militia_faithful_v4.py`,
`model3d/tools/animate_militiaman_v4.py`.

Ảnh: `docs/militia-v4-blender-preview.png`,
`docs/militia-v4-animation-frames/frame017.png`.
Log: `docs/militia-v4-import.log`, `docs/militia-v4-check.log`,
`docs/militia-v4-bake.log`, `docs/militia-v4-showcase.log`.

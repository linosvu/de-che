# Farmer v3 — bản chuẩn bị trong Blender

Ngày 30/10/2026. Đầu ra: `model3d/farmer/farmer_v3_prepared.blend`.
Blender đang mở bản này, idle frame 1, đã lưu. Không xuất asset hoặc chỉnh mã Deche.

## Đã làm

- Giữ nguyên `farmer_v3.blend`; SHA-256 trước/sau: `E76951C4561F1955F3754FCF6FE0D63E56035FDD9B6710E99EC646CFC56CBD25`.
- Chuẩn hóa mesh và rig về chiều cao rest 1,75; object scale 1. Giữ 65 xương, bốn Action riêng, không xóa rig.
- Nhúng texture albedo 1024×1024 đang dùng. LOD0 giữ texture gốc; material metallic 0, roughness 0,88, backface culling bật.
- Loại offset/chuyển động ngang Hips trong từng clip theo hệ trục rest bone. Giữ chuyển động dọc và bù lún nền.
- Làm khớp tư thế đầu/cuối các clip; riêng run ban đầu lệch tối đa khoảng 0,2375 m tại vertex. Trộn quaternion về tư thế đầu trong sáu khoảng frame cuối, giữ thời lượng 1,25 giây.
- Tạo LOD0/1/2 tương ứng 1084/346/204 tam giác, 544/175/104 vertex tác giả; cả ba cao 1,75 ở rest pose.
- Thêm Col và TeamMask trên miền CORNER cho cả ba LOD. Palette được phân vùng theo rest-space, là màu xấp xỉ texture, không phải bake texture chính xác. Mask gồm vạt trước/sau và vùng vai.
- Ảnh đầu phát hiện UV texture bị kéo méo sau decimate ở LOD1/2. Đã đổi hai mức này sang material màu vertex và render lại. LOD0 vẫn dùng texture.

## Kiểm chứng

Kiểm tra toàn bộ 616 frame (idle 369, walk 57, run 31, chop 159) trên ba LOD, tổng 1848 lần đánh giá mesh:

- Ba mesh kín: không cạnh non-manifold; không vertex thiếu weight.
- Không tọa độ không hữu hạn; Hips không thay đổi vị trí ngang trong mỗi clip.
- Chân thấp nhất sau bù lún: khoảng -8,5e-8 m, thuộc sai số tính toán.
- Chênh vị trí vertex đầu/cuối clip: 0 hoặc khoảng 6e-8 m. Đây là kiểm tra khớp vị trí, không bảo đảm vận tốc ở điểm nối liên tục.
- Xem ảnh Blender trước/sau/góc chéo, sáu thời điểm run và render EEVEE của bốn động tác cùng ba LOD. Không thấy rách mesh hoặc vertex văng rõ rệt ở các ảnh đã xem.

[Số liệu kiểm tra](validation.json).

## Ảnh thực tế

Từ trái qua phải: idle, walk, run, chop. Đây là ảnh Blender, chưa phải ảnh trong Godot.

![Bốn động tác](animations.png)

Từ trái qua phải: LOD0, LOD1, LOD2. LOD xa giảm chi tiết mặt/tay rõ khi phóng lớn; cần duyệt ở ngưỡng pixel thật trong game trước khi chốt.

![Ba LOD](lods.png)

## Giới hạn và bước tiếp theo

- Chưa bake VAT, chưa xuất GLB, chưa nối animation idle mới hoặc albedo vào shader hiện tại. UV0 vẫn giữ UV texture; chưa đổi sang hợp đồng chọn công cụ của Deche.
- Mask và palette mới là dữ liệu nguồn; chưa kiểm chứng đổi màu đội trong engine hoặc chuyển màu giữa các LOD.
- Chưa thêm cuốc/rìu, carry, death, build/attack riêng. Chop hiện là động tác tay không.
- Bù lún nền không phải foot IK, chưa bảo đảm hết trượt chân hoặc giữ nguyên thời gian bay của run. Đoạn cuối run đã được chỉnh để khép vòng; cần duyệt playback và tốc độ gameplay khi bake.
- Chưa kiểm tra mọi mặt tự giao, chuyển tiếp giữa các clip, hay benchmark 5000 dân. LOD1/2 dùng giảm lưới tự động, vẫn cần duyệt ở camera Deche.

Trạng thái: bản nguồn Blender đã chuẩn bị và có ảnh kiểm tra; đủ để bước sang thử chuyển đổi VAT trong staging sau khi duyệt mỹ thuật.

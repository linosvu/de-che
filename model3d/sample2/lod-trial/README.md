# Sample2 — thử ba LOD, chưa đưa vào game chính

Nguồn giữ nguyên: ../foot-fix/sample2-feet-corrected.blend (2518 tam giác).
File mới: sample2-three-lods.blend, scene Sample2_LOD_Trial.
Script tái tạo: ../build_sample2_lods.py.

LOD0: 1396 tam giác, 710 đỉnh authoring, 1467 đỉnh render, 176236 byte GLB.
LOD1: 588 tam giác, 304 đỉnh authoring, 777 đỉnh render, 135356 byte GLB.
LOD2: 290 tam giác, 155 đỉnh authoring, 511 đỉnh render, 119740 byte GLB.
Giảm tam giác khoảng 44,6% / 76,6% / 88,5% so với nguồn.
Mỗi mức một mesh/surface/material, rig gốc 65 xương và clip đi native.
Chưa VAT, chưa giảm số xương hoặc benchmark nhiều quân.

Đã giảm trên bản sao, loại các triangle flap nhỏ ở mặt nắp vùng đầu/áo
phát sinh khi triangulate/decimate; bỏ mảnh không có đủ mặt tạo thể tích.
Không cắt lại cơ thể. Tính lại normals sau giảm thay vì giữ split normals
nguồn đã không còn khớp topology; giữ nếp ở góc 55 độ.
Mỗi LOD có bản copy action riêng bù root theo chiều đứng để chân không
lơ lửng khi đường đế giày thay đổi. Không đổi clip gốc hoặc tốc độ unit.

Blender: cả ba mức có 0 boundary edge, 0 cạnh trên hai mặt, 0 vertex
non-manifold, 0 mặt suy biến; trọng số chuẩn hóa tối đa bốn ảnh hưởng.
Kiểm tra 225 thời điểm/mức: giãn cạnh giày tối đa 1,153 / 1,128 / 1,075;
ground khoảng 0,0005 đơn vị nguồn, không tái xuất hiện lỗi weight chân.
Sai lệch từ đỉnh nguồn đến bề mặt LOD mới đo ở rest pose:
P95 khoảng 0,00332 / 0,01014 / 0,01675 đơn vị nguồn; max 0,0232 / 0,0255 /
0,0284. Đây không phải đo silhouette ở mọi góc hoặc chứng nhận thẩm mỹ.
LOD xa mất chi tiết rõ khi nhìn cận; chỉ sử dụng ở khoảng cách phù hợp.

Godot import thành công. SAMPLE2_LOD_CHECK PASS qua 57 frame mỗi LOD,
tính vị trí skinning từ bind matrices của Skin và bone poses:
min ground lần lượt -0,000285 / -0,001006 / -0,000803 m ở chiều cao thử 1,75m,
giãn cạnh chân tối đa 1,151 / 1,126 / 1,073. Hiển thị so sánh đã xem ảnh.

Cảnh riêng: de-che/scenes/benchmark/sample2_lod_trial/Sample2LODTrial.tscn.
Từ trái: Dân hiện tại (VAT), sample2 gốc đã sửa chân, LOD0, LOD1, LOD2.
Phím 1 gần, 2 RTS, Tab chọn sample, 3 cận chân mẫu đang chọn, Space pause.
Scene này hiển thị các mức đồng thời, chưa tích hợp chuyển LOD tự động
hoặc thay quân trong renderer chính. Vẫn material trắng, chưa repack UV.

Đã đối chiếu SHA256 với ../game-trial/production-before.json: asset Dân,
Dân quân, renderer, catalog, unit definition và project.godot không đổi.
Log: docs/sample2-lods-import.log, docs/sample2-lods-check.log.
Ảnh: docs/sample2-lods-close.png, docs/sample2-lods-rts.png và
docs/sample2-feet-fixed-7-lod0/1/2.png.

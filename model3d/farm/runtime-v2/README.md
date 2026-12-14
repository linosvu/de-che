# Ruộng v2 — rau mềm, dùng nền terrain, xây dựng theo giai đoạn

Thay dải rau nhọn bằng 24 cụm rau thấp, tán tám cạnh làm mượt ở LOD gần.
Palette xanh dịu hơn, vị trí/kích thước cụm có biến thiên nhỏ ổn định.
Không có tấm nền chữ nhật, viền hoặc đáy. Ruộng hoàn tất chỉ hiện rau trên lớp
đất/giáp ranh sẵn có của TerrainVisual; không thêm mặt đất phủ khác màu.

Luống đất mép lệch nhẹ chỉ hiện trong quá trình xây. Vertex alpha mã hóa:
0 = lớp luống xây dựng; 1 = cây rau. Shader luôn opaque, không alpha blending.

Hiệu ứng xây: luống lần lượt xuất hiện, một vệt sáng nhẹ quét trên đất,
sau khoảng nửa tiến độ cây con xuất hiện và tăng chiều cao đến hoàn tất.
Cuối tiến độ, lớp luống tạm biến mất để dùng trực tiếp nền terrain.
Không particle, không animation player hoặc node riêng cho từng cây.

Mesh/material được chia sẻ; trạng thái xây/hư hại là instance uniform.
232 / 96 / 48 tam giác và 260 / 112 / 56 đỉnh render cho ba LOD.
LOD gần khoảng 11 KB GLB; ít đỉnh render hơn bản v1 (604 đỉnh).
LOD xa vẫn tắt bóng. Footprint gameplay giữ 6×6.

Vì giữa các luống là khoảng trống thật, picking có fallback vào footprint
để người chơi vẫn chọn/ra lệnh thu hoạch khi bấm đường đất giữa ruộng.

`farm_v2.blend` và `build_farm_v2.py` là nguồn dựng. Bản v1 được giữ nguyên.
Runtime dùng đường dẫn GLB cũ trong `de-che/assets/buildings/farm`.

Đã kiểm tra trên terrain thật: các LOD, mask, xây/hư hại, chọn cây/đường giữa,
thu hoạch/nộp thức ăn, reset và 100–300 ruộng. Ảnh Godot:
`docs/farm-v2-game-preview.png` và `docs/farm-v2-construction.png`.

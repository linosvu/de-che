# Ruộng rau tối giản — runtime v1

Đây là bản v1 lưu lại. Game đang dùng bản `../runtime-v2`, bỏ nền chữ nhật
và có hiệu ứng xây dựng theo luống/cây con.

Bốn dải rau, nền đất mỏng và khoảng đường đi ở giữa. Không nhà kính, nhà phụ,
bồn nước, hàng rào, giỏ hay chi tiết trang trí. Hình học cây là dải liên tục,
không có object/collider riêng cho từng cây/lá.

- Footprint gameplay 6×6; nền model 5,8×5,8 m, cao tối đa 0,40 m.
- Pivot tâm chân; các bề mặt đặt cao hơn terrain vài cm để tránh z-fighting.
- LOD0: 234 tam giác, 604 đỉnh render, 21904 byte.
- LOD1: 82 tam giác, 212 đỉnh render, 8464 byte.
- LOD2: 18 tam giác, 36 đỉnh render, 2440 byte.
- Một mesh, một primitive và một material opaque/LOD; không texture/UV/animation.
- Vertex RGB chứa màu đất/rau; alpha luôn 1. Không có bề mặt trong suốt.
- Lược đáy và mặt bị đất che; đây không phải collider hình học.

`farm_prepared.blend` chứa riêng scene ruộng. Script `../../tools/build_farm.py`
giữ mọi scene/file nguồn có sẵn. Manifest ghi kết quả xuất và import lại Blender.

Trong game, `StaticVisualCatalog` nạp chung các mesh và một ShaderMaterial.
`WorldRenderer` chọn LOD theo độ rộng chiếu lên màn hình của footprint (180/70 pixel,
có hysteresis), không theo chiều cao rau. Tắt bóng ở LOD xa; material chỉ một pass.
Xây dựng/hư hại dùng instance uniform, không nhân bản material cho mỗi ô ruộng.
Collider/navigation vẫn dùng box gameplay hiện có. Ruộng cung cấp thức ăn liên tục.

Các công trình vẫn có node tương tác/HP riêng như renderer hiện tại; chưa chuyển
ruộng sang MultiMesh. Không tạo node cho từng cây rau.

Kiểm tra `FarmAssetChecks.tscn`: asset, LOD, bóng, xoay, xây/hư hại, mouse-ray chọn,
lệnh thu hoạch thực, nộp thức ăn và reset. `FarmCrowdChecks.tscn`: 100/300 ô,
chia sẻ mesh/material và reset. Cảnh 300 ô góc nhìn toàn cảnh dùng 299 ô LOD2,
1 ô LOD1 trong lần kiểm tra. p95 frame khoảng 8,4 ms ở giới hạn 120 FPS trên máy này;
đây là smoke check có giới hạn FPS, không phải mức tăng hiệu năng so với bản cũ.

Ảnh: `docs/farm-game-preview.png`, `docs/farm-crowd-300.png`.

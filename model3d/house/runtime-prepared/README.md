# Nhà dân runtime

Đây là bản v1 lưu lại để đối chiếu. Bộ đang dùng trong game là `../runtime-optimized`.

Nguồn được giữ nguyên tại `../house.blend`. `before_house.blend` là snapshot trước khi chuẩn bị;
`house_prepared.blend` chỉ chứa scene và dependency của nhà đã chuẩn bị.

- Ba GLB: 780 / 439 / 204 tam giác; 1528 / 739 / 341 đỉnh render.
- Một mesh và một material opaque mỗi LOD; không texture, UV hoặc animation.
- RGB vertex color chứa màu tường, gỗ, đá và mái. Alpha là mask màu phe, không phải độ trong suốt.
- Kích thước LOD0 Blender: 3,80 × 2,81 × 2,73 m; pivot tâm chân, nằm trong footprint gameplay 4 × 4.
- Không còn mặt diện tích 0, cạnh nối hơn hai mặt hoặc cạnh manifold có winding không nhất quán.
  Giữ các cạnh hở của tấm mái/đáy/kiến trúc; đây không phải mesh kín dành cho physics.
- Collider và navigation tiếp tục dùng box gameplay, độc lập hình học chi tiết.
- Bản xuất đã được import lại Blender để xác nhận số tam giác và bảo toàn mask ở mọi LOD.

Trong game, `StaticVisualCatalog` nạp một lần ba mesh và cache material theo phe, dùng chung
qua các LOD. `WorldRenderer` chọn LOD theo chiều cao chiếu lên màn hình (100 / 35 pixel,
có hysteresis); giữ hiệu ứng xây dựng, hư hại, màu phe và pass hiển thị dân bị che.
Nhà dùng MeshInstance theo công trình để giữ tương thích với chọn/xây/HP hiện tại.
Chưa chuyển công trình sang MultiMesh hoặc khẳng định hiệu năng ở quy mô hàng nghìn nhà.

Kiểm tra: `HouseAssetChecks.tscn` chạy renderer thật, LOD gần/vừa/xa, mask, chia sẻ material,
đổi phe, xoay nhà, trạng thái xây/hư hại, mesh ray picking, lệnh dân xây hoàn tất và reset trận.
Ảnh `docs/house-game-preview.png` chụp trong Godot với ambient giống Playground.

Script chuẩn bị: `../../tools/prepare_house.py`; để tạo phiên bản mới hãy đổi tên scene/output,
không ghi đè bản đã chuẩn bị. Manifest ghi số liệu chính xác của bộ GLB hiện tại.

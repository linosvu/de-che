# Doanh trại — biến thể từ nhà dân tối ưu

Bản v1 lưu để đối chiếu; bộ runtime đang dùng là `../runtime-v2`.

Nguồn nhà dân được giữ nguyên. Bản riêng: `barracks_prepared.blend`.
Script dựng: `../../tools/build_barracks.py`.

Nhà được phóng đều 1,25 lần, rộng 4,75 m, cao khoảng 3,42 m trong footprint 6×6 của doanh trại.
Giá vũ khí ở phía trước, bên trái cửa: giáo cán gỗ đầu thép, kiếm có chuôi/chắn tay và khiên
có viền kim loại. Mái và mặt khiên dùng mask đổi màu theo phe.

- LOD0: 823 tam giác / 998 đỉnh render.
- LOD1: 490 tam giác / 717 đỉnh render.
- LOD2: 242 tam giác / 464 đỉnh render.

Mỗi LOD có một mesh, một primitive/material opaque; không texture/UV/animation.
Vũ khí được gộp vào mesh, không thêm node, collider hay material riêng trong game.
Các món giáo, kiếm và khiên vẫn hiện diện ở cả ba LOD; LOD xa lược chi tiết trang trí.
Alpha vertex color là mask màu phe, không phải độ trong suốt.

Đã kiểm tra số tam giác, mask khi import lại Blender và topology. Các phần tấm hở của nhà
được giữ nguyên; gameplay dùng collider box đơn giản và điểm xuất quân ngoài footprint.
Renderer dùng chung shader/material theo phe với nhà dân, giữ xây dựng/hư hại/xoay/LOD.

Scene kiểm tra: `res://scenes/benchmark/BarracksAssetChecks.tscn`.
Ảnh Godot: `docs/barracks-game-preview.png`.

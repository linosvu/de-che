# Nhà dân tối ưu v2 — bộ runtime đang dùng

Nguồn `../house.blend` và bộ v1 `../runtime-prepared` được giữ nguyên.
Bản Blender mới: `house_optimized.blend`; script: `../../tools/optimize_house.py`.

Đã giảm biến thiên màu mặt dư thừa gây tách đỉnh, dùng lại năm màu kiến trúc,
giảm hình học offline và giữ mask màu mái theo phe. Không có modifier runtime.

- LOD0: 780 → 607 tam giác; 1528 → 582 đỉnh render; 54804 → 23460 byte GLB.
- LOD1: 439 → 310 tam giác; 739 → 363 đỉnh render; 27508 → 14688 byte GLB.
- LOD2: 204 → 110 tam giác; 341 → 206 đỉnh render; 13380 → 8464 byte GLB.

Normal của mặt mái được chuẩn hóa theo mặt phẳng để tránh ánh sáng phồng trên mái
sau khi collapse. Giữ thêm một số đỉnh tại ranh giới normal để giữ dáng khối.

Mỗi GLB vẫn có một mesh, một surface/material opaque, không texture/UV/animation.
RGB vertex color chứa palette; alpha chứa mask màu phe, không phải transparency.
Pivot chân và footprint 4×4 được giữ; LOD xa lược chi tiết nhỏ và có sai khác hình học.
Không tạo thêm material, collider hoặc draw call. Cơ chế công trình trong renderer giữ nguyên.

Đã kiểm tra topology, import lại Blender và bảo toàn mask cả ba LOD. Manifest chứa số liệu.
Kiểm tra Godot: `HouseAssetChecks.tscn` xác nhận ngân sách tam giác/đỉnh render, màu phe,
LOD, chọn nhà, xoay, xây dựng, hư hại và reset. Ảnh game mới: `docs/house-v2-game-preview.png`.

Số liệu là giảm hình học/dung lượng asset; chưa phải phần trăm tăng FPS. Chi phí draw call,
bóng đổ, simulation và navigation còn phụ thuộc cảnh chơi và số lượng công trình.

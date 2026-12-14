# Lò rèn ngoài trời v1

Lò đá mở, ống khói, than hồng, đe có mũi nhọn, búa, ống bễ, bể tôi,
phôi kim loại và giá kìm/tạp dề. Không nhà, mái che, nền đất vuông.
Hòa nền bằng TerrainVisual hiện có. Footprint gameplay giữ 6×6.
Kích thước model khoảng 4,30×4,14×3,01 m, pivot chân ở mặt đất.

Một mesh/material opaque cho mỗi LOD; không texture, UV, animation,
particle, đèn hay collider riêng cho dụng cụ. Mọi chi tiết gộp vào mesh.
Alpha vertex color: 0 vật liệu thường, .5 than hồng, 1 màu phe.
Shader phát sáng nhẹ trên than khi gần hoàn tất xây; giảm sáng khi hư hại.
Không ảnh hưởng palette thép/đá. Material cache theo phe, dùng chung qua LOD.

- LOD0: 656 tam giác, 1304 đỉnh render, 46864 byte.
- LOD1: 476 tam giác, 944 đỉnh render, 34260 byte.
- LOD2: 368 tam giác, 728 đỉnh render, 26696 byte.

Bản Blender `blacksmith_outdoor.blend`; script `../../tools/build_blacksmith.py`.
GLB game: `de-che/assets/buildings/blacksmith/blacksmith_lod0/1/2.glb`.
Giữ thời đại Feudal, giá xây, nghiên cứu và các quy tắc gameplay hiện tại.

Đã import lại Blender kiểm tra mask/mesh/material. `BlacksmithAssetChecks.tscn`
kiểm tra renderer, LOD, màu phe, than hồng, xây/hư hại, xoay, picking, reset,
lệnh dân xây và hoàn tất nghiên cứu fletching. Fixture chỉ đặt thời đại
Feudal cho cảnh kiểm tra, không thay luật game. Build đạt.
Ảnh thực tế: `docs/blacksmith-game-preview.png`.

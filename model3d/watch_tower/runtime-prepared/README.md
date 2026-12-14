# Tháp canh runtime v1

Thân đá thuôn, chòi quan sát gỗ với lan can, mái chóp, cửa/khe bắn và cờ phe.
Thiết kế nguyên bản đồng bộ palette công trình hiện tại, không nền vuông.
Footprint 2×2, model rộng/sâu 1,96 m, cao 5,53 m, pivot chân.

LOD0/1/2: 258 / 234 / 186 tam giác; 520 / 472 / 376 đỉnh render.
Một mesh/material opaque mỗi LOD, không texture/UV/animation/modifier runtime.
Cờ và huy hiệu đổi màu theo phe. Giữ nguyên damage, range, giá, thời đại,
footprint và luật tự động bắn unit của simulation.

Blender `watch_tower_prepared.blend`; script `../../tools/build_tower_market.py`.
Runtime `de-che/assets/buildings/watch_tower/watch_tower_lod0/1/2.glb`.
Đã import lại Blender kiểm tra mask/material/số tam giác; cảnh Godot
`TowerMarketAssetChecks.tscn` kiểm tra LOD, màu phe, chọn, xoay, xây/hư hại,
lệnh dân xây, bắn unit đối phương và reset. Build đạt.
Ảnh `docs/tower-market-game-preview.png`.

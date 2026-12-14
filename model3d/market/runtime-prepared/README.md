# Chợ runtime v1

Hai dãy quầy mái vải sọc, lối đi giữa, rau quả, vải gấp, thùng và bao hàng,
biển giao thương phía sau. Không nền vuông; dùng TerrainVisual sẵn có.
Footprint 6×6, model khoảng 5,20×4,54×2,88 m, pivot chân.

LOD0/1/2: 812 / 672 / 436 tam giác; 1560 / 1312 / 856 đỉnh render.
Một mesh/material opaque mỗi LOD, không texture/UV/animation/modifier runtime.
LOD xa giảm sọc mái, hàng hóa, bỏ biển/quầy chân và chi tiết thùng.
Mái vải sọc đổi màu theo phe, giữ màu gỗ và thực phẩm tự nhiên.
Giữ nguyên giá, footprint, thời đại và quy tắc mua bán của TradeSystem.

Blender `market_prepared.blend`; script `../../tools/build_tower_market.py`.
Runtime `de-che/assets/buildings/market/market_lod0/1/2.glb`.
Đã import lại Blender kiểm tra mask/material/số tam giác. Cảnh Godot
`TowerMarketAssetChecks.tscn` kiểm tra LOD, màu phe, chọn, xoay, xây/hư hại,
lệnh dân xây, bán 100 wood nhận 20 gold, mua 100 food trả 80 gold và reset.
Build đạt. Ảnh `docs/tower-market-game-preview.png`.

# Trại mỏ runtime v1

Thiết kế RTS đồng bộ với Trại gỗ: chòi khung gỗ, hai mái đơn, xe quặng,
bàn phân loại, đống đá/vàng, cuốc chim bắt chéo và xẻng. Không hang mỏ giả
hay nền vuông, dùng lớp đất giáp ranh terrain sẵn có. Không asset ngoài.

Footprint gameplay 4×4; model khoảng 3,45×3,26×2,55 m; pivot chân.
Diềm mái đổi màu theo phe; quặng/gỗ/kim loại giữ màu tự nhiên.

- LOD0: 606 tam giác, 1242 đỉnh render, 44572 byte.
- LOD1: 516 tam giác, 1070 đỉnh render, 38528 byte.
- LOD2: 374 tam giác, 796 đỉnh render, 28900 byte.

Một mesh/material opaque mỗi LOD; không texture/UV/animation/modifier runtime.
LOD xa bỏ xẻng, đai xe, giằng gỗ và giảm số mặt bánh xe. Dụng cụ và quặng
gộp chung vào mesh, không thêm collider/node riêng. Shader/material theo phe
dùng chung với nhà dân/trại gỗ, giữ xây dựng/hư hại/rotation/LOD.

File Blender: `mining_camp_prepared.blend`; script `../../tools/build_mining_camp.py`.
GLB active: `de-che/assets/buildings/mining_camp/mining_camp_lod0/1/2.glb`.
Giữ chi phí, thời gian xây, nghiên cứu và quy tắc nộp vàng/đá hiện tại.

Kiểm tra: import lại Blender xác nhận mesh/material/mask. Scene Godot
`MiningAssetChecks.tscn` kiểm tra LOD, palette, chọn, rotation, xây/hư hại,
hoàn tất lệnh xây và dân nộp 6 vàng + 6 đá khi không có TC, cùng reset.
Ảnh: `docs/mining-camp-game-preview.png`.

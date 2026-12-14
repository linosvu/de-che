# Trại gỗ runtime v1

Thiết kế RTS nguyên bản lấy cảm hứng từ chức năng/đặc trưng trại gỗ AOE:
chòi khung gỗ mở phía trước, mái dốc một phía, đống thân cây có mặt cắt sáng,
ván xẻ, giá đỡ khúc gỗ, cưa tay và rìu trên thớt. Không dùng asset AOE.
Giữ palette gỗ/kim loại và vertex color giống công trình hiện tại.

Footprint gameplay 4×4, model khoảng 3,40×3,51×2,55 m; pivot ở mặt đất.
Không nền đất vuông; dùng lớp đất giáp ranh TerrainVisual của game.
Dải diềm trước mái đổi màu theo phe; gỗ và công cụ giữ màu tự nhiên.

- LOD0: 612 tam giác, 1146 đỉnh render, 41556 byte GLB.
- LOD1: 464 tam giác, 900 đỉnh render, 32792 byte GLB.
- LOD2: 248 tam giác, 492 đỉnh render, 18400 byte GLB.

Một mesh/material opaque mỗi LOD; không texture/UV/animation/modifier runtime.
LOD xa bỏ cưa, gờ mái, giằng và giảm mặt tròn của thân cây.
Các chi tiết chỉ là hình học chung, không thêm node/collider riêng cho từng món.
Shader/material theo phe dùng chung với nhà dân, hỗ trợ xây dựng và hư hại.

Blender: `lumber_camp_prepared.blend`; script `../../tools/build_lumber_camp.py`.
GLB active: `de-che/assets/buildings/lumber_camp/lumber_camp_lod0/1/2.glb`.
Không thay đổi giá, thời gian xây, footprint hoặc quy tắc nộp gỗ.

Đã import lại Blender xác nhận triangle/vertex/mask ở mọi LOD. Godot scene
`LumberAssetChecks.tscn` kiểm tra mesh/material, màu phe, LOD, xoay, xây,
hư hại, picking, hoàn tất lệnh xây, dân chặt 6 gỗ và nộp vào trại (không TC), reset.
Build và kiểm tra hồi quy nhà dân đạt. Ảnh: `docs/lumber-game-preview.png`.

# Doanh trại v2

Bỏ nhà phụ, mái hiên, cửa mái nhỏ và ống khói của bản v1. Một khối sảnh chính,
đúng hai khối mái dốc hai bên. Giữ palette gỗ/tường/mái của nhà dân.

Vũ khí chia hai bên cửa, giữ lối vào giữa:
- Hai cây giáo đầu thép.
- Kiếm thẳng và gươm cong, mỗi món có chuôi/chắn tay.
- Rìu lưỡi rộng.
- Khiên viền kim loại có huy hiệu, đổi màu theo phe cùng mái.

Tất cả được gộp thành một mesh/material opaque cho mỗi LOD, không texture,
animation hoặc modifier runtime. LOD gần 752 tam giác, vừa 628, xa 520;
LOD xa bỏ tay nắm, bậc cửa, cửa sổ, giằng mái và chi tiết trang trí.
Số đỉnh render: 1470 / 1242 / 1026 do các cạnh sắc của kiến trúc và vũ khí.

Kích thước khoảng 4,68 × 4,23 × 3,64 m theo Blender X/Y/Z; pivot chân ở tâm,
nằm trong footprint gameplay 6×6. Mesh đã kiểm tra kín, không mặt suy biến,
không cạnh nonmanifold/winding lỗi ở cả ba LOD.

File Blender: `barracks_v2.blend`. Script: `../../tools/build_barracks_v2.py`.
Nguồn nhà dân và doanh trại v1 vẫn giữ nguyên. Runtime GLB được cập nhật vào
`de-che/assets/buildings/barracks` với đường dẫn hiện có.

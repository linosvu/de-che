# Primary berry — đa diện v2

Mở `primary_berry_faceted_v2.blend`. Scene đang hoạt động là `PrimaryBerry_FacetedV2`; mặc định chỉ hiện LOD0. Có camera và hai đèn để xem/render. Bản v1 và nguồn vẫn ở scene cũ, được giữ nguyên. Không có thay đổi trong project Godot.

## Thay đổi chính

- Tán là **một lớp vỏ kín**, có năm múi đa diện nối nhau. Các đỉnh được cắt thành mặt phẳng nhỏ bằng một đoạn bevel, tránh hình chóp nhọn; không thêm bề mặt cong hoặc modifier runtime.
- LOD0 có **320 tam giác**: tán 100, quả 220. So với v1 924 tam giác, giảm **65,4%**. Số đỉnh render thực trong GLB là **427**, giảm từ 496, dù có cạnh sắc.
- Giữ **11 quả** ở LOD0 và LOD1; mỗi quả LOD0 là icosahedron 20 tam giác, có một số mặt sắc và phần còn lại dùng normals mượt để hạn chế tách đỉnh. LOD2 giữ sáu quả và chỉ dùng xa.
- **Một mesh, một primitive, một material opaque**, backface culling. Màu lấy từ `BerryColor` xuất thành `COLOR_0`; không có texture, UV, normal map hoặc alpha blending trong GLB. Phải giữ vertex color khi tích hợp.
- Giữ kích thước LOD0 như v1: khoảng **1,123 × 1,115 × 0,732 m**, origin ở chân, scale `(1,1,1)`, đáy Z=0. Từng LOD được dựng/bám quả vào mặt tán tương ứng.
- GLB LOD0 **17.996 byte**, so với v1 304.228 byte có ảnh 512 nhúng. Giảm dung lượng file không đồng nghĩa tăng FPS tương ứng.

## Các đầu ra

- `primaryberry_facetedv2_lod0.glb`: 320 tam giác, 427 đỉnh render, 11 quả.
- `primaryberry_facetedv2_lod1.glb`: 148 tam giác, 208 đỉnh render, 11 quả.
- `primaryberry_facetedv2_lod2.glb`: 78 tam giác, 100 đỉnh render, sáu quả.
- `primaryberry_facetedv2_depleted.glb`: 100 tam giác, 196 đỉnh render, không quả.
- `primaryberry_facetedv2_depleted_lod1.glb`: 60 tam giác, 142 đỉnh render.
- `primaryberry_facetedv2_depleted_lod2.glb`: 30 tam giác, 64 đỉnh render.

Các LOD và trạng thái hết quả dùng cùng một material trong Blender. Khi tích hợp, chia sẻ mesh/material giữa các instance; tránh tạo bản sao tài nguyên riêng cho mỗi bụi.

`PrimaryBerry_FacetedV2_CollisionGuide` giữ cylinder guide bán kính 0,32 m, cao 0,36 m của v1. Guide được ẩn, không đi vào GLB hình ảnh và chưa phải collision shape trong engine.

## Kiểm tra và giới hạn

Cả sáu mesh đều qua kiểm tra cạnh hở/non-manifold, hướng mặt tại cạnh nối, đỉnh rời và mặt diện tích bằng 0. Tán là một component kín; mỗi quả là một component kín riêng. Mọi GLB đã được đọc lại để xác nhận số tam giác/đỉnh render, một mesh/material và không texture/UV; đã nhập lại Blender thành công. Xem `manifest.json` và `roundtrip_validation.json`.

Các ảnh `*_preview.png` được render từ GLB đã nhập lại. Các ảnh `*_rts.png` dùng cùng camera, ánh sáng và khung 256 × 256 để đối chiếu ở kích thước nhỏ. LOD0/LOD1 giữ dáng gần nhau; LOD2 bỏ bớt quả và múi tán, chỉ dùng ở xa. Chưa chốt ngưỡng chuyển LOD, chưa tích hợp hoặc đo FPS trong game.

File Blender vẫn chứa scene tham chiếu v1 cùng ảnh của nguồn cũ; **chỉ material và GLB v2 không cần texture**. Không lấy object hoặc material ở scene tham chiếu khi tích hợp.

## Nguồn và tái tạo

`primary_berry_before_v2.blend` là snapshot trạng thái Blender trước khi làm v2. Các file ở `../runtime-prepared`, `../food.blend` và `../food_before_optimization.blend` không bị ghi đè.

Script: `../../tools/prepare_primary_berry_faceted_v2.py`. Để tái tạo, mở snapshot trước v2, đổi `OUT` sang thư mục phiên bản mới rồi chạy script trong Blender. Script bảo vệ snapshot hiện có, không dọn dữ liệu toàn cục và không ghi asset vào Godot. Lưu chỉnh sửa tay thành phiên bản riêng trước khi dựng lại.

# Nhà chính và cây — đã tạo bộ nhẹ

**Cập nhật:** bộ nhẹ đã được tích hợp vào game sau lần duyệt này. Xem [báo cáo tích hợp và ảnh trong Godot](../static-assets-game/report.md). Nội dung bên dưới ghi lại giai đoạn chuẩn bị.

Ngày30/10/2026. Chỉ tạo staging trong `model3d/home/runtime-prepared` và `model3d/tree/runtime-prepared`; chưa thay asset hoặc mã game Deche.

## Đầu ra

- Nhà chính: LOD0/1/2 **7996 /1996 /596 tam giác**; vertex tác giả4000/1000/300. Cao7,8, rộng5,30, sâu4,86; đặt trong footprint8×8 và giữ điểm ra quân Z+5 bên ngoài thân nhà. LOD0 GLB khoảng1,73MB thay cho nguồn68MB.
- Cây gốc: **998 /300 /80 tam giác**; vertex tác giả501/152/42, cao4,0. LOD0 GLB khoảng1,71MB thay cho nguồn62,5MB.
- Hai biến thể cây có cùng ba ngân sách, thay đổi tỷ lệ và xoay hình học, cao4,48 và3,52. Gốc cây riêng36 tam giác, một surface/material dùng vertex color.
- Mỗi GLB visual có một surface/material; file Blender đã nhúng texture. Mesh nguồn chi tiết giữ nguyên, tham chiếu bằng đường dẫn và SHA-256 trong manifest.

## Đã làm

- Weld seam xuất GLB, giảm lưới theo nhiều bước, unwrap lại và bake albedo/normal từ bản chi tiết cho từng LOD. Texture1024/512/256 theo LOD; không giữ UV bị kéo méo sau giảm lưới.
- Chuẩn hóa tâm chân, scale visual1, mặt trước nhà Blender-Y tương ứng glTF+Z. Làm phẳng vùng tiếp đất, nhất là cây LOD2.
- Nhà có mask riêng cho cờ, bảng trước cửa và nền khiên. Giữ mái đỏ, tường đá và huy hiệu vàng. Sau render đầu đã sửa vùng mask ăn ra viền, vùng bảng hiệu chưa phủ hết và các đốm màu nhỏ do projection trên huy hiệu.
- Khắc phục một mối ghép hình học cực nhỏ ở thân nhà bằng weld cục bộ, bỏ3 tam giác lỗi trên mỗi LOD. Không phải đóng một cửa hoặc lỗ kiến trúc hữu ích.
- Thêm collision guide trong file authoring và thông số trong manifest: box nhà8×8×8; cylinder thân cây radius0,4 cao1,0. Guide được ẩn và không nằm trong visual GLB.
- Giữ thiết kế kiến trúc đã chọn; chưa dựng thêm sân/đế hoặc đổi dáng tháp. Dấu nhận diện chính được chuẩn bị qua màu đội.

## Kiểm chứng

- Cả sáu mesh authoring LOD có **0 cạnh non-manifold, 0 mặt suy biến**, tọa độ hữu hạn, UV và đáy Z0.
- Đọc lại cấu trúc của toàn bộ13 GLB xuất: đúng một surface, không skeleton/animation thừa. Gốc cây đã chuyển về một material.
- Đã xem ảnh trước/sau/góc chéo, ba LOD, màu đội mẫu xanh/đỏ/xanh lá, hai biến thể và gốc cây. LOD0 giữ được silhouette; cây LOD2 giảm rõ độ lượn của tán, chỉ phù hợp nhìn xa.
- SHA-256 nguồn nhà không đổi: `1F767802FBA2BF72B84493D2FB4258C41B5C20FE361B68216E2CBF1162308F53`.
- SHA-256 nguồn cây không đổi: `5AF0B56D3D2C9427B71E4BE52CCBD635B984C7015224E5D4A7B94D77BC337C10`.
- Chưa benchmark Godot hoặc xác nhận FPS; lần này không thay renderer, gameplay hoặc navigation. Mask màu đội và collision guide cần nối vào engine khi tích hợp.

## Ảnh Blender

Nhà: mẫu ba màu đội, giữ mái đỏ và huy hiệu vàng.

![Nhà với mask màu đội](town_center-teams.png)

Cây gốc, hai biến thể và gốc cây.

![Các biến thể và gốc cây](pine-variants-stump.png)

[Ba LOD nhà](town_center-lods.png), [ba LOD cây](pine-lods.png). Số liệu chi tiết ở [build-results.json](build-results.json).

## Tái tạo

Chạy từng script bằng Blender background, theo thứ tự `model3d/tools/build_static_assets.py`, `finalize_static_assets.py`, rồi `review_static_assets.py`. Dùng `--background --factory-startup --python-exit-code 1 --python <script>`; không chạy builder trong một scene đang có thay đổi chưa lưu vì builder chủ động tạo scene sạch.

Builder đọc hai GLB nguồn và chỉ ghi staging/ảnh/báo cáo. Finalizer sửa mối ghép nhỏ và mask/huy hiệu. Reviewer kiểm tra mesh, export, collision guide, render và lưu file Blender cuối. Các bước ghi đè bộ staging cùng tên khi tái tạo.

Trước tích hợp: chọn ngưỡng LOD theo camera, dùng chung material/texture giữa biến thể cây, thêm culling rừng và kiểm tra chuyển sang gốc cây khi cạn gỗ. Nhà cần shader màu đội, trạng thái xây dựng/hư hỏng và đường ra quân; không dùng collision từ lưới render.

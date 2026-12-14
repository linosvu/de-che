# Primary berry — bản chuẩn bị cho game

Đã chỉnh trong Blender qua MCP ngày 31/10/2026. Đây là bộ staging; chưa thay asset trong Godot và chưa benchmark trong game.

- Mở `primary_berry_prepared.blend`. Mặc định chỉ hiện `PrimaryBerry_LOD0`; nguồn, LOD khác, bụi hết quả và collision guide được ẩn.
- `primary_berry_source.blend` là snapshot của mô hình đang mở trước khi chỉnh. Hai file `../food.blend` và `../food_before_optimization.blend` không bị ghi đè. Nguồn cũng còn trong file prepared dưới tên `PrimaryBerry_Source_REFERENCE`.
- Tán được dựng thành sáu cụm lệch nhau, có biến thiên xanh sáng/tối. Giữ đủ 11 quả; giảm hình học quả từ 928 xuống 444 tam giác và đặt lại để quả bám sát tán mới. Tán mới 480 tam giác.
- LOD bụi có quả: **924 / 414 / 184 tam giác**, **496 / 241 / 126 đỉnh render**. Mỗi GLB có một mesh, một primitive và một material. LOD2 làm quả rất đơn giản; chỉ dùng khi bụi hiển thị nhỏ trên màn hình.
- Bụi đã hái hết: **480 / 216 / 96 tam giác**, giữ nguyên tán và loại quả. Các file tương ứng mang tên `primaryberry_depleted*.glb`.
- Albedo mặc định **512 × 512**, có PNG ngoài và nhúng trong từng GLB. Bản **256 × 256** chỉ để đối chiếu, chưa phải mặc định. File Blender vẫn chứa ảnh 4K của mô hình nguồn ẩn; material runtime và GLB chỉ dùng ảnh 512. Không sao chép vật liệu của object nguồn sang runtime.
- Material opaque, có backface culling, roughness 0,88; màu = albedo × `BerryTint`/`COLOR_0`. Cần giữ vertex color khi tích hợp. Các instance và LOD nên dùng chung material/texture resource ở bước tích hợp.
- Scale object `(1, 1, 1)`, pivot ở tâm chân, đáy các LOD ở Z=0. Kích thước LOD0 khoảng **1,12 × 1,12 × 0,73 m**; tán mới rộng hơn nguồn khoảng 12%. Blender Z-up được exporter chuyển sang glTF Y-up.
- `PrimaryBerry_CollisionGuide` là cylinder kín 8 cạnh, bán kính 0,32 m, cao 0,36 m. Đây là guide trong Blender, chưa phải collision shape của engine và không nằm trong GLB hình ảnh.

Đã kiểm tra cả sáu mesh: không cạnh hở/non-manifold, đỉnh rời, mặt diện tích bằng 0 hoặc hướng mặt không nhất quán tại cạnh nối. Các cụm tán giao nhau có chủ ý; mesh không phải một khối boolean liền.

`export_validation.json` kiểm tra trực tiếp từng GLB: tam giác, đỉnh render, một material/primitive, `COLOR_0`, texture PNG nhúng thực sự là 512. LOD0 đã được nhập lại Blender và render thành `primary_berry_preview.png`. Chưa xác định khoảng cách đổi LOD hay số bụi tối đa trong game.

Script tái tạo: `../../tools/prepare_primary_berry.py`. Mở snapshot nguồn, chọn mesh nguồn, chạy `build()` rồi `finalize()`. `finalize()` xuất sáu GLB, kiểm tra và lưu bản prepared; không dọn dữ liệu toàn cục hoặc xóa nguồn. Nếu đã sửa tay LOD, lưu thành phiên bản riêng trước khi tái tạo.

# Berry V1 — 02/11/2026

Đã tích hợp hái dâu và mang giỏ vào game, tiếp nối Carry Wood V1 đã duyệt. File nguồn mang gỗ không thay đổi. `before/` lưu runtime và mã trước thay đổi; `integration-snapshot/` lưu bản bàn giao.

## Hành vi

- Khi dân thu **food từ resource node** (hiện được game vẽ thành bụi dâu), dùng clip cúi người, tay trái giữ giỏ, tay phải với hái rồi đưa về giỏ. Quay mặt về tâm bụi, kể cả nhận lệnh khi đã đứng trong tầm và không cần di chuyển.
- Giỏ rỗng dùng tag 4; sau khi có thức ăn, tag 6 hiện thêm dâu đỏ. Đây là hình ảnh biểu tượng, không đếm từng quả theo số tài nguyên.
- Mang dâu về kho hoặc nhận lệnh đi thủ công khi còn thức ăn: hai tay giữ giỏ, có clip đi/đứng riêng. Chuyến cuối chưa đầy tải vẫn hiện giỏ. Trả xong bỏ giỏ và chạy tay không.
- Đi xây/sửa hoặc đang xây/đánh thì không cầm giỏ. Làm ruộng (`GatheringBuildingId`) tiếp tục dùng động tác và công cụ cũ. Thực phẩm đang mang mà không còn thông tin công việc ruộng dùng giỏ thức ăn làm hình ảnh mặc định; hiện dữ liệu cargo chưa phân biệt nguồn dâu/ruộng sau khi hủy công việc thủ công.
- Không thay kinh tế, tốc độ thu tài nguyên, lượng thức ăn, tốc độ di chuyển, tầm tương tác hoặc cách tìm kho. Động tác mô phỏng hái, không có IK bám từng quả ở từng vị trí; khoảng đứng vẫn theo cơ chế khai thác hiện có.

## Animation và mô hình

- Nguồn độc lập: [farmer_berry_v1.blend](farmer_berry_v1.blend). Giữ sáu clip của bản mang gỗ, thêm `BerryV1_berry_pick`, `BerryV1_carry_berry_walk`, `BerryV1_carry_berry_idle`.
- Hái: 16 tư thế chính trong 2 giây nguồn, bake 48 mẫu. Nhịp food hiện tại là 1 đơn vị/tick 50 ms: tải cơ bản 10 mất khoảng 0,5 giây. Shader phát clip hái ở 4x để vòng động tác kịp nhịp hiện tại, không sửa dữ liệu mô phỏng.
- Đi mang: 8 tư thế chính, bake 24 mẫu/1,167 giây. Đứng mang: 8 mẫu với nhịp thở nhẹ. Blend vào hái 0,07 giây; vào mang 0,18 giây. Clock theo thời gian game, tạm dừng và tăng tốc cùng trận.
- Giỏ hình lục giác có thành trong, miệng mở và viền sáng, dâu đỏ đa diện. Xương `BerryBasket` chỉ dùng khi dựng/bake; runtime không thêm skeleton hay object giỏ cho từng dân.

## Tối ưu

- Vẫn ba LOD và **một surface/material cho mỗi mesh**, GPU VAT + MultiMesh, không thêm draw call theo người. Giỏ và dâu ghép trong mesh, shader ẩn theo trạng thái.
- LOD0/1/2: **1276 / 446 / 292 tam giác**, tăng **84 / 52 / 52** so với Carry Wood V1. LOD xa giữ một phần quả đỏ để giỏ không trông như rỗng. Hình học bị ẩn vẫn có chi phí vertex.
- VAT thô ba LOD: **8.012.880 byte**, trước đó **5.821.200 byte**; tăng khoảng 2,09 MiB dữ liệu dùng chung. Record instance vẫn 80 byte như bản mang gỗ. Không thêm texture màu mới.
- Cache vị trí resource food cập nhật từ simulation diff; chỉ chỉnh hướng render khi hái. Không quét toàn bộ bản đồ hoặc tạo object theo từng dân mỗi frame. Không khẳng định FPS khi chưa đo scene đông dân.

## Kiểm chứng và cách thử

- Build: 0 warning/error. Godot import không có lỗi cú pháp/shader.
- 893/893 kiểm thử gameplay đạt (không chạy soak/scale dài), TRX: `docs/test-results/berry-v1/berry-v1.trx`.
- `BerryV1Checks`: 15 kiểm tra qua renderer thật, gồm vòng lấy 12 food thành chuyến 10 + 2, chuyển công cụ, hướng hái, bỏ giỏ khi trả kho, đứng ôm, tạm dừng, đổi tài nguyên, đi xây và làm ruộng.
- `CarryWoodV1Checks`: 12 kiểm tra đạt; `FarmerVisualChecks`: PASS cho mesh, VAT, UV/tag, buffer, pivot và ba LOD. Kiểm tra cũ về tài nguyên khác được cập nhật để nhận diện bằng tag đạo cụ, vì activity mang giờ được chia sẻ cho cả gỗ và dâu.
- Log: `docs/berry-v1-*.log` và `.err`.
- [Preview chuyển động từ Godot](review/berry-v1-animated.png). Mở `res://scenes/benchmark/BerryV1Showcase.tscn` rồi F6 để xem cả hái và mang; dùng `--hero` để xem riêng bên bụi.
- Chạy lại game, chọn dân và chuột phải bãi dâu; đặt cối xay/kho nhận food gần đó, theo dõi khi đủ tải và lúc trả kho. Thử dừng giữa đường, chuyển sang xây nhà, rồi kiểm tra lại dân chặt/mang gỗ.

Script dựng: `model3d/tools/prepare_berry_v1.py`, `build_berry_v1.py`; chuyển VAT bằng `de-che/tools/build_farmer_vat.gd --build-dir=.../berry-v1/runtime-build`. `encode_berry_preview.py` chỉ đóng gói chuỗi PNG render thành APNG.

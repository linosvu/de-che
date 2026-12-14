# Carry Wood V1 — 02/11/2026

Đã tích hợp vào game để duyệt riêng animation mang gỗ. Nguồn Blender cũ được giữ nguyên; tài nguyên chạy game trước thay đổi nằm trong `before/`.

## Phân tích và lựa chọn

Bản trước chỉ chọn run khi tay không và walk khi có tài nguyên. Không có clip ôm tài nguyên, không có bó gỗ; vì vậy không thể nhận biết chuyến mang gỗ qua tư thế và vật mang. Ảnh tham khảo do người dùng cung cấp nhấn mạnh hai tay đỡ gỗ trước ngực, thân nhún nhẹ và chân bước luân phiên.

V1 giữ nhân vật và bốn clip cũ, bổ sung `carry_wood_walk` và `carry_wood_idle`. Tám tư thế chính tạo một vòng 28 frame ở 24 fps (1,167 giây); clip đi bake 24 mẫu VAT và nội suy trên GPU, clip đứng có 8 mẫu thở nhẹ. Bó ba khúc gỗ có vỏ nâu và mặt cắt sáng, gắn theo xương ngực; tay được giải tư thế đỡ theo cùng chuyển động thân. Chuyển vào ôm gỗ có blend 0,18 giây.

## Trạng thái trong game

- Dân đang chặt cây dùng rìu, dù số gỗ đang mang tăng dần.
- Dân có gỗ và đi về kho hoặc được lệnh đi thủ công dùng dáng đi ôm gỗ. Tải cuối chưa đủ 10 gỗ vẫn hiện bó gỗ; kích thước bó mang tính biểu tượng, không biểu diễn từng đơn vị tài nguyên.
- Dừng lại khi còn gỗ dùng tư thế đứng ôm. Trả kho xong bỏ bó gỗ và dùng lại dáng tay không.
- Đi xây/sửa hoặc đang xây/đánh không giữ bó gỗ trong tay. Dữ liệu tài nguyên vẫn do mô phỏng quản lý.
- Chỉ gỗ có tư thế/đạo cụ mới. Đồ ăn, vàng, đá và relic chưa được đổi animation ở lần này.

Các loại tài nguyên khác nên dùng chung cơ chế chọn trạng thái và bước chân nhưng có tư thế tay/đạo cụ phù hợp: giỏ thức ăn, túi quặng hoặc vật mang tương ứng. Chờ duyệt gỗ trước khi thực hiện các biến thể đó.

## Tối ưu và giới hạn

- Ba LOD, mỗi mesh vẫn một surface/material; bó gỗ ghép trong mesh, ẩn bằng tag UV khi không sử dụng. Không thêm skeleton, AnimationPlayer hay object gỗ cho từng dân trong runtime.
- LOD0/1/2: **1192 / 394 / 240 tam giác**, tăng **60 / 48 / 36** so với bản trước. Phần gỗ ẩn vẫn có chi phí vertex; số draw call cho một batch dân không tăng.
- Tổng VAT thô ba LOD: **5.821.200 byte**, trước đó **4.829.040 byte**. Bổ sung hai clip và các đỉnh gỗ tăng khoảng 0,95 MiB bộ nhớ dữ liệu VAT dùng chung, không nhân theo số dân.
- Instance màu trắng được ghi rõ để palette không bị đen trong Compatibility. Record của dân tăng từ 64 lên 80 byte/instance; buffer vẫn tải hàng loạt, không gọi native theo từng dân mỗi frame. Không tuyên bố FPS khi chưa đo scene đông dân.
- Không thay giá tài nguyên, tốc độ chạy/đi, thời gian chặt cây hoặc thuật toán trả kho.

## Kiểm chứng

- Build game: 0 warning/error.
- 893/893 kiểm thử gameplay đạt, không chạy các bài soak/scale dài. Kết quả `docs/test-results/carry-wood-v1/carry-wood-v1.trx`.
- `CarryWoodV1Checks`: 12 kiểm tra đạt qua renderer thật: rìu khi chặt, chuyến đầy, chuyến cuối 2 gỗ, trả đủ 12 gỗ, bỏ đạo cụ sau trả, đứng ôm, không dùng gỗ cho tài nguyên khác và đi xây.
- `FarmerVisualChecks`: PASS, gồm một surface, VAT khớp đỉnh, pivot, ngân sách ba LOD, tăng batch và custom data.
- `FarmerPacingChecks`: PASS, tay không đi 3,2 wu/s và mang tài nguyên 1,6 wu/s; gỗ tăng dần 1..10.
- `FarmerChopTimingChecks`: PASS, clock khi tới cây, tạm dừng, tăng tốc, chuyển từ chặt sang mang và quay lại chặt.
- Log lưu ở `docs/carry-wood-v1-*.log` và `.err`.

## Tệp và cách duyệt

- Blender độc lập: [farmer_carry_wood_v1.blend](farmer_carry_wood_v1.blend). Nguồn rig/LOD, hai action mới và bó gỗ có thể chỉnh tiếp; action dùng tiền tố `CarryWoodV1_`.
- Bản xem chuyển động: [APNG](review/carry-wood-v1-animated.png); [ảnh tĩnh](review/carry-wood-v1.png). Đây là hình render từ shader Godot, không phải ảnh minh họa sinh bằng AI.
- Trong Godot mở `res://scenes/benchmark/CarryWoodV1Showcase.tscn` và F6 để xem vòng lặp.
- Trong trận mới hoặc trận đã lưu, cho dân chặt cây có trại gỗ gần đó; theo dõi lúc đủ tải, lúc dừng giữa đường và khi trả kho. Cần chạy lại game để nạp tài nguyên/shader mới.
- Dữ liệu bake: `runtime-build/`; bản trước: `before/`; bản mã và runtime bàn giao: `integration-snapshot/`.
- Script dựng có thể chạy lại: `model3d/tools/prepare_carry_wood_v1.py`, `build_carry_wood_v1.py`, `encode_carry_wood_preview.py`. Chuyển VAT bằng `de-che/tools/build_farmer_vat.gd --build-dir=.../runtime-build`.

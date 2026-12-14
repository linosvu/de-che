# Farming V1 — 02/11/2026

Đã tích hợp hoạt ảnh làm ruộng và mang nông sản. Nguồn Mining V2, Berry V1 và Carry Wood V1 giữ nguyên. `before/` lưu runtime và mã trước thay đổi; `integration-snapshot/` lưu bản bàn giao.

## Hành vi

- Dân Gathering food từ công trình ruộng dùng cuốc hai tay: nâng, hạ và kéo rồi nhấc lại. Mặt quay về tâm ruộng khi làm việc; không dùng động tác hái dâu hoặc cuốc chim.
- Khi rời ruộng với thức ăn, dùng túi nông sản có bông lúa vàng, tái sử dụng tư thế đi/đứng mang đã duyệt. Dừng lại vẫn giữ túi. Trả kho xong cất túi; nhận lệnh xây/sửa hoặc đang đánh thì cất đạo cụ.
- Cả chuyến đầy 10 và chuyến cuối chưa đầy tải đều mang nông sản. Ruộng cạn không còn làm việc nhưng dân vẫn trả phần thức ăn cuối. Không thay thuật toán công việc ruộng, giá xây, sức chứa, sản lượng, tốc độ đi hoặc tìm kho.
- `CarriedFromFarm` lưu nguồn nông sản cùng cargo: giữ qua lệnh đi thủ công, xây dựng, save/load; xóa khi trả kho hoặc lấy nguồn resource khác. Khi false, JSON không ghi trường để tương thích checksum save cũ. Khi true, có tham gia state hash và diff metadata.
- Save cũ thiếu nguồn cargo: nếu còn nhiệm vụ ruộng thì renderer vẫn nhận diện nông sản; nếu đã hủy nhiệm vụ trước lúc lưu thì không thể suy lại nguồn thức ăn, vẫn dùng hình mặc định food của phiên bản trước.
- Nông sản/động tác là hình ảnh biểu tượng, không mô phỏng mỗi lần cuốc làm thay đổi địa hình hoặc từng bông lúa; điểm đứng/tầm làm việc vẫn theo mô phỏng hiện có. Không thêm IK bám luống hoặc thay vòng sinh trưởng của ruộng.

## Nguồn Blender và grip

- [farmer_farming_v1.blend](farmer_farming_v1.blend), thêm `FarmingV1_farm`. Source action 1,5 giây, 32 tư thế chính, bake 36 mẫu VAT. Shader phát ở 3x để khớp nhịp hiện tại 10 food trong khoảng 0,5 giây game; không thay kinh tế.
- Giữ nguyên cả 10 clip trước, kể cả tư thế cuốc chim đã sửa trong Mining V2. Hai tay theo đúng phía vai, cán gắn theo tâm bàn tay hiển thị, không theo đầu xương cổ tay.
- Kiểm tra 96 thời điểm gồm giữa keyframe: tâm bàn tay tới trục cán tối đa **1,97 mm**, khoảng cách theo X hai bàn tay nhỏ nhất **28,48 cm**. `grip-contact-report.json` và `docs/farming-v1-grip-audit.log`.
- Hash xác nhận toàn bộ action cũ và hình học mesh cũ giữ nguyên. Có thêm cuốc ruộng tag UV 10 và nông sản tag 11, dùng túi đã có tag 8. Không đổi weight toàn nhân vật.

## Tối ưu

- Ba LOD, mỗi mesh một surface/material; GPU VAT + MultiMesh, không thêm skeleton/AnimationPlayer/object đạo cụ riêng cho từng dân. Instance record vẫn 80 byte.
- **1456 / 592 / 414 tam giác** ở LOD0/1/2, tăng **84 / 66 / 52** so với Mining V2. Đạo cụ ẩn vẫn có chi phí vertex; draw call theo batch không tăng.
- Tổng VAT thô **11.650.800 byte**, trước đó **9.670.464 byte**; tăng khoảng **1,89 MiB** dữ liệu dùng chung. Không thêm texture màu. Chưa đo FPS trong trận đông dân.

## Kiểm chứng

- .NET game build: 0 warning/error; Godot import không có lỗi script/shader.
- **894/894 kiểm thử gameplay** đạt (không chạy soak/scale dài), gồm bài mới xác nhận nguồn nông sản giữ qua lệnh đi/save/load và xóa sau trả kho. `docs/test-results/farming-v1/farming-v1.trx`.
- `FarmingV1Checks`: **11 kiểm tra đạt** qua renderer thật: cuốc riêng, metadata nguồn food, pause, chuyến 10+2, ruộng cạn, trả kho, đứng/đi giữ nông sản, đi xây cất đạo cụ.
- Hồi quy: MiningV1Checks 36 PASS trên dữ liệu mới, BerryV1Checks 15 PASS, CarryWoodV1Checks 12 PASS, FarmerVisualChecks PASS (mesh/VAT/UV/tag/buffer/pivot/LOD). Bài dâu cập nhật kỳ vọng công cụ ruộng từ tag cũ 1 sang cuốc mới 10.
- Log `docs/farming-v1-*.log` và `.err`.

## Duyệt

- [Preview chuyển động](review/farming-v1-animated.png), [ảnh góc nhìn và LOD](review/farming-v1.png).
- Chạy lại game. Cho dân làm ruộng, đặt cối xay hoặc nhà chính nhận food gần đó, theo dõi lúc làm, đủ tải, dừng giữa đường và trả kho. Thử ruộng gần cạn, đổi việc và lưu/tải khi đang mang nông sản.
- Godot: mở `res://scenes/benchmark/FarmingV1Showcase.tscn`, F6. `--hero` xem cạnh ruộng.
- Scripts `model3d/tools/prepare_farming_v1.py`, `build_farming_v1.py`, `audit_farming_v1.py`, `encode_farming_preview.py`; chuyển VAT bằng `de-che/tools/build_farmer_vat.gd --build-dir=.../farming-v1/runtime-build`.

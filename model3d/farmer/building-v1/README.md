# Building V1 — 02/11/2026

Đã tích hợp động tác xây dựng/sửa chữa riêng. Tiếp nối Farming V1, giữ nguyên các nguồn đã duyệt. Nguồn độc lập: [farmer_building_v1.blend](farmer_building_v1.blend). `before/` lưu runtime/mã trước thay đổi, `integration-snapshot/` lưu bản bàn giao.

## Hành vi

- Khi dân đến vị trí làm việc và simulation chuyển sang `Building`, dùng búa tay phải: nâng búa, gõ phía trước, thu tay về. Tay trái ở bên còn lại, tránh đường vung. Dân quay mặt về công trình đang xây/sửa.
- Không gõ khi đang đi tới hoặc đi giữa các công trình. Nhận công trình tiếp theo trong hàng đợi bắt đầu clock mới; cập nhật HP trong cùng công trình không khởi động lại vòng animation.
- Dừng/hủy hoặc hoàn thành thì cất búa. Sửa công trình bị hỏng dùng cùng động tác; sửa xong cũng cất búa. Tạm dừng/tăng tốc trận điều khiển cùng clock hoạt ảnh.
- Không thay tốc độ xây/sửa, chi phí, HP, hàng đợi xây, thuật toán tiếp cận hoặc khôi phục công việc. Không thêm âm thanh, bụi, đinh bay hay cơ chế va chạm búa. Điểm gõ mang tính biểu tượng; chưa có IK bám từng bề mặt công trình.

## Animation và kiểm tra tay

- Thêm action `BuildingV1_build`, dài 1 giây nguồn, 32 tư thế chính, bake 24 mẫu VAT và nội suy trên GPU. Nhịp runtime 1x (một chu kỳ/giây game), blend vào công việc 0,18 giây.
- Búa tag UV 12, có ở ba LOD, gắn qua bone authoring `ConstructionHammer`. Điểm bám lấy từ phần bàn tay đã biến dạng, tránh lệch cổ tay.
- Audit 96 thời điểm giữa keyframe: tâm phần bàn tay cầm búa cách trục cán tối đa **8,92 mm**, nhỏ hơn nửa bề rộng cán (22 mm). Hai bàn tay giữ hai phía, khoảng cách X nhỏ nhất 48,7 cm. Đây là kiểm tra model low-poly, không mô phỏng từng ngón.
- Hash xác nhận **11 action cũ và hình học các mesh cũ giữ nguyên**. Có thêm mesh búa, không sửa weight toàn nhân vật. Báo cáo `grip-contact-report.json`, log `docs/building-v1-grip-audit.log`.

## Tối ưu

- Vẫn một surface/material mỗi mesh, ba LOD, GPU VAT + MultiMesh. Không thêm skeleton, AnimationPlayer hoặc object búa cho từng dân trong runtime.
- LOD0/1/2: **1480 / 612 / 430 tam giác**, tăng **24 / 20 / 16** so với Farming V1. Búa ẩn vẫn có chi phí vertex; draw call theo batch không tăng.
- VAT thô ba LOD: **12.552.336 byte**, trước **11.650.800 byte**, tăng khoảng **0,86 MiB** dữ liệu dùng chung. Instance record vẫn 80 byte. Không thêm texture màu mới. Chưa đo FPS ở trận đông dân.
- Renderer cache vị trí công trình từ diff và chỉ xoay hướng khi làm việc. Không quét scene theo từng dân mỗi frame.

## Kiểm chứng

- Build game 0 warning/error; Godot import không có lỗi script/shader.
- `BuildingV1Checks`: **32 kiểm tra đạt** qua renderer: đi tới móng chưa gõ; tới nơi gõ đúng búa và hướng; HP update giữ phase; pause; stop; resume; chuyển công trình trong queue khởi động phase mới; xây xong cất búa; sửa và sửa xong.
- Hồi quy renderer: FarmingV1Checks 11 PASS, MiningV1Checks 36 PASS, BerryV1Checks 15 PASS, CarryWoodV1Checks 12 PASS, FarmerVisualChecks PASS cho UV/VAT/mesh/buffer/pivot/LOD.
- **894/894 kiểm thử gameplay** đạt, không chạy soak/scale dài. Kết quả `docs/test-results/building-v1/building-v1.trx`.
- Log `docs/building-v1-*.log` và `.err`.

## Cách duyệt

- [Preview chuyển động](review/building-v1-animated.png), [ảnh góc nhìn/LOD](review/building-v1.png).
- Chạy lại game để nạp dữ liệu mới. Cho dân xây nhà/tường, thử dừng rồi tiếp tục, xếp hàng hai công trình và sửa một công trình hỏng. Quan sát hướng, tay cầm, lúc bắt đầu/dừng và chuyển sang khai thác.
- Godot: mở `res://scenes/benchmark/BuildingV1Showcase.tscn`, F6. `--hero` có khối gỗ minh họa phía trước để xem nhịp búa; khối này chỉ nằm trong scene duyệt.
- Blender đã mở scene riêng `Building_V1_Review`. Source Farming V1 và các nguồn gỗ/dâu/mỏ không bị ghi đè.
- Scripts `model3d/tools/prepare_building_v1.py`, `build_building_v1.py`, `audit_building_v1.py`, `encode_building_preview.py`; chuyển VAT qua `de-che/tools/build_farmer_vat.gd --build-dir=.../building-v1/runtime-build`.

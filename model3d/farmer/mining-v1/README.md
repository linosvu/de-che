# Mining V1 — 02/11/2026

Đã tích hợp hoạt ảnh khai thác vàng/đá và mang quặng. Tiếp nối Berry V1; các nguồn Blender gỗ/dâu được giữ nguyên. `before/` chứa runtime và mã trước thay đổi, `integration-snapshot/` chứa bản bàn giao.

## Hành vi

- Dân đang khai thác node Gold/Stone dùng cuốc chim hai tay: nâng cuốc, đập xuống, thu về. Quay mặt về mỏ kể cả khi nhận lệnh ngay trong tầm tương tác.
- Khi có quặng và rời mỏ, chuyển sang mang túi: vàng màu vàng nâu, đá màu xám xanh. Đứng lại vẫn giữ túi, chuyến cuối chưa đầy tải vẫn hiển thị quặng.
- Trả kho xong cất túi; chuyển sang xây/sửa hoặc đang đánh thì cất đạo cụ khai thác. Nhịp phát theo thời gian game, tạm dừng và tăng tốc cùng trận.
- Giữ nguyên animation và đạo cụ gỗ/dâu, động tác ruộng. Không đổi lượng tài nguyên, tốc độ thu, sức chứa, tốc độ đi, thuật toán tìm mỏ/kho hay tầm tương tác.
- Động tác mang là hình ảnh biểu tượng, không thể hiện đúng từng đơn vị quặng; không thêm va chạm cho cuốc, IK bám bề mặt từng mỏ hoặc hiệu ứng đá vỡ.

## Nguồn và animation

- [farmer_mining_v1.blend](farmer_mining_v1.blend): nguồn độc lập gồm rig, ba LOD và các clip cũ, thêm `MiningV1_mine`. Bone `MiningPick` dùng khi dựng/bake, runtime vẫn dùng GPU VAT.
- Clip mine dài 1 giây nguồn, 16 tư thế chính, bake 24 mẫu. Hai tay được giải vị trí trước, cán cuốc đặt theo hai điểm cầm thực tế. Chân đứng tại chỗ, thân cúi theo cú đập; hai đầu vòng trùng nhau.
- Vàng/đá hiện thu cơ bản 1 đơn vị mỗi tick 50 ms, đầy 10 trong khoảng 0,5 giây. Shader phát mine ở 2x để có một chu kỳ trong nhịp hiện có; không sửa mô phỏng kinh tế.
- Tư thế đi/đứng mang quặng dùng lại pose mang giỏ đã duyệt, thay bằng túi quặng riêng. Không nhân đôi VAT cho hai màu quặng hoặc cho cùng tư thế mang.
- UV tag 7 = cuốc chim, 8 = túi, 9 = đá/quặng. Instance tool 7 khi đào, 8 khi mang vàng, 9 khi mang đá; màu quặng chọn theo instance, không tạo material riêng cho từng dân.

## Tối ưu

- Một surface/material mỗi mesh, ba LOD, MultiMesh và dữ liệu VAT dùng chung. Không thêm skeleton, AnimationPlayer hoặc object đạo cụ riêng trên từng dân.
- LOD0/1/2: **1372 / 526 / 362 tam giác**, tăng **96 / 80 / 70** so với Berry V1. Đạo cụ ẩn vẫn tốn xử lý vertex; số draw call của batch dân không tăng.
- VAT thô ba LOD: **9.670.464 byte**, trước đó **8.012.880 byte**; tăng khoảng **1,58 MiB** dữ liệu dùng chung. Instance record vẫn 80 byte. Không thêm texture màu mới.
- Vị trí mỏ được cache từ simulation diff để xoay hướng làm việc, không quét bản đồ mỗi frame. Chưa đo FPS ở scene đông dân, nên không đưa ra cam kết FPS.

## Kiểm chứng

- Build game: 0 warning/error; Godot import không có lỗi script/shader.
- `MiningV1Checks`: **36 kiểm tra đạt**: hai vòng khai thác 12 vàng/đá, mỗi vòng chuyến 10 + 2; chuyển công cụ, hướng làm việc, pause, clock ổn định trong lượt đào, đúng túi khi mang/đứng, trả kho và đi xây.
- Hồi quy qua renderer: `CarryWoodV1Checks` 12 PASS, `BerryV1Checks` 15 PASS, `FarmerVisualChecks` PASS (mesh/UV/VAT, buffer, pivot và ba LOD).
- **893/893 kiểm thử gameplay** đạt, không chạy soak/scale dài. TRX: `docs/test-results/mining-v1/mining-v1.trx`.
- Log: `docs/mining-v1-*.log` và `.err`.

## Duyệt và chạy lại

- [Preview chuyển động từ Godot](review/mining-v1-animated.png), [ảnh các góc và LOD](review/mining-v1.png). Preview dài 3,5 giây để cả chu kỳ cuốc 0,5 giây và bước mang 1,167 giây cùng khép vòng.
- Mở `res://scenes/benchmark/MiningV1Showcase.tscn`, F6 để xem mining và mang vàng/đá. Source cũng đã được mở trong scene Blender riêng `Mining_V1_Review`.
- Chạy lại game để nạp tài nguyên mới. Cho một dân lấy vàng, một dân lấy đá, đặt trại mỏ gần từng mỏ. Kiểm tra lúc đào, mang về, dừng giữa đường và sau khi trả kho; thử chuyển dân đang mang quặng sang xây nhà.
- Script dựng: `model3d/tools/prepare_mining_v1.py`, `build_mining_v1.py`; chuyển VAT bằng `de-che/tools/build_farmer_vat.gd --build-dir=.../mining-v1/runtime-build`. `encode_mining_preview.py` đóng gói chuỗi PNG render thành APNG, không chỉnh sửa hình ảnh.

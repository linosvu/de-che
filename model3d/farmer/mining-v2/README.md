# Mining V2 — sửa tay cầm cuốc, 02/11/2026

Đã tích hợp vào game. Giữ nguyên [nguồn V1](../mining-v1/farmer_mining_v1.blend); runtime trước thay đổi nằm trong `before/`. Nguồn mới: [farmer_mining_v2.blend](farmer_mining_v2.blend).

## Nguyên nhân và chỉnh sửa

V1 giao điểm cầm bên X dương cho tay phải và điểm X âm cho tay trái, trong khi tay trái của model nằm ở X dương. Vì vậy hai cẳng tay bị bắt chéo. Ngoài ra, cán bám theo đầu xương cổ tay; phần bàn tay hiển thị lệch khỏi xương, đặc biệt bàn tay trái được weight phần lớn vào cẳng tay. Chỉ xoay bone bàn tay chưa đủ sửa tiếp xúc.

V2 đặt tay trái tại phần cuối cán, tay phải giữ phía gần giữa cán; khuỷu tay theo đúng phía vai. Cán cuốc được đặt qua tâm hình học của hai bàn tay đã biến dạng, thay vì qua hai đầu xương cổ tay. Không đổi weight toàn nhân vật để tránh ảnh hưởng các clip đã duyệt. Tăng tư thế authoring từ 16 lên 32, giữ thời lượng 1 giây nguồn và 24 mẫu VAT runtime.

Tham khảo [USDA Forest Service, Tools for Grubbing, trang 19](https://www.fs.usda.gov/t-d/pubs/pdfpubs/pdf05232810/pdf05232810dpi300.pdf): một tay giữ gần cuối cán, tay kia gần giữa để điều khiển; thao tác phía trước và có kiểm soát. V2 là diễn giải hoạt ảnh cho nhân vật RTS, không mô phỏng đầy đủ kỹ thuật lao động thực tế.

## Kiểm chứng tư thế

- Lấy mẫu 96 thời điểm trên toàn chu kỳ, gồm các thời điểm giữa keyframe.
- V1: chênh vị trí X hai tay luôn ngược thứ tự, từ −19,0 đến −1,0 cm; khoảng cách nhỏ nhất giữa hai đường cẳng tay khoảng 1,5 cm.
- V2: thứ tự tay đúng, khoảng cách nhỏ nhất giữa đường cẳng tay khoảng 19,7 cm. Tâm hai phần bàn tay hiển thị cách nhau theo X ít nhất 19,8 cm.
- Khoảng cách lớn nhất từ tâm phần bàn tay hiển thị tới trục cán là **4,2 mm** khi kiểm tra giữa các keyframe. Đây là kiểm tra vùng nắm của model low-poly, không phải mô phỏng từng ngón tay.
- Dữ liệu: `grip-report.json`, `grip-contact-report.json`; script kiểm tra độc lập `model3d/tools/audit_mining_v2_grip.py`.
- Hash xác nhận **chín action không phải mine giữ nguyên** và hình học tất cả mesh nguồn giữ nguyên.

## Runtime và hồi quy

- LOD vẫn **1372 / 526 / 362 tam giác**, một surface/material mỗi mesh.
- VAT vẫn **9.670.464 byte** cho ba LOD, không tăng so với V1. Giữ nhịp mine, tốc độ di chuyển, kinh tế, vật mang và bộ chọn trạng thái cũ. Không thêm skeleton hoặc object cho từng dân trong game.
- Godot import không có lỗi. `MiningV1Checks`: 36 PASS trên tài nguyên V2; `CarryWoodV1Checks`: 12 PASS; `BerryV1Checks`: 15 PASS; `FarmerVisualChecks`: PASS cho mesh/UV/VAT/buffer/pivot/LOD.
- Log `docs/mining-v2-*.log` và `.err`. Lần này không chạy lại core/soak vì không sửa mã mô phỏng hoặc runtime C#, chỉ thay dữ liệu animation và scene duyệt.

## Duyệt

- [Preview chuyển động V2](review/mining-v2-animated.png), [ảnh V2](review/mining-v2.png), [ảnh V1 để so sánh](../mining-v1/review/mining-v1.png).
- Chạy lại game rồi cho dân khai thác vàng/đá. Hoặc mở `res://scenes/benchmark/MiningV2Showcase.tscn`, F6 để xem góc trước/bên/sau và chu kỳ vung.
- Blender đã mở scene riêng `Mining_V2_Final_Grip`. Nguồn V1 và các nguồn gỗ/dâu vẫn giữ nguyên.
- Script dựng: `prepare_mining_v2.py`, `build_mining_v2.py`; kiểm tra: `audit_mining_v2_grip.py`; tạo APNG: `encode_mining_v2_preview.py`, trong `model3d/tools/`.

# Building V2 — cúi sâu rõ hơn, 02/11/2026

Đã tích hợp vào game. Nguồn mới [farmer_building_v2.blend](farmer_building_v2.blend); [Building V1](../building-v1/farmer_building_v1.blend) giữ nguyên. `before/` lưu runtime trước thay đổi, `integration-snapshot/` lưu bản bàn giao.

- Tăng độ cúi theo nhịp xây/sửa: thân cúi sâu khi hạ búa, nhấc lên khi thu tay. Góc xoay bổ sung ở xương gốc thân đổi từ 5–17° sang 18–50°. Tay/búa được giải lại theo thân, không giữ nguyên vị trí cũ khi lưng cúi. Chân và gốc nhân vật giữ vị trí.
- Đo 96 thời điểm: độ nghiêng đường hông–đầu lớn nhất tăng từ **14,7° lên 45,2°**; độ cao đầu thấp nhất giảm từ **1,487 m xuống 1,314 m** (hạ thêm 17,3 cm). Đây là số đo trên rig nguồn.
- Tâm bàn tay cầm búa cách trục cán tối đa **9,13 mm**, vẫn nằm trong bề rộng cán. Vòng animation khép kín, cùng thời lượng 1 giây, 32 tư thế authoring và 24 mẫu VAT runtime.
- Audit hash xác nhận **11 action tài nguyên/di chuyển và toàn bộ hình học nguồn giữ nguyên**. Chỉ thay clip build; sửa chữa dùng chung clip này. Không đổi logic xây, tốc độ, giá, HP hoặc hành vi dân.
- Ba LOD vẫn **1480 / 612 / 430 tam giác**; VAT ba LOD vẫn **12.552.336 byte**, không tăng. Không thêm draw call hoặc object theo dân.
- `BuildingV1Checks` chạy trên V2: **32 PASS**, gồm đi tới móng, bắt đầu gõ/hướng, cập nhật HP, pause, stop/resume, đổi công trình trong hàng đợi, xây xong và sửa xong cất búa. `FarmerVisualChecks`: PASS cho mesh/VAT/tag/buffer/pivot/LOD. Godot import không có lỗi script/shader.
- Không chạy lại core suite lần này vì chỉ sửa dữ liệu animation và scene duyệt, không sửa mã simulation/runtime. Báo cáo `grip-contact-report.json`; log `docs/building-v2-*.log` và `.err`.

[Preview V2](review/building-v2-animated.png) · [Ảnh V2](review/building-v2.png) · [Ảnh V1](../building-v1/review/building-v1.png).

Chạy lại game để nạp asset mới, cho dân xây/sửa và quan sát góc chéo hoặc góc bên. Hoặc mở `res://scenes/benchmark/BuildingV2Showcase.tscn`, F6. Blender đang mở scene review riêng `Building_V2_Deeper_Bend`.

Scripts: `model3d/tools/prepare_building_v2.py`, `build_building_v2.py`, `audit_building_v2.py`, `encode_building_v2_preview.py`.

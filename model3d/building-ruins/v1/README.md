# Building ruins v1 — 2026-11-02

## Thay đổi

Khi công trình bị phá, renderer tạo một dấu vết thấp dựa trên diện tích và
hướng của móng: nền đất sẫm, các đoạn viền móng đứt và vài mảnh đá nhỏ.
Không dùng model toàn bộ nhà bị ép thấp, không có mô phỏng vật lý đổ vỡ.
Các đỉnh được lấy cao độ từ cùng bề mặt địa hình đang hiển thị cho quân.

- Chỉ là MeshInstance3D; không có collider, vùng chọn, navigation obstacle
  hoặc entity trong simulation. Quân đi qua và có thể xây lại trên đó.
- Nhà, công trình kinh tế/quân sự và móng bị phá đều có dấu vết.
- Ruộng còn hoạt động bị phá cũng tạo dấu vết; ruộng đã cạn được thay mới
  không tạo tàn tích giả.
- Tường đá giữ bộ rubble riêng, không tạo thêm một dấu vết trùng.
- Xây mới chồng lên tàn tích sẽ dọn dấu vết cũ.
- Tối đa 128 dấu vết, mỗi dấu vết khoảng 240–252 tam giác, 1 surface,
  dùng chung material, không đổ bóng. Hình học chỉ được tạo lúc phá hủy.
- Tự dọn sau 180 giây thời gian game; pause đóng băng tuổi tàn tích.
- Reset/tải trận mới dọn các dấu vết. Đây là trang trí runtime, không lưu
  vào save game và không phục hồi các công trình bị phá trước bản cập nhật.

## Kiểm chứng

- Godot C# build thành công: 0 warning, 0 error.
- BuildingRuinsV1Checks: PASS, 16 kiểm tra với renderer D3D12 thật.
  Kiểm tra phá hủy qua combat, kích thước dấu vết, không collider,
  mở walking grid, xây lại, pause/lifetime, ruộng bị phá, cap và reset.
- StoneWallV2Checks: PASS, 19 kiểm tra.
- FarmConstructionChecks: PASS, xây 3 ruộng, khai thác 750 thức ăn và xây lại.
- Ảnh xem trước: `docs/building-ruins-v1-preview.png`.
- Log: `docs/building-ruins-v1-rendered.log`, `-wall.log`, `-farm.log`
  cùng các file `.err` tương ứng.

## Lưu version

- `before/`: WorldRenderer trước cập nhật này.
- `integration-snapshot/`: mã tích hợp và scene kiểm tra sau cập nhật.
- Các version building-navigation và model berry trước đó được giữ lại.

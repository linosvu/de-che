# Sửa giật khi dân làm việc — 30/10/2026

## Nguyên nhân đã tái hiện

FPS trung bình cao không thể hiện việc một unit liên tục bị thay route. ResourceSystem và ConstructionSystem tính lại StandPoint theo vị trí đang thay đổi của dân mỗi tick. Điểm đứng còn bị A* snap theo clearance của grid; hệ thống so điểm đã snap với điểm StandPoint mới, vượt ngưỡng SameTarget 0,25 và gửi lại MoveUnits. Movement xóa memory/waypoint rồi lập đường lại. Đích công việc vì thế trôi liên tục, khác với lệnh move tới một điểm cố định.

Kiểm thử có grid thật, một dân đi tới nguồn, mang hàng về nhà chính rồi quay lại, trong 2.400 tick:

- Trước sửa: 2.382 lệnh di chuyển cho lấy gỗ; 2.382 cho thức ăn.
- Sau sửa: 5 lệnh cho mỗi ca, nộp được 20 tài nguyên và tiếp tục làm việc.
- Đi xây nhà: từ 464 lệnh xuống 1; nhà vẫn hoàn thành.
- Nhóm 12 dân: 60 lệnh tổng cộng qua 2.400 tick, nộp 240 gỗ hoặc thức ăn.

Các con số là số movement directive ở fixture, không phải số click, FPS hoặc số lần gọi nội bộ A*.

## Thay đổi

ResourceSystem.ApproachPoint giữ endpoint hiện tại khi dân còn đang đi, điểm đó vẫn ở trong tầm tương tác của đúng footprint và còn walkable. Khi bắt đầu chặng mới, tìm điểm có clearance phù hợp bán kính unit trên grid. Đổi nguồn, chuyển sang kho, hoàn thành chặng hoặc endpoint bị chặn vẫn cho phép chọn lại. ConstructionSystem dùng cùng quy tắc cho xây/sửa.

SelectionPanel trước đây xóa rồi dựng lại các ô nhóm unit mỗi tick. Nay giữ node khi thành phần lựa chọn không đổi, cập nhật nhãn/HP tại chỗ và tái sử dụng StyleBox của thanh máu. Khi thành viên/loại unit thay đổi, dựng lại để nút focus trỏ đúng unit.

## Kiểm chứng

- 212/212 test core PASS, gồm các trận AI dài, ca mới cho gỗ/thức ăn với 1 và 12 dân, ruộng, xây nhà và endpoint bị chặn.
- Build Godot C# thành công, không warning/error; project test còn warning nullable có sẵn ở StockpileTests.cs:92.
- PresentationChecks PASS, bao gồm node của bảng chọn được giữ qua 20 lần đổi HP; HP vẫn cập nhật và đổi thành viên vẫn dựng lại đúng focus.
- Kịch bản engine WorkerGameplayChecks chạy grid thực, renderer và HUD thực, chọn 12 dân rồi lấy gỗ, lấy thức ăn, xây nhà. Cấu hình giới hạn 144 FPS, time_scale 4 để đi qua nhiều chu trình nhanh hơn; không dùng FPS của ca tăng tốc này làm benchmark cho trận lớn.

Chạy lại: `dotnet test tests/simulation/DeChe.Core.Tests.csproj --no-restore`; Godot với scene `res://scenes/benchmark/WorkerGameplayChecks.tscn`. Kết quả engine lưu ở worker-gameplay-check.log và worker-gameplay-check.err.

Cần dừng và chạy lại phiên game đang mở để nạp assembly C# mới; build không tự thay logic trong tiến trình game đã nạp bản cũ.

## Kết quả engine cuối

`worker-gameplay-check.log`: WORKER_CHECK PASS; kho cuối 1.322 gỗ, 1.190 thức ăn (khởi tạo 1.000 mỗi loại, có trừ chi phí xây), nhà hoàn thành, 0 lần dựng lại ô nhóm dân trong lúc giữ lựa chọn. Tổng path_requests 143 cho fixture nhiều chặng/12 dân; đây là metric khác với movement directive của core tests.

Frame p99 7,683 ms, frame max 20,692 ms; tick avg 0,124 ms, emit avg 0,376 ms. File stderr rỗng. Ca này xác minh chu trình công việc ở quy mô 12 dân với time_scale 4 và giới hạn 144 FPS, không chứng minh mọi khung hình/trận lớn đều giữ 144 FPS.

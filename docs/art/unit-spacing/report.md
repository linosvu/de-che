# Khoảng cách đứng của dân và lính

Cập nhật31/10/2026. Đã tích hợp vào logic di chuyển và bản Godot C# đang dùng.

![Dân xây nhà và lính đứng tách nhau](building-and-soldiers.png)

Nguyên nhân: đội hình di chuyển đã có slot riêng, nhưng dân khi vào tầm làm việc dừng ở điểm gần nhất. Solver cũ chỉ tách unit đang đi; nhiều unit đã dừng cạnh nhau không tự giãn.

## Đã thay đổi

- Quân do người chơi điều khiển ở trạng thái nghỉ, xây hoặc thu thập tự giãn nhẹ, ưu tiên khoảng cách tâm **1,5 đơn vị**. Khoảng cách tăng theo bán kính đối với unit lớn. Đây là khoảng cách mềm, phụ thuộc chỗ đứng hợp lệ.
- Dân vẫn nằm trong tầm tương tác của công trình/tài nguyên. Nếu hướng tách đụng cạnh nhà, thử trượt dọc cạnh thay vì đi xuyên nhà hoặc liên tục đi ra/vào tầm làm việc.
- Giữ quy tắc né nhau khi đang đi và khả năng thu đội hình ở lối hẹp. Giữ nguyên bán kính vật lý/pathfinding trong dữ liệu, tốc độ và tầm đánh.
- Không tự dịch unit giữ vị trí, thế đứng yên/không đánh hoặc đang mang lệnh tác chiến. Bộ điều khiển AI tiếp tục quản lý vị trí chiến thuật và chỗ làm của quân nó; lớp tự giãn của người chơi không ghi đè các vị trí này.
- Khi đã ổn định, cache tư thế nghỉ và ngừng chạy bước giãn. Cache được làm mới khi vị trí, hành vi, lệnh/thế chiến đấu, mục tiêu công việc, số unit hoặc bản đồ vật cản thay đổi. Dùng spatial grid và các buffer tái sử dụng.

## Xác minh

- Thêm8 test khoảng cách: dân/lính/cung đứng nghỉ; dân xây ở góc và cùng cạnh phẳng; dân lấy gỗ; giữ vị trí; quyền điều khiển của AI.
- Toàn bộ suite **602/602 PASS**. Log kết quả: `docs/test-results/unit-spacing/unit-spacing-final.trx`.
- Scene `UnitSpacingChecks`: **PASS**, ba dân đang xây đạt1,5000đơn vị; ba lính nghỉ đạt1,5000đơn vị. Dân tiếp tục xây, lính đã ổn định không rung/trôi qua20tick tiếp theo.
- Build Godot:0 lỗi,0 cảnh báo. Các kiểm tra GPU/input cuối được ghi ở `docs/unit-spacing-check.log`, `docs/unit-spacing-occlusion.log`, `docs/unit-spacing-playground.log`.

Mã chính: `core/movement/LocalSeparation.cs`, `DefaultMovementAlgorithm.cs`, `IMovementAlgorithm.cs` và `core/simulation/WorldSimulation.cs` trong `de-che`. Fixture GPU: `de-che/scenes/benchmark/UnitSpacingChecks.tscn`.

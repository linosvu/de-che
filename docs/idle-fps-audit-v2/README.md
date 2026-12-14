# Rà soát FPS tái diễn — 2026-11-02

Không chỉnh mã gameplay trong lượt này. Đọc 3 bản F10 mới nhất và sao chép
autosave mới để đo lại trên mã hiện có.

- F10 16:10:59–16:11:37: 85,88 → 83,37 → 80,42 FPS trung bình.
- Frame p99: 27,08–28,48 ms; GPU p99: 3,09–3,31 ms.
- 217–219 unit, 344–348 tài nguyên; viewport 5412×2893, cửa sổ 2560×1369,
  debugger kết nối, VSync bật. Tick/emit average là số tích lũy cả phiên.
- Autosave 16:07:54: 218 unit, 501 công trình, gồm 308 ruộng và 66 cối xay.
  Các ruộng/cối xay thuộc player 1, không có bằng chứng do AI sinh ra.
- Replay core bằng bản DLL hiện tại: mean 5,95 ms/tick, p99 18,88 ms,
  max 22,88 ms; gather+build bình quân 3,92 ms, nền 8.000 lượt duyệt/tick.
  Đối chứng bỏ mọi công việc/AI: mean 0,328 ms/tick.
- Tiến trình game PID 20592 khởi chạy 14:47:34; DeChe.Core.dll hiện tại
  biên dịch 14:57:50, DeChe.dll 14:58:50. Chưa xác nhận phiên game đang mở
  đã nạp DLL mới; không thể coi số F10 đó là nghiệm thu bản sửa hiện tại.

Ưu tiên: người dùng lưu trận, dừng/chạy lại debug để nạp mã đã build,
tải save và đo F10 cùng góc ở 2× và 1×. Nếu vẫn có p99 cao, đo riêng đỉnh
gather/pathfinding và presentation/LOD; đồng thời xử lý render target lớn
do scale/DPI. Không dùng giới hạn FPS để che các frame vượt ngân sách.

Không tự đóng game, ghi đè save hoặc thay đổi trận của người dùng.

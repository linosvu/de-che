# Idle gather FPS fix v1 — 2026-11-02

## Nguyên nhân đã đo

Đọc bản sao autosave gần nhất của trận người dùng, không thao tác hay ghi đè
trận đang chạy. Snapshot: tick 119695, tốc độ 2×, 176 unit, 203 công trình,
823 nguồn tài nguyên, bản đồ 448×448 và 1 AI Normal.

Phần lớn unit đang idle nhưng vẫn giữ việc: 149 có GatheringResourceId,
6 có GatheringBuildingId, không có thợ đang xây. Số này là tham chiếu lệnh
đang giữ, không đồng nghĩa tất cả đang thực sự khai thác.

Trước sửa, tìm tài nguyên dùng hết 80.000 lượt duyệt ô mỗi tick. Mỗi truy vấn
đắt vượt giới hạn lại trả Deferred và lần sau khởi động lại từ đầu, nên không
chứng minh được mục tiêu không tới được và tiếp tục đốt CPU khi dân đứng chờ.

Đo core Debug đã bật Optimize, 40 tick warmup + 240 tick đo:

- Bản đầu: trung bình 24,11 ms/tick, gather+build 23,21 ms/tick.
- Lặp lại với counter: 23,88 ms/tick, đúng 80.000 lượt duyệt/tick.
- Đối chứng hủy mọi việc và AI trên bản sao: khoảng 0,21 ms/tick.
- Bản cuối đo tuần tự: trung bình 6,74 ms/tick, gather+build 5,23 ms/tick;
  nền dùng 8.000 lượt/tick. Giảm khoảng 72% thời gian core trung bình.

Đây là đo CPU mô phỏng từ autosave, không phải cam kết FPS tại góc camera
trong ảnh người dùng. Quân có thể tiến triển khác nhau sau thay đổi scheduler.

## Thay đổi

- Giữ frontier và chi phí A* của tối đa 4 tìm kiếm đang dở để tiếp tục qua tick.
- Nền tối đa 8.000 lượt/tick, mỗi tìm kiếm tối đa 4.000 lượt/lát.
- Lệnh gather mới vẫn được ưu tiên và có ngân sách ban đầu tối đa 80.000,
  giữ phản hồi khi click cây bị vây và chuyển sang mặt rừng phù hợp.
- Dùng trang điểm số 1.024 ô, cấp phát lười và generation stamp; không tạo
  lại hash table lớn cho mỗi lát tìm kiếm.
- Kết quả mục tiêu, mức tài nguyên và penalty đông dân được tính lại khi resume;
  không giữ lại một người thắng cũ có thể đã sai.
- Hủy continuation khi lưới/địa hình, tập goal hoặc vị trí bắt đầu thay đổi,
  worker rời trạng thái chờ, lệnh gather mới hoặc restore trận.
- Deferred tiếp tục ở tick sau thay vì nghỉ nhiều tick rồi khởi động lại.
- Không đổi tốc độ game, hiệu ứng, chất lượng hình ảnh, vị trí bãi tài nguyên,
  luật trả tài nguyên hoặc quyền sở hữu lệnh của dân.

## Kiểm chứng

- 916/916 core test đạt, lọc bỏ các suite tên Soak và Scale.
- 4 regression mới: slice tới cùng kết quả, tìm không tới được vượt giới hạn
  40.000 cũ, tính lại penalty của goal đã duyệt, hủy khi xuất hiện vật cản.
- Godot build đạt: 0 warning, 0 error.
- GATHER_RELOCATION_CHECK PASS: 3 dân tới B, 3 trả ở B, wood=30.
- MINING_DROPOFF_CHECK PASS: 24 lần trả, gold=240, stone=250.
- Replay Godot bằng renderer D3D12 thật, viewport 1152×648, camera cố định:
  pause 668,6 FPS; 1× 455,2 FPS; 2× 411,7 FPS. GPU median khoảng 0,65–0,76 ms;
  tick bình quân 4,16 ms ở 1× và 3,72 ms ở 2×. Đây là phiên benchmark riêng,
  không đo trực tiếp cửa sổ/góc nhìn của người dùng và không so trực tiếp với
  ảnh 43 FPS. Có 2 cảnh báo navmesh voxel hóa đã có từ scene Playground.

Mã đo, snapshot sao chép và log nằm trong `docs/idle-fps-audit-v1/`.
`core-final.log` là lần đo có chạy test đồng thời; dùng `core-final-serial.log`
cho kết luận trước/sau. Bản đo rendered dùng scene IdleSessionPerformanceV1.

## Lưu version và sử dụng

Bổ sung F10 từ phiên thật, người dùng đo lúc 15:50:23 ngày 02/11:
`docs/idle-fps-audit-v1/user-f10-capture.json`. 826 frame trong khoảng 8 giây,
103,07 FPS trung bình, frame p50 3,274 ms, p99 29,356 ms; GPU p50 2,983 ms,
p99 3,803 ms. 221 unit và 569 tài nguyên, khác snapshot đối chứng 176 unit.
Viewport thực 5412×2893, cửa sổ 2560×1369, logical viewport 1211×648,
MSAA enum 2, scale 1, VSync bật, debugger đang kết nối.
Tick average 3,735 ms và emit average 0,646 ms là thống kê tích lũy của phiên,
không phải phép đo riêng cửa sổ F10. Không coi đây là so sánh trước/sau cùng
điều kiện hoặc bằng chứng phiên thật chắc chắn đã nạp DLL mới. GPU nhẹ nhưng
frame p99 còn tăng; cần đo theo frame/stage nếu người dùng còn thấy khựng.

- `before/`: 4 file core trước bản sửa (GatheringPlanner/ResourceSystem được
  khôi phục đúng các dòng trước chỉnh trong bản sao để lưu baseline).
- `integration-snapshot/`: mã sau chỉnh và công cụ kiểm tra.
- Các version model/animation/tàn tích trước vẫn giữ nguyên.
- Lưu trận và chạy lại debug để nạp DLL mới, rồi tải lại trận đã lưu. Phiên
  đã mở trước khi biên dịch vẫn chạy mã cũ; không tự đóng hay restart phiên đó.

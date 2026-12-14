# Building navigation v1 — 2026-11-02

## Phạm vi

Hoàn thiện quy tắc di chuyển qua công trình theo trạng thái. Đây là bản cập
nhật navigation, không phải bản thay toàn bộ model/giai đoạn xây dựng.

## Hành vi

- Xem trước vị trí (Placing): không giữ đất và không chặn đường.
- Nhà/tường đã đặt móng, đang xây, tạm ngừng hoặc hoàn thành: giữ nguyên
  diện tích chặn đường, không phụ thuộc độ cao model hoặc tỷ lệ máu.
- Ruộng ở mọi giai đoạn xây dựng: quân đi xuyên qua được, nhưng vẫn giữ
  đất để ngăn xây chồng khi còn hoạt động.
- Ruộng cạn: đi qua được và có thể thay bằng công trình khác. Vị trí đặt
  công trình mới vẫn phải hợp lệ, bao gồm không đè lên quân đang đứng đó.
- Công trình/móng bị đánh hết máu: giải phóng walking grid ngay trong
  tick gây sát thương. Móng vẫn được ConstructionSystem dọn trong bước
  kế tiếp theo cơ chế cleanup/hoàn tiền hiện hành.
- Tàn tích tường tiếp tục chỉ là trang trí, không có collider chặn quân.

`BuildingState.OccupiesLand` tách việc giữ đất khỏi `BlocksMovement`.
Hai thuộc tính là dữ liệu tính lại, JsonIgnore; không đổi cấu trúc save.
Đất của móng hết máu có thể vẫn được giữ tới bước cleanup kế tiếp.
SimulationDiffProxy xuất `blocks_movement` cho collider của WorldRenderer;
vùng chọn/click công trình vẫn tồn tại kể cả khi quân được đi xuyên qua.

## Khi đường thay đổi

- Đổi revision lưới làm vô hiệu cache đường đi.
- Tính lại các tuyến đang chạy theo lượt quay vòng, giữ ô đích của từng
  quân và mục tiêu chiến lược; không tự đổi sang đánh tường.
- Dùng chung ngân sách lập đường với lệnh mới (runtime hiện tại 2 lượt/tick),
  với trần 16 lượt/tick cho nhánh cập nhật vật cản.
- Nếu không còn đường, không chạy tiếp theo các đỉnh cũ gây đi tới/lùi lui.
  Quân chờ tại vị trí hợp lệ, thử lại qua cơ chế recovery có giới hạn và
  dừng/báo bị chặn khi hết thời gian. Với tick 0.05s, GiveUpTicks=100 tương
  đương khoảng 5 giây không có tiến triển.
- Nếu đường mở lại khi lệnh còn đang chạy/chờ, tính lại và tiếp tục.
  Lệnh di chuyển đã bị kết thúc do hết thời gian không tự chạy lại sau đó;
  người chơi cần ra lệnh mới. Lệnh chiến đấu/AI do bộ điều khiển tương ứng xử lý.
- Việc tính lại đường trong recovery không ghi đè TargetPosition của một
  chặng chiến thuật đang giữ mục tiêu chiến lược.

## Kiểm chứng

- Core: 912/912 kiểm thử đạt, lọc bỏ các suite có tên Soak hoặc Scale.
- Bao gồm 15 ca BuildingNavigationV1Tests: trạng thái/giữ đất, lưu-tải,
  hoàn thành ruộng, đi xuyên ruộng, móng bị phá, đổi tuyến khi bị chặn,
  mở đường trước timeout, dừng khi bị bịt kín và ngân sách/mục tiêu chiến lược.
- Godot C# build: thành công, 0 lỗi và 0 cảnh báo.
- BuildingNavigationV1Checks: PASS, 9 kiểm tra collider và core grid.
- StoneWallV2Checks với renderer D3D12 thật: PASS, 19 kiểm tra.
- FarmConstructionChecks với renderer D3D12 thật: PASS; xây 3 ruộng,
  khai thác 750 thức ăn, thay ruộng cạn và tiếp tục khai thác.
- Các scene hồi quy tường/ruộng có chờ frame_post_draw nên cần renderer thật;
  chạy headless bị watchdog, không phải kết quả kiểm chứng thành công.

Log đạt nằm trong `docs/building-navigation-v1-*-verified.log` và
`docs/building-navigation-v1-*-rendered.log` (kèm `.err` cho renderer thật).

## Lưu version

- `before/`: mã đang có trước lần chỉnh này.
- `integration-snapshot/`: mã tích hợp sau khi kiểm tra.
- `changes.patch`: diff so với before, không bao gồm những thay đổi cũ khác
  trong working tree của project.

Không ghi đè model berry hoặc các bản model/animation cũ.

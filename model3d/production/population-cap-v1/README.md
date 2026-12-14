# Production population cap v1 — 2026-11-03

## Lỗi

TryEnqueue kiểm tra dân số khi thêm hàng đợi, nhưng Advance không kiểm tra
lại khi đào tạo/sinh unit. Các hàng đã nhận có thể tiếp tục sinh vượt trần,
đặc biệt khi nhiều công trình hoàn thành cùng tick hoặc nhà tăng dân bị phá.

## Sửa

- Mỗi tick sản xuất, lấy dân số thực tế từ unit sống và giới hạn từ công
  trình hoàn thành. Không tin số CurrentPopulation/PopulationCap cũ trong kho.
- Tổng hợp theo từng owner một lần và cập nhật ngay sau mỗi lần sinh. Nếu
  còn một chỗ trống, nhiều công trình cùng hoàn thành cũng chỉ sinh một unit.
- Khi đầy/vượt cap: giữ nguyên hàng đã trả tiền, thời gian còn lại và tiến
  độ; không sinh unit hoặc thử tìm lối ra. Có chỗ trống thì tự tiếp tục.
- ProductionPopulationBlocked độc lập ProductionHalted (lối ra bị chặn).
- SelectionPanel hiển thị lý do chờ, hỗ trợ VI/EN. Diff và renderer truyền
  trạng thái đến HUD. Không có cảnh báo lặp lại mỗi tick.
- Hủy hàng đợi vẫn theo quy tắc hoàn tiền hiện có; không trừ chi phí lần nữa.
- Save cũ vượt cap không bị xóa quân để ép xuống 200; chỉ chặn sinh thêm.
- Cờ chờ có JsonIgnore WhenWritingDefault để save cũ tiếp tục đọc được;
  save đang chờ lưu/tải và tự kiểm tra lại giới hạn ở tick sau.
- Đồng bộ về 0/0 khi owner không còn unit/công trình, tránh HUD giữ số cũ.
- Giữ luật hiện hành: mọi unit dữ liệu hiện tại chiếm một dân, hard cap 200.
  Hàng đợi chưa sinh không được tính là unit đang sống; vẫn được xếp nhiều
  mục khi còn chỗ như trước, nhưng không được sinh vượt giới hạn.

Production chạy trước combat/construction trong tick hiện tại. Nếu nhà tăng
dân bị phá sau bước sinh quân, quân đã sinh hợp lệ trước đó vẫn được giữ;
từ tick kế tiếp hàng đợi dừng theo cap mới. Không có thao tác xóa quân cũ.

## Kiểm chứng

- 926/926 core test đạt, không chạy suite tên Soak/Scale.
- 10 ca ProductionPopulationCapV1Tests: nhiều công trình, đầy/vượt 200,
  giảm/tăng chỗ ở, quân chết, chia theo owner, save/load, lối ra tắc,
  hủy hàng đợi, dân và quân dùng chung giới hạn, HUD reset.
- Cập nhật fixture SerializationTests có town center cung cấp dân số thật;
  test cũ tạo barracks cùng hàng đợi nhưng cap=0, vốn dựa vào lỗi bỏ kiểm tra.
- Godot C# build thành công, 0 warning/0 error.
- ProductionPopulationCapV1Checks: PASS, 7 kiểm tra logic/diff/renderer/HUD.
- ProductionSelectionChecks: PASS, 128 kiểm tra, 5 loại x 3 công trình.
- Log: `docs/production-population-cap-v1/`.

## Version

`before/` giữ các file trước sửa; `integration-snapshot/` giữ bản đã kiểm tra.
Các bản model, animation và tối ưu hiệu năng trước được giữ nguyên.

Lưu trận và chạy lại debug để nạp DLL mới rồi tải save. Không tự đóng phiên
game của người dùng. Nếu save đã 220/200, con số vẫn như vậy cho tới khi giảm
quân xuống dưới cap; hàng đợi không tạo thêm unit trong lúc đó.

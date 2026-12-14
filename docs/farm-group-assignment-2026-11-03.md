# Giao nhóm dân làm ruộng — 03/11/2026

Chọn dân, chuột phải vào một ruộng đã hoàn thành. Lệnh giao một người cho ruộng vừa bấm trước, rồi phân những dân còn lại vào các ruộng trống cùng phe trong bán kính 24 đơn vị tính từ ruộng vừa bấm. Mỗi dân ưu tiên ruộng gần mình; khoảng cách bằng nhau được phân xử theo ID để giữ tính xác định.

Không cần Ctrl và không có nút tự lấy dân rảnh. Chỉ dùng dân trong nhóm đã chọn. Ruộng đang có người làm (kể cả đang đi tới hoặc mang lương thực về kho) được giữ chỗ. Dân đã làm ruộng trong cụm giữ nguyên ruộng; dân dư giữ việc cũ. Bỏ qua ruộng của địch, cạn lương thực, chưa xây xong, bị phá hoặc cần sửa. Không tự gieo lại ruộng và không tự điều dân ở nơi khác.

Phần Ctrl chọn ruộng, viền chọn nhóm và nút giao dân thử nghiệm đã được bỏ. Chỉ luồng chuột phải gửi `distribute: true`; các lệnh GatherCommand hiện có vẫn giữ hành vi cũ nếu không bật cờ này, để bảo toàn AI và các hệ thống gọi trực tiếp.

Kiểm chứng:

- Build game thành công, 0 warning/0 error.
- 32 ca logic trong FarmConstructionTests, FarmDepletionTests và FarmDropOffTests chạy đạt. Vì NuGet cache của môi trường không còn các gói test cần thiết, dùng runner tạm trong `.tmp/farm-assignment-tests` để gọi các Fact/Theory với toàn bộ InlineData và assertion xUnit sẵn có; không phải một lượt VSTest thành công.
- Godot chạy `FarmMultiGatherChecks.tscn`: PASS 6 kiểm tra, gồm picking thực, chuột phải qua cầu nối C#, ba ruộng nhận ba dân, giữ lựa chọn dân, đánh dấu ruộng vừa bấm và bấm lặp không dồn dân dư.

Godot Mono ở ổ E có các DLL GodotSharp, nhưng lượt chạy từ môi trường công cụ báo không nạp được thư viện. Bộ runtime được sao chép đầy đủ vào `.tmp/godot-mono`, chạy với working directory của runtime đã mở được dự án và vượt kiểm tra tích hợp. `Start-Game.ps1` dùng bộ runtime này; thêm `-Editor` để mở editor, `-CheckFarms` để chạy kiểm tra. Launcher không đổi cấu hình hoặc nơi lưu game của người dùng.

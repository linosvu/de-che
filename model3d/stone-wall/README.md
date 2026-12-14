# Tường thành V2 — 01/11/2026

**Sửa tường trên đồi mới nhất: [Wall Terrain V3](terrain-v3/README.md).** Dân tìm phía tiếp cận được quanh móng, tường nối theo cao độ; dùng lại model V2. Bản trước được backup riêng.

**Cơ chế xây mới nhất: [Wall Placement V3](placement-v3/README.md).** Đã thêm preview từng ô/tổng đá, bắt thao tác thả chuột qua UI, Shift/Ctrl đặt tiếp và tiếp tục cả tuyến dang dở sau khi dân đổi việc. Model vẫn dùng V2 bên dưới. Chọn dân rồi chuột phải vào một móng tường chưa xong để xây tiếp các đoạn còn lại cùng tuyến; không trả đá lần nữa. Save cũ nhận các móng dang dở liền nhau, có giới hạn hàng xây.

Đã tích hợp vào game. Nguồn model độc lập: [v2/stone_wall_v2.blend](v2/stone_wall_v2.blend). Bộ trước thay đổi được lưu trong `v1-backup`; mã nguồn bản bàn giao trong `v2/integration-snapshot`. Model cũ của các công trình khác không thay đổi.

## Sử dụng

Chạy lại game, lên Phong Kiến, chọn dân → nút **Tường đá** trong bảng xây dựng → giữ chuột trái tại điểm đầu, kéo tới điểm cuối và thả. Ctrl giữ chế độ đặt để nối thêm tuyến; chuột phải hủy. Mỗi lượt kéo tối đa 20 đoạn, đường preview hiển thị đúng tuyến giới hạn này. Dân xếp hàng xây lần lượt; có thể nối vào đoạn tường cùng đội đã tồn tại mà không mất đá lần nữa. Khi gặp vật cản hoặc hết đá, tuyến dừng ở đó, không đặt các đoạn phía sau để tránh tạo lỗ hổng ngoài ý muốn.

## Cơ chế và cân bằng

- Tường có HP, giáp, dân xây/sửa, mất tài nguyên khi đặt móng, chặn đường cả hai phe, nhận sát thương quân công thành và mất chặn đường khi bị phá.
- Thông số dự án hiện tại: **900 HP, 8 giáp, 5 đá/đoạn, 10 giây xây cơ bản**, footprint 2 × 2 wu, mở từ Phong Kiến. Các giá trị HP/giáp/giá/thời gian giữ theo dữ liệu tường đã có; thay đổi thời đại từ Lâu Đài sang Phong Kiến.
- Đây là cơ chế theo hướng AOE II, không khẳng định sao chép toàn bộ cân bằng của một bản AOE. HP tường/cổng đã thay đổi theo phiên bản AOE, ví dụ [ghi chú chính thức Update 66692](https://staging.ageofempires.com/news/age-of-empires-ii-definitive-edition-update-66692/). Hiện chưa thêm nâng cấp Fortified Wall, giáp xuyên riêng hoặc cổng tự mở trong bản tường này.
- Quân công thành tiếp tục dùng bonus sát thương lên công trình hiện hữu. Không thêm luật miễn nhiễm khiến quân thường không thể phá tường.

## Model và hiển thị

18 GLB module: trụ/đoạn nối × nguyên/sứt vỡ/gạch vụn × 3 LOD. Mỗi module một material vertex palette, không texture. Blender kiểm tra module kín, normal nhất quán, xuất tam giác. Runtime ghép các module thành **một surface cho mỗi đoạn tường**, cache mesh theo mặt nối/trạng thái/LOD và chia sẻ vật liệu màu đội.

Tự nối 8 hướng trên lưới 2 wu, cùng đội và chênh cao dưới 0,8 wu. Các nối chéo thừa ở góc L được bỏ để tránh tạo mảng tam giác cắt góc. Đầu tuyến luôn là trụ đá có chân/cap hoàn thiện, không lộ mặt cắt phẳng. Tường vẽ theo lưới, không hỗ trợ hướng nối tự do ngoài 8 hướng.

Thân nguyên có màu tối dần khi mất HP. Dưới 45% HP chuyển sang module sứt vỡ; sửa lên trên ngưỡng này khôi phục hình nguyên. Phá hoàn toàn tạo gạch vụn, cập nhật mặt nối của các đoạn lân cận và mở ô đi lại ngay trong simulation. Gạch vụn chỉ trang trí, không collider, không picking; tự dọn sau 45 giây thời gian game, tối đa 128 đống, dọn sớm khi xây đè hoặc reset. Gạch vụn không ghi vào save; tường và hàng xây được save/load như công trình bình thường.

Đoạn thẳng nguyên: **412 / 268 / 208 tam giác** ở LOD0/1/2; đầu tuyến nguyên **280 / 208 / 148**. Không có rigid-body cho từng viên gạch. Chưa đo FPS với hàng nghìn đoạn.

## Kiểm chứng

- Build game: 0 warning/error.
- **856/856** kiểm thử mô phỏng đạt (trừ scale/soak dài), gồm 8 ca mới: bốn hướng kéo, vật cản, xây xong/lưu tải, phá bằng siege mở đường và giới hạn tuyến/thời đại. Kết quả: `docs/test-results/stone-wall-v2/stone-wall-v2.trx`.
- Godot renderer thật: **19 kiểm tra PASS**, nối thẳng/góc/chéo/đầu tuyến, ba LOD, hư hại, phá hủy/gạch vụn, reset và thao tác kéo chuột qua GameInputHandler tạo 5 móng/trừ 25 đá. Log `docs/stone-wall-v2-check.log`.

![Nguyên và hư hại trong game](v2/intact-and-damaged.png)

![Sau khi bị phá](v2/in-game.png)

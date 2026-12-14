# Sửa vùng click sau thay model

Ngày30/10/2026. Áp dụng trong project hiện tại.

Nguyên nhân: cây dùng đoạn trục chiếu lên màn hình với bán kính chọn36pixel, unit dùng một điểm với bán kính28pixel, nhà chính dùng hộp8×8 lớn hơn silhouette. Chuột phải còn tìm cây trước unit/nhà nên có thể ra lệnh lấy gỗ dù đang trỏ vào đối tượng khác hoặc khoảng đất trống cạnh cây.

Đã thay bằng một truy vấn `WorldRenderer.pick_at_screen` dùng ray từ Camera3D. Nhà và tài nguyên raycast vào tam giác của mesh LOD đang hiển thị, với đầy đủ transform/yaw/scale của instance. Dân dùng capsule thân tại vị trí nội suy và scale tương ứng, chọn được chân/thân/đầu; không dùng bán kính cố định28pixel. Truy vấn chọn giao điểm gần camera nhất giữa các loại đối tượng. Chọn bằng chuột trái, double click và lệnh chuột phải cùng dùng kết quả này. Khoảng trống trả về không có mục tiêu để lệnh di chuyển lấy đúng giao điểm mặt đất.

`VisualPicker.gd` cache TriangleMesh/BVH dùng chung theo mesh; chỉ truy vấn khi người chơi click, không tạo collider riêng cho hàng nghìn cây. Hộp NavBody và footprint di chuyển vẫn giữ nguyên; PickArea cũ của nhà không còn quyết định lựa chọn trong GameInputHandler.

## Xác minh

- `PickingChecks.tscn` render nhà màu đỏ/cây màu xanh để đối chiếu silhouette GPU với ray click. Kiểm tra rừng trước/sau nhà ở khoảng cách25/55/110, cửa sổ1600×900 với hai chế độ: tọa độ viewport1600×900 và viewport960×540 co giãn lên1600×900. Tổng49411 điểm bên trong vùng màu ổn định, gồm45721 điểm trống: **0 sai lệch**. Không kiểm tra pixel nằm sát mép antialiasing.
- Gọi GameInputHandler thật: click chân/thân/đầu dân; chuột phải chọn đúng ID cây và dân thu được gỗ; chuột phải đất trống cạnh rừng đặt target_position đúng tọa độ đất. **PASS**.
- `StaticAssetChecks`: **PASS**, LOD/chọn/khai thác/gốc cây/xuất dân/reset trận.
- `Playground --self-test`: lượt đầu kiểm tra đi tới đích lệch1,91wu; chạy lại đạt **PASS,0 lỗi**. Các kiểm tra chọn và lấy gỗ đều qua; không thay thuật toán di chuyển trong lần sửa này.
- `git diff --check`: đạt.

Log: `docs/picking-regression.log`, `docs/picking-static-check.log`, `docs/picking-playground.log`. Ảnh sau kiểm tra: [picking-fixed.png](picking-fixed.png).

Giới hạn: thân dân dùng capsule bao cơ thể, không raycast riêng từng ngón tay/công cụ đang chuyển động bằng VAT. Chọn nhà/cây khớp tam giác của LOD hiện tại. Chưa đo lại FPS toàn trận vì thay đổi này không thêm xử lý mỗi frame.

# Berry → Bụi dâu — tích hợp vào Deche

Ngày31/10/2026. Đã thay visual tài nguyên `food` trước hiển thị “Nai” bằng bụi dâu, đổi tên tiếng Việt thành **Bụi dâu**. Tiếng Anh là Berry Bush, hai câu hướng dẫn thu thập được cập nhật tương ứng.

## Phân tích model

Đã đọc `model3d/food/food_before_optimization.blend` qua Blender MCP: mesh955.306 vertex,1.910.608 tam giác, file75.719.279 byte, kích thước khoảng0,98×0,92×0,71. Không phù hợp nhân bản trực tiếp trong RTS.

Trong cùng thư mục đã có bộ faceted-v2 được chuẩn bị. Đã kiểm tra bằng Blender và dùng bộ đó để tích hợp, không ghi đè hoặc tự làm lại nguồn:

- LOD0:320 tam giác /427 vertex render /17.996 byte,11 quả.
- LOD1:148 tam giác /208 vertex render /9.952 byte,11 quả.
- LOD2:78 tam giác /100 vertex render /5.756 byte,6 quả.
- Hết quả LOD0/1/2:100/60/30 tam giác, chỉ còn tán lá.
- Một mesh/primitive/material mỗi GLB, COLOR_0 cho lá xanh/quả đỏ, opaque/backface culling, không texture hoặc UV. Sáu GLB tổng52.852 byte.
- Kích thước khoảng1,12m rộng,0,73m cao, origin ở chân, scale1. Không xuất collision guide/camera/đèn vào game.

File Blender dùng làm nguồn runtime: [primary_berry_faceted_v2.blend](../../../model3d/food/faceted-v2/primary_berry_faceted_v2.blend). Hướng dẫn tái tạo và kiểm tra topology đã có trong `model3d/food/faceted-v2/README.md` và manifest. Nguồn original SHA-256 `aad90e067a6e1b9eb789585024d68a3f34de1a96497c14438da8a25bdf74faca`; bản faceted `f68fe2dd34c9b2a6dd3a67f4053ba0b822775d14f6d355a37a0ab27e4cb12abd`.

## Triển khai

- Asset ở `de-che/assets/resources/berry/berry_lod0/1/2.glb` và `berry_depleted_lod0/1/2.glb`; manifest nguồn đi kèm.
- `StaticVisualCatalog` nạp sáu mesh một lần, dùng một material vertex color chung cho toàn bộ LOD và trạng thái; không tạo scene/node/collision trên mỗi bụi.
- WorldRenderer dùng sector MultiMesh đang có. Berry đứng ngay tọa độ tài nguyên, không còn offset1,45 của sphere placeholder; không co cả bụi theo lượng thức ăn còn lại. Yaw theo ID ổn định qua swap/save-load.
- LOD theo pixel render tại tâm sector, khoảng42/14px và hysteresis15%, đánh giá4 lần/giây cùng tài nguyên static. Không sinh thêm LOD tự động khi import; không import tangents/animation rỗng. Shadow bật cho bụi nhỏ để có điểm tựa mặt đất; không thêm pass silhouette cho mỗi bụi.
- Khi lượng thức ăn về0, chuyển sang tán không quả. Sau khi simulation xóa node, tán trống nằm trong batch trang trí riêng, không còn là mục tiêu gather và được xóa khi reset trận.
- Click/raycast dùng mesh thật và transform từng instance nên chọn được lá/quả đúng vị trí, không dùng điểm giữa sphere cũ. SelectionPanel lấy tên qua khóa `resource.food`.

## Phạm vi gameplay

Game hiện gom berry/các nguồn thức ăn trước đây dưới cùng `ResourceType.Food`, cùng nhãn “Nai”; chưa có subtype hình ảnh riêng cho cừu/heo/hươu. Vì vậy lần này thay cách hiển thị của **toàn bộ food resource node**. Không đổi số node, lượng thức ăn, vị trí spawn, footprint, collision/pathfinding, tốc độ thu hay hành vi trả kho. Ruộng là building riêng nên không bị biến thành bụi dâu.

Các hằng tên DeerAmount/SheepAmount/BoarAmount trong map generation vẫn giữ để không thay cân bằng map; chúng không còn quyết định tên hiển thị. Nếu muốn nhiều loài food tồn tại đồng thời, cần bổ sung subtype riêng trong dữ liệu trước khi tách visual.

Không sửa farmer hoặc animation trong nhiệm vụ này. Động tác thu hái vẫn là clip công việc chung hiện tại; chưa làm clip hái quả riêng.

## Kiểm chứng

- Godot import không có lỗi.
- `BerryAssetChecks`: PASS. Xác nhận số tam giác, COLOR_0, chân/chiều cao, một material dùng chung, LOD0→1→2, tên tiếng Việt trong SelectionPanel, ray chọn và lệnh chuột phải vào berry, thu đủ6 thức ăn và mang về mill, hết quả để lại đúng một bụi trống không thể thu, swap index và reset giải phóng batch.
- `PresentationChecks`: PASS.
- `StaticAssetChecks`: PASS cho nhà chính/cây/LOD/picking/stump/train/reset. Fixture được sửa thời gian chờ cạn cây theo nhịp1 wood/giây đã tồn tại trước nhiệm vụ; không đổi production code để làm test qua.
- `WorkerGameplayChecks`: PASS; lấy gỗ, lấy thức ăn, xây nhà; kho cuối1215 gỗ/1260 thức ăn, UI rebuild0, path_requests134. Ca dùng time_scale4/FPS cap144 để kiểm tra chức năng, không dùng số đó làm benchmark hiệu năng.

Log: `docs/berry-{import,check,presentation,static-regression,worker-gameplay}.log`. Không sửa C# hay core simulation; không chạy lại toàn bộ test core cho thay đổi visual/locale này. Chưa có benchmark FPS riêng cho hàng nghìn berry; không suy tăng FPS từ phần trăm giảm polygon của nguồn.

## Ảnh và lưu ý

[Ảnh trong renderer Godot](integration.png), có farmer làm mốc tỷ lệ. Đây là scene kiểm tra với ánh sáng màu/ambient trung tính; môi trường mỗi map có thể làm hình ảnh khác.

Tán đã cạn là trang trí tạm giống stump cây hiện tại, không được serialize riêng: save/load/new match sẽ dựng lại từ các resource còn sống. Không tự bổ sung tài nguyên hay phục hồi bụi đầy. Thu hái và tốc độ chỉ phụ thuộc simulation, không phụ thuộc việc nhìn thấy6 hoặc11 quả ở LOD nào.

Chạy lại game để nạp bộ model và gói locale mới. Để kiểm tra lại, chạy `res://scenes/benchmark/BerryAssetChecks.tscn` bằng GPU thật; thêm `-- --capture=<absolute.png>` để lưu ảnh.

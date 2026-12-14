# Tích hợp nhà chính level 1 và cây gỗ

**Cập nhật vùng click:** đã thay vùng chọn theo pixel/hộp nhà bằng ray theo hình học visual và độ sâu giữa các đối tượng. Xem [bản sửa và kiểm tra silhouette GPU](picking-fix.md).

Ngày 30/10/2026. Bộ nhẹ đã thay placeholder trong WorldRenderer và scene chơi của project `de-che`. Hai GLB chi tiết trong `model3d/home` và `model3d/tree` được giữ nguyên; renderer và JSON trước lần thay được lưu trong `model3d/static-before-integration`.

## Hình ảnh trong game

![Hai nhà chính màu đội, rừng và gốc cây sau khai thác](runtime.png)

![Bản đồ ngẫu nhiên với HUD và model mới](map-benchmark.png)

## Hành vi đã tích hợp

- Nhà chính: `de-che/assets/buildings/town_center`, LOD0/1/2 lần lượt 7996/1996/596 tam giác, texture 1024/512/256. Cờ, vạt trước và khiên dùng mask theo tám màu đội; mái và đá giữ màu nguồn. Material dùng chung theo đội và LOD, tiến độ xây dựng/mức hư hại dùng instance uniform.
- Pivot chân nhà nằm trên mặt đất; visual cao7,8 trong footprint8×8. Giữ Area3D để chọn và NavBody hình hộp. Khi xây, nhà tăng chiều cao từ mặt đất; nhà hoàn thành bị thương giữ nguyên chiều cao. Điểm xuất dân nằm ngoài footprint.
- Cây: `de-che/assets/resources/pine`, LOD998/300/80 tam giác. Mỗi sector dùng một MultiMesh cho cây; ba dáng bằng scale/yaw ổn định theo ID, dùng chung mesh và material. Không thêm node hoặc collider riêng cho từng cây. Va chạm di chuyển dùng footprint tài nguyên của simulation.
- Chọn được tán cây. Cây giữ kích thước khi đang chặt; khi gỗ về0 và tài nguyên bị xóa, hiện gốc36 tam giác bằng MultiMesh. Gốc chỉ trang trí, không cản đường hoặc nhận lệnh khai thác; được xóa khi bắt đầu trận mới.
- LOD dựa trên chiều cao chiếu lên màn hình, cập nhật mỗi0,25 giây: nhà220/80px, cây100/35px, hysteresis15%. Đổi cả mesh và material theo LOD. Cây giữ cấu hình không đổ bóng để giảm chi phí; nhà có bóng.
- Các tài nguyên khác và công trình khác tiếp tục dùng visual hiện có. Bộ này áp dụng cho nhà chính level1; chưa có model riêng cho các cấp tiếp theo.

Catalog: `de-che/nodes/visuals/StaticVisualCatalog.gd`. Renderer: `de-che/nodes/WorldRenderer.gd`. Shader màu đội: `de-che/assets/buildings/town_center/town_center.gdshader`. Đường dẫn GLB trong `de-che/data/buildings/town_center.json` đã trỏ đúng asset mới.

## Kiểm tra

Chạy Godot4.7.2 Mono, D3D12 Forward+, GPU RTX5060. Godot MCP không kết nối ở lượt này nên kiểm tra bằng Godot CLI và ảnh render thực tế.

- `StaticAssetChecks.tscn`: PASS. Kiểm tra ngân sách tam giác, một surface, albedo/normal, tám màu đội, pivot, ray chọn nhà/tán cây, footprint, construction/damage, ba mứcLOD, đổi chủ sở hữu, lấy gỗ đến hết tạo đúng một gốc, slot MultiMesh còn lại, xuất dân ngoài nhà và reset trận.
- Camera cách22/85/250 đơn vị cho kết quả LOD nhà/cây0/0,1/1,2/2.
- `WorkerGameplayChecks`: PASS, dân lấy tài nguyên và nộp kho, xây nhà; `FarmerVisualChecks`: PASS, giữ animation/VAT/LOD và động tác chạy đã có.
- `PresentationChecks`: PASS. `Playground` selftest: PASS,0 lỗi.
- Log nằm ở `docs/static-assets-{check,worker,farmer,presentation,playground}.log`. Import không còn lỗi parser; `git diff --check` đạt.

## Đối chiếu hiệu năng

Hai lượt cùng seed42, bản đồ512, hai đội,506 quân thực tế (500 yêu cầu cộng6 dân khởi đầu),5000 tài nguyên, HUD, camera benchmark, warmup3 giây và đo8 giây. Viewport thực tế **3200×1800** do DPI. Đây là một cặp lượt đo ngắn trên máy hiện tại, không phải cam kết FPS cho mọi cấu hình.

- Placeholder: frame trung vị1,063ms, p99=4,841ms, trung bình812FPS; draw calls trung bình136,1; tối đa297node. Frame dài nhất32,293ms.
- Model mới: frame trung vị1,096ms, p99=5,404ms, trung bình771FPS; draw calls trung bình121,1; tối đa233node. Có một frame45,572ms, không có frame trên50ms.
- Cả hai đạt gate FPS/tick/path và gate p99/realtime của benchmark. Model mới giảm khoảng11% draw calls và64node; hình học/texture chi tiết hơn làm frame tăng nhẹ trong lượt đo này. Không kết luận tăng tốc tổng thể. Baseline cũng preload catalog mới nên số RAM không đại diện cho chênh lệch dung lượng asset giữa hai phiên bản.

Log đầy đủ: `docs/static-assets-bench-before.log`, `docs/static-assets-bench-after.log`. Có thể dùng đối số `--placeholder-static` trong scene benchmark để đối chiếu lại; mặc định scene chơi bật model mới.

## Bảo toàn nguồn

SHA-256 GLB chi tiết sau tích hợp khớp trước khi tạo bộ nhẹ:

- Nhà `1F767802FBA2BF72B84493D2FB4258C41B5C20FE361B68216E2CBF1162308F53`.
- Cây `5AF0B56D3D2C9427B71E4BE52CCBD635B984C7015224E5D4A7B94D77BC337C10`.

Không chạy lại generator để thay asset thủ công nếu chưa lưu các chỉnh sửa nguồn thành phiên bản riêng. Quy trình tạo bộ nhẹ và ảnh từngLOD được giữ tại [báo cáo chuẩn bị](../static-assets-prepared/report.md).

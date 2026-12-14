# Wall Terrain V3 — 02/11/2026

Đã sửa xây tường qua địa hình đồi và nối hình học theo độ cao. `before/` lưu các file trước thay đổi; `integration-snapshot/` lưu bản bàn giao. Model Blender/GLB V2 vẫn dùng lại, không ghi đè nguồn model khác.

## Nguyên nhân đã tái hiện

1. ConstructionSystem chọn điểm đứng gần hình học bằng ApproachPoint. Với interaction radius 1 của tường, nhánh tìm quanh footprint cũ không chạy như tài nguyên radius 2. Khi đoạn tường/góc/đá che điểm đó, dân có thể cố đi tới một phía không tiếp cận được dù phía khác còn lối. Ca kiểm thử đồi có góc tường và đá kề móng thất bại trước sửa (UnderConstruction sau 1700 tick), hoàn thành sau sửa. Các tuyến trên dốc trống vẫn xây được trước sửa: không quy mọi lỗi cho độ cao.
2. Renderer bỏ nối giữa hai tâm tường chênh từ 0,8 wu. Các nửa thân tường cũ nằm ngang, không gặp nhau trên dốc. Đây là lỗi hiển thị riêng với lỗi tìm đường.

## Bản sửa

- ConstructionApproachPlanner tìm một điểm làm việc **có đường tới được** quanh footprint, đúng interaction radius, rồi lấy độ cao mặt đất tại điểm đó. Dùng cùng phép tìm mục tiêu có nhiều điểm đứng đã có trong ResourceSearch, không yêu cầu dân đi vào tâm móng bị chặn.
- Cache theo dân, công trình và revision của lưới; giữ điểm cuối khi đang đi, không tìm lại mỗi tick. Nếu đã mất route thì thử lại sau ít nhất 20 tick; không tìm được lối thì chờ 40 tick, hoặc tìm lại ngay khi lưới đổi. Mỗi lượt tìm giới hạn 24.000 ô, không tìm vô hạn. Cache xóa khi tải save; các công việc đã hủy/đơn vị chết được dọn.
- Dân không xây/sửa xuyên vật cản nằm giữa họ và footprint. Áp dụng cùng cách tiếp cận cho xây mới, sửa, xây tiếp và chuyển công trình trong queue.
- Hai nửa thân tường được shear theo nửa chênh cao giữa hai tâm, gặp nhau tại điểm nối. Trụ vẫn thẳng, phần chân kéo xuống để giảm khe hở với nền dốc. Nối cùng chủ tới chênh 1,6 wu; vách chênh lớn hơn giữ đầu tuyến riêng.
- Tiến độ dựng thân được đưa vào mesh thay vì scale cả trục Y sau khi đặt độ dốc. Độ cao nền/độ nghiêng không bị co theo tiến độ xây. Mesh tiến độ lượng tử hóa 20 nấc; chênh cao lượng tử hóa cm, cache dùng chung giới hạn 2048 tổ hợp.
- Không thêm tam giác, material hoặc object cho mỗi đoạn. LOD/state/đầu tuyến/hư hại/rubble giữ cơ chế cũ. Không thêm rigid body hoặc nền vật lý riêng cho tường.

## Giới hạn giữ lại

- Quy tắc đặt móng không đổi: vẫn kiểm tra ô đi được, nước, vật cản và chênh cao nền trong footprint tối đa 0,8 wu. Không ép xây trên vách đứng hoặc cho dân vượt qua vùng bị chặn.
- Nếu móng thực sự không có đường tới thì chờ; mở lối hoặc điều dân sang phía tiếp cận được rồi chuột phải móng để xây tiếp. Không tự hủy móng hoặc trừ tài nguyên lần nữa.
- Điểm tiếp cận có thể khác bản cũ, nhưng bán kính xây/sửa không tăng. Không sửa địa hình hoặc thuật toán khai thác tài nguyên trong lần này. Chưa đo FPS ở scene hàng nghìn đoạn.

## Kiểm chứng

- Game .NET build: 0 warning/error; Godot import không có lỗi GDScript/shader.
- **900/900 kiểm thử gameplay** đạt (không chạy soak/scale dài). TRX: `docs/test-results/wall-terrain-v3/wall-terrain-v3.trx`.
- 6 ca mới WallHillConstructionTests: lên/xuống dốc thẳng và chéo; móng phía sau góc tường có đá che phía gần; không có lối thì không spam PathBlocked, mở lối thì xây xong.
- WallTerrainV3Checks trên renderer thật: PASS; worker xây xong móng góc trên đồi, chênh cao trên ngưỡng cũ vẫn nối, endpoint nửa thân đúng cao độ, 3 LOD một surface/không tăng số tam giác, vertex và normal hữu hạn.
- Hồi quy Godot: StoneWallV2Checks 19 PASS; WallPlacementV3Checks 8 PASS; BuildingV1Checks 32 PASS trên hoạt ảnh Building V2 hiện tại.
- Log `docs/wall-terrain-v3-*.log` và `.err`; [ảnh scene kiểm tra](wall-terrain-v3.png).

## Cách kiểm tra trong trận

Chạy lại game để nạp mã mới rồi mở trận hoặc save cũ. Chọn dân và chuột phải một móng chưa xong trong tuyến đang bị dừng; nếu có đường tới một mặt khác, dân sẽ tìm lại điểm đứng và xây tiếp. Thử thêm tuyến lên/xuống đồi và tuyến chéo. Nếu bị đá/công trình/vách chặn hoàn toàn, cần mở lối hoặc điều dân sang phía bên kia.

Mã chính: `ConstructionApproachPlanner.cs`, `ConstructionSystem.cs`, `WorldSimulation.cs`, `assets/buildings/stone_wall/v2/WallVisualsV2.gd`. Scene kiểm tra `res://scenes/benchmark/WallTerrainV3Checks.tscn`.

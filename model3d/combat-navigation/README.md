# Combat/navigation V3 — 01/11/2026

Sửa hiện tượng quân tấn công bị tường mới chặn, liên tục phát lại lệnh đi và đổi trạng thái khi có dân/công trình trong tầm. Bản trước nằm trong `v2-backup`; snapshot bản bàn giao và manifest SHA-256 nằm trong `v3`.

## Nguyên nhân đã tái hiện

1. Attack-move giữ đích chiến lược trong `TargetPosition`; combat so đích truy đuổi với waypoint cuối. Khi đợi ngân sách tìm đường, waypoint rỗng; khi đường bị chặn, waypoint có thể kết thúc trước đích. Combat nhận nhầm đó là cần lệnh mới và liên tục thay route/đưa lại vào hàng đợi.
2. Lệnh hành quân phát trước combat trong cùng tick có thể được movement xử lý sau khi combat đã chuyển quân sang Attacking, làm trạng thái đánh bị ghi đè. Registry hình ảnh chọn activity và mốc bắt đầu animation từ Behavior, nên việc đổi trạng thái liên tục có thể làm animation khởi động lại. Kiểm thử xác nhận xung đột trạng thái; không khẳng định mọi dạng nhấp nháy hình ảnh đều có chung nguyên nhân.
3. Cung thủ đánh công trình có nhánh vừa lùi vừa bắn. Lệnh lùi cần được giữ có chủ đích, nhưng cũng phải có nhịp lập kế hoạch và không để HitUnit ghi đè dữ liệu kế hoạch mới bằng bản UnitState cũ.

## Bản sửa

- Lưu `ChaseGoal` và `ChasePlanTick` trong CombatIntent, độc lập đích chiến lược và waypoint.
- Không phát lại truy đuổi chỉ vì route chưa được tính hoặc kết thúc ngắn; giữ tuyến đang chạy khi đích truy đuổi lệch không quá 1 wu.
- Thời gian giữa hai lần lập kế hoạch chase/retreat tối thiểu 20 tick (1 giây mô phỏng). Cùng một đích mà quân đã đứng Idle sau một lần thử thì chờ tới 60 tick trước khi thử lại. Recovery vật cản của movement vẫn hoạt động như trước; đây không phải cơ chế lập lại tất cả đường ngay khi tường xuất hiện.
- Sau combat, lọc quân đã có pose Attacking ra khỏi lệnh march cũ cùng tick. Lệnh Move mới của người chơi vẫn được giữ. Ranged retreat dùng priority 2 để phân biệt với march cũ, được giữ và có throttling.
- HitUnit nhận state mới nhất sau khi lập kế hoạch lùi.
- Hai field mới optional trong save để không làm thay đổi checksum save cũ khi thiếu; được tính vào state hash khi có.
- Không sửa mesh, shader, AI target priority hoặc giả lập frame animation để che hiện tượng.

## Kiểm chứng

Trước sửa, mô phỏng 12 quân hỗn hợp, 500 tick, tường sinh ở tick 30 và dân vào tầm ở tick 80:

- Attack-move: 1.508 lệnh đi, 575–581 path requests.
- Đánh công trình, tường kín: 633 lệnh đi, 245 lần đổi Behavior sau tick 100, 1.391 path requests.
- Đánh công trình, còn đường vòng: 81 lệnh đi, 154 lần đổi Behavior.

Sau sửa, cùng fixture:

- Attack-move: khoảng 33 lệnh đi; Godot ghi nhận 22 lần đổi Behavior.
- Đánh công trình, còn đường vòng: 31 lệnh đi, 60 lần đổi Behavior.
- Tường kín trong core: 57 lệnh đi, 114 lần đổi Behavior; có chờ/đi lại và ranged retreat hợp lệ, không yêu cầu quân hoàn toàn đứng yên.
- Không còn lệnh march ngoài retreat đè lên pose Attacking trong bốn ca core và hai ca Godot.
- Toàn bộ regression trừ scale/soak dài: **860/860 PASS**, gồm 4 ca mới `DynamicWallCombatTests`. Kết quả `docs/test-results/combat-navigation-v3/combat-navigation-v3.trx`.
- Renderer Godot thật: `DynamicWallCombatV3Checks` PASS cho cả attack-move và đánh công trình; 13 unit được render (12 quân + 1 dân). Logs: `docs/combat-navigation-v3-attackmove.log`, `docs/combat-navigation-v3-ordered.log`.
- Hồi quy có kiểm tra lệnh Move ngắt combat, nhóm công trình ổn định và cung thủ lùi bắn. Các bài này đã giúp phát hiện và sửa trường hợp lọc nhầm lệnh Move/retreat trong quá trình triển khai.

Các số liệu là fixture kiểm soát, không phải đo FPS trận thật. Chưa thêm cơ chế tự phá tường để tiếp tục lệnh đánh một mục tiêu nằm sau tường. Khởi động lại game để nạp bản core mới; save hiện có không bị ghi đè.

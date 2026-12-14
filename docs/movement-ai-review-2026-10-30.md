# Rà soát và sửa di chuyển / AI — 30-10-2026

## Kết luận kỹ thuật

Vấn đề chính nằm ở việc thực thi và duy trì đường đi, phân bổ đích đội hình và đồng bộ vật cản. Chỉ đổi A* sang thuật toán khác sẽ không xử lý được các lỗi này. Đợt sửa này giữ kiến trúc simulation C# độc lập với Godot, sửa các lỗi đã tái hiện và tăng kiểm tra trên cả lưới C# lẫn navmesh thật.

Đây là bản sửa nền tảng di chuyển, chưa phải một hệ điều quân đầy đủ tương đương AoE II. Không có căn cứ để khẳng định đã sao chép thuật toán nội bộ của AoE II hoặc DINO.

## Luồng hiện tại của project

- `GameInputHandler.gd` nhận lệnh người chơi; `AIController` tạo lệnh cho máy.
- `WorldSimulation` xử lý kinh tế, xây dựng, chiến đấu, tuần tra rồi gọi movement trong tick 0,05 giây.
- `DefaultMovementAlgorithm` tạo tuyến dùng chung và ô đích cho nhóm; `GroupRoute` quản lý tiến độ cùng làn di chuyển.
- `LocalSeparation` xử lý các thân unit gần nhau qua spatial hash.
- Khi chơi bản đồ, `GridBackedPathService` dùng A* 8 hướng trên ô 0,5 đơn vị, với footprint nhà / tài nguyên. Các scene thử nghiệm M2 dùng dịch vụ navmesh của Godot.
- `SimulationManager` và `SimulationDiffProxy` chuyển kết quả sang Godot; `WorldRenderer.gd` hiển thị và nội suy.

Phần core tách engine là nền tảng tốt để kiểm thử và giữ kết quả xác định. Các điểm còn yếu là nhiều nhánh state phải đồng bộ với nhau, AI giao chiến chủ yếu tạo lệnh riêng lẻ, và kiểm tra hiệu năng trên đất trống không đại diện cho một trận nhiều vật cản.

## Các lỗi đã sửa

1. **Attack-move mất tuyến sau một tick.** `PruneMemory` trước đây chỉ giữ `Moving`, xóa `AttackMoving`. Test tái hiện lính chỉ đi 0,2 đơn vị rồi đứng. Nay giữ cả hai trạng thái.
2. **Đẩy lính đứng yên nhưng không cập nhật simulation.** Solver trả vị trí mới của idle blocker nhưng movement chỉ công bố unit có proposal. Nay công bố các vị trí bị đẩy; `HoldPosition` vẫn giữ nguyên. Unit đã xếp đúng ô được ghi nhận để không bị đẩy trôi trong lúc đồng đội tiếp tục xếp hàng.
3. **Đích bị chặn làm mất đường vòng.** Nhánh fallback dựng thẳng từ đầu đến đích thay thế, bỏ đường A* đã vòng qua tường / rừng. Nay giữ đường hợp lệ hoặc tìm lại đường thật đến điểm thay thế.
4. **Nhầm đích chiến thuật với đích chiến lược.** Điều kiện đến nơi dùng `TargetPosition` dù `KeepGoal` đang giữ một đích attack-move khác. Nay kiểm tra theo goal của chặng hiện tại.
5. **Tải save giữ tuyến cũ hoặc mất route memory.** Thêm reset trạng thái tạm khi restore và tái tạo chặng cho unit còn đang di chuyển.
6. **Cache dùng chung đường không an toàn.** Trước đây ghép tọa độ theo ô 2 đơn vị và bỏ bán kính unit. Nay dùng tọa độ chính xác cùng bán kính; layout vật cản đổi thì vô hiệu cache. Đổi lại, số cache hit có thể giảm; chia sẻ đường số lượng lớn nên thực hiện ở tầng tuyến nhóm.
7. **Vật cản không đồng bộ vòng đời.** Ghi footprint theo entity ID, tránh cộng trùng khi hoàn thành công trình; xóa đúng footprint khi phá nhà / hủy site / cạn tài nguyên; khôi phục lại khi tải save. Refcount vẫn bảo vệ vùng có nhiều vật cản chồng nhau.
8. **Đích vây công trình thay đổi khi lính vòng đường.** Nay giữ tuyến tiếp cận đang hợp lệ thay vì tính lại theo góc tiếp cận mỗi tick. Kịch bản kiểm tra 600 tick chỉ cần 2 yêu cầu đường đi.
9. **Ô đội hình gần tường bị đẩy quá xa.** Co khoảng cách khi vùng quanh đích bị vật cản chiếm; chỉ chọn ô nối được với điểm cuối tuyến. Khi co, dùng chung một lưới ô thay vì trộn ô vuông với ô tam giác, tránh làm mất sức chứa. Test mới kiểm tra 20 unit nhận đích trong bán kính 4.
10. **A* cấp phát mảng theo toàn bản đồ mỗi truy vấn.** Thêm kiểm tra đường thẳng hợp lệ trước tìm kiếm; dùng ArrayPool cho các mảng scratch khi phải chạy A*. Giới hạn số node mở rộng và luật chống cắt góc vẫn giữ nguyên.

## Kiểm chứng và cách đọc kết quả

Thêm `MovementRegressionTests.cs` cho attack-move, idle yielding / hold, đường vòng đến đích bị chặn, tactical goal, restore, cache, thay đổi vật cản, bộ nhớ A*, AI địch vòng tường, vây công trình, cửa hẹp và đội hình gần tường.

Godot .NET build thành công. Chuỗi đổi lệnh Playground trên engine thật đã PASS sau bản sửa phân bổ ô: bước lớn nhất 0,230 đơn vị/tick, trôi sau khi dừng 0,000; lệnh lâu nhất 656 tick trong lần đo đó.

Mẫu INF trong phép đo bước nhảy M2 là ID của trận cũ được đọc trong callback khởi tạo tick 0. Harness đã bỏ mẫu khởi tạo và tọa độ không hữu hạn, không nới tiêu chí bước nhảy cho unit thật.

Test bản đồ mẫu trước đây yêu cầu 256 trong khi `maps/skirmish.json` hiện là 448. Cập nhật assertion và giới hạn số tài nguyên theo kích thước fixture hiện tại.

Sau khi đăng ký đầy đủ footprint nhà mới, diễn biến kinh tế / sản xuất thay đổi. Trận soak mẫu không kết thúc trong 112.000 tick nhưng có kết thúc khi cho phép 160.000 tick. Đã ghi rõ thay đổi giới hạn này trong test; nó không chứng minh AI thắng nhanh hơn hoặc throughput tốt hơn. Assertion vẫn đòi trận kết thúc bằng điều kiện thắng.

Các gate 1.000 / 3.000 unit dùng StraightLinePathService, không bao gồm render, rừng dày hoặc hàng nghìn A* chạy đồng thời. Không suy diễn kết quả gate này thành FPS hoặc cam kết tải cho trận thật.

## Thứ tự phát triển tiếp theo

1. **Ngân sách tìm đường theo tick.** Hiện A* vẫn chạy đồng bộ; khi nhiều lính cùng repath, số query có thể tạo spike. Nên có hàng đợi ưu tiên, xử lý giới hạn thời gian / số node mỗi tick, hủy request cũ khi lệnh đổi.
2. **Đơn vị điều khiển theo tiểu đội.** AI hiện chia mảng `AttackCommand`, nhưng `CombatSystem` vẫn chuyển phần lớn thành `MoveUnits` đơn lẻ. Nên có trạng thái tập kết → hành quân theo tuyến chung → triển khai → giao chiến; giữ riêng mục tiêu chiến dịch và mục tiêu cục bộ.
3. **Chỗ đứng giao chiến có reservation.** Chọn slot quanh footprint công trình và vòng cận chiến; lính xa giữ cự ly và tránh chen vào cùng điểm. Tách quyền giữ slot khỏi va chạm vật lý để tránh nhiều unit cùng muốn một chỗ.
4. **Nhường đường trước va chạm.** Solver hiện chủ yếu xử lý chồng lấn ở vị trí đề xuất. Cần dự đoán va chạm, ưu tiên ổn định khi hai luồng gặp nhau và cơ chế nhường ở cửa hẹp. Không mặc định bật avoidance cho mọi node: phải đo chi phí và giữ tính xác định.
5. **Đích không tới được và clearance.** `FindNearestReachable` thực tế tìm ô gần nhất có thể đứng, không bảo đảm cùng vùng liên thông. Nhánh A* pad=0 vẫn có rủi ro đường không đủ bề rộng. Cần phân vùng liên thông, kiểm tra bán kính trên đoạn di chuyển và trạng thái thất bại có cooldown để AI đổi mục tiêu.
6. **Benchmark trận thật.** Đo p50/p95/p99 tick, thời gian A*, số query / tick, số lần repath / unit, thời gian không tiến triển và tỷ lệ đến đích trên map 448/512 có rừng, xây / phá nhà, hai phe đánh nhau và đổi lệnh liên tục. Lưu seed để tái hiện.

## Tài liệu tham khảo

- Dave Pottinger, [Coordinated Unit Movement](https://www.gamedeveloper.com/programming/coordinated-unit-movement): tách tìm đường khỏi thực thi đường đi, chú ý phối hợp và chi phí CPU cho nhiều unit.
- Dave Pottinger, [Implementing Coordinated Movement](https://www.gamedeveloper.com/programming/implementing-coordinated-movement): dự đoán va chạm và phối hợp nhóm. Dùng làm nguyên tắc thiết kế, không coi là mô tả chính xác mã nguồn AoE II hiện tại.
- Godot, [Using NavigationAgents](https://docs.godotengine.org/en/stable/tutorials/navigation/navigation_using_navigationagents.html): việc di chuyển thực tế thuộc mã của game; cập nhật đường quá thường xuyên có thể khiến agent dao động.

# Rà soát và tối ưu hệ thống DeChe — 30/10/2026

## Mục tiêu và phạm vi

Mốc người dùng chọn: 60 FPS, 5.000 unit, 12.000 tài nguyên trên máy hiện tại. Đo gameplay hiện có: unit và cây dạng mesh đơn giản, mô phỏng kinh tế/chiến đấu, AI, chọn lính, minimap và HUD. Đây là stress test vượt giới hạn dân số trận bình thường; không thay đổi luật population cap để đạt số lượng đó. Chưa nghiệm thu model có skeleton, animation, texture dung lượng lớn hoặc multiplayer.

## Đánh giá kiến trúc

Giữ core C# độc lập với Godot. Luồng hiện tại là input/AI → command → WorldSimulation ở tick 0,05 giây → SimulationDiff → renderer/HUD. Chưa có bằng chứng cần viết lại toàn bộ sang ECS hay thay engine. Các điểm nghẽn đo được nằm ở phân bổ công việc, cấp phát bộ nhớ, số lần qua biên C#/GDScript và số lệnh vẽ UI.

Tái cấu trúc có giới hạn: thêm UnitRenderBuffer và UnitRenderRegistry cho presentation; giữ quyền sở hữu trạng thái ở core. Presentation dùng vị trí nội suy, simulation vẫn là nguồn tọa độ chính thức. Adapter dictionary cũ được tạo lười để tương thích giao diện hiện có.

## Những thay đổi đã triển khai

### Lập đường và điều quân

- Sửa attack-move mất route, fallback xuyên vật cản, đẩy lính idle không công bố vị trí, mục tiêu siege đổi liên tục và footprint nhà/tài nguyên không đồng bộ vòng đời. Chi tiết và các bước tái hiện trong movement-ai-review-2026-10-30.md.
- A* dùng trang nhớ 1.024 ô và generation stamp; tái sử dụng heap/parent/cost thay vì xóa mảng toàn bản đồ mỗi truy vấn. Có đường tắt khi nhìn thẳng được đích. Runtime grid dùng weighted heuristic 1,15; đây là đánh đổi chất lượng đường/tốc độ, không khẳng định đường ngắn nhất tuyệt đối.
- Cache độ trống quanh ô cho bán kính phổ biến, cập nhật tăng/giảm theo footprint chồng lấp. Cache đường bị vô hiệu khi revision vật cản thay đổi, phân biệt tọa độ và bán kính chính xác.
- Runtime grid xử lý tối đa hai công việc lập đường mỗi tick, theo thứ tự xác định; giữ tuổi chờ khi thay lệnh để nhóm cuối hàng không chờ mãi; lệnh move/attack-move người chơi được ưu tiên trước hàng AI. Stop và lệnh mới hủy token cũ. Ngân sách này giới hạn số job, chưa giới hạn thời gian cứng của một A*.
- Nhóm chia sẻ hành lang và giữ làn/ô đích; bỏ việc tìm đường nối riêng cho mọi lính ngay lúc nhận lệnh. Recovery dùng chung ngân sách lập đường. Lệnh AI đánh công trình hành quân theo nhóm 25 rồi chuyển sang tiếp cận/chiến đấu cục bộ.
- Khi có ít nhất 512 lính trên grid, tính proposal bước đi theo các lô 64 trên tối đa nửa số logical processor. Mỗi worker chỉ đọc grid/route và cập nhật memory riêng của unit; join trước khi resolve va chạm hay ghi world, rồi công bố theo thứ tự ban đầu. Navmesh Godot vẫn chạy tuần tự. Test 768 lính qua 64 tick với đổi đích đối chiếu vị trí, góc, behavior, stuck và waypoint chính xác với bản tuần tự. Đây là song song một pha độc lập, không chuyển toàn bộ simulation sang worker.
- Solver tránh nhau dùng chỉ số thân lính liên tục, spatial hash và buffer tái sử dụng; vẫn xử lý theo ID ổn định, hai lượt, không đẩy HoldPosition. Tái sử dụng waypoint tail khi tiến độ chưa qua đoạn mới.
- AI chiến lược Normal quyết định mỗi 5 tick, Easy mỗi 10 tick; combat vẫn chạy mỗi tick. Đây là giảm tần suất quyết định, có độ trễ phản ứng tối đa tương ứng, không giảm tần suất đòn đánh.

### Simulation và bộ nhớ

- Spatial index cho tài nguyên/nhà dựng lười khi có người đọc thay vì chèn lại 12.000 đối tượng tĩnh mỗi tick. Unit index động vẫn được cập nhật.
- Fog đánh dấu theo unit/nhà một lượt cho các chủ sở hữu; dân số tổng hợp một lượt. Không chạy solver separation khi không có lính đang đi.
- Tái sử dụng các dictionary, danh sách ID, vị trí và bộ đệm; cấp kết quả đúng sức chứa để tránh bước nhảy lên Large Object Heap ở khoảng 5.000 update.
- Capture và Restore tự sở hữu các collection có thể thay đổi: waypoint, patrol/build order, damage bonus, hàng sản xuất, danh sách dân xây, research set và fog pixel. Tránh snapshot bị trận đang chạy sửa ngầm.
- Manager chạy tối đa một tick mỗi frame để tránh chuỗi catch-up chặn input/render. TickSystem giữ backlog có giới hạn và thứ tự tick cố định. Khi quá tải nặng, thời gian mô phỏng có thể chậm; không được dùng FPS để che hiện tượng này, benchmark có thêm tick/giây.

### Rendering, tải và HUD

- Nội suy và ghi transform MultiMesh bằng buffer C# theo batch, thay hàng nghìn lời gọi GDScript/native mỗi frame. Registry áp diff trực tiếp managed-to-managed một lần/tick; metadata chỉ chuyển dictionary khi UI thực sự cần.
- Unit batch theo loại/chủ sở hữu; tài nguyên batch thêm theo chunk, dùng mesh chung. Đổi sức chứa MultiMesh sao chép buffer hiện hữu; bảo toàn transform/scale/facing và swap-remove.
- Hàng tạo resource dùng con trỏ đầu hàng thay pop_front; công việc tạo tài nguyên tiếp tục chia qua frame. Báo cáo cả số đang chờ để không tuyên bố nhanh khi chưa dựng đủ scene.
- Minimap cập nhật 10 Hz; dot unit gộp theo màu/kích thước thành draw_multiline. Tài nguyên bake thành texture theo tọa độ thế giới, xoay texture khi camera xoay. Không bake lại toàn bộ cây chỉ vì đổi yaw.
- Đồng hồ HUD chỉ định dạng lại khi số giây đổi. FPS đo bằng đồng hồ monotonic; CPU hiển thị thời gian process (ms), không gắn phần trăm CPU hệ điều hành cho một phép chia ngân sách frame.
- Metadata lấy lười vẫn cập nhật pose chính thức từ packed motion trước khi trả UI; tránh vị trí cũ khi chưa có full-state diff mới.
- Hàng sản xuất dựng style một lần và chỉ cập nhật nhãn/tooltip khi nội dung đổi. ProgressBar được gắn parent ngay khi dựng HUD, tránh node mồ côi khi chưa mở hàng sản xuất. Texture minimap cập nhật lại vùng dữ liệu thay tái tạo khi kích thước không đổi.
- Cảnh báo tự hết hạn trong danh sách tối đa năm dòng, bỏ timer lambda giữ node đã giải phóng. Signal locale dùng method có vòng đời rõ ràng.

## Kiểm chứng và giới hạn

- Toàn bộ 205 test core đã đạt, gồm các trận AI chạy dài; không bỏ assertion phân thắng bại.
- Build Godot C# thành công, không warning/error. Project test có warning nullable sẵn ở StockpileTests.cs:92.
- M2: 10/10 kịch bản đạt, không xuyên tường trong các ca có kiểm tra, bước nhảy và sai lệch hiển thị tối đa 0,230; kiểm tra request đường có giới hạn đạt.
- Playground self-test, PresentationChecks và RenderBufferChecks đều PASS. GPU check xác minh ma trận/scale không đều, nội suy, swap-remove, tăng sức chứa unit/resource và phép chiếu minimap theo nhiều góc yaw. Presentation check gồm vị trí metadata khi chỉ cập nhật motion và giải phóng thanh tiến độ chưa sử dụng.
- Lượt Playground verbose cuối không còn cảnh báo RID/ObjectDB leak đã thấy ở bản trước; log system-hud-lifecycle-fixed.log. Chỉ kết luận cho lượt kiểm tra này, không thay thế soak bộ nhớ dài giờ.
- Benchmark GPU dùng Godot 4.7.2, D3D12 Forward+, độ phân giải được ghi theo từng lượt đo, i5-12400F và RTX 5060. Không chạy benchmark song song với test CPU/GPU khác.
- FPS mới dùng thời gian tường monotonic. Baseline cũ dùng delta engine có thể bị clamp khi frame rất dài; không lấy tỷ lệ tăng tốc chính xác từ hai đồng hồ khác nhau.
- Random-map benchmark có AI và ra lệnh cho các nhóm mỗi 5 giây. Không đồng nghĩa 5.000 lính cùng giao chiến cận chiến trong một điểm; camera quét zoom 10–80, batching/culling vẫn có hiệu lực.

## Số đo cuối và kết luận nghiệm thu

**Đạt mốc FPS trung bình; chưa đạt 60 FPS ổn định theo p99.** Không được lấy FPS trung bình để kết luận không còn khựng.

Lượt chính: `perf-system-final-1080p.log`, đo 60,001 giây trên map random 256, seed 42, Normal AI, HUD bật. Tên file phản ánh kích thước cửa sổ yêu cầu. **Log API texture ghi 3200×1800 nhưng PNG lưu ở cuối lượt có header 1920×1080.** Có sai khác kích thước trong môi trường HiDPI/resize chưa được giải thích đầy đủ; không đồng nhất hai số đo hoặc khẳng định chính xác số pixel render trong toàn bộ lượt. FPS dưới đây ứng với cấu hình cửa sổ yêu cầu `--resolution 1920x1080` trên máy này, không phải số đo chuẩn hóa chéo độ phân giải.

- Yêu cầu spawn 5.000 lính; cuối lượt còn 5.002 unit tổng cộng, gồm dân có sẵn/diễn biến trận. Renderer có đủ 5.002 unit và 12.000 tài nguyên, không còn tài nguyên chờ dựng.
- FPS trung bình **306,13**; 1% low (được định nghĩa trong harness là 1000/p99) **39,42**; p50 **1,820 ms**, p99 **25,371 ms**; frame dài nhất **114,875 ms** ở khoảng 4,56 giây sau khởi tạo. Có 42/18.368 frame trên 33,3 ms, 6 frame trên 50 ms.
- Mô phỏng **1.200 tick / 60 giây**, gần **20,00 tick/giây**. Tick trung bình **15,92 ms**, tối đa **51,99 ms**; emit trung bình **2,58 ms**, tối đa **5,78 ms**. Gate trung bình FPS đạt; gate tick max dưới 50 ms và gate p99 dưới 16,67 ms chưa đạt.
- 2.655 unit có vị trí cuối cách vị trí ban đầu ít nhất một đơn vị. Đây là kiểm tra game có tiến triển, không chứng minh mọi unit đều hành quân thành công; stress fixture rải thêm cây có thể tạo vùng không nối được. Các ca đi qua khe/đi vòng/đổi lệnh được kiểm chứng riêng bằng regression và M2.
- Khoảng **140 draw call/frame**, tối đa 161; tối đa **190 node**. Godot tracked static memory tối đa **157,68 MiB**; chỉ số này không bao gồm đầy đủ managed heap, VRAM hoặc tổng working set của process.
- Renderer dựng đủ scene sau **3,443 giây** tính từ mốc harness; frame startup dài nhất **993,677 ms**. Khởi tạo map/spawn hiện vẫn đồng bộ, còn dư địa tối ưu tải; không tuyên bố tải không khựng.
- Movement chiếm trung bình **10,87 ms/tick**: plan **3,13**, follow **1,27**, separation/publication **5,41**, recovery **0,30**. Một phần overhead chuẩn bị/công bố nằm ngoài các nhãn con. Trước pha follow đa lõi, lượt 60 giây ở độ phân giải thấp hơn có follow **3,77 ms/tick**; các lượt khác nhau về diễn biến nên không lấy đó làm bảo đảm tỷ lệ tăng tốc cố định.
- File stderr của lượt cuối rỗng: không thấy script error, lambda-freed hoặc RID/ObjectDB leak trong lượt này.

Hai lượt bổ sung, cùng phiên bản code và 12.000 tài nguyên, HUD bật, mỗi lượt 30 giây, ảnh thực tế **1152×648**:

- Map 256: **341,67 FPS trung bình**, 1% low **38,86**, p99 **25,734 ms**, tick trung bình **16,39 ms**, 19,89 tick/giây; 5.004 unit cuối lượt.
- Map 512: **382,46 FPS trung bình**, 1% low **33,92**, p99 **29,478 ms**, tick trung bình **19,18 ms**, 19,86 tick/giây; 5.006 unit cuối lượt, 4 công trình, 3.729 unit đổi vị trí trên một đơn vị. Bản đồ rộng làm chi phí đường đi tăng dù mật độ tài nguyên giảm; không dùng riêng kết quả map nhỏ để đại diện mọi bản đồ.

Baseline presentation trước thay đổi (`perf-system-before-stress.log`, debug fixture): khoảng 5.128 draw call/frame và 7,5 FPS theo engine delta cũ. Đây là căn cứ cho nút thắt UI và số lệnh vẽ. Không chia trực tiếp FPS baseline với FPS map thật cuối vì khác fixture, độ phân giải và cách đo thời gian.

Một lượt trung gian (`perf-system-final-real-map.log`) ghi nhận frame khoảng 33,9 giây ngoài tick profiler, đồng thời có lỗi lambda cảnh báo. Lượt đó được giữ nguyên làm bằng chứng thất bại, không dùng nghiệm thu. Lỗi vòng đời cảnh báo đã sửa; chưa đủ bằng chứng quy toàn bộ lần dừng dài đó cho duy nhất một nguyên nhân.

Ưu tiên tiếp theo từ số đo: giảm chi phí separation/công bố state và giới hạn thời gian A* từng job; sau đó mới cân nhắc tách simulation bằng snapshot đọc riêng. Chưa có căn cứ bảo đảm 60 FPS tối thiểu trên mọi máy, mọi bản đồ hay trận 5.000 lính cùng cận chiến.

## Chạy lại

Build `dotnet build DeChe.csproj --no-restore`; test `dotnet test tests/simulation/DeChe.Core.Tests.csproj --no-restore`.

Godot console: `--path D:/APP/GAME1/de-che --resolution 1920x1080 res://scenes/benchmark/Benchmark.tscn -- --units=5000 --resources=12000 --hud --map=random --measure=60 --capture=D:/APP/GAME1/docs/perf-system-final-1080p.png`. Kiểm tra `viewport_size` và kích thước PNG thực tế vì HiDPI; không suy độ phân giải render từ tham số cửa sổ. Lượt hiện tại có chênh lệch giữa API texture và PNG cuối lượt như đã ghi ở trên.

Các kiểm tra engine: `res://scenes/m2/MovementScenarios.tscn`; `res://scenes/m2/Playground.tscn -- --self-test`; `res://scenes/benchmark/PresentationChecks.tscn`; `res://scenes/benchmark/RenderBufferChecks.tscn`. RenderBufferChecks phải dùng rendering device thật, không chạy dummy headless.

## Hạng mục cần theo dõi tiếp

- p99 và frame dài nhất phải được báo riêng với FPS trung bình. Mục tiêu 60 FPS ổn định chỉ đạt khi chi phí frame thực tế phù hợp 16,67 ms; tick trung bình nhanh chưa đủ.
- A* vẫn đồng bộ và có giới hạn số expansion; trường hợp không nối được vùng hoặc đích trong rừng có thể gây spike. Nếu profiler tiếp tục chỉ ra vấn đề này, bước sau là tìm đường phân cấp hoặc job A* có thể tiếp tục qua nhiều tick, kèm kiểm thử hủy/đổi lệnh.
- Nhiều lính đi qua khe hẹp vẫn cần kiểm tra tắc nghẽn theo mật độ và thời gian chờ. Hệ thống chưa tương đương toàn bộ điều quân AoE II; không có căn cứ nói đã sao chép thuật toán nội bộ của AoE II/DINO.
- Save JSON và đọc/sinh map còn đồng bộ. Snapshot sâu là điều kiện để có thể chuyển serialization/IO ra worker sau này; hiện chưa chuyển. Tải lại rất nhiều lính đang đi có thể mất thời gian tái lập route theo ngân sách.
- Spatial radius query xử lý riêng dải làm tròn sát biên để kết quả trùng phép kiểm tra khoảng cách inclusive; test property từng phát hiện seed `6iYSj8mce8R6`, đã chạy lại đúng seed và thêm ca cố định.
- Chưa tách simulation sang worker vì nhiều API đọc world trực tiếp từ UI. Làm việc đó cần snapshot đọc riêng, hàng command và ownership rõ ràng; chuyển Task đơn thuần sẽ tạo race.
- Online tương lai: giữ command/tick/diff boundary; cần bổ sung authority, tick-stamped command, kiểm tra quyền ra lệnh, hash/resync và lọc fog theo client. Không gửi toàn bộ trạng thái kẻ địch dưới fog. Chưa triển khai networking hoặc đảm bảo lockstep đa nền tảng.
- Asset 3D thật về sau cần đo riêng vertex/shadow/animation/material/texture budget, LOD và mức đồ họa. Không lấy stress test mesh đơn giản làm bảo đảm cho asset chưa có.

## Tài liệu kỹ thuật

- Godot MultiMesh: https://docs.godotengine.org/en/stable/classes/class_multimesh.html
- MultiMesh và cập nhật buffer: https://docs.godotengine.org/en/stable/tutorials/performance/using_multimesh.html
- Tối ưu rendering 3D: https://docs.godotengine.org/en/stable/tutorials/performance/optimizing_3d_performance.html

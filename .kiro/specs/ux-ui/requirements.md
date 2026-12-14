# Requirements Document

## Introduction

**ux-ui** là toàn bộ hệ thống giao diện người dùng (UI) và trải nghiệm người dùng (UX) của một game Chiến Lược Thời Gian Thực (RTS) 3D lấy cảm hứng từ Age of Empires 2, xây dựng trên **Godot 4** (GDScript). Spec này bao gồm: HUD trong game (resource bar, minimap, selection panel, action buttons, alerts, age display, game speed controls, clock), các màn hình menu (main menu, game setup, pause menu, settings, save/load, game result), và các luồng UX tương tác (building placement, construction queue, tech tree UI, unit group selection, right-click context menu, tooltip system).

UI được xây dựng hoàn toàn bằng Godot 4 `CanvasLayer` + `Control` nodes (GDScript). UI không đọc `WorldSimulation`. Mỗi tick nhận `SimulationDiffProxy` qua signal `tick_completed`. Lệnh đi qua `SimulationManager.submit_command(command_type, args)`. Chi tiết field và lệnh nằm ở `../interface-contract.md`. UI hỗ trợ độ phân giải từ 1280×720 đến 3840×2160, không che khuất quá 20% màn hình game, và đáp ứng tiêu chuẩn accessibility cơ bản.

---

## Glossary

- **HUD**: Heads-Up Display — lớp giao diện trong game hiển thị thông tin gameplay theo thời gian thực, nằm trên `CanvasLayer`.
- **Resource_Bar**: Phần tử HUD hiển thị số lượng 4 loại tài nguyên (Food, Wood, Gold, Stone) và dân số hiện tại/tối đa của Player.
- **Minimap**: Bản đồ thu nhỏ top-down hiển thị toàn bộ Map với markers đơn vị, công trình, và Fog of War.
- **Selection_Panel**: Phần tử HUD phía dưới màn hình, hiển thị thông tin về Unit hoặc Building đang được chọn.
- **Action_Bar**: Hàng nút hành động hiển thị trong Selection_Panel, chứa các lệnh khả dụng cho thực thể đang chọn.
- **Alert_System**: Hệ thống thông báo hiển thị các sự kiện quan trọng trong game (đơn vị bị tấn công, sản xuất hoàn thành, tài nguyên thấp).
- **Age_Display**: Phần tử HUD hiển thị thời đại hiện tại của Player và nút nâng cấp Age.
- **Game_Speed_Control**: Phần tử HUD cho phép Player điều chỉnh tốc độ simulation hoặc tạm dừng game.
- **Placement_Preview**: Overlay 3D hiển thị vị trí đặt Building trước khi xác nhận, tô xanh nếu hợp lệ và đỏ nếu không hợp lệ.
- **Construction_Queue_UI**: Phần tử giao diện hiển thị và quản lý hàng đợi sản xuất/xây dựng của một Building đang chọn.
- **Tech_Tree_UI**: Màn hình đồ thị nút hiển thị cây công nghệ, prerequisites, và chi phí Research.
- **Tooltip**: Hộp thông tin nhỏ xuất hiện khi con trỏ hover lên một thực thể hoặc nút trong UI, hiển thị stats và mô tả.
- **Context_Menu**: Menu chuột phải xuất hiện tùy theo ngữ cảnh (Unit đang chọn, terrain, Building đối phương).
- **UI_Scale**: Hệ số tỷ lệ UI tự động tính từ độ phân giải màn hình, đảm bảo UI hiển thị đúng kích thước trên mọi resolution.
- **SimulationDiffProxy**: Object Godot phát ra sau mỗi tick. Đây là nguồn dữ liệu duy nhất của UI. Tên field nằm ở interface-contract mục 5.
- **SimulationManager**: Node Godot 4 (C#) phát signal `tick_completed(SimulationDiffProxy)` và nhận `submit_command(command_type: String, args: Dictionary)`.
- **LocalPlayerId**: Id người chơi đang xem, đọc từ `SimulationManager.local_player_id`. Mọi lookup kho và age dùng id này, không lấy phần tử đầu của mảng.
- **HUD_Layer**: `CanvasLayer` chứa toàn bộ các phần tử HUD trong game, luôn render trên cùng.
- **Menu_Layer**: `CanvasLayer` chứa các màn hình menu (Main Menu, Pause, Settings, v.v.), hiển thị khi game không chạy hoặc bị pause.
- **Drag_Selection_Rect**: Hình chữ nhật kéo bằng chuột trái để chọn nhiều Unit cùng lúc trên màn hình 2D.
- **Keybind**: Phím tắt bàn phím hoặc tổ hợp phím được gán cho một hành động cụ thể, có thể remapped qua Settings.
- **Save_Slot**: Một trong 10 slot lưu game thủ công hoặc 1 slot autosave, hiển thị tên, ngày giờ, và thumbnail.
- **Thumbnail**: Ảnh chụp màn hình 128×72 pixel đại diện cho trạng thái game tại thời điểm lưu.
- **Contrast_Ratio**: Tỷ lệ tương phản màu sắc giữa text và nền, tính theo tiêu chuẩn WCAG 2.1 (yêu cầu tối thiểu 4.5:1).
- **Focus_Point**: Điểm trong không gian 3D mà Camera_Controller đang nhìn vào. Camera_Controller thuộc spec ux-ui.
- **AlertEvent**: Sự kiện cảnh báo trong `diff.alerts`, có loại (UnitUnderAttack, ProductionComplete, LowResource, PathBlocked, v.v.) và WorldPosition liên quan.
- **Population_Cap**: Giới hạn dân số tối đa của Player, tính bằng tổng capacity từ Town Center (10), House (5) và Castle (20), trần 200.

---

## Requirements

### Requirement 1: Resource Bar

**User Story:** Là một người chơi, tôi muốn thấy số lượng tài nguyên và dân số hiện tại ở mọi thời điểm trong game, để đưa ra quyết định xây dựng và sản xuất đúng lúc mà không cần mở thêm màn hình nào.

#### Acceptance Criteria

1. THE HUD_Layer SHALL hiển thị Resource_Bar ở phía trên màn hình, luôn hiển thị 4 loại tài nguyên theo thứ tự: Food, Wood, Gold, Stone, cùng với dân số theo định dạng `[hiện_tại]/[tối_đa]`.
2. WHEN SimulationManager phát signal `tick_completed`, THE Resource_Bar SHALL cập nhật giá trị hiển thị của tất cả tài nguyên và dân số trong vòng 1 frame render (≤16ms tại 60 FPS).
3. THE Resource_Bar SHALL hiển thị icon riêng biệt cho từng loại tài nguyên (Food: lúa mì, Wood: gỗ, Gold: vàng, Stone: đá) và icon người cho dân số, mỗi icon kích thước tối thiểu 20×20 pixel tại độ phân giải 1280×720.
4. WHEN giá trị của một loại tài nguyên trong Stockpile đạt 99,999 (giới hạn tối đa), THE Resource_Bar SHALL hiển thị giá trị đó bằng màu vàng thay vì màu trắng mặc định để báo hiệu đầy kho.
5. WHEN dân số hiện tại đạt Population_Cap, THE Resource_Bar SHALL hiển thị giá trị dân số bằng màu đỏ để báo hiệu không thể sản xuất thêm đơn vị.
6. WHEN dân số hiện tại vượt quá 80% Population_Cap, THE Resource_Bar SHALL hiển thị giá trị dân số bằng màu vàng để cảnh báo sắp đầy.
7. THE Resource_Bar SHALL chiếm chiều cao tối đa 5% chiều cao màn hình và chiều rộng không quá 60% chiều rộng màn hình, không che khuất vùng gameplay trung tâm.

---

### Requirement 2: Minimap

**User Story:** Là một người chơi, tôi muốn xem bản đồ thu nhỏ và nhấp vào đó để di chuyển camera đến vị trí bất kỳ, để nhanh chóng quan sát và phản ứng với các tình huống trên toàn chiến trường.

#### Acceptance Criteria

1. THE HUD_Layer SHALL hiển thị Minimap ở góc dưới bên phải màn hình với kích thước từ 200×200 đến 300×300 pixel (tùy cấu hình Settings), hiển thị toàn bộ Map từ góc nhìn top-down.
2. THE Minimap SHALL hiển thị Unit markers theo màu sắc Player (màu xanh cho Player 1, màu đỏ cho đối thủ), Building markers lớn hơn Unit markers ít nhất 2 pixel, và tài nguyên bằng icon nhỏ tương ứng.
3. THE Minimap SHALL phủ FogTexture lên toàn bộ bề mặt: vùng Chưa_Khám_Phá hiển thị đen hoàn toàn, vùng Đã_Khám_Phá hiển thị tối hơn 60%, vùng Nhìn_Thấy hiển thị đầy đủ — không hiển thị marker của đối thủ trong vùng chưa nhìn thấy.
4. WHEN SimulationManager phát signal `tick_completed`, THE Minimap SHALL cập nhật vị trí tất cả markers trong vòng 1 frame render.
5. WHEN người chơi nhấp trái chuột vào một vị trí trên Minimap, THE Minimap SHALL gửi lệnh teleport camera đến WorldPosition tương ứng trên Map (tỷ lệ 1:1 giữa pixel Minimap và world units) trong vòng 1 frame render.
6. WHEN người chơi kéo chuột trái trên Minimap, THE Minimap SHALL liên tục cập nhật Focus_Point của camera theo vị trí con trỏ, không phải chỉ nhảy một lần.
7. THE Minimap SHALL hiển thị khung chữ nhật màu trắng bán trong suốt đại diện cho vùng camera hiện tại đang nhìn thấy trên Map; WHEN camera di chuyển, THE Minimap SHALL cập nhật vị trí và kích thước khung đó trong vòng 1 frame.
8. IF người chơi nhấp chuột phải vào Minimap, THE Minimap SHALL ra lệnh di chuyển tất cả Unit đang được chọn đến WorldPosition tương ứng, tương đương nhấp phải vào terrain.

---

### Requirement 3: Selection Panel — Đơn Vị Đơn

**User Story:** Là một người chơi, tôi muốn thấy thông tin chi tiết về đơn vị đang chọn ngay trong HUD, để quyết định hành động tiếp theo mà không cần nhớ stats trong đầu.

#### Acceptance Criteria

1. WHEN người chơi chọn đúng một Unit, THE Selection_Panel SHALL hiển thị ở phía dưới màn hình với: ảnh avatar Unit, tên loại Unit, thanh HP (màu xanh lá khi >50%, vàng khi 25–50%, đỏ khi <25%), giá trị HP dạng `[hiện_tại]/[tối_đa]`, trạng thái hành động hiện tại (Idle / Moving / Attacking / Gathering / HoldPosition).
2. WHEN người chơi chọn đúng một Unit có khả năng tấn công, THE Selection_Panel SHALL hiển thị thêm: giá trị Damage, Armor, Attack_Range, và Cooldown của Unit đó.
3. WHEN người chơi chọn đúng một Gatherer đang mang tài nguyên, THE Selection_Panel SHALL hiển thị icon loại tài nguyên đang mang cùng số lượng (ví dụ: icon gỗ + "7/10").
4. WHEN người chơi chọn đúng một Building ở trạng thái Complete, THE Selection_Panel SHALL hiển thị: ảnh avatar Building, tên loại Building, thanh HP, và Construction_Queue_UI với tối đa 10 icon slot hàng đợi.
5. WHEN người chơi chọn đúng một Building đang ở trạng thái Đang_Xây, THE Selection_Panel SHALL hiển thị: ảnh avatar Building, tên loại, thanh tiến trình xây dựng (0%–100%), và số lượng Villager đang xây.
6. THE Selection_Panel SHALL chiếm tối đa 25% chiều cao màn hình và không che khuất vùng gameplay trung tâm.

---

### Requirement 4: Selection Panel — Đa Đơn Vị

**User Story:** Là một người chơi, tôi muốn thấy danh sách icon các đơn vị đang chọn khi chọn nhiều đơn vị cùng lúc, để nhanh chóng nhận ra thành phần đội quân và bấm vào từng đơn vị nếu cần.

#### Acceptance Criteria

1. WHEN người chơi chọn từ 2 đến 40 Unit, THE Selection_Panel SHALL hiển thị icon nhỏ (tối thiểu 32×32 pixel tại 1280×720) cho từng Unit, sắp xếp theo hàng từ trái sang phải, mỗi icon có thanh HP nhỏ bên dưới theo màu sắc tương ứng (xanh/vàng/đỏ).
2. WHEN người chơi nhấp trái vào icon một Unit trong Selection_Panel đa đơn vị, THE Selection_Panel SHALL chuyển sang hiển thị thông tin đơn lẻ của Unit đó (như Requirement 3.1), đồng thời giữ nguyên selection tổng thể.
3. WHEN người chơi nhấp đúp vào icon một Unit trong Selection_Panel đa đơn vị, THE Camera_Controller SHALL di chuyển Focus_Point đến WorldPosition của Unit đó và THE Selection_Panel SHALL chuyển sang hiển thị thông tin đơn lẻ.
4. THE Selection_Panel SHALL nhóm icon theo loại Unit (tất cả Swordsman trước, rồi Archer, v.v.) và hiển thị số lượng của mỗi loại bên cạnh icon đầu tiên của loại đó.
5. IF số Unit được chọn vượt quá 40 (giới hạn Camera_Controller), THE Selection_Panel SHALL hiển thị thông báo "40/[tổng_đã_chọn]" ở góc trên bên phải panel để Player biết không phải tất cả đều được chọn.

---

### Requirement 5: Action Bar — Nút Hành Động

**User Story:** Là một người chơi, tôi muốn nhìn thấy các nút hành động phù hợp với đơn vị đang chọn và thực thi lệnh nhanh bằng hotkey, để điều khiển game hiệu quả mà không cần dùng chuột cho mọi lệnh.

#### Acceptance Criteria

1. THE Action_Bar SHALL hiển thị tối đa 15 nút hành động trong lưới 5×3, mỗi nút tối thiểu 40×40 pixel tại 1280×720, chỉ hiển thị các hành động hợp lệ cho thực thể đang chọn tại thời điểm đó.
2. THE Action_Bar SHALL hiển thị các nút hành động chung cho Unit di chuyển được: Move (M), Attack (A), Stop (S), Patrol (P), Hold Position (H) — mỗi nút hiển thị icon tương ứng và ký hiệu hotkey ở góc dưới.
3. WHEN người chơi chọn Villager, THE Action_Bar SHALL hiển thị thêm nút Build (B) mở submenu danh sách Building có thể xây, và nút Repair (R) để sửa chữa Building.
4. WHEN người chơi chọn Building ở trạng thái Complete có khả năng sản xuất, THE Action_Bar SHALL hiển thị icon từng loại Unit hoặc Research có thể sản xuất từ Building đó, chỉ làm sáng (enabled) những mục Player đang đủ điều kiện (đủ tài nguyên và đủ Age).
5. WHEN người chơi hover chuột lên một nút trong Action_Bar trong 0.5 giây, THE Action_Bar SHALL hiển thị Tooltip với tên hành động, hotkey, chi phí tài nguyên (nếu có), và mô tả ngắn tối đa 2 dòng.
6. WHEN người chơi nhấn Keybind tương ứng với một nút Action_Bar đang hiển thị, THE Action_Bar SHALL thực thi hành động đó giống như nhấp chuột vào nút đó.
7. IF một nút hành động không khả dụng (thiếu tài nguyên, sai Age, đang sản xuất), THE Action_Bar SHALL hiển thị nút đó ở trạng thái mờ (alpha 50%) và khi nhấp vào SHALL hiển thị Tooltip giải thích lý do không khả dụng thay vì thực thi lệnh.
8. WHEN người chơi nhấn phím Escape khi đang ở submenu Build, THE Action_Bar SHALL quay lại Action_Bar cấp cha mà không thực thi hành động nào.

---

### Requirement 6: Construction Queue UI

**User Story:** Là một người chơi, tôi muốn xem và quản lý hàng đợi sản xuất của công trình một cách trực quan, để hủy hoặc thêm mục sản xuất mà không bị nhầm lẫn.

#### Acceptance Criteria

1. WHEN người chơi chọn Building ở trạng thái Complete có Construction_Queue, THE Construction_Queue_UI SHALL hiển thị tối đa 10 icon slot theo hàng ngang, slot thứ nhất là mục đang sản xuất với thanh tiến trình bán tròn bên dưới icon.
2. WHEN một mục trong Construction_Queue đang sản xuất, THE Construction_Queue_UI SHALL cập nhật thanh tiến trình của slot đầu tiên mỗi tick từ trường `production_progress` trên dictionary của building trong `diff.updated_buildings`.
3. WHEN người chơi nhấp chuột phải vào slot đầu tiên (mục đang sản xuất) trong Construction_Queue_UI, THE Construction_Queue_UI SHALL hủy mục đó, hoàn trả 50% tài nguyên theo game-core logic, và cập nhật hiển thị ngay lập tức.
4. WHEN người chơi nhấp chuột phải vào bất kỳ slot nào từ thứ 2 đến thứ 10 trong Construction_Queue_UI, THE Construction_Queue_UI SHALL hủy mục đó, hoàn trả 100% tài nguyên theo game-core logic, và dịch chuyển các mục còn lại sang trái.
5. IF Construction_Queue đã có 10 mục và người chơi cố gắng thêm mục thứ 11, THE Construction_Queue_UI SHALL không thêm vào hàng đợi và hiển thị thông báo "Hàng đợi đã đầy (10/10)" trong Alert_System.
6. WHEN người chơi hover lên icon trong Construction_Queue_UI, THE Construction_Queue_UI SHALL hiển thị Tooltip gồm tên đơn vị/research và chi phí tài nguyên gốc.

---

### Requirement 7: Alert và Notification System

**User Story:** Là một người chơi, tôi muốn nhận thông báo tự động khi có sự kiện quan trọng xảy ra (bị tấn công, sản xuất xong, hết tài nguyên), để phản ứng kịp thời mà không cần liên tục theo dõi toàn bộ bản đồ.

#### Acceptance Criteria

1. THE Alert_System SHALL hiển thị thông báo ở góc trên bên phải màn hình (bên dưới Resource_Bar), mỗi thông báo tồn tại 5 giây trước khi biến mất; tối đa 5 thông báo hiển thị cùng lúc — thông báo mới đẩy thông báo cũ nhất ra khỏi danh sách nếu đã đủ 5.
2. WHEN `SimulationDiffProxy.Alerts` chứa sự kiện loại `UnitUnderAttack` với WorldPosition, THE Alert_System SHALL hiển thị thông báo "[Tên_Unit] đang bị tấn công!" với icon thanh kiếm màu đỏ và nhấp vào thông báo đó SHALL di chuyển camera đến WorldPosition của sự kiện.
3. WHEN `SimulationDiffProxy.Alerts` chứa sự kiện loại `ProductionComplete`, THE Alert_System SHALL hiển thị thông báo "[Tên_Unit/Research] đã hoàn thành!" với icon check màu xanh lá.
4. WHEN giá trị của bất kỳ loại tài nguyên nào trong Stockpile giảm xuống dưới 100 đơn vị, THE Alert_System SHALL hiển thị thông báo "[Tên_tài_nguyên] đang cạn kiệt!" tối đa 1 lần mỗi 30 giây thực tế cho mỗi loại tài nguyên để tránh spam.
5. WHEN `SimulationDiffProxy.Alerts` chứa sự kiện loại `PathBlocked`, THE Alert_System SHALL hiển thị thông báo "Đơn vị không thể đến đích!" với icon cảnh báo màu vàng.
6. WHEN `SimulationDiffProxy.Alerts` chứa sự kiện loại `BuildingExitBlocked`, THE Alert_System SHALL hiển thị thông báo "Lối ra [Tên_Building] bị chặn!" với icon màu cam và nhấp vào SHALL di chuyển camera đến vị trí Building đó.
7. THE Alert_System SHALL phát âm thanh riêng biệt cho từng loại thông báo (Attack: tiếng trống, Production: tiếng chuông, LowResource: tiếng còi nhẹ) — âm thanh có thể tắt riêng qua Settings.

---

### Requirement 8: Age Display và Age Advance

**User Story:** Là một người chơi, tôi muốn biết thời đại hiện tại và trạng thái nâng cấp Age của mình để lên kế hoạch phát triển kinh tế và quân sự.

#### Acceptance Criteria

1. THE Age_Display SHALL hiển thị tên thời đại hiện tại của Player (Thời_Đồng / Phong_Kiến / Lâu_Đài / Đế_Chế) bằng icon đặc trưng và text, đặt ở cạnh bên phải Resource_Bar trên HUD_Layer.
2. WHEN điều kiện nâng Age đã được đáp ứng (tài nguyên và công trình đủ), THE Age_Display SHALL làm sáng nút "Nâng Cấp Age" và hiển thị Tooltip gồm: tên Age tiếp theo, điều kiện yêu cầu (đã đủ ✓ hoặc chưa đủ ✗), và chi phí tài nguyên.
3. IF điều kiện nâng Age chưa đủ và người chơi nhấn nút "Nâng Cấp Age", THE Age_Display SHALL không thực thi lệnh nâng Age mà hiển thị Tooltip danh sách điều kiện chưa đạt (thiếu công trình nào, thiếu bao nhiêu tài nguyên).
4. WHEN người chơi xác nhận nâng Age, THE Age_Display SHALL hiển thị thanh tiến trình đếm ngược 60 giây (tại tốc độ 1x), cập nhật mỗi tick, và vô hiệu hóa nút "Nâng Cấp Age" trong thời gian đó.
5. WHEN quá trình nâng Age hoàn thành, THE Age_Display SHALL cập nhật tên và icon thời đại ngay lập tức và THE Alert_System SHALL phát thông báo "Đã nâng lên [Tên_Age]!" với hiệu ứng fanfare.
6. IF Player đang ở Đế_Chế (Age tối đa), THE Age_Display SHALL ẩn nút "Nâng Cấp Age" và hiển thị biểu tượng vương miện thay thế.

---

### Requirement 9: Game Speed Controls và Đồng Hồ

**User Story:** Là một người chơi, tôi muốn điều chỉnh tốc độ game và tạm dừng bất cứ lúc nào, cùng với theo dõi thời gian đã chơi, để kiểm soát nhịp độ của ván game theo ý muốn.

#### Acceptance Criteria

1. THE Game_Speed_Control SHALL hiển thị 5 nút tốc độ: Pause (0x), 0.5x, 1x, 1.5x, 2x — nút đang active hiển thị nền sáng hơn các nút còn lại; đặt ở góc trên bên phải HUD_Layer cạnh Age_Display.
2. WHEN người chơi nhấn một nút tốc độ trong Game_Speed_Control, THE Game_Speed_Control SHALL gửi lệnh `SetGameSpeedCommand` đến SimulationManager với giá trị tương ứng trong vòng 1 frame.
3. WHEN người chơi nhấn phím P (action `game_pause`), THE Game_Speed_Control SHALL toggle giữa trạng thái Pause (0x) và tốc độ đang chạy gần nhất trước khi pause. Phím Space không pause; Space là `game_event_jump` (interface-contract mục 7).
4. THE HUD_Layer SHALL hiển thị đồng hồ thời gian đã chơi theo định dạng `HH:MM:SS` tại góc trên bên phải, cập nhật mỗi giây thực tế (không phải mỗi tick game), ngay cạnh Game_Speed_Control.
5. WHILE game đang ở trạng thái Pause, THE HUD_Layer SHALL hiển thị biểu tượng Pause lớn bán trong suốt ở trung tâm màn hình game (không che khuất hoàn toàn) để Player nhận biết game đang tạm dừng.

---

### Requirement 10: Tooltip System

**User Story:** Là một người chơi, tôi muốn xem thông tin chi tiết của bất kỳ đơn vị, công trình, hoặc nút UI nào khi hover chuột lên chúng, để tìm hiểu game mà không cần mở tài liệu bên ngoài.

#### Acceptance Criteria

1. THE Tooltip SHALL xuất hiện sau khi con trỏ chuột dừng hover lên một phần tử tương tác (Unit, Building, Resource node trong 3D world, hoặc nút trong UI) trong 0.5 giây (±0.05 giây), và biến mất ngay khi con trỏ rời khỏi phần tử đó.
2. WHEN Tooltip xuất hiện cho Unit trong 3D world, THE Tooltip SHALL hiển thị: tên loại Unit, Player sở hữu, HP hiện tại/tối đa, Damage, Armor, Speed, và Attack_Range.
3. WHEN Tooltip xuất hiện cho Building trong 3D world, THE Tooltip SHALL hiển thị: tên loại Building, Player sở hữu, HP hiện tại/tối đa, Armor, và trạng thái (Đang_Xây / Hoàn_Thành).
4. WHEN Tooltip xuất hiện cho Resource node trong 3D world, THE Tooltip SHALL hiển thị: loại tài nguyên (Food/Wood/Gold/Stone) và số lượng còn lại.
5. THE Tooltip SHALL tự động định vị để không bị cắt ra ngoài rìa màn hình: mặc định xuất hiện bên phải và bên trên con trỏ; IF vị trí đó vượt cạnh phải màn hình, THE Tooltip SHALL xuất hiện bên trái con trỏ; IF vượt cạnh trên, THE Tooltip SHALL xuất hiện bên dưới con trỏ.
6. THE Tooltip SHALL có nền bán trong suốt (alpha 85%) với viền mỏng, font size tối thiểu 14px, và contrast ratio giữa text và nền tối thiểu 4.5:1 theo tiêu chuẩn WCAG 2.1.
7. IF Fog_of_War che khuất Unit hoặc Building của đối thủ (trạng thái Chưa_Khám_Phá hoặc Đã_Khám_Phá), THE Tooltip SHALL không hiển thị bất kỳ thông tin nào về thực thể đó.

---

### Requirement 11: Building Placement Preview

**User Story:** Là một người chơi, tôi muốn thấy ngay vị trí đặt công trình có hợp lệ không khi đang chọn vị trí, để tránh đặt sai vị trí và mất tài nguyên.

#### Acceptance Criteria

1. WHEN người chơi chọn loại Building để xây từ Action_Bar, THE HUD_Layer SHALL chuyển sang chế độ Placement và hiển thị Placement_Preview theo vị trí con trỏ trên terrain — ghost mesh 3D bán trong suốt (alpha 60%) tô màu xanh lá nếu vị trí hợp lệ, màu đỏ nếu không hợp lệ.
2. THE Placement_Preview SHALL cập nhật màu sắc và vị trí theo từng pixel di chuyển của con trỏ, không chỉ cập nhật theo frame, đảm bảo phản hồi tức thì.
3. THE Placement_Preview SHALL hiển thị màu đỏ khi bất kỳ điều kiện nào sau đây xảy ra: vùng terrain không phải Đất_Bằng hoặc Đồi, độ dốc vượt 15 độ, chồng lên Unit/Building/Resource node khác, hoặc Player không đủ tài nguyên để xây.
4. WHEN người chơi nhấp trái chuột tại vị trí hợp lệ (Placement_Preview màu xanh), THE HUD_Layer SHALL gửi `BuildCommand` đến SimulationManager và thoát khỏi chế độ Placement.
5. WHEN người chơi nhấn Escape trong chế độ Placement, THE HUD_Layer SHALL hủy Placement_Preview và thoát khỏi chế độ Placement mà không gửi bất kỳ lệnh nào.
6. THE Placement_Preview SHALL hiển thị bán kính Interaction_Radius (2.0 world units) dưới dạng vòng tròn mờ xung quanh Building preview để Player biết Villager cần đứng gần đến đâu để xây.

---

### Requirement 12: Tech Tree UI

**User Story:** Là một người chơi, tôi muốn xem toàn bộ cây công nghệ dưới dạng đồ thị trực quan để hiểu các mối quan hệ tiên quyết và lên kế hoạch nghiên cứu.

#### Acceptance Criteria

1. WHEN người chơi mở Tech_Tree_UI (qua hotkey T mặc định hoặc nút trong HUD), THE Menu_Layer SHALL hiển thị màn hình đồ thị DAG toàn màn hình hoặc panel lớn, trong đó mỗi Research là một node hình chữ nhật, các cạnh mũi tên thể hiện quan hệ prerequisite, sắp xếp theo Age từ trái sang phải.
2. THE Tech_Tree_UI SHALL phân biệt trạng thái node bằng màu sắc: Đã_Nghiên_Cứu (màu vàng/gold), Khả_Dụng (màu trắng/sáng), Chưa_Khả_Dụng (màu xám), Đang_Nghiên_Cứu (viền nhấp nháy).
3. WHEN người chơi hover lên một node Research trong Tech_Tree_UI, THE Tech_Tree_UI SHALL hiển thị Tooltip gồm: tên Research, mô tả hiệu ứng, chi phí tài nguyên, thời gian nghiên cứu, và danh sách prerequisites (đã đủ ✓ hoặc chưa đủ ✗).
4. WHEN người chơi nhấp vào một node Research khả dụng (trạng thái Khả_Dụng), THE Tech_Tree_UI SHALL gửi `ResearchCommand` đến SimulationManager và đóng Tech_Tree_UI.
5. IF người chơi nhấp vào node Research chưa khả dụng, THE Tech_Tree_UI SHALL không gửi lệnh và highlight các node prerequisite chưa đạt bằng viền đỏ.
6. THE Tech_Tree_UI SHALL hỗ trợ pan (kéo chuột giữa) và zoom (scroll chuột) để điều hướng khi đồ thị lớn hơn màn hình, với giới hạn zoom từ 50% đến 150%.
7. WHEN người chơi nhấn Escape hoặc phím T, THE Tech_Tree_UI SHALL đóng lại và trả Focus về màn hình gameplay.

---

### Requirement 13: Unit Group Selection và Hotkeys

**User Story:** Là một người chơi, tôi muốn tạo nhóm đơn vị bằng hotkey Ctrl+số và gọi lại nhanh bằng phím số, để điều phối nhiều nhóm quân cùng lúc mà không cần chọn thủ công mỗi lần.

#### Acceptance Criteria

1. WHEN người chơi kéo Drag_Selection_Rect bằng chuột trái trên màn hình 2D, THE HUD_Layer SHALL vẽ hình chữ nhật selection màu xanh lá bán trong suốt theo đúng kích thước kéo, và THE Camera_Controller SHALL chọn tất cả Unit của Player nằm trong frustum tương ứng (tối đa 40 Unit theo game-core logic).
2. WHEN người chơi nhấn tổ hợp Ctrl+[1–9], THE HUD_Layer SHALL lưu tập hợp Unit đang chọn vào slot nhóm tương ứng và hiển thị icon nhóm nhỏ ở cạnh trái màn hình với số thứ tự slot và tổng số đơn vị trong nhóm.
3. WHEN người chơi nhấn phím [1–9] (không giữ Ctrl), THE HUD_Layer SHALL chọn lại nhóm đã lưu ở slot tương ứng, cập nhật Selection_Panel, và không di chuyển camera.
4. WHEN người chơi nhấn đúp phím [1–9] trong vòng 0.3 giây, THE Camera_Controller SHALL di chuyển Focus_Point đến WorldPosition trung bình của nhóm đó.
5. IF một Unit trong nhóm đã lưu bị tiêu diệt, THE HUD_Layer SHALL tự động xóa Unit đó khỏi nhóm và cập nhật icon nhóm với số lượng đơn vị còn lại mà không xóa slot nhóm.
6. WHEN người chơi nhấn Ctrl+[1–9] với selection mới đè lên slot đã có, THE HUD_Layer SHALL ghi đè nhóm cũ và hiển thị flash animation ngắn (0.2 giây) trên icon nhóm để xác nhận.
7. WHEN người chơi nhấp đúp vào một Unit trong 3D world, THE HUD_Layer SHALL chọn tất cả Unit cùng loại hiện đang nằm trong frustum camera hiện tại và cập nhật Selection_Panel.

---

### Requirement 14: Context-Sensitive Right-Click Menu

**User Story:** Là một người chơi, tôi muốn chuột phải thực thi đúng hành động hợp lý tùy theo điều kiện (di chuyển, tấn công, thu thập) thay vì phải nhấn nút riêng, để điều khiển game tự nhiên và nhanh hơn.

#### Acceptance Criteria

1. WHEN người chơi có Unit được chọn và nhấp chuột phải vào terrain trống, THE HUD_Layer SHALL gửi `MoveCommand` đến SimulationManager với WorldPosition tương ứng — không hiển thị menu popup.
2. WHEN người chơi có Unit được chọn và nhấp chuột phải vào Unit hoặc Building của đối thủ trong vùng Nhìn_Thấy, THE HUD_Layer SHALL gửi `AttackCommand` với mục tiêu đó — không hiển thị menu popup.
3. WHEN người chơi có Gatherer được chọn và nhấp chuột phải vào Resource node, THE HUD_Layer SHALL gửi lệnh di chuyển đến gần Resource và bắt đầu thu thập — không hiển thị menu popup.
4. WHEN người chơi có Villager được chọn và nhấp chuột phải vào Building của cùng Player ở trạng thái Đang_Xây, THE HUD_Layer SHALL gửi lệnh Villager di chuyển đến và xây Building đó — không hiển thị menu popup.
5. WHEN người chơi nhấp chuột phải vào Unit hoặc Building của đối thủ trong vùng Đã_Khám_Phá (đã thấy trước nhưng hiện bị Fog), THE HUD_Layer SHALL gửi `MoveCommand` đến WorldPosition đó (không phải AttackCommand) vì không xác nhận được thực thể còn tồn tại.
6. WHEN người chơi nhấp chuột phải khi không có Unit nào được chọn, THE HUD_Layer SHALL không thực thi bất kỳ hành động nào và không hiển thị menu.

---

### Requirement 15: Main Menu

**User Story:** Là một người chơi, tôi muốn có màn hình chính với đầy đủ các lựa chọn cơ bản để bắt đầu hoặc tiếp tục ván game, để điều hướng dễ dàng khi khởi động game.

#### Acceptance Criteria

1. THE Menu_Layer SHALL hiển thị Main Menu khi game khởi động, bao gồm đúng 4 nút theo thứ tự từ trên xuống: "Ván Game Mới", "Tải Game", "Cài Đặt", "Thoát", cùng với logo game ở phía trên và phiên bản game ở góc dưới bên phải.
2. WHEN người chơi nhấp "Ván Game Mới", THE Menu_Layer SHALL chuyển sang màn hình Game Setup (Requirement 16) với animation transition fade-in 0.3 giây.
3. WHEN người chơi nhấp "Tải Game", THE Menu_Layer SHALL chuyển sang màn hình Save/Load (Requirement 19) ở chế độ Load.
4. WHEN người chơi nhấp "Cài Đặt", THE Menu_Layer SHALL chuyển sang màn hình Settings (Requirement 18).
5. WHEN người chơi nhấp "Thoát", THE Menu_Layer SHALL hiển thị hộp thoại xác nhận "Bạn có chắc muốn thoát game?" với 2 nút "Xác Nhận" và "Hủy"; WHEN người chơi xác nhận, THE Menu_Layer SHALL thoát ứng dụng sạch (gọi `get_tree().quit()`).
6. THE Main Menu SHALL hỗ trợ điều hướng bằng phím mũi tên lên/xuống và Enter để xác nhận, Tab để chuyển focus giữa các nút.

---

### Requirement 16: Game Setup Screen

**User Story:** Là một người chơi, tôi muốn cấu hình ván game trước khi bắt đầu (kích thước bản đồ, độ khó, nền văn minh, điều kiện thắng), để tuỳ chỉnh trải nghiệm phù hợp với sở thích của mình.

#### Acceptance Criteria

1. THE Menu_Layer SHALL hiển thị Game Setup Screen với các tùy chọn sau, mỗi tùy chọn dùng dropdown hoặc radio button: Map Size (512×512 / 1024×1024 / 1536×1536 / 2048×2048 / 2560×2560 / 3072×3072 / 4096×4096), Độ Khó AI (Dễ / Thường / Khó), Civilization (danh sách từ data config), Win Condition (Tiêu Diệt / Wonder Race / Relics), Map Seed (text field số nguyên, hoặc nút "Ngẫu Nhiên").
2. THE Game Setup Screen SHALL hiển thị tóm tắt thông tin Civilization đang chọn ở panel bên phải: tên, mô tả ngắn, và các bonus/đặc điểm đặc trưng.
3. WHEN người chơi nhấp nút "Bắt Đầu", THE Menu_Layer SHALL đọc toàn bộ tham số cấu hình, gọi `SimulationManager` khởi tạo ván game mới với các tham số đó, và chuyển sang HUD_Layer trong 0.5 giây.
4. IF người chơi chọn Win Condition là Wonder Race hoặc Relics, THE Game Setup Screen SHALL hiển thị thêm trường cấu hình tương ứng: thời gian giữ Wonder (phút, mặc định 10) hoặc số Relic cần kiểm soát (1–9, mặc định 5).
5. WHEN người chơi nhấp nút "Quay Lại", THE Menu_Layer SHALL quay về Main Menu với animation fade.
6. THE Game Setup Screen SHALL ghi nhớ tùy chọn cuối cùng của người chơi bằng `ConfigFile` Godot và tự động điền lại khi mở lại màn hình này.

---

### Requirement 17: Pause Menu

**User Story:** Là một người chơi, tôi muốn tạm dừng game và truy cập nhanh vào Save, Load, Settings, hoặc Quit mà không mất tiến trình hiện tại.

#### Acceptance Criteria

1. WHEN người chơi nhấn phím Escape trong khi đang chơi, THE HUD_Layer SHALL tạm dừng simulation (gửi `SetGameSpeedCommand` với multiplier 0.0) và THE Menu_Layer SHALL hiển thị Pause Menu overlay bán trong suốt trên màn hình game với 5 nút: "Tiếp Tục", "Lưu Game", "Tải Game", "Cài Đặt", "Thoát ra Main Menu".
2. WHEN người chơi nhấp "Tiếp Tục" hoặc nhấn Escape lần nữa, THE Menu_Layer SHALL đóng Pause Menu và THE HUD_Layer SHALL tiếp tục simulation với tốc độ trước khi pause.
3. WHEN người chơi nhấp "Lưu Game" trong Pause Menu, THE Menu_Layer SHALL mở Save/Load Screen (Requirement 19) ở chế độ Save mà không tắt Pause.
4. WHEN người chơi nhấp "Tải Game" trong Pause Menu, THE Menu_Layer SHALL mở Save/Load Screen ở chế độ Load mà không tắt Pause.
5. WHEN người chơi nhấp "Thoát ra Main Menu", THE Menu_Layer SHALL hiển thị hộp thoại xác nhận "Tiến trình chưa lưu sẽ mất. Bạn có muốn thoát?"; WHEN xác nhận, THE Menu_Layer SHALL reset simulation và quay về Main Menu.

---

### Requirement 18: Settings Screen

**User Story:** Là một người chơi, tôi muốn tùy chỉnh cài đặt đồ họa, âm thanh, và phím tắt theo sở thích, để game chạy mượt mà trên phần cứng của mình và điều khiển theo thói quen cá nhân.

#### Acceptance Criteria

1. THE Settings Screen SHALL tổ chức cài đặt thành 3 tab: "Đồ Họa", "Âm Thanh", "Điều Khiển" — mỗi tab hiển thị các tùy chọn liên quan và thay đổi giữa tab không reset tùy chọn chưa lưu.
2. THE Settings Screen SHALL có trong tab "Đồ Họa": dropdown Resolution (danh sách độ phân giải từ 1280×720 đến 3840×2160 lấy từ `DisplayServer.get_screen_size()`), dropdown chất lượng đồ họa (Thấp/Trung Bình/Cao/Rất Cao), và toggle Fullscreen/Windowed.
3. THE Settings Screen SHALL có trong tab "Âm Thanh": 3 slider từng bước 5% cho âm lượng Master (0–100%), Music (0–100%), và SFX (0–100%), mỗi slider hiển thị giá trị % hiện tại bên cạnh.
4. THE Settings Screen SHALL có trong tab "Điều Khiển": danh sách tất cả Keybind trong game (tên hành động + phím gán hiện tại); WHEN người chơi nhấp vào một Keybind, THE Settings Screen SHALL chuyển sang chế độ "Đang lắng nghe phím..." và gán phím tiếp theo người chơi nhấn.
5. IF người chơi gán một phím đã được dùng cho hành động khác, THE Settings Screen SHALL hiển thị cảnh báo "Phím này đã được dùng cho [Tên_Hành_Động]. Ghi đè?" với 2 nút "Ghi Đè" và "Hủy".
6. THE Settings Screen SHALL có 2 nút ở cuối: "Lưu" (ghi vào `ConfigFile` Godot và áp dụng ngay) và "Đặt Lại Mặc Định" (reset toàn bộ về giá trị mặc định trong data config) cùng với hộp thoại xác nhận trước khi reset.
7. WHEN người chơi thay đổi Resolution hoặc Fullscreen và nhấp "Lưu", THE Settings Screen SHALL áp dụng thay đổi ngay lập tức bằng `DisplayServer.window_set_size()` và `DisplayServer.window_set_mode()`.
8. THE Settings Screen SHALL hỗ trợ nút "Quay Lại" để thoát mà không lưu thay đổi, hiển thị hộp thoại xác nhận "Bỏ qua thay đổi chưa lưu?" nếu có tùy chọn đã thay đổi nhưng chưa nhấn "Lưu".

---

### Requirement 19: Save/Load Screen

**User Story:** Là một người chơi, tôi muốn lưu game vào slot cụ thể và tải lại bất kỳ slot nào, xem thumbnail và thông tin thời gian lưu để nhận biết nhanh, mà không cần nhớ tên file.

#### Acceptance Criteria

1. THE Menu_Layer SHALL hiển thị Save/Load Screen với danh sách 11 slot theo chiều dọc: 10 slot thủ công (Slot 1–10) và 1 slot Autosave ở cuối danh sách; mỗi slot hiển thị: Thumbnail 128×72 pixel (hoặc placeholder "Trống" nếu chưa có), tên slot, ngày giờ lưu, và tổng thời gian ván game.
2. WHEN người chơi ở chế độ Save và nhấp vào một slot, THE Save/Load Screen SHALL hiển thị hộp thoại xác nhận "Ghi đè [Tên_Slot]?" nếu slot đã có dữ liệu; WHEN xác nhận, THE Save/Load Screen SHALL gọi `SimulationManager.SaveToFile()` và cập nhật hiển thị slot ngay sau khi lưu xong.
3. WHEN người chơi ở chế độ Load và nhấp vào slot có dữ liệu, THE Save/Load Screen SHALL tải game từ slot đó thông qua `SimulationManager.LoadFromFile()`, đóng màn hình và chuyển sang HUD_Layer.
4. IF `SimulationManager.LoadFromFile()` trả về lỗi (file hỏng, thiếu trường), THE Save/Load Screen SHALL hiển thị hộp thoại lỗi gồm tên slot và mô tả lỗi cụ thể, không crash game.
5. WHEN người chơi hover lên slot đã có dữ liệu, THE Save/Load Screen SHALL phóng to thumbnail lên kích thước 256×144 pixel trong 0.2 giây (animation scale) để xem rõ hơn.
6. THE Save/Load Screen SHALL làm mờ (disabled) slot Autosave khi ở chế độ Save thủ công, Player không thể ghi đè Autosave thủ công.
7. WHEN người chơi nhấn Escape hoặc nút "Quay Lại", THE Save/Load Screen SHALL đóng và trở về màn hình gọi nó (Main Menu hoặc Pause Menu).

---

### Requirement 20: Game Result Screen

**User Story:** Là một người chơi, tôi muốn thấy kết quả ván game cùng với thống kê khi game kết thúc, để biết mình thắng/thua và quyết định chơi lại hay thoát.

#### Acceptance Criteria

1. WHEN `SimulationDiffProxy.GameResult` không null (game kết thúc), THE Menu_Layer SHALL hiển thị Game Result Screen toàn màn hình với: "CHIẾN THẮNG!" (màu vàng) hoặc "THẤT BẠI!" (màu đỏ), tên Player thắng, tổng thời gian ván game, và 3 nút: "Chơi Lại", "Về Main Menu", "Thoát".
2. THE Game Result Screen SHALL hiển thị bảng thống kê cơ bản gồm: tổng đơn vị đã tạo, tổng đơn vị đã mất, tổng tài nguyên đã thu thập (từng loại), Age cao nhất đạt được, và tổng Research đã hoàn thành.
3. WHEN người chơi nhấp "Chơi Lại", THE Menu_Layer SHALL quay về Game Setup Screen (Requirement 16) với cấu hình tương tự ván vừa kết thúc.
4. WHEN người chơi nhấp "Về Main Menu", THE Menu_Layer SHALL reset simulation và quay về Main Menu.
5. WHEN người chơi nhấp "Thoát", THE Menu_Layer SHALL thoát ứng dụng (gọi `get_tree().quit()`).
6. THE Game Result Screen SHALL hiển thị animation xuất hiện: tiêu đề CHIẾN THẮNG/THẤT BẠI scale từ 0 lên 1 trong 0.5 giây, sau đó fade-in bảng thống kê trong 0.3 giây tiếp theo.

---

### Requirement 21: UI Scaling và Accessibility

**User Story:** Là một người chơi sử dụng nhiều loại màn hình khác nhau, tôi muốn UI tự động scale phù hợp với độ phân giải của mình và dễ đọc, để không bị UI quá nhỏ hoặc quá lớn làm cản trở trải nghiệm.

#### Acceptance Criteria

1. THE HUD_Layer SHALL tính UI_Scale tự động theo công thức: `UI_Scale = min(viewport_width / 1920.0, viewport_height / 1080.0)` và áp dụng vào `theme_override_font_size` hoặc `Control.scale` của tất cả các phần tử HUD, sao cho UI tại 3840×2160 (4K) hiển thị gấp đôi kích thước pixel so với 1920×1080.
2. THE HUD_Layer SHALL đảm bảo tổng diện tích che khuất bởi tất cả phần tử HUD (Resource_Bar, Minimap, Selection_Panel, Action_Bar, Alert_System) không vượt quá 20% tổng diện tích viewport tại mọi độ phân giải được hỗ trợ.
3. THE HUD_Layer SHALL sử dụng font size tối thiểu 14px (sau khi áp dụng UI_Scale) cho tất cả text trong HUD và menus tại độ phân giải 1280×720.
4. THE HUD_Layer SHALL đảm bảo contrast ratio giữa text và nền trong mọi phần tử UI tối thiểu 4.5:1 theo tiêu chuẩn WCAG 2.1, áp dụng cho màu text mặc định (trắng trên nền tối, đen trên nền sáng).
5. WHEN viewport thay đổi kích thước (bao gồm khi người dùng thay đổi Resolution trong Settings), THE HUD_Layer SHALL tái tính và áp dụng UI_Scale trong vòng 1 frame sau khi nhận tín hiệu `get_viewport().size_changed`.
6. THE HUD_Layer SHALL hỗ trợ điều hướng toàn bộ menus và Settings Screen bằng bàn phím (Tab/Shift+Tab để di chuyển focus, Enter để xác nhận, Escape để hủy/quay lại) mà không cần chuột.

---

### Requirement 22: Formation Selection UI

**User Story:** Là một người chơi, tôi muốn chọn kiểu đội hình cho nhóm đơn vị bằng hotkey hoặc nút giao diện trước khi ra lệnh di chuyển, để nhóm quân di chuyển có tổ chức và giữ đúng đội hình chiến thuật.

#### Acceptance Criteria

1. WHEN người chơi chọn từ 2 Unit trở lên, THE Action_Bar SHALL hiển thị nút Formation với icon đại diện kiểu đội hình hiện tại; nhấp vào nút đó SHALL mở submenu gồm 3 lựa chọn: Line (Q mặc định), Box (W mặc định), Scatter (E mặc định), mỗi lựa chọn hiển thị icon hình ảnh minh họa đội hình tương ứng.
2. WHEN người chơi chọn kiểu Formation từ submenu hoặc nhấn Keybind tương ứng, THE Action_Bar SHALL đóng submenu và cập nhật icon nút Formation để phản ánh kiểu vừa chọn, đồng thời gửi `SetFormationCommand` đến SimulationManager.
3. IF người chơi chọn kiểu Box với ít hơn 4 Unit được chọn, THE Action_Bar SHALL hiển thị nút Box ở trạng thái mờ (alpha 50%) và Tooltip giải thích "Cần tối thiểu 4 đơn vị cho đội hình Box".
4. IF người chơi chọn kiểu Line hoặc Scatter với ít hơn 2 Unit được chọn, THE Action_Bar SHALL ẩn hoàn toàn nút Formation.
5. WHEN người chơi nhấn phím Escape khi đang ở submenu Formation, THE Action_Bar SHALL đóng submenu mà không thay đổi kiểu Formation đang chọn.
6. THE Action_Bar SHALL duy trì kiểu Formation đã chọn khi người chơi thêm hoặc bớt Unit khỏi selection hiện tại, cho đến khi người chơi chủ động thay đổi hoặc bỏ chọn toàn bộ.

---

### Requirement 23: Serialization Trạng Thái UI

**User Story:** Là một lập trình viên, tôi muốn trạng thái giao diện (nhóm unit đã lưu, cài đặt UI) được lưu và khôi phục đúng cách cùng với Snapshot game, để người chơi tiếp tục từ đúng ngữ cảnh UI sau khi tải game.

#### Acceptance Criteria

1. WHEN Save_System tạo Snapshot, THE HUD_Layer SHALL cung cấp `UIState` gồm: trạng thái 9 slot nhóm Unit (mỗi slot: mảng Unit_ID), cấu hình Game_Speed_Multiplier hiện tại, và thông tin Age Advance progress (nếu đang tiến hành) để đưa vào Snapshot.
2. WHEN Load_System khôi phục Snapshot, THE HUD_Layer SHALL đọc `UIState` từ Snapshot và khôi phục: nhóm Unit theo Unit_ID (bỏ qua Unit_ID không còn tồn tại), Game_Speed_Multiplier hiển thị, trong vòng 1 frame sau khi `SimulationManager` phát signal `tick_completed` đầu tiên.
3. FOR ALL `UIState` hợp lệ, serialize `UIState` sang JSON rồi deserialize lại SHALL tạo ra `UIState` với giá trị giống hệt ban đầu (round-trip property).
4. IF `UIState` trong Snapshot thiếu trường (do lưu từ phiên bản cũ hơn), THE HUD_Layer SHALL sử dụng giá trị mặc định cho trường bị thiếu (nhóm trống, tốc độ 1x) thay vì báo lỗi.


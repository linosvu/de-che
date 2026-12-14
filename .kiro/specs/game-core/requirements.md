# Requirements Document

## Introduction

**game-core** là tập hợp các hệ thống gameplay cốt lõi cho một game Chiến Lược Thời Gian Thực (RTS) **3D** lấy cảm hứng từ Age of Empires 2. Game được xây dựng trên engine Godot 4 (GDScript/C#) với không gian 3D đầy đủ — terrain heightmap, đơn vị di chuyển theo waypoint trên NavigationMesh, camera kiểu RTS góc nghiêng. Phạm vi spec này bao gồm simulation thế giới, bản đồ 3D, đơn vị, tài nguyên, công trình, cây công nghệ, AI đối thủ, điều kiện thắng/thua, và lưu/tải trạng thái game. Multiplayer và art pipeline là các spec riêng biệt.

Ranh giới với `ux-ui` và `art-pipeline` nằm ở `../interface-contract.md`. File đó thắng khi có mâu thuẫn: simulation C# là nguồn sự thật cho vị trí, UI gửi lệnh bằng dictionary, schema JSON là schema chung.

---

## Glossary

- **Game_Loop**: Vòng lặp cập nhật chính của game, xử lý simulation từng tick.
- **World_Simulation**: Hệ thống mô phỏng toàn bộ trạng thái thế giới game (đơn vị, công trình, tài nguyên).
- **Tick_System**: Cơ chế chia thời gian simulation thành các đơn vị cố định (tick) để đảm bảo tính nhất quán.
- **Map**: Hệ thống bản đồ 3D dựa trên terrain mesh và heightmap, quản lý địa hình và vùng di chuyển.
- **HeightMap**: Ảnh grayscale 16-bit hoặc mảng float xác định độ cao (Y) của từng điểm trên terrain mesh.
- **Terrain_Type**: Loại địa hình tại một vị trí trên Map (Đất_Bằng, Rừng, Nước_Nông, Nước_Sâu, Đồi, Đá, Đầm_Lầy), được encode vào terrain material layer.
- **WorldPosition**: Tọa độ vị trí trong không gian 3D, biểu diễn bằng Vector3 (x, y, z), đơn vị là world unit.
- **WorldUnit**: Đơn vị đo khoảng cách trong không gian 3D của game (tương đương 1 meter trong Godot).
- **Vector3**: Kiểu dữ liệu Godot biểu diễn vị trí hoặc hướng trong không gian 3D (x, y, z).
- **NavigationMesh**: Lưới polygon 3D được bake từ terrain, xác định vùng có thể đi được cho các Unit.
- **NavigationServer3D**: API Godot 4 được `GodotNavigationPathService` dùng để truy vấn đường đi trên NavigationMesh. Unit scene không gắn `NavigationAgent3D`.
- **Fog_of_War**: Hệ thống che khuất tầm nhìn — render texture phủ lên terrain, phân vùng thành trạng thái Nhìn_Thấy (sáng), Đã_Khám_Phá (tối hơn), Chưa_Khám_Phá (đen).
- **FogTexture**: Render texture 2D chiếu đè lên terrain mesh để hiển thị trạng thái Fog_of_War; độ phân giải 1 pixel/4 world units.
- **Unit**: Đơn vị di chuyển được trong game (lính, dân công, kỵ binh, v.v.), di chuyển trong không gian 3D.
- **Formation**: Cách sắp xếp đội hình của một nhóm Unit khi di chuyển hoặc chiến đấu, tính bằng Vector3 offset.
- **Pathfinder**: Hệ thống tìm đường đi cho Unit. `core/` gọi `IPathService`. Bản cài Godot dùng `NavigationServer3D` trên NavigationMesh của terrain, không gắn `NavigationAgent3D` lên từng Unit.
- **Combat_System**: Hệ thống xử lý chiến đấu giữa các Unit hoặc Unit với công trình.
- **Resource**: Tài nguyên trong game (Food, Wood, Gold, Stone).
- **Gatherer**: Unit có khả năng thu thập Resource trong phạm vi Interaction_Radius.
- **Interaction_Radius**: Khoảng cách thêm (world units, mặc định 2.0) bên ngoài cạnh footprint. Gatherer hoặc Villager tương tác được khi khoảng cách từ vị trí của họ tới điểm gần nhất trên footprint XZ nhỏ hơn hoặc bằng giá trị này. Không đo tới tâm entity.
- **Stockpile**: Kho lưu trữ tài nguyên của một người chơi.
- **Building**: Công trình cố định do người chơi xây dựng, được snap xuống mặt terrain khi đặt.
- **Construction_Queue**: Hàng đợi xây dựng hoặc sản xuất của một Building.
- **Tech_Tree**: Cây công nghệ biểu diễn các nghiên cứu và nâng cấp có sẵn.
- **Age**: Thời đại phát triển của nền văn minh người chơi (Thời Đồng, Phong Kiến, Lâu Đài, Đế Chế).
- **Research**: Hành động nghiên cứu một nút trong Tech_Tree.
- **AI_Controller**: Hệ thống điều khiển người chơi bot (AI opponent), sử dụng WorldPosition thay vì tọa độ tile.
- **Camera_Controller**: Hệ thống quản lý camera 3D kiểu RTS với góc nghiêng cố định và khả năng xoay ngang.
- **Win_Condition**: Điều kiện thắng của một ván game.
- **Lose_Condition**: Điều kiện thua của một ván game.
- **Save_System**: Hệ thống lưu trạng thái game ra file.
- **Load_System**: Hệ thống tải trạng thái game từ file.
- **Player**: Một người chơi hoặc AI tham gia ván game.
- **Line_of_Sight (LOS)**: Phạm vi tầm nhìn của một Unit hoặc Building, đo bằng world units; kiểm tra bằng raycast 3D có tính terrain occlusion.
- **Attack_Range**: Phạm vi tấn công của một Unit hoặc Building, đo bằng world units.
- **Hit_Points (HP)**: Điểm máu của một Unit hoặc Building.
- **Armor**: Giá trị giáp của một Unit hoặc Building, giảm sát thương nhận vào.
- **Damage**: Sát thương gây ra mỗi lần tấn công.
- **Cooldown**: Thời gian chờ giữa hai lần tấn công.
- **Speed**: Tốc độ di chuyển của một Unit, tính bằng world units/giây.
- **Game_Speed_Multiplier**: Hệ số nhân tốc độ toàn bộ simulation (0.5x, 1x, 1.5x, 2x).
- **Snapshot**: Bản sao trạng thái đầy đủ của World_Simulation tại một thời điểm, dùng cho Save/Load.
- **AlertEvent**: Sự kiện cảnh báo phát ra từ C# simulation sang GDScript visual layer, gồm các trường: `Type` (enum: Info, Warning, Error, Attack, ProductionComplete, BlockedExit), `WorldPosition` (Vector3, vị trí sự kiện xảy ra), `ResourceType` (ResourceType?, null nếu không liên quan đến tài nguyên), `EntityId` (int, ID của thực thể liên quan, -1 nếu không có), `Message` (string, mô tả ngắn gọn để hiển thị trên HUD).
- **Population_Cap**: Giới hạn dân số tối đa của một Player tại một thời điểm, xác định bởi tổng năng lực dân số của tất cả Building còn sống thuộc Player đó.
- **Current_Population**: Số lượng Unit đang sống của một Player tại một thời điểm.
- **Population_System**: Hệ thống quản lý dân số, kiểm soát số lượng Unit tối đa mà một Player có thể sở hữu đồng thời.
- **Civilization**: Nền văn minh mà Player lựa chọn trước ván game, áp dụng bộ bonus modifiers lên chỉ số Unit, Building, tốc độ thu thập tài nguyên, hoặc giảm chi phí nghiên cứu.
- **Patrol**: Hành vi tuần tra của một Unit, di chuyển lặp lại giữa hai hoặc nhiều waypoint theo thứ tự và tự động tấn công kẻ địch trong Attack_Range khi phát hiện.
- **Waypoint**: Một WorldPosition trung gian trong lộ trình tuần tra của Unit đang ở chế độ Patrol.

---

## Requirements

### Requirement 1: Game Loop và World Simulation

**User Story:** Là một lập trình viên game, tôi muốn có một vòng lặp simulation nhất quán dựa trên tick, để đảm bảo mọi thực thể trong game cập nhật đồng bộ và có thể tái hiện lại kết quả.

#### Acceptance Criteria

1. THE Game_Loop SHALL cập nhật World_Simulation theo chu kỳ tick cố định là 20 tick/giây (mỗi tick = 50ms ± 2ms thời gian thực).
2. THE Tick_System SHALL đánh số thứ tự từng tick bắt đầu từ 0, tăng dần 1 đơn vị mỗi tick.
3. WHEN Game_Speed_Multiplier thay đổi, THE Game_Loop SHALL điều chỉnh thời gian mỗi tick thành 50ms ÷ Game_Speed_Multiplier ± 2ms, sao cho tốc độ simulation thay đổi tương ứng.
4. WHERE Game_Speed_Multiplier được hỗ trợ, THE Game_Loop SHALL chấp nhận các giá trị 0.5, 1.0, 1.5, và 2.0.
5. IF Game_Speed_Multiplier được đặt thành giá trị ngoài tập {0.0, 0.5, 1.0, 1.5, 2.0}, THEN THE Game_Loop SHALL từ chối giá trị đó, giữ nguyên Game_Speed_Multiplier hiện tại, và ghi log cảnh báo.
6. WHEN Game_Speed_Multiplier bằng 0 (game tạm dừng), THE Game_Loop SHALL dừng cập nhật World_Simulation và giữ nguyên toàn bộ trạng thái cho đến khi Game_Speed_Multiplier được đặt lại về giá trị hợp lệ khác 0.
7. THE World_Simulation SHALL duy trì danh sách tất cả Unit, Building, và Resource chưa bị loại bỏ khỏi game trong ván game hiện tại.
8. WHEN một thực thể (Unit, Building, Resource) bị loại bỏ khỏi game, THE World_Simulation SHALL xóa thực thể đó khỏi danh sách trong cùng tick xảy ra sự kiện.
9. IF trạng thái ban đầu của World_Simulation và chuỗi đầu vào (lệnh người chơi, lệnh AI) là giống nhau qua hai lần chạy, THEN THE Tick_System SHALL tạo ra kết quả World_Simulation (entity list, entity attributes, Tick_Counter) giống hệt nhau sau cùng số tick.

---

### Requirement 2: Map và Hệ Thống Địa Hình 3D

**User Story:** Là một người chơi, tôi muốn chơi trên một bản đồ 3D có địa hình đa dạng với đồi núi và thung lũng thực sự, để tạo ra sự phong phú về chiến thuật và trải nghiệm hình ảnh khác nhau mỗi ván.

#### Acceptance Criteria

1. THE Map SHALL được cấu thành từ terrain mesh 3D kích thước từ 512×512 đến 4096×4096 world units theo bội số của 512 (512, 1024, 1536, 2048, 2560, 3072, 4096), chiều cao (Y) xác định bởi HeightMap.
2. THE Map SHALL gán mỗi vùng bề mặt đúng một Terrain_Type trong tập: Đất_Bằng, Rừng, Nước_Nông, Nước_Sâu, Đồi, Đá, Đầm_Lầy — được encode vào terrain material layer tương ứng.
3. WHEN một Unit cố gắng di chuyển vào vùng có Terrain_Type là Nước_Sâu hoặc Đá, THE NavigationMesh SHALL không bake polygon cho vùng đó, khiến IPathService không trả đường đi xuyên qua vùng đó và Unit giữ nguyên vị trí hiện tại.
4. IF Pathfinder không tìm được đường đi hợp lệ đến WorldPosition đích do toàn bộ đường đi bị chặn, THEN THE Pathfinder SHALL hủy lệnh di chuyển và thông báo cho Player rằng đích không thể đến được.
5. THE Map SHALL xác định độ cao địa hình bằng HeightMap liên tục với giá trị Y từ 0.0 đến 50.0 world units, độ phân giải HeightMap tối thiểu 1 sample/4 world units.
6. WHEN Combat_System tính Damage từ Unit tấn công đến mục tiêu, THE Combat_System SHALL tính delta Y = (Y_attacker − Y_target); IF delta Y lớn hơn 5.0 world units, THEN THE Combat_System SHALL tăng Damage thêm 25%; IF delta Y lớn hơn 10.0 world units, THEN THE Combat_System SHALL tăng Damage thêm 50%; IF delta Y nhỏ hơn hoặc bằng 5.0, THEN THE Combat_System SHALL không áp dụng bonus.
7. IF chế độ game là campaign hoặc scenario, THEN THE Map SHALL đặt các cluster tài nguyên tại WorldPosition cố định. Mỗi người chơi có từ 1 đến 20 cluster cho mỗi loại tài nguyên. Mỗi cây trong một cụm rừng là một Resource_Node riêng. Tổng Resource_Node trên một Map không vượt quá `clamp(200 + 120×players + map_size/8, 400, 2000)`.
8. IF chế độ game là skirmish hoặc multiplayer, THEN THE Map SHALL đặt các cluster tài nguyên theo seed của Map, cùng giới hạn 1 đến 20 cluster mỗi loại mỗi người chơi và cùng trần Resource_Node theo công thức ở 2.7. Layout Arabia-lite mỗi phe: 3 woodline, 6 berry, 3 cụm vàng (amount 5600/3200/3200), 2 cụm đá (1750/1400); mặt trước TC thoáng về phía giữa map.
9. THE Map SHALL được tạo sinh bằng thuật toán xác định dựa trên một seed số nguyên 32-bit có dấu (−2,147,483,648 đến 2,147,483,647), sao cho cùng seed trên cùng phiên bản game luôn tạo ra cùng bản đồ.

#### Acceptance Criteria — Fog of War

10. THE Fog_of_War SHALL sử dụng FogTexture phủ lên terrain mesh để biểu diễn ba trạng thái cho mỗi Player: Nhìn_Thấy (độ sáng 100%), Đã_Khám_Phá (độ sáng 40%), Chưa_Khám_Phá (đen hoàn toàn, 0%).
11. WHEN một Unit hoặc Building của Player được đặt hoặc di chuyển, THE Fog_of_War SHALL cập nhật FogTexture để đặt tất cả vùng trong bán kính LOS của đơn vị đó (đo bằng khoảng cách trên mặt phẳng XZ, world units) sang trạng thái Nhìn_Thấy. LOS lấy từ data config của Unit hoặc Building; IF trường đó thiếu, THEN LOS fallback là 6.0 world units. Độ phân giải FogTexture là 1 pixel trên 4 world units.
12. WHEN tất cả Unit và Building của Player rời khỏi vùng LOS bao phủ một điểm trên FogTexture, THE Fog_of_War SHALL chuyển điểm đó sang trạng thái Đã_Khám_Phá và giữ nguyên màu sắc terrain lần cuối nhìn thấy.
13. IF một vùng có trạng thái Đã_Khám_Phá hoặc Chưa_Khám_Phá đối với Player, THEN THE Fog_of_War SHALL không hiển thị mesh/sprite của Unit và Building đối phương trong vùng đó trên màn hình của Player đó.
14. WHEN Player bắt đầu ván game, THE Fog_of_War SHALL khởi tạo toàn bộ FogTexture sang trạng thái Chưa_Khám_Phá, sau đó mở vùng Nhìn_Thấy theo LOS ban đầu của các Unit và Building khởi đầu.
15. IF terrain giữa Unit quan sát và điểm đích có độ cao Y cao hơn Y của Unit quan sát cộng 2.0 world units, THEN THE Fog_of_War SHALL thực hiện raycast 3D để kiểm tra occlusion và không mở trạng thái Nhìn_Thấy sang vùng bị chắn bởi địa hình đó.

---

### Requirement 3: Đơn Vị — Di Chuyển và Pathfinding 3D

**User Story:** Là một người chơi, tôi muốn điều khiển các đơn vị di chuyển đến vị trí chỉ định trong không gian 3D một cách tự nhiên và tránh chướng ngại vật, để không phải tự quản lý từng bước đi.

#### Acceptance Criteria

1. WHEN người chơi ra lệnh di chuyển cho một Unit đến một WorldPosition đích, THE Pathfinder SHALL tính toán đường đi trên NavigationMesh có tổng khoảng cách ít nhất trong vòng 100ms thời gian thực (wall-clock) tính từ thời điểm nhận lệnh, áp dụng cho mỗi Unit riêng lẻ.
2. THE Pathfinder SHALL tính đường đi 3D bằng `IPathService`. Bản cài trong game dùng NavigationServer3D và A* trên NavigationMesh của terrain. Waypoint được lưu trên Unit ngay khi lệnh được nhận; các tick sau không hỏi lại dịch vụ đường đi. Unit không mang NavigationAgent3D.
3. WHEN đường đi đến WorldPosition đích bị chặn hoàn toàn, THE Pathfinder SHALL di chuyển Unit đến WorldPosition có thể đi được có khoảng cách XZ nhỏ nhất tính từ đích; nếu có nhiều vị trí cùng khoảng cách, THE Pathfinder SHALL chọn vị trí có tọa độ X nhỏ hơn, ưu tiên Z nhỏ hơn nếu X bằng nhau.
4. THE Unit SHALL di chuyển với tốc độ bằng Speed (đơn vị: world units/giây, giá trị từ 2.0 đến 15.0) được định nghĩa trong data config của loại Unit đó, nhân với Game_Speed_Multiplier.
5. WHEN nhiều Unit được ra lệnh di chuyển cùng lúc đến cùng khu vực, THE Pathfinder SHALL phân công mỗi Unit một WorldPosition đích riêng biệt trong bán kính 4.0 world units quanh điểm chỉ định; IF không đủ vị trí trống trong bán kính đó, THEN THE Pathfinder SHALL giữ nguyên WorldPosition đích gốc cho các Unit không được phân công vị trí thay thế.
6. WHEN một Unit đang di chuyển và nhận lệnh di chuyển mới, THE Unit SHALL hủy đường đi hiện tại và bắt đầu tính toán đường đi mới đến WorldPosition đích mới ngay trong cùng tick xử lý lệnh đó.
7. WHEN người chơi ra lệnh Patrol cho một Unit với ít nhất 2 Waypoint, THE Unit SHALL chuyển sang trạng thái Patrol và di chuyển lần lượt đến từng Waypoint theo thứ tự, lặp lại từ Waypoint đầu tiên khi đến Waypoint cuối cùng.
8. WHILE một Unit đang ở trạng thái Patrol và phát hiện Unit thù trong Attack_Range, THE Combat_System SHALL cho Unit đó tự động tấn công mục tiêu thù theo cùng ưu tiên như tấn công tự động thông thường; WHEN không còn mục tiêu thù trong Attack_Range, THE Unit SHALL tiếp tục di chuyển đến Waypoint tiếp theo.
9. IF người chơi ra lệnh Patrol với ít hơn 2 Waypoint, THEN THE Pathfinder SHALL từ chối lệnh và không thay đổi hành vi hiện tại của Unit.
10. WHEN một Unit đang Patrol nhận lệnh di chuyển, tấn công, hoặc Stop, THE Unit SHALL hủy lộ trình Patrol và thực thi lệnh mới ngay trong cùng tick.

---

### Requirement 4: Đơn Vị — Chiến Đấu

**User Story:** Là một người chơi, tôi muốn các đơn vị của tôi tự động tấn công kẻ thù trong tầm với, để tôi tập trung vào chiến lược tổng thể thay vì ra lệnh tấn công thủ công từng đơn vị.

#### Acceptance Criteria

1. WHEN một Unit của Player A ở trong Attack_Range của Unit thù (Player B), THE Combat_System SHALL khởi động tấn công tự động vào mục tiêu thù có khoảng cách 3D nhỏ nhất sau 1 tick phát hiện, trừ khi Unit đang ở chế độ Hold_Position; nếu có nhiều mục tiêu cùng khoảng cách, THE Combat_System SHALL chọn mục tiêu có Unit_ID nhỏ nhất.
2. THE Combat_System SHALL tính sát thương theo công thức: `sát_thương_thực = max(1, Damage_attacker - Armor_defender)`.
3. WHEN một Unit nhận sát thương, THE Combat_System SHALL giảm HP của Unit đó đúng bằng sát thương thực tính theo công thức trên.
4. WHEN HP của một Unit giảm về 0 hoặc âm, THE World_Simulation SHALL loại bỏ Unit đó khỏi game ngay trong tick hiện tại.
5. THE Combat_System SHALL áp dụng Cooldown (đơn vị: giây, giá trị từ 0.1 đến 60.0 theo data config của loại Unit) giữa hai lần tấn công liên tiếp của cùng một Unit; trong thời gian Cooldown, Unit không thực hiện thêm bất kỳ đòn tấn công nào.
6. WHERE Unit có loại là Archer hoặc Trebuchet (tấn công tầm xa), THE Combat_System SHALL đo Attack_Range bằng khoảng cách 3D (world units) và không yêu cầu Unit tiếp xúc vật lý với mục tiêu; THE Combat_System SHALL thực hiện raycast 3D để kiểm tra LOS trước khi cho phép tấn công.
7. WHEN mục tiêu tấn công chết hoặc rời khỏi Attack_Range, THE Combat_System SHALL chọn mục tiêu thay thế có khoảng cách 3D nhỏ nhất trong Attack_Range sau 1 tick chờ; IF không có mục tiêu nào trong Attack_Range, THEN THE Combat_System SHALL dừng tấn công và chuyển Unit về trạng thái Idle.
8. THE Combat_System SHALL hỗ trợ 5 loại kháng cự (armor class): Bộ Binh, Kỵ Binh, Công Thành, Công Trình, Tàu Chiến. Tàu Chiến không có unit nào ở v1. WHEN tính sát thương, THE Combat_System SHALL áp dụng công thức: `sát_thương_thực = max(1, (Damage_attacker + Damage_Bonus_vs_ArmorClass) - Armor_defender)`, trong đó Damage_Bonus_vs_ArmorClass là giá trị được định nghĩa trong data config của loại Unit tấn công cho từng armor class mục tiêu (giá trị từ 0 đến 999). Kết quả luôn tối thiểu 1: giáp cao hơn sát thương không chặn đòn.
9. WHERE Unit có `deploy_time` trong data config (Trebuchet), THE Combat_System SHALL không gây sát thương cho đến khi Unit đứng yên đủ `deploy_time` giây thực ở tốc độ 1x sau lệnh tấn công. WHEN Unit đó nhận lệnh di chuyển hoặc dừng, THE Combat_System SHALL hủy trạng thái triển khai và đặt lại thời gian chờ.

---

### Requirement 5: Đơn Vị — Đội Hình

**User Story:** Là một người chơi, tôi muốn sắp xếp đơn vị theo đội hình, để di chuyển nhóm lớn trông có tổ chức và duy trì lợi thế chiến thuật.

#### Acceptance Criteria

1. THE Formation SHALL hỗ trợ 3 kiểu đội hình: Line (hàng ngang), Box (hình hộp bảo vệ trung tâm), Scatter (phân tán).
2. WHEN người chơi chọn nhiều Unit và chọn kiểu đội hình trước khi ra lệnh di chuyển, THE Formation SHALL tính toán Vector3 offset đích riêng cho từng Unit dựa trên kiểu đội hình được chọn, với Unit tốc độ cao nhất làm anchor (vị trí trung tâm); tọa độ Y của từng đích được snap xuống bề mặt NavigationMesh tại XZ tương ứng.
3. IF số Unit được chọn nhỏ hơn số tối thiểu yêu cầu của kiểu đội hình (Line/Scatter: 2, Box: 4), THEN THE Formation SHALL không áp dụng đội hình và di chuyển từng Unit đến WorldPosition đích độc lập.
4. WHEN đội hình di chuyển, THE Formation SHALL duy trì khoảng cách XZ giữa các Unit bằng đúng 2.0 world units, sai số không vượt quá 0.5 world units.
5. WHEN một Unit trong đội hình bị tiêu diệt, THE Formation SHALL tự động điều chỉnh Vector3 offset của các Unit còn lại để lấp khoảng trống trong vòng 3 tick.
6. IF một Unit trong đội hình bị địa hình chặn tại WorldPosition đích được phân công, THEN THE Formation SHALL tìm WorldPosition trống gần nhất trên NavigationMesh trong bán kính 4.0 world units (XZ) quanh vị trí đích ban đầu của Unit đó.

---

### Requirement 6: Hệ Thống Tài Nguyên

**User Story:** Là một người chơi, tôi muốn thu thập và quản lý tài nguyên, để xây dựng đội quân và phát triển nền văn minh của mình.

#### Acceptance Criteria

1. THE Resource SHALL có 4 loại: Food, Wood, Gold, Stone — mỗi loại được biểu diễn bằng một số nguyên không âm.
2. THE Stockpile SHALL lưu trữ số lượng từng loại Resource của mỗi Player, giới hạn tối đa là 99,999 đơn vị mỗi loại.
3. WHILE khoảng cách từ Gatherer tới điểm gần nhất trên footprint XZ của Resource node nhỏ hơn hoặc bằng Interaction_Radius (mặc định 2.0 world units, đo ngoài cạnh footprint), THE Gatherer SHALL tự động thu thập Resource với tốc độ được định nghĩa theo loại Gatherer trong data config (đơn vị: tài nguyên/tick).
4. WHEN Gatherer đang mang đủ `carry_capacity` của loại unit đó (Villager mặc định 10; research được phép tăng sức chứa này), THE Gatherer SHALL tự động di chuyển đến Building kho chứa gần nhất — khoảng cách tới cạnh footprint — để nộp tài nguyên vào Stockpile. Kho hợp lệ là Town Center, Lumber Camp, Mining Camp, Mill, hoặc Farm khi Farm nhận Food.
5. IF không có Building kho chứa hợp lệ trong phạm vi bản đồ, THEN THE Gatherer SHALL dừng lại tại WorldPosition hiện tại và chờ cho đến khi có Building kho chứa xuất hiện, không tiếp tục thu thập thêm.
6. WHEN một Gatherer nộp tài nguyên vào kho, THE Stockpile SHALL tăng đúng bằng lượng tài nguyên nộp vào; nếu tổng vượt 99,999 thì giá trị được giới hạn tại 99,999 và phần dư bị mất.
7. WHEN một Resource node bị thu thập hết (số lượng về 0), THE World_Simulation SHALL xóa Resource node đó khỏi bản đồ ngay trong tick tiếp theo; nếu Gatherer đang mang ít hơn `carry_capacity` tại thời điểm đó, THE Gatherer SHALL di chuyển về kho và nộp phần tài nguyên đang mang. Node có lượng vô hạn (Farm) không bị xóa.
8. IF người chơi cố gắng chi tiêu một loại Resource vượt quá số lượng hiện có trong Stockpile, THEN THE Game_Loop SHALL từ chối hành động đó và hiển thị thông báo không đủ tài nguyên.
9. THE Stockpile SHALL trả về số lượng hiện tại của từng loại Resource trong không quá 1 millisecond khi được truy vấn.

---

### Requirement 7: Hệ Thống Dân Số

**User Story:** Là một người chơi, tôi muốn có giới hạn dân số rõ ràng để cân bằng chiến lược phát triển giữa xây nhà và đào tạo quân, giúp ván game có chiều sâu kinh tế.

#### Acceptance Criteria

1. THE Population_System SHALL tính Population_Cap của mỗi Player bằng tổng giá trị năng lực dân số của tất cả Building ở trạng thái Hoàn_Thành thuộc Player đó, trong đó Town Center đóng góp 10, House đóng góp 5, Castle đóng góp 20; các Building không thuộc danh sách này đóng góp 0.
2. THE Population_System SHALL tính Current_Population của mỗi Player bằng tổng số Unit đang sống thuộc Player đó.
3. THE Population_System SHALL giới hạn Population_Cap tối đa là 200 đơn vị bất kể Player xây bao nhiêu Building cung cấp dân số.
4. IF Current_Population của Player lớn hơn hoặc bằng Population_Cap khi Player cố gắng thêm Unit vào Construction_Queue, THEN THE Game_Loop SHALL từ chối lệnh sản xuất và hiển thị thông báo "Dân số đã đạt giới hạn" kèm theo giá trị Current_Population và Population_Cap hiện tại.
5. WHEN một Unit bị tiêu diệt, THE Population_System SHALL giảm Current_Population của Player sở hữu Unit đó đúng 1 đơn vị ngay trong tick xảy ra sự kiện.
6. WHEN một Unit sản xuất xong và xuất hiện trên bản đồ, THE Population_System SHALL tăng Current_Population của Player sở hữu Unit đó đúng 1 đơn vị ngay trong tick đó.
7. WHEN một Building cung cấp dân số bị tiêu diệt và Population_Cap mới nhỏ hơn Current_Population, THE Population_System SHALL không tiêu diệt các Unit hiện có; THE Game_Loop SHALL chỉ ngăn sản xuất Unit mới cho đến khi Population_Cap vượt lại Current_Population.
8. THE Population_System SHALL expose Current_Population và Population_Cap hiện tại trong PlayerState để HUD truy vấn và hiển thị theo dạng "Current_Population / Population_Cap".

---

### Requirement 8: Hệ Thống Công Trình — Đặt Và Xây Dựng

**User Story:** Là một người chơi, tôi muốn xây dựng công trình trên bản đồ 3D, để mở rộng căn cứ, sản xuất đơn vị và phát triển nền kinh tế.

#### Acceptance Criteria

1. WHEN người chơi chọn đặt một Building, THE Building SHALL hiển thị bản xem trước 3D (placement preview) trên terrain, bôi xanh nếu vị trí hợp lệ và bôi đỏ nếu không hợp lệ; preview SHALL được snap xuống bề mặt terrain tại WorldPosition con trỏ chỉ.
2. THE Building SHALL chỉ được đặt trên vùng Terrain_Type là Đất_Bằng hoặc Đồi với độ dốc không vượt quá 15 độ, và không chồng lên Unit, Building khác, hoặc Resource node.
3. WHEN người chơi xác nhận đặt Building tại vị trí hợp lệ, THE Game_Loop SHALL trừ chi phí tài nguyên tương ứng từ Stockpile ngay lập tức.
4. WHEN một Villager được giao xây một Building và khoảng cách từ Villager tới cạnh footprint của Building nhỏ hơn hoặc bằng Interaction_Radius (2.0 world units), THE Building SHALL chuyển sang trạng thái Đang_Xây với HP ban đầu bằng 1, và tăng dần HP theo thời gian xây dựng được định nghĩa trong data config cho đến khi đạt HP tối đa.
5. WHEN HP của Building đang xây đạt 100% HP tối đa, THE Building SHALL chuyển sang trạng thái Hoàn_Thành và bắt đầu hoạt động.
6. WHEN nhiều Villager cùng xây một Building, THE Building SHALL tăng tốc độ xây dựng theo công thức: tốc độ_base × (1 + 0.5 × N_villager_bổ_sung), tối đa 5 Villager tổng cộng (tốc độ tối đa = 3× tốc độ base).
7. IF một Building đang xây bị tấn công và HP về 0, THEN THE World_Simulation SHALL xóa Building đó và hoàn trả 50% chi phí tài nguyên gốc theo data config về Stockpile của Player.
8. IF Villager đang xây bị tiêu diệt, THEN THE Building SHALL giữ nguyên HP hiện tại và chuyển sang trạng thái chờ, cho đến khi có Villager mới được giao xây tiếp.
9. THE Building SHALL có thuộc tính HP tối đa, Armor, và chi phí tài nguyên, được định nghĩa trong data config và có thể thay đổi qua Research.
10. WHEN một Villager được giao sửa chữa (repair) một Building ở trạng thái Hoàn_Thành có Current_HP nhỏ hơn Max_HP và khoảng cách từ Villager tới cạnh footprint nhỏ hơn hoặc bằng Interaction_Radius (2.0 world units), THE Building SHALL tăng HP với tốc độ bằng 50% tốc độ xây dựng base của loại Building đó, được định nghĩa trong data config.
11. WHEN một Building đang được repair đạt đến Max_HP, THE World_Simulation SHALL dừng hành động repair và chuyển Villager về trạng thái Idle.
12. IF không có Villager nào được giao repair Building, THEN THE Building SHALL không tự phục hồi HP theo thời gian.

---

### Requirement 9: Hệ Thống Công Trình — Hàng Đợi Sản Xuất

**User Story:** Là một người chơi, tôi muốn xếp hàng sản xuất nhiều đơn vị cùng lúc tại một công trình, để duy trì nhịp độ sản xuất quân đội liên tục mà không cần quan tâm thường xuyên.

#### Acceptance Criteria

1. THE Construction_Queue SHALL hỗ trợ tối đa 10 mục trong hàng đợi cho mỗi Building sản xuất.
2. WHEN người chơi thêm một Unit vào Construction_Queue và Stockpile có đủ tài nguyên, THE Game_Loop SHALL trừ chi phí tài nguyên của Unit đó từ Stockpile trong cùng tick mà lệnh được tiếp nhận.
3. IF Stockpile không đủ tài nguyên để thêm Unit vào Construction_Queue, THEN THE Game_Loop SHALL từ chối thêm mục đó và hiển thị thông báo chỉ rõ loại tài nguyên và lượng còn thiếu.
4. WHEN Construction_Queue đang trống và một mục mới được thêm vào, THE Building SHALL bắt đầu sản xuất mục đó ngay trong tick tiếp theo.
5. WHEN việc sản xuất một Unit hoàn thành, THE Building SHALL xuất Unit đó tại WorldPosition kế bên cửa ra của Building (được định nghĩa trong data config theo offset Vector3 từ tâm Building) và tự động bắt đầu sản xuất mục tiếp theo trong hàng đợi (nếu có).
6. WHEN người chơi hủy một mục trong Construction_Queue chưa bắt đầu sản xuất, THE Game_Loop SHALL hoàn trả 100% chi phí tài nguyên của mục đó về Stockpile.
7. WHEN người chơi hủy mục đang sản xuất dở, THE Game_Loop SHALL hoàn trả 50% chi phí tài nguyên của mục đó về Stockpile.
8. IF WorldPosition kế bên cửa ra của Building bị chặn hoàn toàn khi Unit sản xuất xong, THEN THE Building SHALL giữ Unit đó trong trạng thái chờ tối đa 10 tick, sau đó tìm WorldPosition trống gần nhất trên NavigationMesh trong bán kính 6.0 world units.
9. IF sau 10 tick chờ không tìm được WorldPosition trống trong bán kính 6.0 world units, THEN THE Building SHALL dừng sản xuất toàn bộ hàng đợi và hiển thị cảnh báo "lối ra bị chặn" đến Player cho đến khi vị trí trống xuất hiện.

---

### Requirement 10: Tech Tree và Nâng Cấp Thời Đại

**User Story:** Là một người chơi, tôi muốn nghiên cứu công nghệ và nâng cấp thời đại để mở khóa đơn vị và công trình mạnh hơn, tạo chiều sâu phát triển lâu dài trong ván game.

#### Acceptance Criteria

1. THE Tech_Tree SHALL định nghĩa 4 Age theo thứ tự: Thời_Đồng (Bronze Age), Phong_Kiến (Feudal Age), Lâu_Đài (Castle Age), Đế_Chế (Imperial Age).
2. THE Tech_Tree SHALL cấu trúc các nút Research dưới dạng đồ thị có hướng không chu trình (DAG), trong đó mỗi nút có thể yêu cầu một hoặc nhiều nút tiên quyết (prerequisites) đã hoàn thành.
3. WHEN Player hoàn thành các điều kiện nâng cấp Age, THE Tech_Tree SHALL khởi động quá trình nâng cấp trong 60 giây thực (ở tốc độ 1x); khi hoàn thành, mở khóa tất cả Unit, Building, và Research thuộc Age mới.
4. THE Tech_Tree SHALL yêu cầu điều kiện tối thiểu để nâng cấp từ Thời_Đồng lên Phong_Kiến: có Town Center và đủ 500 Food; từ Phong_Kiến lên Lâu_Đài: có 2 công trình thuộc Phong_Kiến và đủ 800 Food + 200 Gold; từ Lâu_Đài lên Đế_Chế: có 3 công trình thuộc Lâu_Đài và đủ 1000 Food + 800 Gold.
5. WHEN một Research hoàn thành, THE Tech_Tree SHALL áp dụng hiệu ứng của Research đó cho tất cả Unit và Building hiện có lẫn sản xuất sau này của Player đó trong vòng 1 tick.
6. WHILE một Research đang được thực hiện tại Building, THE Construction_Queue của Building đó SHALL chặn không cho thêm Research khác cho đến khi Research hiện tại hoàn thành.
7. IF Player hủy một Research đang thực hiện, THEN THE Game_Loop SHALL hoàn trả 50% chi phí tài nguyên gốc của Research đó về Stockpile.
8. IF Player cố gắng nghiên cứu một nút Research chưa đủ điều kiện tiên quyết, THEN THE Tech_Tree SHALL từ chối và hiển thị danh sách tên nút tiên quyết chưa hoàn thành và tài nguyên còn thiếu.
9. THE Tech_Tree SHALL lưu trạng thái hoàn thành của từng Research (đã nghiên cứu / chưa nghiên cứu) vào Snapshot khi game lưu.

---

### Requirement 11: Civilization và Bonus

**User Story:** Là một người chơi, tôi muốn chọn một nền văn minh với bộ chỉ số đặc trưng, để mỗi ván game có phong cách chiến lược khác nhau và khuyến khích khám phá nhiều cách chơi.

#### Acceptance Criteria

1. THE Game_Loop SHALL đọc danh sách Civilization từ file `data/civilizations/*.json` khi khởi động, trong đó mỗi file định nghĩa một Civilization với các bonus modifiers: tốc độ thu thập tài nguyên (multiplier, giá trị từ 0.5 đến 2.0), giảm chi phí nghiên cứu (phần trăm từ 0 đến 50%), tăng chỉ số Unit cụ thể (Damage, Armor, Speed — giá trị tuyệt đối hoặc phần trăm), và giảm chi phí xây dựng Building (phần trăm từ 0 đến 30%).
2. WHEN một ván game bắt đầu, THE Game_Loop SHALL áp dụng toàn bộ bonus modifier của Civilization được Player chọn lên tất cả Unit, Building, và Research cost của Player đó trong tick đầu tiên (tick 0).
3. WHEN một Unit mới được sản xuất sau khi ván game đã bắt đầu, THE Game_Loop SHALL áp dụng đầy đủ Civilization bonus của Player sở hữu Unit đó ngay khi Unit xuất hiện trên bản đồ.
4. WHEN một Research hoàn thành và áp dụng effect lên Unit/Building, THE Game_Loop SHALL tính Civilization bonus trước khi áp dụng Research bonus, đảm bảo Civilization bonus và Research bonus cộng gộp chính xác.
5. IF một Player chưa chọn Civilization khi ván game bắt đầu, THEN THE Game_Loop SHALL tự động gán Civilization mặc định (Civilization đầu tiên trong danh sách theo thứ tự alphabet) và ghi log cảnh báo.
6. THE Game_Loop SHALL lưu lựa chọn Civilization của mỗi Player vào Snapshot để khôi phục đúng bonus khi tải lại game.

---

### Requirement 12: AI Opponent

**User Story:** Là một người chơi đơn, tôi muốn có AI đối thủ có thể điều hành nền kinh tế và quân đội một cách hợp lý, để trải nghiệm thách thức tương tự chơi với người thật.

#### Acceptance Criteria

1. THE AI_Controller SHALL thực hiện các hành động thông qua cùng bộ lệnh (API) mà Player người dùng sử dụng, không được truy cập trực tiếp vào World_Simulation ngoài các hàm công khai.
2. THE AI_Controller SHALL đưa ra quyết định mỗi 5 tick (250ms thực tế ở tốc độ 1x), không vượt quá 10ms CPU mỗi lần quyết định.
3. WHILE tỷ lệ Gatherer : tổng dân số của AI thấp hơn 40% trong giai đoạn Thời_Đồng hoặc Phong_Kiến, THE AI_Controller SHALL ưu tiên sản xuất thêm Gatherer trong chu kỳ quyết định tiếp theo trước các hành động quân sự.
4. WHEN AI_Controller có đủ tài nguyên và công trình yêu cầu, THE AI_Controller SHALL phát lệnh nâng cấp Age trong vòng 3 chu kỳ quyết định (15 tick) trước khi thực hiện thêm bất kỳ hành động huấn luyện quân nào.
5. WHEN AI_Controller phát hiện quân địch tiến vào lãnh thổ (trong bán kính 120.0 world units quanh Town Center của AI), THE AI_Controller SHALL điều động đơn vị quân sự gần nhất để bảo vệ trong vòng 3 tick phát hiện.
6. WHEN 3 phút thực tế trôi qua kể từ thời điểm game bắt đầu hoặc kể từ kết thúc đợt tấn công trước, THE AI_Controller SHALL tổ chức ít nhất 1 đợt tấn công vào căn cứ Player với nhóm tối thiểu 5 Unit quân sự.
7. THE AI_Controller SHALL hỗ trợ 3 mức độ khó với chu kỳ quyết định như sau: Dễ (mỗi 10 tick, Fog_of_War đầy đủ), Thường (mỗi 5 tick, Fog_of_War đầy đủ), Khó (mỗi 5 tick, Fog_of_War đầy đủ, thời gian chờ nâng Age giảm 20%).
8. IF AI_Controller gặp lỗi nội bộ trong một chu kỳ quyết định, THEN THE AI_Controller SHALL ghi log lỗi và bỏ qua chu kỳ đó mà không làm crash game.

---

### Requirement 13: Camera 3D và Điều Khiển

**User Story:** Là một người chơi, tôi muốn di chuyển camera 3D kiểu RTS linh hoạt và chọn đơn vị dễ dàng, để quan sát toàn bộ chiến trường 3D và ra lệnh hiệu quả.

**Chủ sở hữu triển khai:** spec `ux-ui`. game-core không viết lại các task camera, selection, minimap. Hành vi dưới đây vẫn là hợp đồng. Phím cụ thể nằm ở `interface-contract.md` mục 7.

#### Acceptance Criteria

1. THE Camera_Controller SHALL hỗ trợ di chuyển bằng 4 cách: phím mũi tên (không dùng WASD vì Q/W/E là đội hình, S là Stop), di chuột đến rìa màn hình, kéo chuột giữa (middle-click drag), và nhấp vào minimap.
2. THE Camera_Controller SHALL duy trì góc pitch cố định từ 45° đến 60° so với mặt phẳng XZ, hỗ trợ xoay ngang (yaw) toàn bộ 360° bằng cách giữ Alt + chuột giữa và kéo ngang (kéo chuột giữa không có Alt là pan).
3. THE Camera_Controller SHALL giới hạn focal point của camera trong phạm vi Map (0 đến chiều rộng Map trên X, 0 đến chiều sâu Map trên Z), không cho phép cuộn ra ngoài biên bản đồ.
4. THE Camera_Controller SHALL hỗ trợ zoom bằng scroll chuột bằng cách thay đổi khoảng cách từ camera đến focal point trong khoảng từ 18.0 đến 140.0 world units với bước nhảy 9.0 world units mỗi lần scroll, với FOV 30°. Góc mở ván là yaw 45° và pitch 45°.
5. WHEN người chơi nhấp trái vào một Unit hoặc Building của mình, THE Camera_Controller SHALL chọn thực thể đó và hiển thị panel thông tin (HP, trạng thái, hành động khả dụng).
6. WHEN người chơi kéo vùng chọn (drag selection) trên màn hình 2D, THE Camera_Controller SHALL chiếu vùng chọn thành frustum 3D và chọn tất cả Unit của người chơi đó có WorldPosition nằm trong frustum đó; IF số Unit vượt quá 40, THEN THE Camera_Controller SHALL chọn 40 Unit có HP cao nhất.
7. THE Camera_Controller SHALL hỗ trợ phím tắt Ctrl+[1–9] để lưu nhóm đơn vị. Phím [1–9] chỉ chọn lại nhóm và cập nhật panel, không di chuyển camera. Nhấn đúp [1–9] trong vòng 0.3 giây thì di chuyển camera đến focal point trung bình của nhóm.
8. WHEN người chơi nhấp đúp vào một Unit, THE Camera_Controller SHALL chọn tất cả Unit cùng loại đang hiển thị trong frustum camera hiện tại.
9. WHEN người chơi nhấn phím Space (`game_event_jump`), THE Camera_Controller SHALL di chuyển camera đến WorldPosition của sự kiện quan trọng chưa được xem gần nhất theo thời gian thực, ưu tiên theo thứ tự: Unit đang bị tấn công trước, sản xuất hoàn thành sau. Tạm dừng game dùng phím P (`game_pause`), không dùng Space.

---

### Requirement 14: Điều Kiện Thắng/Thua

**User Story:** Là một người chơi, tôi muốn có điều kiện thắng thua rõ ràng, để biết khi nào ván game kết thúc và tôi có thắng không.

#### Acceptance Criteria

1. THE Win_Condition SHALL mặc định là Tiêu_Diệt: Player thắng khi tất cả Town Center và Villager của tất cả đối thủ bị tiêu diệt.
2. THE Lose_Condition SHALL kích hoạt khi tất cả Town Center và Villager của Player bị tiêu diệt — Player đó thua và bị loại khỏi ván game ngay lập tức.
3. WHEN điều kiện thắng/thua được kích hoạt, THE Game_Loop SHALL dừng simulation trong vòng 1 tick và hiển thị màn hình kết quả ván game bao gồm tối thiểu: tên Player thắng/thua, tổng thời gian ván game, và nút "Chơi lại" / "Thoát".
4. WHERE chế độ Wonder Race được bật, THE Win_Condition SHALL thay đổi thành: Player đầu tiên xây xong Wonder và duy trì Wonder đó ở trạng thái HP > 0 trong 10 phút thực tế (ở tốc độ 1x) sẽ thắng; nếu Player sở hữu Wonder bị loại, đồng hồ Wonder Race dừng và Wonder bị hủy.
5. WHERE chế độ Relics được bật, THE Win_Condition SHALL thay đổi thành: Player đầu tiên kiểm soát đủ số Relic được cấu hình sẵn (từ 1 đến 9) trong vòng 10 phút thực tế sẽ thắng.
6. THE Win_Condition và Lose_Condition SHALL được cấu hình trước ván game và lưu vào Snapshot cùng với trạng thái game.

---

### Requirement 15: Hệ Thống Lưu và Tải Game

**User Story:** Là một người chơi, tôi muốn lưu tiến trình ván game và tải lại sau, để không mất công nếu phải dừng giữa chừng.

#### Acceptance Criteria

1. THE Save_System SHALL tạo một Snapshot bao gồm: số tick hiện tại, trạng thái đầy đủ của tất cả Unit (bao gồm WorldPosition Vector3), Building (bao gồm WorldPosition Vector3), Resource, Stockpile mỗi Player, trạng thái FogTexture, trạng thái Tech_Tree, và cấu hình Win_Condition.
2. THE Save_System SHALL ghi Snapshot ra file định dạng JSON hoặc binary (cấu hình được) tại đường dẫn do người dùng chỉ định trong thư mục user data của Godot.
3. IF đường dẫn lưu file không hợp lệ hoặc ứng dụng không có quyền ghi, THEN THE Save_System SHALL hiển thị thông báo lỗi mô tả nguyên nhân (đường dẫn sai / thiếu quyền) và không làm crash game.
4. WHEN Save_System ghi file, THE Save_System SHALL hoàn thành thao tác ghi trong vòng 2 giây cho ván game có tối đa 500 Unit và 200 Building.
5. THE Load_System SHALL đọc Snapshot từ file và khôi phục toàn bộ World_Simulation về trạng thái lưu trong vòng 5 giây.
6. WHEN Load_System hoàn thành tải, THE World_Simulation SHALL tiếp tục chạy từ đúng tick được lưu, với tất cả trạng thái AI_Controller và hành động đang dở được khôi phục.
7. IF file lưu bị lỗi hoặc không đầy đủ (checksum sai, thiếu trường bắt buộc), THEN THE Load_System SHALL từ chối tải và hiển thị thông báo lỗi chỉ rõ nguyên nhân cụ thể (checksum không khớp / tên trường bị thiếu) mà không làm crash game.
8. THE Save_System SHALL hỗ trợ tối thiểu 10 slot lưu game độc lập, mỗi slot hiển thị tên, ngày giờ lưu, và ảnh chụp màn hình thumbnail (128×72 pixel).
9. THE Save_System SHALL tạo file lưu tự động (autosave) mỗi 5 phút thực tế tính từ lần autosave hoặc lần lưu thủ công gần nhất, ghi đè vào slot autosave riêng biệt không trùng với slot thủ công.

---

### Requirement 16: Serialization Dữ Liệu Game

**User Story:** Là một lập trình viên, tôi muốn có hệ thống serialize/deserialize nhất quán cho trạng thái game 3D, để đảm bảo dữ liệu lưu trữ không bị hỏng và có thể debug dễ dàng.

#### Acceptance Criteria

1. WHEN Save_System serialize một Snapshot ra file JSON, THE Save_System SHALL tạo ra chuỗi JSON hợp lệ có thể parse được bởi bộ phân tích JSON chuẩn.
2. THE Load_System SHALL deserialize file JSON thành Snapshot và khôi phục World_Simulation với toàn bộ thuộc tính số nguyên, số thực (bao gồm tọa độ Vector3 chính xác đến 4 chữ số thập phân), và chuỗi ký tự chính xác đến từng bit.
3. FOR ALL Snapshot hợp lệ, thực hiện serialize rồi deserialize rồi serialize lại SHALL tạo ra file byte-for-byte giống nhau (round-trip property).
4. WHEN một trường dữ liệu trong Snapshot có giá trị mặc định (zero, empty, Vector3.ZERO), THE Save_System SHALL vẫn ghi trường đó ra file để đảm bảo tính đầy đủ của schema.
5. THE Save_System SHALL tính toán và lưu checksum SHA-256 của toàn bộ nội dung Snapshot vào header file để phát hiện file bị hỏng khi tải.

---

### Requirement 17: Công Trình Bắn

**User Story:** Là một người chơi, tôi muốn Town Center, tháp và Castle bắn vào quân địch trong tầm, để căn cứ không chỉ là mục tiêu đứng yên.

#### Acceptance Criteria

1. WHERE data config của một Building có khóa `attack` (`damage`, `range`, `cooldown`), THE Combat_System SHALL cho Building đó gây sát thương theo cùng công thức Requirement 4, kể cả height bonus.
2. WHEN có ít nhất một Unit địch trong `attack.range`, THE Combat_System SHALL chọn Unit có khoảng cách XZ nhỏ nhất; nếu hòa, chọn Unit_ID nhỏ hơn.
3. THE Combat_System SHALL không di chuyển Building và không chọn mục tiêu ngoài tầm.
4. IF data config không có khóa `attack`, THEN THE Combat_System SHALL không tạo đòn đánh cho Building đó.
5. THE Building bắn trong v1 là Town Center, Watch Tower và Castle. Chỉ số nằm trong JSON, không hard-code trong system.

---

### Requirement 18: Farm, Deer và Sức Chứa

**User Story:** Là một người chơi, tôi muốn có nguồn Food bền và sức chứa của Villager thay đổi được theo công nghệ, để kinh tế không dừng khi bụi dâu hết.

#### Acceptance Criteria

1. THE Resource_System SHALL coi Building có `drop_off` chứa Food và lượng Food vô hạn (Farm) là một nguồn thu thập, dùng tốc độ trong data config, và SHALL NOT xóa Building đó khi đang bị thu thập.
2. THE Map SHALL đặt Deer như Resource_Node loại Food, đứng yên. Hươu bỏ chạy và lợn rừng nằm ngoài v1.
3. THE Resource_System SHALL đọc `carry_capacity` từ data config của Gatherer. Villager mặc định là 10. Research được phép ghi đè sức chứa này cho các unit hiện có và unit sinh sau, trong cùng tick research hoàn thành.
4. WHILE Gatherer đang mang một lượng bằng `carry_capacity` hiện tại, THE Gatherer SHALL ngừng thu thập và đi nộp kho.

---

### Requirement 19: Wonder và Relic

**User Story:** Là một người chơi, tôi muốn các chế độ Wonder và Relic có thực thể thật trên map, để điều kiện thắng không chỉ là một cờ trong config.

#### Acceptance Criteria

1. WHERE Win_Mode là Wonder, THE World_Simulation SHALL có Building type Wonder. Điều kiện thắng Requirement 14.4 áp lên Building đó.
2. WHEN người chơi sở hữu Wonder bị loại, THE Win_Condition SHALL dừng đồng hồ và xóa Wonder trong cùng tick.
3. WHERE Win_Mode là Relics, THE Map SHALL đặt đúng số Relic entity được cấu hình (1 đến 9) tại các vị trí xác định bởi seed hoặc scenario.
4. WHEN một Unit của Player đứng trong Interaction_Radius của một Relic chưa có chủ, THE World_Simulation SHALL gắn Relic đó vào Unit. WHEN Unit nộp Relic vào footprint của Monastery cùng Player, THE Win_Condition SHALL tính Relic đó vào số Relic Player đang giữ.
5. THE World_Simulation SHALL NOT yêu cầu unit type Monk. Conversion nằm ngoài v1.
6. Snapshot SHALL ghi vị trí từng Relic, Unit đang mang nó (nếu có), và Monastery đang giữ nó (nếu có).

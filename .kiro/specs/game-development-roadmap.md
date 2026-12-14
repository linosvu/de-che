# Roadmap Phát Triển Tối Ưu — RTS 3D

> **Phiên bản:** 1.0  
> **Engine:** Godot 4 .NET  
> **Nguồn chuẩn kỹ thuật:** `interface-contract.md`  
> **Mục tiêu đầu tiên:** một vertical slice chơi được bằng placeholder; không phải sản xuất toàn bộ content.

---

## 1. Chiến lược

Phát triển theo vòng lặp:

**Rủi ro lớn nhất → lát cắt nhỏ chơi được → đo đạc → mở rộng → thay placeholder**

Không triển khai tuần tự toàn bộ `game-core`, rồi toàn bộ `ux-ui`, rồi toàn bộ `art-pipeline`. Mỗi milestone phải tạo ra một bản build chạy được từ đầu đến cuối.

### Thứ tự ưu tiên

1. Tính đúng và ranh giới kiến trúc.
2. Khả năng chịu tải của simulation, rendering và pathfinding.
3. Vòng lặp chơi cơ bản.
4. AI và progression.
5. Content thật và polish.
6. Multiplayer/backend chỉ được xem xét sau bản single-player ổn định.

### Nguyên tắc không thương lượng

- `WorldSimulation` C# là nguồn sự thật duy nhất cho vị trí và gameplay state.
- Rendering không gây damage, không quyết định path, không ghi state ngược vào simulation.
- GDScript gửi lệnh bằng `command_type + Dictionary`; không tạo C# record.
- Stats và metadata art của một entity nằm trong cùng một JSON schema.
- Bản đồ chơi là file JSON độc lập. Editor và generator chỉ ghi file đó. Trận đấu chỉ tải file.
- Mọi milestone có test tự động, build chạy được và số đo hiệu năng.
- Không làm đủ 4 civilization trước khi một civilization chơi trọn ván được.
- Không làm art hàng loạt trước khi 500 placeholder đạt performance gate.

---

## 2. Phạm vi bản đầu tiên

### Vertical slice bắt buộc

- Một map phẳng hoặc terrain đơn giản kích thước 512×512 wu.
- Player đấu với một AI.
- Villager, Militiaman, Spearman, Archer.
- Town Center, House, Barracks.
- Tree và Gold Mine; Food khởi đầu hoặc một Farm placeholder.
- Chọn một/nhiều unit, di chuyển, thu thập, xây dựng, sản xuất, chiến đấu.
- Population cap.
- Điều kiện thắng Annihilation.
- UI placeholder cho tài nguyên, dân số, selection, queue và alert.
- Save/load một slot debug.

### Chưa làm trong vertical slice

- 4 civilization đầy đủ.
- Castle/Imperial content.
- Wonder và Relic.
- Campaign.
- Art hoàn chỉnh, voice-over, VFX phức tạp.
- Map 1024–2048 wu.
- Multiplayer/backend.
- Naval, wall/gate, Monk, garrison.

---

## 3. Các milestone theo thứ tự

## M0 — Khởi tạo và hợp đồng kiến trúc

**Mục tiêu:** có project chạy được và core test được ngoài scene tree.

### Công việc

- Khởi tạo repository Git và Godot 4 .NET project.
- Tạo cấu trúc thư mục trong `game-core/design.md`.
- Cấu hình `.gitignore`, build và test command.
- Tạo `SimVec3`, data models tối thiểu, `IGameCommand`, `TickSystem`, `WorldSimulation`.
- Tạo `DataRegistry` và JSON stub hợp schema chung.
- Tạo `SimulationManager`, `SimulationDiffProxy`, `Main.tscn`.
- Tạo `IPathService` cùng fake implementation cho test.
- Thêm CI tối thiểu: build C#, chạy test C#, chạy asset validator.

### Gate hoàn thành

- Project mở và chạy không lỗi.
- Core project không reference Godot.
- Tick 20 Hz và pause/speed test pass.
- `MoveCommand` đi qua: GDScript → bridge → C# → diff → renderer.
- Hai simulation cùng state, command và fake path tạo cùng kết quả.

### Không làm

- Terrain3D hoàn chỉnh.
- Combat, economy, AI.
- Model thật.

---

## M1 — Spike hiệu năng và lựa chọn rendering

**Mục tiêu:** loại bỏ rủi ro lớn nhất trước khi xây hệ thống quanh một cách render không chịu tải.

### Scene benchmark

- 500 unit placeholder có Idle/Walk animation.
- 200 building placeholder tĩnh.
- Terrain hoặc plane 2048×2048.
- Cập nhật vị trí unit từ một diff giả ở 20 Hz.
- Camera zoom từ 10–80 wu.
- Một batch gồm 100 path query; không query lại mỗi frame.

### Phải đo

- FPS trung bình và 1% low.
- Main-thread frame time.
- Thời gian một simulation tick.
- Thời gian 100 path query.
- Số node, draw call và memory.

### Gate hoàn thành

- 500 unit + 200 building đạt ≥30 FPS trên máy mục tiêu.
- Tick trung bình <20 ms, không tick nào vượt 50 ms trong benchmark 60 giây.
- 100 path query được phân bổ ngân sách, không gây frame spike >50 ms.

### Quyết định bắt buộc

- Nếu node-per-unit không đạt gate: dùng MultiMesh hoặc rendering batching cho LOD2.
- Nếu animation là nút thắt: dùng animation sharing/VAT hoặc giảm số AnimationPlayer đang active.
- Nếu path query là nút thắt: thêm request queue, cache corridor và group path.

Không sang M2 cho đến khi ghi kết quả benchmark vào `docs/performance-baseline.md`.

---

## M2 — Prototype điều khiển và di chuyển

**Mục tiêu:** người chơi điều khiển quân bằng placeholder trên một map có chướng ngại.

### Công việc

- Camera phím mũi tên/edge scroll/middle drag (Alt + middle drag xoay), zoom.
- Click, Shift-click, drag-box; tối đa 40 unit.
- Chuột phải xuống terrain gửi `move`.
- `GodotNavigationPathService`.
- Waypoint lưu trong `UnitState`.
- Mỗi unit có điểm đích riêng trong bán kính 4 wu.
- Stop, hold position.
- Indicator chọn và move ping placeholder.
- Spatial hash/grid cho truy vấn unit lân cận; không quét toàn bộ danh sách.

### Kịch bản nghiệm thu

1. Chọn và di chuyển 1 unit.
2. Chọn 10 unit đi vòng một vật cản.
3. 50 unit đi qua chokepoint.
4. Hai nhóm 50 unit đi ngược chiều mà không kẹt vĩnh viễn.
5. Ra lệnh mới giữa đường hủy path cũ trong cùng tick.
6. Đích không tới được trả alert và fallback đúng.

### Gate hoàn thành

- Không unit nào lệch authoritative position quá 2 wu sau khi nội suy.
- Không gọi pathfinding lại mỗi tick.
- Không có unit kẹt quá 5 giây trong các test chuẩn mà không phát alert/recovery.
- FPS và tick vẫn đạt gate M1.

---

## M3 — Vertical slice kinh tế

**Mục tiêu:** tạo vòng lặp Villager → tài nguyên → xây dựng.

### Content tối thiểu

- Unit: Villager.
- Resource: Tree, Gold Mine, một nguồn Food placeholder.
- Building: Town Center, House.
- Resource: Food, Wood, Gold, Stone vẫn có trong stockpile; Stone chưa cần node ở slice đầu.

### Công việc

- `GatherCommand`.
- Đi đến cạnh footprint, thu thập, đạt `carry_capacity`, về kho và nộp.
- Kho gần nhất theo khoảng cách tới footprint.
- Placement preview, slope/overlap/cost validation.
- Xây một/multiple Villager, HP construction và hủy/refund.
- Population cap: Town Center 10, House 5, trần 200.
- HUD: tài nguyên, population, selected Villager, trạng thái gathering/building.

### Gate hoàn thành

- Villager có thể tự hoàn tất chu kỳ khai thác–nộp ít nhất 10 lần.
- Không mất hoặc nhân đôi tài nguyên qua gather/build/cancel.
- Không tương tác xuyên qua tâm công trình; khoảng cách tính tới cạnh footprint.
- Xây House tăng cap đúng ngay tick hoàn thành.
- Save/load giữa lúc thu thập và xây dựng tiếp tục đúng.

---

## M4 — Production và combat

**Mục tiêu:** từ kinh tế tạo quân và kết thúc một trận đánh.

### Content tối thiểu

- Building: Barracks.
- Unit: Militiaman, Spearman, Archer.
- Một Town Center có attack config để kiểm chứng building attack.

### Công việc

- Queue tối đa 10, trừ tài nguyên, cancel/refund, exit blocking.
- Attack, auto-target, cooldown, damage, armor class, height bonus, death.
- Ranged LOS.
- Stop, hold, patrol.
- Công trình bắn theo cùng CombatSystem.
- Formation Line trước; Box và Scatter chỉ thêm sau khi Line ổn.
- Spatial query cho target acquisition.
- HUD queue, HP, action bar, alert bị tấn công/sản xuất xong.

### Gate hoàn thành

- Bài test công thức damage và counter pass.
- Hai nhóm quân tự đánh đến khi một bên bị loại.
- Không apply damage từ animation event.
- 100 vs 100 unit giao tranh vẫn đạt tick <50 ms và FPS ≥30.
- Queue và combat save/load không sai state.

---

## M5 — AI tối thiểu và một trận hoàn chỉnh

**Mục tiêu:** chơi từ khởi đầu đến thắng/thua với một AI.

### AI v1

- Chỉ đọc public observation/snapshot dành cho AI.
- Gửi cùng command API với người chơi.
- Duy trì tỷ lệ Villager.
- Phân công Food/Wood/Gold.
- Xây House trước khi population block.
- Xây Barracks và sản xuất đội quân hỗn hợp.
- Phòng thủ khi địch gần Town Center.
- Tấn công khi có ít nhất 5 quân.

### Game flow

- Game setup tối thiểu: seed, AI difficulty, civilization mặc định.
- Annihilation.
- Pause, result screen, restart.
- Fog of War chỉ bật sau khi AI hoạt động đúng khi không có fog.

### Gate hoàn thành

- AI hoàn thành 10 trận tự chạy mà không exception/deadlock.
- AI không đọc trực tiếp state bị fog che khi fog được bật.
- Có thể chơi trọn ván 15–30 phút.
- Thắng/thua dừng simulation trong một tick.

---

## M6 — Progression, save/load và UI MVP

**Mục tiêu:** chuyển vertical slice thành MVP single-player.

### Công việc

- Bronze → Feudal trước; Castle và Imperial sau khi nhánh đầu ổn.
- Một số economic/military research đại diện.
- Data-driven effects.
- Save checksum, autosave, 10 slot và UI load.
- Minimap, control groups, event jump.
- Settings cần thiết: resolution, fullscreen, audio, key remap.
- Tutorial text hoặc onboarding ngắn.

### Gate hoàn thành

- Serialize → deserialize → serialize byte-identical.
- Load khôi phục tick, command đang dở, queue, AI, fog, research.
- Không có thao tác gameplay nào yêu cầu truy cập trực tiếp `WorldSimulation` từ UI.
- Người chơi mới có thể hoàn thành một trận mà không dùng debug controls.

---

## M7 — Content alpha

**Mục tiêu:** mở rộng nội dung sau khi mọi hệ thống lõi đã được chứng minh.

### Thứ tự content

1. Hoàn thiện roster Bronze/Feudal.
2. Castle Age.
3. Imperial Age.
4. Civilization thứ hai; cân bằng và test.
5. Civilization thứ ba và thứ tư.
6. Wonder, Relic.
7. Map lớn hơn và nhiều seed. Mỗi bản đồ là một file JSON (`game-core/design.md`, mục "Bản đồ độc lập"). Editor thủ công và generator ghi cùng schema.

Mỗi unit/building mới phải chỉ cần:

- JSON đúng schema.
- Asset đúng validator.
- Scene shell.
- Test smoke spawn/train/use.

Nếu thêm entity yêu cầu sửa switch lớn trong nhiều system, phải quay lại thiết kế data-driven trước khi tiếp tục.

### Gate hoàn thành

- Mỗi civilization có ít nhất một chiến lược khả thi.
- Không có crash trong soak test 60 phút.
- Tất cả asset pass validator.
- Không vượt budget CPU/GPU/memory đã đặt.

---

## M8 — Art, audio và polish

**Mục tiêu:** thay placeholder có kiểm soát, không làm thay đổi simulation.

### Production order

1. Villager + Town Center làm chuẩn style.
2. Militiaman, Spearman, Archer, House, Barracks.
3. Resource P0 và terrain.
4. Feudal/Castle content.
5. Imperial/P2 content.
6. VFX, audio, UI art.

### Quy trình mỗi asset

Concept → LOD0 → in-place animation → LOD1/LOD2 → textures → GLB → validator → Godot smoke test → benchmark.

### Gate hoàn thành

- LOD và texture budget pass.
- Silhouette đọc được ở khoảng cách gameplay.
- Thay asset không đổi kết quả simulation test.
- 500-unit benchmark vẫn đạt chuẩn.

---

## M9 — Beta, tối ưu và phát hành

### Công việc

- Profile bằng dữ liệu, không tối ưu theo cảm giác.
- Object pooling nơi có churn đo được.
- Giới hạn/tái sử dụng path request.
- Tối ưu fog, minimap và animation update theo khoảng cách.
- Balance scenario tests.
- Crash reporting/log.
- Packaging Windows và kiểm tra máy cấu hình mục tiêu.
- Regression suite và save migration/versioning.

### Gate phát hành

- Không blocker/critical bug.
- 30 FPS tối thiểu trong worst-case đã công bố.
- Save cũ cùng version load được.
- 20 trận soak test liên tục không crash.
- Toàn bộ checklist gameplay, UI và asset pass.

---

## 4. Kế hoạch bắt đầu thực tế

### Tuần 1 — Project foundation

- Ngày 1: repository, Godot .NET, cấu trúc thư mục, build/test command.
- Ngày 2: `SimVec3`, models, `TickSystem`.
- Ngày 3: commands và `WorldSimulation` shell.
- Ngày 4: JSON schema/stubs và `DataRegistry`.
- Ngày 5: `SimulationManager` + proxy + scene smoke test.

**Đầu ra:** một unit state giả đi qua bridge và được render bằng capsule.

### Tuần 2 — Performance spike

- Scene 500 capsule + 200 cube.
- Diff giả 20 Hz.
- Benchmark node-per-unit.
- Spike MultiMesh/animation fallback nếu cần.
- Spike 100 path query.

**Đầu ra:** `performance-baseline.md` và quyết định rendering/path budget.

### Tuần 3 — Camera và selection

- Camera, click, drag select, selection ring.
- Command dictionary.
- 10 unit di chuyển trên plane.

### Tuần 4 — Movement at scale

- Navigation mesh, obstacles, group destinations.
- Spatial grid/local separation.
- Test 50/100/500 unit.

Kết thúc tuần 4 mới quyết định bắt đầu economy hay cần thêm một sprint tối ưu movement.

---

## 5. Nhánh công việc song song

Nếu có nhiều người, chỉ song song những phần có interface ổn định:

### Track A — Simulation

Models, tick, commands, economy, combat, AI, save.

### Track B — Godot integration/UX

Bridge, renderer, camera, input, HUD placeholder, minimap.

### Track C — Tools/art pipeline

Validator, atlas builder, JSON schema tests, một asset chuẩn P0.

Không sản xuất hàng loạt asset cho tới khi Track A/B qua M2 và benchmark đạt gate.

---

## 6. Definition of Done cho mọi task

Một task chỉ hoàn thành khi:

1. Acceptance criteria pass.
2. Có test phù hợp hoặc ghi rõ vì sao không thể tự động hóa.
3. Không tạo warning/error mới.
4. Không phá performance gate hiện tại.
5. Tài liệu contract/schema được cập nhật nếu public interface đổi.
6. Có thể chạy lại từ clean checkout bằng command đã ghi.
7. Không để placeholder `TODO` trong đường chạy chính mà không có task theo dõi.

Checkpoint không được bỏ qua chỉ để bắt đầu phase thú vị hơn.

---

## 7. Chỉ số theo dõi từ ngày đầu

- FPS trung bình và 1% low.
- Simulation tick average/max/p95.
- Path requests mỗi giây, average/max latency.
- Unit/building/resource count.
- Draw calls và memory.
- Số alert/error trong một trận.
- Thời gian load/save.
- Số test pass/fail và asset validator errors.

Ghi baseline sau mỗi milestone. Nếu một chỉ số xấu đi hơn 20%, điều tra trước khi thêm content mới.

---

## 8. Khi nào mới cân nhắc multiplayer

Chỉ lập spec multiplayer khi:

- Single-player loop đã ổn định.
- Simulation determinism test pass dài hạn.
- Snapshot đầy đủ waypoint, queue, AI và progression.
- Command API không còn thay đổi thường xuyên.
- Performance 500 unit đạt gate.

Multiplayer không chỉ là thêm backend. Nó có thể buộc thay đổi số thực, đồng bộ path, rollback/lockstep, desync diagnostics và authority model. Vì vậy không nằm trên critical path của bản đầu tiên.

---

## 9. Thứ tự tài liệu dùng khi bắt đầu

1. `interface-contract.md` — ranh giới và API.
2. File roadmap này — thứ tự milestone và gate.
3. `game-core/requirements.md` — hành vi cần đạt.
4. `game-core/design.md` — kiến trúc và model.
5. `game-core/tasks.md` — danh sách implementation chi tiết, chọn task theo milestone thay vì làm máy móc từ trên xuống.
6. `ux-ui/*` và `art-pipeline/*` khi milestone tương ứng bắt đầu.
7. `game-design/*` là nguồn số liệu và định hướng content.


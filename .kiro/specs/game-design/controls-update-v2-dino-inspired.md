# Controls Update v2 — DINO-Inspired
*Tài liệu tham chiếu — không ghi đè specs hiện tại*

---

## Tóm Tắt

Sau khi phân tích game **Diplomacy is Not an Option (DINO)** của Door 407, document này liệt kê các tính năng điều khiển đáng sao chép để cải thiện trải nghiệm game. Gameplay rule và balance của AOE2 được **giữ nguyên hoàn toàn** — chỉ thay đổi camera, input và formation control.

**Triết lý:** DINO có camera 3D tự do + context-sensitive hotkeys + attack-move rõ ràng → cảm giác điều khiển smooth hơn AOE2 trong môi trường 3D.

---

## Phần 1: Camera System

### 1.1 Tilt Dọc Tự Do (Camera Pitch)

**Vấn đề hiện tại:** `game-core/requirements.md` Req 11.2 định nghĩa pitch cố định 45–60°. DINO cho phép tilt tự do từ ~20° đến 80° bằng Page Up/Page Down.

**Lý do thêm:**
- Địa hình 3D với đồi cao (Y 0–50wu) cần xem góc khác nhau để plan chiến thuật
- Tilt thấp: nhìn ngang để estimate elevation advantage
- Tilt cao: nhìn gần overhead để micromanage unit trong combat

**Đề xuất thay đổi:**

| | Spec Cũ (Req 11.2) | Update v2 |
|---|---|---|
| Pitch range | 45°–60° cố định | 25°–75° tự do |
| Điều khiển pitch | Không có | Page Up (+5°/scroll), Page Down (-5°/scroll) |
| Default pitch | 50° | 50° (giữ nguyên default) |
| Reset pitch | Không có | Home key reset về default 50° |

**Mapping vào specs:**
- Extends: `game-core/requirements.md` Req 11.2
- Affects: `ux-ui/requirements.md` Req 9.1 (Game Speed Controls area — cần đảm bảo không conflict Page Up/Down)
- Affects: `game-core/tasks.md` Task 29.2 — cập nhật CameraController

**Code hint cho Godot 4:**
```gdscript
# Trong CameraController.gd
const PITCH_MIN := 25.0  # degrees
const PITCH_MAX := 75.0  # degrees
const PITCH_DEFAULT := 50.0
const PITCH_STEP := 5.0  # degrees per key press

func _process_pitch_input(delta: float) -> void:
    if Input.is_action_pressed("camera_tilt_up"):    # Page Up
        _current_pitch = clamp(_current_pitch + PITCH_STEP, PITCH_MIN, PITCH_MAX)
    if Input.is_action_pressed("camera_tilt_down"):  # Page Down
        _current_pitch = clamp(_current_pitch - PITCH_STEP, PITCH_MIN, PITCH_MAX)
    if Input.is_action_just_pressed("camera_reset"):  # Home
        _current_pitch = PITCH_DEFAULT
    spring_arm.rotation_degrees.x = -_current_pitch
```

**Priority:** P1 — hữu ích cho 3D terrain, không blocking prototype

---

### 1.2 Context-Sensitive Q/E Keys

**Vấn đề hiện tại:** Q/E chưa được assign. DINO dùng Q/E cho camera rotate khi không chọn unit, và formation control khi đang chọn unit.

**Đề xuất:**

| Trạng thái | Q | E |
|---|---|---|
| Không có unit nào được chọn | Rotate camera clockwise (yaw +15°) | Rotate camera counter-clockwise (yaw -15°) |
| Có unit được chọn | Widen formation (+1 rank width) | Narrow formation (-1 rank width) |
| Đang đặt Building | Rotate building preview clockwise | Rotate building preview counter-clockwise |

**Mapping vào specs:**
- Extends: `game-core/requirements.md` Req 11.2 (Camera yaw)
- Extends: `game-core/requirements.md` Req 5 (Formation system) — thêm rank width control
- New: Building placement rotation (hiện tại chưa có trong Req 8)

**Code hint:**
```gdscript
# Trong InputManager.gd — context detection
func _handle_qe_keys() -> void:
    var has_selection := SelectionPanel.has_selection()
    var is_placing := PlacementPreviewIndicator.is_active()

    if Input.is_action_just_pressed("game_q"):
        if is_placing:
            PlacementPreviewIndicator.rotate_clockwise()
        elif has_selection:
            FormationSystem.widen_formation()
        else:
            CameraController.rotate_yaw(15.0)

    if Input.is_action_just_pressed("game_e"):
        if is_placing:
            PlacementPreviewIndicator.rotate_counter_clockwise()
        elif has_selection:
            FormationSystem.narrow_formation()
        else:
            CameraController.rotate_yaw(-15.0)
```

**Priority:** P1 — context Q/E là UX improvement lớn, building rotation là QoL tốt

---

## Phần 2: Unit Selection

### 2.1 Select All Visible (Backtick)

**Vấn đề hiện tại:** `game-core/requirements.md` Req 11.8 chỉ có double-click same-type. Không có "chọn tất cả unit trên màn hình" nhanh.

**DINO approach:** Backtick (`` ` ``) nhấn 1 lần = select all own units trong camera frustum.

**Đề xuất:**

| Phím | Hành động | Điều kiện |
|---|---|---|
| `` ` `` (backtick, lần 1) | Select tất cả own units trong camera frustum | Bất kỳ lúc nào |
| `` ` `` (backtick, lần 2 trong 0.5s) | Select tất cả own units trên toàn map | Double-tap |
| `` ` `` (backtick, lần 3 trong 0.5s) | Deselect tất cả (cycle back) | Triple-tap |

**Cap:** Vẫn giữ max 40 units theo `game-core` Req 11.6 — nếu > 40 thì chọn 40 unit có HP cao nhất.

**Mapping vào specs:**
- Extends: `game-core/requirements.md` Req 11.6 (drag selection)
- Extends: `ux-ui/requirements.md` Req 13 (Unit Group Selection)
- New hotkey cần thêm vào `ux-ui/requirements.md` Req 18.4 (remappable keybinds list)

**Code hint:**
```gdscript
# Trong UnitGroupSystem.gd
var _backtick_timer: float = 0.0
var _backtick_count: int = 0

func _unhandled_input(event: InputEvent) -> void:
    if event.is_action_just_pressed("game_select_all"):  # backtick
        _backtick_count += 1
        _backtick_timer = 0.5  # reset timer

func _process(delta: float) -> void:
    if _backtick_timer > 0:
        _backtick_timer -= delta
        if _backtick_timer <= 0:
            _execute_backtick_action(_backtick_count)
            _backtick_count = 0

func _execute_backtick_action(count: int) -> void:
    match count:
        1: SelectionManager.select_all_in_frustum()       # visible
        2: SelectionManager.select_all_on_map()           # all map
        3: SelectionManager.deselect_all()                # clear
        _: SelectionManager.select_all_on_map()
```

**Priority:** P0 — cực kỳ hữu ích trong combat, dễ implement

---

### 2.2 Attack-Move Command

**Vấn đề hiện tại:** `game-core` có Patrol (Req 3.7–3.10) nhưng không có Attack-Move riêng biệt. DINO dùng **F key** cho attack-move — unit di chuyển đến đích, tự động tấn công enemy gặp trên đường, rồi **tiếp tục di chuyển** đến đích (không quay lại waypoint như Patrol).

**Phân biệt rõ 3 lệnh di chuyển:**

| Lệnh | Phím | Behavior |
|---|---|---|
| **Move** (Right click) | Right click | Di chuyển thẳng đến đích, KHÔNG tự tấn công |
| **Attack-Move** | **F** rồi Left click | Di chuyển đến đích, auto-attack enemy gặp dọc đường, tiếp tục khi enemy chết |
| **Patrol** | P | Di chuyển qua lại giữa waypoints vô hạn, auto-attack trong range |

**Behavior detail của Attack-Move:**
- Unit di chuyển theo path đến đích
- Nếu detect enemy trong Attack_Range: dừng, tấn công đến khi target chết
- Sau khi target chết: tiếp tục di chuyển đến đích cuối cùng
- Nếu enemy xuất hiện khi đang di chuyển sau combat: lại dừng tấn công
- Khi đến đích: dừng và chuyển về Idle (không loop như Patrol)

**Mapping vào specs:**
- New command thêm vào: `game-core/requirements.md` Req 3 (sau Req 3.10)
- New IGameCommand: `AttackMoveCommand(int PlayerId, int[] UnitIds, Vector3 Destination)`
- Extends: `game-core/tasks.md` Task 4.2 — thêm `AttackMoveCommand` record
- New task: Implement AttackMove behavior trong `WorldSimulation.ProcessMovement()`
- Extends: `ux-ui/requirements.md` Req 5.2 (Action Bar) — thêm nút Attack-Move (F)

**New UnitBehavior state:**
```csharp
// Thêm vào UnitBehavior enum trong UnitState.cs
public enum UnitBehavior
{
    Idle,
    Moving,
    AttackMoving,  // ← NEW: di chuyển đến đích, tấn công enemy dọc đường
    Attacking,
    Gathering,
    HoldPosition,
    Patrolling,
    Dead
}
```

**Code hint:**
```csharp
// Trong WorldSimulation.cs ProcessMovement()
case UnitBehavior.AttackMoving:
    // Check enemy trong AttackRange
    var nearestEnemy = CombatSystem.SelectTarget(unit, enemies);
    if (nearestEnemy.HasValue)
    {
        // Dừng di chuyển, tấn công
        unit = unit with { Behavior = UnitBehavior.Attacking, AttackTargetId = nearestEnemy };
        unit = unit with { AttackMoveDestination = unit.TargetPosition }; // nhớ đích cuối
    }
    else if (unit.AttackTargetId == null)
    {
        // Không có enemy, tiếp tục di chuyển đến AttackMoveDestination
        MoveTowardDestination(unit);
    }
    // Khi đến đích: chuyển về Idle
    break;
```

**Priority:** P0 — đây là missing feature quan trọng. Patrol không thay thế được Attack-Move trong RTS

---

## Phần 3: Formation Control Enhancement

### 3.1 Formation Width Adjustment (Q/E khi select)

**Vấn đề hiện tại:** `game-core` Req 5 chỉ có 3 preset (Line/Box/Scatter). DINO cho phép widen/narrow formation linh hoạt hơn — điều chỉnh số hàng ngang (rank width).

**Đề xuất — thêm vào hệ thống formation hiện tại:**

Giữ nguyên 3 preset Line/Box/Scatter. Thêm rank-width adjustment:

| | Rank Width | Kết quả |
|---|---|---|
| Mặc định (Line) | = số unit | Hàng ngang dài |
| Nhấn E (narrow) | Width giảm 1 | Thêm hàng, ít cột |
| Nhấn Q (widen) | Width tăng 1 | Ít hàng, nhiều cột |
| Min width | 1 | Cột dọc (deep formation) |
| Max width | số unit | Hàng ngang (shallow) |

**Mapping vào specs:**
- Extends: `game-core/requirements.md` Req 5.1 (Formation types)
- Thêm: `FormationType.Custom` với `RankWidth` parameter
- Extends: `game-core/tasks.md` Task 16.1 — thêm rank width vào `ComputeFormationOffsets()`

**Priority:** P2 — nice-to-have, không phải core feature

---

## Phần 4: HUD/UI Enhancements

### 4.1 Active Pause

**Vấn đề hiện tại:** `game-core` có pause (`GameSpeedMultiplier = 0`) nhưng khi pause thì UI không nhận lệnh.

**DINO approach:** Khi pause, player vẫn có thể:
- Chọn unit/building
- Ra lệnh move, attack, build
- Queue sản xuất
- Các lệnh sẽ được execute khi resume

**Đề xuất:**

Khi `GameSpeedMultiplier == 0.0`:
- Simulation không chạy (giữ nguyên)
- InputManager **vẫn nhận** và queue commands
- Commands được execute tại tick đầu tiên khi resume
- HUD hiển thị overlay "⏸ ĐANG TẠM DỪNG" bán trong suốt
- Tất cả selection, tooltip, placement preview hoạt động bình thường

**Mapping vào specs:**
- Extends: `game-core/requirements.md` Req 1.6 (Pause behavior)
- Extends: `ux-ui/requirements.md` Req 9.5 (Pause indicator)
- Note: commands queued during pause không vi phạm determinism — chỉ buffer thêm

**Priority:** P1 — rất QoL, moderate implementation effort

---

### 4.2 Keyboard Shortcut: Left Alt — Additional Indication

**DINO feature:** Giữ **Left Alt** hiển thị thêm thông tin overlay:
- Path di chuyển hiện tại của unit được chọn
- Attack range circles hiển thị
- LOS cones hiển thị
- Resource node amounts nổi bật

**Mapping vào specs:**
- Extends: `ux-ui/requirements.md` Req 10 (Tooltip system)
- New hotkey: `game_alt_info` = Left Alt hold
- Extends: `game-core/tasks.md` Task 36 (GdUnit4 tests)

**Priority:** P2 — debug/info feature, useful cho experienced players

---

## Phần 5: Tổng Hợp Thay Đổi Hotkeys

Bảng đầy đủ mapping phím DINO → game:

| Phím | DINO Action | Game v1 (hiện tại) | Update v2 |
|---|---|---|---|
| **W/A/S/D** | Camera pan | Camera pan ✅ | Không đổi |
| **Arrow keys** | Camera pan | Camera pan ✅ | Không đổi |
| **Mouse wheel** | Zoom | Zoom ✅ | Không đổi |
| **+/-** | Zoom | Zoom (Numpad) ✅ | Không đổi |
| **Q** | Rotate CW / Widen formation / Rotate building | Chưa assign | **Context-sensitive** (mục 1.2) |
| **E** | Rotate CCW / Narrow formation / Rotate building | Chưa assign | **Context-sensitive** (mục 1.2) |
| **Page Up** | Camera tilt up | Không có | **Thêm mới** (mục 1.1) |
| **Page Down** | Camera tilt down | Không có | **Thêm mới** (mục 1.1) |
| **Home** | Reset camera | Không có | **Reset pitch về default** |
| **`** (backtick) | Select all visible / all map | Không có | **Thêm mới** (mục 2.1) |
| **F** | Attack-Move | Không có | **Thêm mới** (mục 2.2) |
| **Left Alt** | Additional info overlay | Không có | **Thêm mới** (mục 4.2) |
| **Ctrl+1–9** | Assign group | Ctrl+1–9 ✅ | Không đổi |
| **1–9** | Select group | 1–9 ✅ | Không đổi |
| **Space** | Jump to event | Space ✅ | Không đổi |
| **Esc** | Menu/Cancel | Esc ✅ | Không đổi |
| **F5** | Quick Save | Không có | **Thêm nếu muốn** |
| **F9** | Quick Load | Không có | **Thêm nếu muốn** |
| **M** | Move | Right-click ✅ | Có thể giữ right-click + thêm M |
| **A** | Attack | A ✅ | Không đổi |
| **S** | Stop | S ✅ | Không đổi |
| **P** | Patrol | P ✅ | Không đổi |
| **H** | Hold Position | H ✅ | Không đổi |
| **B** | Build | B ✅ | Không đổi |

---

## Phần 6: Impact Analysis

### 6.1 Files Cần Cập Nhật (Không Ghi Đè — Extend)

| File | Loại thay đổi | Sections liên quan |
|---|---|---|
| `game-core/requirements.md` | Thêm requirements mới | Req 3 (thêm Req 3.11–3.13 cho Attack-Move), Req 11 (thêm pitch control) |
| `game-core/design.md` | Thêm AttackMoveCommand, UnitBehavior.AttackMoving | Commands section, UnitState enum |
| `game-core/tasks.md` | Thêm tasks mới | Phase 3 (unit behaviors), Phase 7 (camera) |
| `ux-ui/requirements.md` | Thêm hotkeys mới | Req 5 (Action Bar — thêm Attack-Move btn), Req 13 (select shortcuts), Req 18 (remappable keys) |
| `ux-ui/tasks.md` | Thêm tasks UI | Phase 2 (HUD), Phase 5 (input handling) |
| `ui-wireframes.md` | Thêm Attack-Move button trong Action Bar | Section 6.3 (Contextual Button Sets) |

### 6.2 Không Cần Thay Đổi

| File | Lý do |
|---|---|
| `game-design/game-design-document.md` | Gameplay rules/balance không đổi |
| `game-design/balance-spreadsheet.md` | Unit stats không đổi |
| `game-design/asset-production-list.md` | Asset list không đổi |
| `game-design/art-direction-document.md` | Visual direction không đổi |
| `art-pipeline/requirements.md` | Pipeline không đổi |

### 6.3 Ưu Tiên Implement

```
P0 — Làm trước (unblock combat experience):
  ├─ Attack-Move command (F key)
  └─ Select All Visible/Map (backtick)

P1 — Phase tiếp theo:
  ├─ Camera pitch tilt (Page Up/Down)
  ├─ Context-sensitive Q/E
  └─ Active Pause (queue commands khi paused)

P2 — Polish:
  ├─ Formation rank width adjustment
  ├─ Left Alt info overlay
  └─ F5/F9 Quick Save/Load
```

---

## Phần 7: Ghi Chú Kỹ Thuật

### 7.1 Attack-Move vs Patrol — Tại Sao Cần Cả Hai

```
Patrol:       A ←──────────── B
              (lặp vô hạn A→B→A→B)
              tấn công enemy khi trong range, quay lại waypoint sau

Attack-Move:  Start ────────────────────→ Destination
              (đi 1 chiều đến đích)
              tấn công enemy gặp trên đường, tiếp tục sau khi xong

Move:         Start ──────────────────→ Destination
              (đi thẳng, KHÔNG tấn công)
```

Patrol phù hợp cho **defensive perimeter** (tuần tra biên giới).
Attack-Move phù hợp cho **offensive push** (tấn công tiến về phía trước).

### 7.2 Context Q/E — Conflict Resolution

Q và E hiện là **default hotkeys cho Formation presets** trong `ux-ui/requirements.md` Req 22.1 (Line=Q, Box=W, Scatter=E trong formation submenu).

Không conflict vì:
- Formation submenu Q/E chỉ active khi submenu đang **mở**
- Context Q/E (camera rotate / widen-narrow) active khi submenu **đóng**

### 7.3 Backtick — Keyboard Layout Note

Phím backtick (`` ` ``) ở bên trái phím 1 trên bàn phím US layout.
Trên bàn phím Vietnamese: vị trí tương đương là **~** hoặc cùng vị trí.
Trong Godot 4: `KEY_QUOTELEFT` hoặc `KEY_GRAVE`.

```gdscript
# Trong Project Settings → InputMap:
# action name: "game_select_all"
# key: KEY_QUOTELEFT  (backtick/grave accent)
```

---

## Changelog

| Version | Date | Tác giả | Ghi chú |
|---|---|---|---|
| v2.0 | 2026-10-25 | Analysis based on DINO (Door 407) | Initial DINO-inspired controls draft |
| v1.0 | — | Original specs | game-core Req 11, ux-ui Req 5/13 |

---

*Tài liệu này là **tham chiếu** — không thay thế specs gốc. Khi implement, tạo task mới bên cạnh tasks.md hiện tại hoặc thêm sub-tasks vào các task hiện có.*

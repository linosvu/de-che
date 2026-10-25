# UI Wireframes & UI Artist Spec
*RTS 3D — Godot 4 | Dành cho UI Artist & UX Designer*

> **Phiên bản:** 0.1 — Draft
> **Ngôn ngữ thiết kế:** Tiếng Việt
> **Base resolution:** 1920×1080 (scale tự động)
> **Engine:** Godot 4, CanvasLayer + Control nodes

---

## Mục Lục

1. [Tổng Quan Layout](#1-tổng-quan-layout)
2. [Resource Bar](#2-resource-bar)
3. [Age Display & Game Speed Control](#3-age-display--game-speed-control)
4. [Minimap](#4-minimap)
5. [Selection Panel](#5-selection-panel)
6. [Action Bar](#6-action-bar)
7. [Alert System](#7-alert-system)
8. [Menus](#8-menus)
9. [Tooltip Design](#9-tooltip-design)
10. [Building Placement Preview](#10-building-placement-preview)
11. [UI Asset Checklist Tổng Hợp](#11-ui-asset-checklist-tổng-hợp)
12. [Typography Spec](#12-typography-spec)
13. [Thứ Tự Làm Việc Cho UI Artist](#13-thứ-tự-làm-việc-cho-ui-artist)

---

## 1. Tổng Quan Layout

### 1.1 Screen Resolution Reference

Base design tại **1920×1080** (1080p). Scale tự động cho các resolution khác theo công thức:

```
UI_Scale = min(viewport_width / 1920.0, viewport_height / 1080.0)
```

| Resolution | UI_Scale | Ghi chú |
|---|---|---|
| 1280×720 | 0.667× | Minimum supported |
| 1920×1080 | 1.000× | Base design |
| 2560×1440 | 0.889× (limited by height) | QHD |
| 3840×2160 | 2.000× | 4K — UI to gấp đôi |

Tất cả kích thước px trong tài liệu này là **giá trị tại 1080p**. Nhân với UI_Scale để ra kích thước thực tế.

### 1.2 CanvasLayer Stack

```
Layer 4 — Popup_Layer  (Dialogs, TechTree)   ← luôn trên cùng
Layer 3 — Menu_Layer   (MainMenu, Pause, Settings, Save/Load, GameResult)
Layer 2 — Overlay_Layer (DragSelectionRect, Tooltip, PlacementRing)
Layer 1 — HUD_Layer    (ResourceBar, Minimap, SelectionPanel, ActionBar, Alerts)
Layer 0 — 3D Viewport  (Game world)
```

### 1.3 HUD Layout Overview (1920×1080)

Wireframe toàn màn hình — vị trí tất cả HUD elements:

```
+====================================================================================+
| RESOURCE BAR (1920×48px)                      | AGE (200px) | SPEED | CLOCK       |
| [🌾]9,999 [🪵]9,999 [💰]9,999 [🪨]9,999  [👥]45/120     | Feudal ▶  |⏸ .5 1 1.5 2| 00:00:00 |
+====================================================================================+
|                                                                                    |
|                                                        ALERT AREA (400×140px)     |
|                                                  +----------------------------+   |
|                                                  | [⚔] Unit đang bị tấn công |   |
|                                                  | [✅] Militiaman hoàn thành |   |
|                                                  +----------------------------+   |
|                                                                                    |
|                       [ 3D GAMEPLAY AREA ]                                        |
|                       (phần còn lại của màn hình)                                 |
|                                                                                    |
|                                                   +--------------------------+    |
|                                                   |                          |    |
|                                                   |   MINIMAP  (240×264px)   |    |
|                                                   |   [terrain + markers]    |    |
|                                                   |   [fog overlay]          |    |
|                                                   +--------------------------+    |
+====================================================================================+
| SELECTION PANEL (1920×160px, bottom)                                               |
| +--------------------------------------------------+  +-------------------------+ |
| | [Avatar 80×80] | Name | HP bar | Stats | Status  |  |   ACTION BAR (360×160)  | |
| |                |      |        |       |          |  | [btn][btn][btn][btn][btn]| |
| |                | Construction queue (if building) |  | [btn][btn][btn][btn][btn]| |
| +--------------------------------------------------+  | [btn][btn][btn][btn][btn]| |
|                                                        +-------------------------+ |
+====================================================================================+
```

**Margin rules:**
- HUD elements: 8px margin từ rìa màn hình
- Selection Panel: dock sát đáy màn hình, full width
- Minimap: margin 8px từ right và từ top của Selection Panel

---

## 2. Resource Bar

### 2.1 Layout Chi Tiết

```
+========================= RESOURCE BAR (1920×48px) =================================+
|                                                                                    |
|  [🌾] 9,999  │  [🪵] 9,999  │  [💰] 9,999  │  [🪨] 9,999  │  [👥] 45/120  │  ...  |
|  food label  │  wood label  │  gold label  │ stone label  │   pop / cap    │       |
|                                                                                    |
+====================================================================================+

Phân bổ chiều rộng (tổng 1920px):
├─ Food slot:   200px  (icon 24px + space 8px + number + padding)
├─ Wood slot:   200px
├─ Gold slot:   200px
├─ Stone slot:  200px
├─ Population:  160px
├─ Divider:     flexible spacer
├─ Age Display: 200px
├─ Speed ctrl:  280px
└─ Clock:       120px  → tổng rightmost = 600px
```

**Spacing chi tiết trong mỗi resource slot:**
```
+-- Resource Slot (200×48px) --+
| [icon]  [number]             |
|  24px    max 5 chữ số        |
|  margin-left: 16px           |
|  gap icon-text: 8px          |
+------------------------------+
```

**Divider giữa các slots:** 1px solid `#C0A860` alpha 30%, chiều cao 28px (vertically centered)

### 2.2 Color States

| Trạng thái | Điều kiện | Màu text | Hex |
|---|---|---|---|
| Normal | Giá trị < 99,999 | Trắng ấm | `#F0ECD8` |
| At cap | Giá trị = 99,999 | Vàng gold | `#D4A017` |
| Pop normal | Pop < 80% cap | Trắng ấm | `#F0ECD8` |
| Pop warning | Pop ≥ 80% cap | Vàng | `#D4A017` |
| Pop full | Pop = cap | Đỏ | `#C03020` |

### 2.3 Background

```
Panel: nền tối semi-transparent
├─ Color:   #1A1008  (nâu tối, từ Art Direction doc)
├─ Alpha:   85%
├─ Height:  48px
└─ Width:   full 1920px (stretch)
```

Có thể dùng **nine-patch texture** với vân parchment nhẹ thay vì flat color — xem Art Direction 10.1.

### 2.4 Asset List — Resource Bar

| Asset | Kích thước | Format | Ghi chú |
|---|---|---|---|
| `icon_resource_food.png` | 24×24px, 48×48px (2x) | PNG, transparent | Hình lúa mì / bánh mì |
| `icon_resource_wood.png` | 24×24px, 48×48px | PNG, transparent | Khúc gỗ |
| `icon_resource_gold.png` | 24×24px, 48×48px | PNG, transparent | Đồng tiền vàng |
| `icon_resource_stone.png` | 24×24px, 48×48px | PNG, transparent | Khối đá |
| `icon_population.png` | 24×24px, 48×48px | PNG, transparent | Hình người |
| `panel_resource_bar_bg.9.png` | 9-patch | PNG | Nền tối 48px height |
| `divider_resource_slot.png` | 2×28px | PNG | Đường kẻ vàng nhạt |

---

## 3. Age Display & Game Speed Control

### 3.1 Age Display (top-right, 200×48px)

```
+======= AGE DISPLAY (200×48px) ========+
|                                        |
|  [🛡] PHONG KIẾN        [▶ NÂNG CẤP]  |
|  icon  tên age bold      button 80×28  |
|                                        |
+========================================+

Khi đang nâng age (progress bar hiện):
+======= AGE DISPLAY (200×72px) ========+
|                                        |
|  [🛡] PHONG KIẾN        [⏳ 0:45...]   |
|  ─────────────────────────────────     |
|  [███████████░░░░░░░░░░░░░] 45%        |
|  progress bar 180×8px                  |
|                                        |
+========================================+
```

**4 Age Icons (hình khiên, phân biệt bằng hoa văn + màu):**
```
Thời Đồng:  khiên đồng đơn giản, màu bronze #C0850A
Phong Kiến: khiên sắt, có vạch ngang, màu gray #808070
Lâu Đài:   khiên bạc với viền, màu silver #C8C8C8
Đế Chế:    khiên vàng + ornate engraving, màu gold #D4A017
```

**Nút "Nâng Cấp Age":**
- Normal (chưa đủ điều kiện): dim, alpha 50%, tooltip hiện lý do
- Available (đủ điều kiện): sáng, có glow nhẹ, border vàng
- In progress: disabled, hiện timer đếm ngược
- Max age (Đế Chế): nút ẩn, hiện icon vương miện thay thế

### 3.2 Game Speed Controls (top-right, 280×36px)

```
+======= GAME SPEED CONTROL (280×36px) =======+
|                                              |
|  [⏸]  [0.5×]  [1×]  [1.5×]  [2×]           |
|  48px  48px   48px   48px   48px             |
|  (tổng 5 buttons × 48px + margin = 280px)    |
|                                              |
+==============================================+

State của mỗi button:
INACTIVE:                  ACTIVE (current speed):
+--------+                 +--------+
|  1.5×  |                 |  1.5×  |
|  dim   |  alpha: 70%     | bright |  nền sáng, border gold
+--------+                 +--------+
```

**Pause button đặc biệt:**
- Icon: ▮▮ (hai thanh dọc)
- Khi game đang pause: icon đổi thành ▶ (play)
- Màu nền khi active: đỏ nhạt `#401010`

### 3.3 Clock (top-right, 120×36px)

```
+======= CLOCK (120×36px) =======+
|                                 |
|  🕐  00:00:00                   |
|  icon  HH:MM:SS monospace       |
|                                 |
+=================================+
```

Font: Roboto Mono, 14px, màu `#C0A860` (vàng nhạt)
Cập nhật mỗi giây thực tế (không phải mỗi tick)

### 3.4 Asset List — Age & Speed

| Asset | Kích thước | Ghi chú |
|---|---|---|
| `icon_age_bronze.png` | 32×32px | Khiên đồng |
| `icon_age_feudal.png` | 32×32px | Khiên sắt |
| `icon_age_castle.png` | 32×32px | Khiên bạc |
| `icon_age_imperial.png` | 32×32px | Khiên vàng ornate |
| `icon_age_crown.png` | 32×32px | Vương miện (max age) |
| `btn_age_advance.png` | 120×40px, 4 states | Normal/Available/InProgress/Hidden |
| `icon_speed_pause.png` | 24×24px | ▮▮ icon |
| `icon_speed_play.png` | 24×24px | ▶ icon (khi đang pause) |
| `icon_clock.png` | 20×20px | Đồng hồ |
| `age_progress_bar_bg.png` | 9-patch, 8px height | Track của progress bar |
| `age_progress_bar_fill.png` | 9-patch, 8px height | Fill vàng |

---

## 4. Minimap

### 4.1 Layout Tổng Thể

```
+============ MINIMAP (240×264px total, bottom-right) =============+
|                                                                  |
|  +-- Top bar (240×24px) ----------------------------------+     |
|  | [+] [-]   [MINIMAP]   [⚙]                             |     |
|  |  zoom zoom  title   settings                           |     |
|  +--------------------------------------------------------+     |
|                                                                  |
|  +-- Map Area (240×240px) --------------------------------+     |
|  |                                                        |     |
|  |  [terrain color-coded texture từ SubViewport]          |     |
|  |                                                        |     |
|  |  · xanh cobalt dots = own units (2px radius)          |     |
|  |  · đỏ crimson dots = enemy units (2px radius)         |     |
|  |  · xanh cobalt rect = own buildings (6×6px)           |     |
|  |  · đỏ rect = enemy buildings (6×6px)                  |     |
|  |                                                        |     |
|  |  [  white camera frame rect, 60% opacity  ]            |     |
|  |                                                        |     |
|  |  [black fog overlay, ~80% opacity — unseen zones]     |     |
|  |  [dark gray 60% — explored but not visible zones]     |     |
|  |                                                        |     |
|  +--------------------------------------------------------+     |
|                                                                  |
+==================================================================+

Vị trí: bottom-right corner
Margin: 8px từ right edge, 8px từ top edge của Selection Panel
```

### 4.2 Color Coding — Terrain trên Minimap

| Terrain type | Màu Minimap | Hex |
|---|---|---|
| Cỏ / đất bằng | Xanh lá đất | `#4A6030` |
| Đồi / đất cao | Nâu vàng nhạt | `#806040` |
| Nước / sông | Xanh lam | `#3A6080` |
| Rừng / cây | Xanh đậm | `#305020` |
| Vùng fog unseen | Đen | `#000000` 100% |
| Vùng explored | Overlay tối | alpha 60% |

### 4.3 Camera Frame Indicator

```
Trong map area, vẽ rect trắng bán trong suốt:
+-- (camera rect) --+
|                   |  border: 1px white, alpha 60%
|                   |  fill: transparent (không che map)
+-------------------+
Kích thước và vị trí thay đổi theo zoom level camera 3D.
```

### 4.4 Asset List — Minimap

| Asset | Kích thước | Ghi chú |
|---|---|---|
| `minimap_frame_border.9.png` | 9-patch | Viền frame, medieval style |
| `minimap_top_bar_bg.png` | 240×24px | Nền top bar |
| `icon_minimap_zoom_in.png` | 16×16px | Dấu + |
| `icon_minimap_zoom_out.png` | 16×16px | Dấu - |
| `icon_minimap_settings.png` | 16×16px | Bánh răng |

Fog overlay: xử lý bằng **shader** trên SubViewport texture — không cần asset riêng.

---

## 5. Selection Panel

Selection Panel là component phức tạp nhất trong HUD, có 5 states khác nhau. Dock ở đáy màn hình, full width 1920px, height 160px.

### 5.1 State: NONE — Không Chọn Gì

```
+============ SELECTION PANEL (1920×160px) — STATE: NONE ==========================+
|                                                                                  |
|                                                                                  |
|           [ panel mờ, không có content — chỉ hiện background ]                  |
|                                                                                  |
|                                                                                  |
+==================================================================================+

Background: #1A1008, alpha 70% (mờ hơn khi không active)
```

### 5.2 State: SINGLE_UNIT — Chọn 1 Đơn Vị

```
+============ SELECTION PANEL (1920×160px) — STATE: SINGLE_UNIT ==================+
|  +----------+                                                                    |
|  |          |   Kiếm Sĩ Trường Kiếm                    +-- ACTION BAR --+       |
|  |  AVATAR  |   ─────────────────────────               |[Mv][At][St][Pt][Hd]|  |
|  |  80×80px |   [████████████████████░░░░]  HP: 70/70   |[Bd][Rp][Fm][  ][  ]|  |
|  |  border  |   HP bar: 200×12px                        |[  ][  ][  ][  ][  ]|  |
|  |  2px civ |                                            +--------------------+  |
|  |  color   |   ⚔ DMG: 9   🛡 ARM: 2   🏃 SPD: 4.0   📏 RNG: 0.5wu             |
|  |          |   Trạng thái: Idle                                                 |
|  +----------+                                                                    |
|  ←8px→←4px→                                                                      |
+==================================================================================+

Layout chi tiết:
├─ Avatar: 80×80px, position (8px, 40px center-vertical)
│   ├─ Border: 2px solid, màu civ player (xanh/đỏ/vàng/teal)
│   ├─ Border-radius: 4px
│   └─ Drop shadow: 2px offset
├─ Name text: 14px SemiBold, position (100px, 16px)
├─ HP bar container: position (100px, 40px)
│   ├─ Track: 200×12px, bg #303030
│   ├─ Fill: màu theo HP % (xem states bên dưới)
│   └─ HP text: "70/70", 12px, bên phải bar
├─ Stats row: position (100px, 64px), 12px Regular
│   ├─ Icons: 14×14px mỗi icon
│   └─ Gap giữa mỗi stat: 16px
├─ Behavior text: position (100px, 88px), 12px gray #808070
└─ Action Bar: position (1560px, 0px), width 360px (xem Section 6)
```

**HP Bar States:**
```
> 50% HP:   fill màu xanh lá    #30A030  ████████████░░░░
25-50% HP:  fill màu vàng       #C0A030  ████████░░░░░░░░
< 25% HP:   fill màu đỏ         #C03020  ████░░░░░░░░░░░░
```

**Khi Unit là Gatherer đang mang tài nguyên — thêm dòng:**
```
|   Đang mang: [icon gỗ] 7/10 Wood                                  |
```

### 5.3 State: MULTI_UNIT — Chọn 2–40 Đơn Vị

```
+============ SELECTION PANEL (1920×160px) — STATE: MULTI_UNIT ===================+
|                                                                                  |
|  [unit][unit][unit][unit][unit][unit][unit][unit][unit][unit][unit][unit] ...    |
|  [█▓░ ][█▓░ ][█▓░ ][█▓░ ][█▓░ ][█▓░ ]  ← HP mini bars 48×4px                  |
|                                                                                  |
|  Swordsman ×5     Archer ×3     Knight ×2                [40/52 được chọn]      |
|  ↑ type group label, 12px                                ↑ overflow indicator   |
+==================================================================================+

Mỗi unit icon:
+--------+
|  ICON  |  48×48px
|        |  border 1px, màu civ
| [████] |  HP mini bar: 48×4px, sát đáy icon
+--------+
margin: 4px giữa các icons

Overflow (> 40 units):
Hiện badge "40/52" góc trên phải panel, background đỏ #C03020

Nhóm theo type:
"Swordsman ×5" ← label xuất hiện phía dưới group đầu tiên của type đó
```

**Click behavior:**
- Click 1 lần vào icon unit → chuyển sang SINGLE_UNIT view cho unit đó
- Double click → camera teleport đến unit đó + SINGLE_UNIT view

### 5.4 State: SINGLE_BUILDING — Building Hoàn Thành

```
+============ SELECTION PANEL (1920×160px) — STATE: SINGLE_BUILDING ==============+
|  +----------+                                                                    |
|  |          |   Doanh Trại                              +-- ACTION BAR --+       |
|  |  AVATAR  |   ─────────────────────────               |[Vm][Ms][Sp][Ac][  ]|  |
|  |  80×80px |   [████████████████████████]  HP:1200/1200 |[  ][  ][  ][  ][  ]|  |
|  |          |   HP bar 200×12px                          |[  ][  ][  ][  ][  ]|  |
|  |          |   Hàng đợi sản xuất:                      +--------------------+  |
|  |          |   [🗡][🗡][  ][  ][  ][  ][  ][  ][  ][  ]                         |
|  |          |   [==  ] ← progress 25% (slot đầu tiên)                           |
|  +----------+                                                                    |
+==================================================================================+

Construction Queue:
├─ 10 slots, mỗi slot 36×36px, margin 2px
├─ Slot 1 (đang sản xuất): có progress bar bán tròn bên dưới icon, hoặc bar 36×4px
├─ Slot trống: icon placeholder mờ, border dashed
└─ Right-click slot để cancel (slot 1: hoàn trả 50%, slot 2-10: 100%)
```

### 5.5 State: BUILDING_CONSTRUCTION — Building Đang Xây

```
+============ SELECTION PANEL (1920×160px) — STATE: BUILDING_CONSTRUCTION ========+
|  +----------+                                                                    |
|  |          |   Doanh Trại  (Đang Xây)                                          |
|  |  AVATAR  |   ─────────────────────────                                       |
|  |  80×80px |   Tiến độ xây dựng:                                               |
|  | (dimmed  |   [██████████████░░░░░░░░░░░░░░░░] 45%  ← 400×20px               |
|  |  tint)   |                                                                    |
|  |          |   👷 2/5 Villager đang xây dựng                                   |
|  +----------+                                                                    |
+==================================================================================+

Construction progress bar:
├─ Width: 400px, height: 20px
├─ Track: #303030
├─ Fill: xanh lam #4080D0 (màu "success" theo Art Direction)
├─ Text "45%" ở bên phải bar
└─ Avatar: tinted dark 50% để phân biệt "chưa xong"
```

### 5.6 Asset List — Selection Panel

| Asset | Kích thước | Ghi chú |
|---|---|---|
| `panel_selection_bg.9.png` | 9-patch | Nền panel, full width |
| `hp_bar_bg.9.png` | 9-patch, height 12px | Track HP bar |
| `hp_bar_fill_green.9.png` | 9-patch | Fill >50% |
| `hp_bar_fill_yellow.9.png` | 9-patch | Fill 25-50% |
| `hp_bar_fill_red.9.png` | 9-patch | Fill <25% |
| `hp_bar_mini_bg.png` | 48×4px | Track mini HP bar (multi-select) |
| `construction_progress_bar_bg.9.png` | 9-patch, height 20px | Track xây dựng |
| `construction_progress_bar_fill.9.png` | 9-patch | Fill xanh lam |
| `panel_queue_slot_empty.9.png` | 36×36px | Slot trống dashed |
| `panel_queue_slot_filled.9.png` | 36×36px | Slot có item |
| `icon_villager_builder.png` | 14×14px | Icon 👷 nhỏ |
| `unit_avatar_[name].png` | 80×80px mỗi unit | Bust shot, bo góc |
| `building_avatar_[name].png` | 80×80px mỗi building | Isometric thumbnail |

---

## 6. Action Bar

Action Bar nằm bên phải Selection Panel, kích thước **360×160px** (5 cột × 3 hàng).

### 6.1 Layout Grid

```
+============ ACTION BAR (360×160px) ============+
|                                                |
|  +------+------+------+------+------+          |
|  |  Mv  |  At  |  St  |  Pt  |  Hd  | row 1   |
|  |  M   |  A   |  S   |  P   |  H   |          |
|  +------+------+------+------+------+          |
|  |  Bd  |  Rp  |  Fm  |      |      | row 2   |
|  |  B   |  R   |  F   |      |      |          |
|  +------+------+------+------+------+          |
|  |      |      |      |      |      | row 3   |
|  |      |      |      |      |      |          |
|  +------+------+------+------+------+          |
|                                                |
+================================================+

Mỗi button: 40×40px
Margin giữa buttons: 4px (column-gap và row-gap)
Padding ngoài cùng: 12px top, 12px bottom
Tổng: (40×5) + (4×4) + (12×2) = 200+16+24 = 240px wide — còn lại là padding sides
```

**Nhãn Mv/At/St = tên hành động viết tắt (hiện trong nút)**
**M/A/S = hotkey label, 10px text góc dưới-phải**

### 6.2 Button States — 4 States

```
+-- 4 STATES CỦA MỖI ACTION BUTTON --+

NORMAL                HOVER                 ACTIVE (pressed)      DISABLED
+----------+          +----------+          +----------+          +----------+
|          |          |          |          |          |          |▒▒▒▒▒▒▒▒▒▒|
|  [ICON]  |          |  [ICON]  |          |  [ICON]  |          |  [ICON]  |
|          |          |  brighter|          |  darker  |          |  dimmed  |
|        M |          |        M |          |        M |          |        M |
+----------+          +----------+          +----------+          +----------+
bg: #201808  alpha:100  bg: #403020           bg: #100800          alpha: 50%
border: 1px #604030    border: 2px #C0A860    border: 2px #808060  border: 1px #404040
no shadow              glow: 2px #D4A017      inset shadow         cursor: default
```

**Kích thước pixel chi tiết:**
```
Button tổng: 40×40px
├─ Icon area: 28×28px (centered, margin 6px from edge)
├─ Hotkey label: 10px monospace, position (28px, 28px) from top-left
└─ Border: 1px solid (thay đổi theo state)
```

### 6.3 Contextual Button Sets

**Unit di chuyển được (standard):**
```
Row 1: [Move(M)] [Attack(A)] [Stop(S)] [Patrol(P)] [Hold(H)]
Row 2: (contextual — xem dưới)
Row 3: (empty hoặc contextual)
```

**Villager (thêm vào row 2):**
```
Row 2: [Build(B)] [Repair(R)] [Formation(F)] [ ] [ ]
```

**Building Complete (production):**
```
Row 1: [Train Unit 1] [Train Unit 2] [Train Unit 3] [Research 1] [Research 2]
Row 2: [Train Unit 4] [Research 3] [Research 4] [ ] [ ]
Row 3: [ ] [ ] [ ] [ ] [ ]
```

**Multi-unit selection (2+):**
```
Row 1: [Move(M)] [Attack(A)] [Stop(S)] [Patrol(P)] [Hold(H)]
Row 2: [Formation(F)] [ ] [ ] [ ] [ ]
```

### 6.4 Formation Submenu

Khi nhấn nút Formation (F), row 2–3 của Action Bar được thay thế bằng submenu:

```
+============ FORMATION SUBMENU (xuất hiện trong Action Bar area) ================+
|  Chọn đội hình:                                                                 |
|                                                                                 |
|  +------------+   +------------+   +------------+                              |
|  |            |   |            |   |            |                              |
|  | = = = = =  |   | □ □ □ □ □  |   | •  •    •  |                              |
|  | = = = = =  |   | □       □  |   |    •  •    |                              |
|  |            |   | □ □ □ □ □  |   | •    •  •  |                              |
|  |            |   |            |   |            |                              |
|  |   LINE     |   |    BOX     |   |  SCATTER   |                              |
|  |    Q       |   |     W      |   |     E      |                              |
|  | min: 2 ✓   |   |  min: 4    |   |  min: 2 ✓  |                              |
|  +------------+   +------------+   +------------+                              |
|                                                                                 |
+==================================================================================+

Kích thước mỗi formation card: 100×80px
BOX disabled nếu < 4 units: card alpha 50%, tooltip giải thích
ESC → đóng submenu, không thay đổi formation
```

### 6.5 Asset List — Action Bar

| Asset | Kích thước | States | Ghi chú |
|---|---|---|---|
| `btn_move.png` | 40×40px | 4 | Mũi tên / boot |
| `btn_attack.png` | 40×40px | 4 | Thanh kiếm |
| `btn_stop.png` | 40×40px | 4 | Dấu × hoặc bàn tay dừng |
| `btn_patrol.png` | 40×40px | 4 | Mũi tên 2 chiều |
| `btn_hold.png` | 40×40px | 4 | Mỏ neo / khiên |
| `btn_build.png` | 40×40px | 4 | Búa + gỗ |
| `btn_repair.png` | 40×40px | 4 | Cờ lê / búa sửa |
| `btn_formation.png` | 40×40px | 4 | Grid/formation icon |
| `btn_formation_line.png` | 100×80px | 2 | Card hình minh họa |
| `btn_formation_box.png` | 100×80px | 2 | Card (có disabled state) |
| `btn_formation_scatter.png` | 100×80px | 2 | Card hình minh họa |
| `btn_train_villager.png` | 40×40px | 4 | Unit bust |
| `btn_train_militiaman.png` | 40×40px | 4 | |
| `btn_train_spearman.png` | 40×40px | 4 | |
| `btn_train_archer.png` | 40×40px | 4 | |
| `btn_train_man_at_arms.png` | 40×40px | 4 | |
| `btn_train_scout.png` | 40×40px | 4 | |
| `btn_train_crossbowman.png` | 40×40px | 4 | |
| `btn_train_knight.png` | 40×40px | 4 | |
| `btn_train_long_swordsman.png` | 40×40px | 4 | |
| `btn_train_heavy_cav_archer.png` | 40×40px | 4 | |
| `btn_train_battering_ram.png` | 40×40px | 4 | |
| `btn_train_champion.png` | 40×40px | 4 | |
| `btn_train_paladin.png` | 40×40px | 4 | |
| `btn_train_trebuchet.png` | 40×40px | 4 | |
| `btn_research_[name].png` | 40×40px | 4 | ×25 research techs |
| `panel_action_bar_bg.9.png` | 9-patch | — | Nền action bar |

---

## 7. Alert System

### 7.1 Layout Tổng Thể

Alert Area nằm ở **top-right**, bên dưới Clock, phía trên Minimap.

```
+============ ALERT AREA (400×max 160px, top-right) ==============================+
|                                                          (Clock ở trên)          |
|                                                                                  |
|  +-- Alert Entry (400×28px) -----------------------------------+                |
|  | [⚔] Kỵ Sĩ đang bị tấn công!                          [4s] |  ← newest      |
|  +-----------------------------------------------------------+                  |
|  +-- Alert Entry -------------------------------------------+                  |
|  | [✅] Barracks: Militiaman đã hoàn thành!               [2s] |               |
|  +-----------------------------------------------------------+                  |
|  +-- Alert Entry -------------------------------------------+                  |
|  | [⚠] Gỗ đang cạn kiệt!                                  [1s] |               |
|  +-----------------------------------------------------------+                  |
|                                                                                  |
+==================================================================================+

Slide-in animation: từ phải sang trái, 0.2s ease-out
Slide-out animation: fade + move right, 0.3s ease-in
Max 5 entries — oldest bị push out khi vượt giới hạn
```

### 7.2 Alert Entry Chi Tiết

```
+============ ALERT ENTRY (400×28px) =============================================+
|                                                                                  |
|  [ICON 20×20]  Nội dung thông báo ngắn gọn           [timer]                   |
|  ←8px→         ←12px→                                 ←4px→                    |
|                                                                                  |
+==================================================================================+

Padding: 4px top/bottom, 8px left
Icon: 20×20px, margin-right 8px
Text: 12px Medium, màu #F0ECD8
Timer: 10px, dim (#808070), align right, update mỗi giây
```

### 7.3 Background Theo Loại Alert

```
Loại alert       Background color          Icon
─────────────    ─────────────────────    ──────────────────
UnitUnderAttack  #C03020 (đỏ), 40% alpha  ⚔  sword icon
ProductionDone   #204080 (xanh), 30% alpha ✅ check icon
LowResource      #C08000 (vàng), 35% alpha ⚠  warning icon
PathBlocked      #C08000 (vàng), 35% alpha ⚠  warning icon
BuildingBlocked  #C04000 (cam), 35% alpha  🔶 orange warning
```

Hover effect: border trắng 1px, cursor pointer → click teleports camera

### 7.4 Asset List — Alert System

| Asset | Kích thước | Ghi chú |
|---|---|---|
| `alert_icon_attack.png` | 20×20px | Thanh kiếm đỏ |
| `alert_icon_production.png` | 20×20px | Check mark xanh |
| `alert_icon_warning.png` | 20×20px | Tam giác cảnh báo vàng |
| `alert_icon_blocked.png` | 20×20px | X đỏ / blocked |
| `panel_alert_bg.9.png` | 9-patch | Nền entry chung |

---

## 8. Menus

Tất cả menus nằm trên **Menu_Layer (CanvasLayer layer=3)**. Background thường là overlay mờ phủ lên 3D world hoặc full-screen artwork.

### 8.1 Main Menu

```
+============ MAIN MENU (1920×1080, full screen) =================================+
|                                                                                  |
|  [full-screen background art — terrain render hoặc painted backdrop]           |
|  [vignette overlay gradient: edges tối hơn center]                              |
|                                                                                  |
|                    +============================+                                |
|                    |  [LOGO / GAME TITLE]       |                                |
|                    |    400×120px, centered      |                               |
|                    +============================+                                |
|                    margin-bottom: 48px                                           |
|                                                                                  |
|                    +----------------------------+                                |
|                    |     Ván Game Mới           |  240×50px                      |
|                    +----------------------------+  margin: 12px                  |
|                    +----------------------------+                                |
|                    |     Tải Game               |  240×50px                      |
|                    +----------------------------+                                |
|                    +----------------------------+                                |
|                    |     Cài Đặt                |  240×50px                      |
|                    +----------------------------+                                |
|                    +----------------------------+                                |
|                    |     Thoát                  |  240×50px                      |
|                    +----------------------------+                                |
|                                                                                  |
|                                              v0.1  [bottom-right, 12px]         |
|                                          © 2025 Studio Name                     |
+==================================================================================+

Tổng chiều cao button group: 4×50 + 3×12 = 236px
Vertically: logo + button group centered, shift up 10% từ center
```

**Button style cho Main Menu:**
```
+-- MENU BUTTON (240×50px) --+
|                             |
|    Ván Game Mới             |  font: Cinzel 18px SemiBold
|                             |  bg: #1A1008 80% alpha
+-----------------------------+  border: 1px #604030

HOVER:
+-----------------------------+
|  ▶  Ván Game Mới           |  thêm "▶ " prefix, bg sáng hơn
|                             |  border: 2px #D4A017 (gold)
+-----------------------------+  text-shadow: 1px #D4A017
```

**Keyboard navigation:** mũi tên ↑↓ để di chuyển focus, Enter để xác nhận, lần đầu vào menu focus ở "Ván Game Mới"

### 8.2 Pause Menu Overlay

```
+============ PAUSE OVERLAY (1920×1080) ==========================================+
|                                                                                  |
|  [full-screen dim overlay: #000000, alpha 50%]                                  |
|  [blurred game world vẫn visible phía sau]                                      |
|                                                                                  |
|           +========================================+                            |
|           |                                        |  400×340px                  |
|           |   ▮▮  GAME ĐÃ TẠM DỪNG               |  centered trên màn hình    |
|           |   ─────────────────────────            |                            |
|           |                                        |                            |
|           |  +----------------------------------+  |                            |
|           |  |    Tiếp Tục              |  350×44px                             |
|           |  +----------------------------------+  |  margin: 8px               |
|           |  +----------------------------------+  |                            |
|           |  |    Lưu Game              |           |                           |
|           |  +----------------------------------+  |                            |
|           |  +----------------------------------+  |                            |
|           |  |    Tải Game              |           |                           |
|           |  +----------------------------------+  |                            |
|           |  +----------------------------------+  |                            |
|           |  |    Cài Đặt               |           |                           |
|           |  +----------------------------------+  |                            |
|           |  +----------------------------------+  |                            |
|           |  |    Thoát ra Main Menu    |           |                           |
|           |  +----------------------------------+  |                            |
|           |                                        |                            |
|           +========================================+                            |
+==================================================================================+

Panel background: #1A1008, alpha 92%, border 1px #C0A860, bo góc 8px
Title: "GAME ĐÃ TẠM DỪNG" — Cinzel 20px, màu #C0A860
Buttons: 350×44px, tương tự Main Menu nhưng nhỏ hơn
ESC hoặc click "Tiếp Tục" → đóng pause menu
```

### 8.3 Settings Screen

```
+============ SETTINGS SCREEN (1920×1080, full screen) ==========================+
|  [background: dimmed game world hoặc artwork]                                  |
|                                                                                  |
|  +== SETTINGS PANEL (900×620px, centered) ===================================+ |
|  |                                                                            | |
|  |  CÀI ĐẶT                                                [X] đóng          | |
|  |  ─────────────────────────────────────────────────────────────────         | |
|  |                                                                            | |
|  |  +----------+  +----------+  +------------+                               | |
|  |  |  ĐỒ HỌA  |  | ÂM THANH |  | ĐIỀU KHIỂN |  ← tabs, active = underline  | |
|  |  +----------+  +----------+  +------------+                               | |
|  |  ────────────────────────────────────────                                  | |
|  |                                                                            | |
|  |  [TAB CONTENT AREA, 860×480px]                                            | |
|  |                                                                            | |
|  |  ─────────────────────────────────────────────────────────────────         | |
|  |                          [LƯU]    [ĐẶT LẠI MẶC ĐỊNH]   [QUAY LẠI]        | |
|  +============================================================================+ |
+==================================================================================+
```

**Tab: Đồ Họa**
```
+-- TAB NỘI DUNG: ĐỒ HỌA --------------------------------------------------+
|                                                                           |
|  Resolution:      [1920×1080              ▼]  dropdown, 280px wide       |
|  Chất lượng:      [Cao                   ▼]  dropdown                    |
|  Fullscreen:      [  ●  ]  BẬT                toggle switch              |
|                                                                           |
+--------------------------------------------------------------------------+
```

**Tab: Âm Thanh**
```
+-- TAB NỘI DUNG: ÂM THANH ------------------------------------------------+
|                                                                           |
|  Master:    [════════════════════════○────] 80%    ← slider + value      |
|  Nhạc nền:  [═══════════════○──────────── ] 60%                          |
|  Hiệu ứng:  [════════════════════════○────] 80%                          |
|                                                                           |
+--------------------------------------------------------------------------+

Slider: 300px wide, thumb 16×16px
Value text: 12px, bên phải slider
Bước nhảy: 5% (click arrow hoặc drag)
```

**Tab: Điều Khiển — Keybind Rows**
```
+-- TAB NỘI DUNG: ĐIỀU KHIỂN ----------------------------------------------+
|                                                                           |
|  Hành động               Phím hiện tại     Đổi phím                      |
|  ───────────────────────────────────────────────────────                 |
|  Di chuyển camera lên    W                 [Nhấn để đổi]                 |
|  Di chuyển camera xuống  S                 [Nhấn để đổi]                 |
|  Di chuyển camera trái   A                 [Nhấn để đổi]                 |
|  Di chuyển camera phải   D                 [Nhấn để đổi]                 |
|  Tạm dừng                SPACE             [Nhấn để đổi]                 |
|  Chọn (chuột trái)       LMB               [Nhấn để đổi]                 |
|  Lệnh (chuột phải)       RMB               [Nhấn để đổi]                 |
|  Đội hình Line           Q                 [Nhấn để đổi]                 |
|  Đội hình Box            W                 [Nhấn để đổi]                 |
|  Đội hình Scatter        E                 [Nhấn để đổi]                 |
|  Xây dựng                B                 [Nhấn để đổi]                 |
|  Sửa chữa                R                 [Nhấn để đổi]                 |
|  Cây công nghệ           T                 [Nhấn để đổi]                 |
|  Nhóm 1–9                1-9               [Nhấn để đổi]                 |
|  Gán nhóm 1–9            Ctrl+1-9          [Nhấn để đổi]                 |
|                                                                           |
+--------------------------------------------------------------------------+

Khi đang listen (sau click "Nhấn để đổi"):
|  Tạm dừng         [  ... đang chờ phím ...  ]   [Hủy]                   |

Conflict dialog:
+--------------------------------------------+
|  ⚠ Phím này đã dùng cho "Di chuyển lên"   |
|  Bạn có muốn ghi đè?                       |
|           [Ghi Đè]    [Hủy]               |
+--------------------------------------------+
```

### 8.4 Save/Load Screen

```
+============ SAVE/LOAD SCREEN (1200×700px, centered) ===========================+
|                                                                                 |
|  LƯU GAME  /  TẢI GAME          [QUAY LẠI]                                     |
|  ─────────────────────────────────────────────────────────────────────          |
|                                                                                 |
|  +------ SLOT ROW (full width, 48px height) -------- +                         |
|  | SLOT 1  [thumbnail 128×72]  Ván game 1  01/01/2025 10:30  45:22    [Chọn]   |
|  +-------------------------------------------------------+                      |
|  +------ SLOT ROW ----------------------------------------+                    |
|  | SLOT 2  [thumbnail 128×72]  Ván game 2  02/01/2025      01:20:00   [Chọn]   |
|  +----------------------------------------------------------+                   |
|  +------ SLOT ROW ----------------------------------------+                    |
|  | SLOT 3  [  TRỐNG  128×72  ]  Slot trống                             [Chọn]  |
|  +----------------------------------------------------------+                   |
|  | SLOT 4  ...                                                                  |
|  | SLOT 5  ...                                                                  |
|  | SLOT 6  ...                                                                  |
|  | SLOT 7  ...                                                                  |
|  | SLOT 8  ...                                                                  |
|  | SLOT 9  ...                                                                  |
|  | SLOT 10 ...                                                                  |
|  +------ AUTOSAVE ROW (special, dim khi ở mode Save) -----+                    |
|  | AUTO    [thumbnail 128×72]  Autosave  02/01/2025 16:00  01:25:00   [Chọn]   |
|  +----------------------------------------------------------+                   |
|                                                                                 |
+==================================================================================+

Slot row layout (1160×80px):
├─ Slot label:  60px  "SLOT 1"
├─ Thumbnail:   128×72px (ratio 16:9), rounded 2px
├─ Name:        180px flex
├─ DateTime:    160px
├─ Playtime:    80px
└─ Action btn:  80px "Chọn" / "Ghi Đè"

Hover thumbnail: scale lên 256×144px, animation 0.2s, z-index trên các slot khác
Autosave row khi mode Save: toàn bộ row alpha 40%, "Chọn" button disabled
```

**Confirmation dialog khi ghi đè:**
```
+----------------------------------------------+
|  Ghi đè SLOT 1?                              |
|  "Ván game 1" — 01/01/2025 10:30             |
|  Dữ liệu cũ sẽ bị xóa vĩnh viễn.            |
|                                              |
|         [Xác Nhận]       [Hủy]              |
+----------------------------------------------+
```

### 8.5 Game Setup Screen

```
+============ GAME SETUP (1920×1080, full screen) ================================+
|  [background: world map / terrain artwork]                                      |
|                                                                                  |
|  +== SETUP PANEL (800×600px, left-center) ==+  +== CIV INFO (400×600px) ==+   |
|  |                                           |  |                          |   |
|  |  TẠO VÁN GAME MỚI                        |  |  [Civ logo 80×80]        |   |
|  |  ──────────────────────────               |  |  Việt Nam                |   |
|  |                                           |  |  ──────────────          |   |
|  |  Kích thước bản đồ:                       |  |  "Đế chế lúa nước với    |   |
|  |  ○ 512×512  ○ 1024×1024  ● 1536×1536     |  |  truyền thống dân gian   |   |
|  |  ○ 2048×2048                              |  |  phong phú..."           |   |
|  |                                           |  |  ──────────────          |   |
|  |  Độ khó AI:  [Thường    ▼]                |  |  Bonus:                  |   |
|  |                                           |  |  • Bamboo spear +1 ATK   |   |
|  |  Civilization:  [Việt Nam ▼]             |  |  • Villager carry +20%   |   |
|  |                                           |  |  • Rice farm +10% food   |   |
|  |  Điều kiện thắng:                         |  |                          |   |
|  |  ○ Tiêu Diệt  ○ Wonder Race  ○ Relics    |  +==========================+   |
|  |                                           |                                  |
|  |  Map Seed: [          ] [🎲 Ngẫu Nhiên]  |                                  |
|  |                                           |                                  |
|  |  ──────────────────────────               |                                  |
|  |         [QUAY LẠI]  [BẮT ĐẦU ▶]         |                                  |
|  +==========================================+                                   |
+==================================================================================+

Wonder Race extra config (hiện khi chọn Wonder Race):
|  Thời gian giữ Wonder: [10] phút  ← number input  |

Relics extra config:
|  Số Relic cần kiểm soát: [5] (1-9)  ← slider or number  |
```

### 8.6 Game Result Screen

```
+============ GAME RESULT (1920×1080, full screen) ===============================+
|  [background: battlefield artwork, dim overlay]                                 |
|                                                                                  |
|                                                                                  |
|              ★  CHIẾN THẮNG!  ★                                                 |
|              (màu vàng #D4A017, font Cinzel 48px Bold)                          |
|              [scale-in animation: từ 0 → 1 trong 0.5s, ease-out-back]          |
|                                                                                  |
|              Người chiến thắng: Player 1                                        |
|              Thời gian: 42:30                                                    |
|                                                                                  |
|  +== STATS TABLE (900×160px, centered) =======================================+ |
|  |                                                                             | |
|  |  Đơn vị đã tạo: 42    │  Đơn vị đã mất: 18   │  Gold thu: 12,500         | |
|  |  Age cao nhất: Đế Chế │  Research: 8/15       │  Wood thu: 8,200          | |
|  |                        │                        │  Food thu: 25,000        | |
|  +============================================================================+ |
|  [fade-in stats table 0.3s sau khi title animation xong]                        |
|                                                                                  |
|                                                                                  |
|    +-------------------+   +-------------------+   +-------------------+        |
|    |    Chơi Lại       |   |   Về Main Menu    |   |      Thoát        |        |
|    +-------------------+   +-------------------+   +-------------------+        |
|    200×50px                200×50px                200×50px                     |
|                                                                                  |
+==================================================================================+

THẤT BẠI version:
- Text: "THẤT BẠI" màu đỏ #C03020, không có ★
- Background artwork: darker, more somber
- Animation: slow fade-in, không có bounce
```

---

## 9. Tooltip Design

### 9.1 Layout Cơ Bản

Tooltip là một floating panel xuất hiện sau 0.5s hover, tự động định vị để không bị cắt ra ngoài màn hình.

```
+============ TOOLTIP — UNIT (max 280×auto px) ===================================+
|                                                                                  |
|  Kiếm Sĩ Trường Kiếm                    ← 14px Bold #F0ECD8                    |
|  Player 1  (Việt Nam)                   ← 12px Regular #808070                 |
|  ────────────────────────────            ← divider 1px #C0A860 30%             |
|                                                                                  |
|  HP:   [████████████████░░░░] 70/70     ← hp bar 120×8px + text                |
|                                                                                  |
|  ⚔ DMG: 9         🛡 ARM: 2             ← 12px Regular, icon 12×12px           |
|  🏃 SPD: 4.0wu    📏 RNG: 0.5wu                                                 |
|  👁 LOS: 5.0wu                                                                   |
|                                                                                  |
+==================================================================================+

Background: #1A1008, alpha 90%
Border: 1px solid #C0A860 (vàng nhạt)
Border-radius: 4px
Padding: 8px
Box-shadow: 2px 2px 4px #00000060
```

### 9.2 Tooltip — Building

```
+============ TOOLTIP — BUILDING ====================+
|                                                    |
|  Doanh Trại                                        |
|  Player 1                                          |
|  ──────────────────────                            |
|  HP:   [████████████████████] 1200/1200            |
|  Giáp: 0   Trạng thái: Hoàn Thành                 |
|  Sản xuất: [🗡] Militiaman... 45%                  |
|                                                    |
+====================================================+
```

### 9.3 Tooltip — Resource Node

```
+============ TOOLTIP — RESOURCE ==+
|                                  |
|  Mỏ Vàng                        |
|  [💰] Gold còn lại: 800 đơn vị  |
|                                  |
+==================================+
```

### 9.4 Tooltip — Action Button

```
+============ TOOLTIP — ACTION BUTTON (max 280px) ==============================+
|                                                                               |
|  Đào Tạo Cung Thủ          [Hotkey: A]    ← tên + hotkey cùng dòng           |
|  ─────────────────────────────────────                                        |
|  Chi phí: [🌾] 40  [🪵] 45                ← resource icons + cost             |
|  Thời gian: 35 giây                                                           |
|  Cung thủ tầm xa, sát thương vừa phải.   ← mô tả ngắn 1-2 dòng              |
|                                                                               |
+===============================================================================+

Khi button DISABLED:
|  ──────────────────────────────────── |
|  ✗ Thiếu: [🌾] 20 Food               |  ← lý do không khả dụng, text đỏ
|  ✗ Yêu cầu: Stable (chưa có)         |
```

### 9.5 Positioning Logic

```
Default:          Cạnh phải màn hình:    Cạnh trên màn hình:
[cursor]          [cursor]               [tooltip]
         [tip]  [tip][cursor]            [cursor]
```

---

## 10. Building Placement Preview

### 10.1 Visual States

Placement Preview là một **3D node** trong scene (không phải UI), nhưng UI Artist cần biết màu sắc và visual cues.

```
VỊ TRÍ HỢP LỆ                      VỊ TRÍ KHÔNG HỢP LỆ
──────────────────────────          ──────────────────────────
+--------------------+              +--------------------+
|                    |              |                    |
|  [ghost mesh       |              |  [ghost mesh       |
|   màu XANH LÁ     |              |   màu ĐỎ          |
|   #20FF20 alpha60] |              |   #FF2020 alpha60] |
|                    |              |                    |
|  ○ ─ ─ ─ ─ ─ ○   |              |  ✗ biểu tượng     |
|  interaction ring  |              |  lý do không hợp  |
|  trắng dashed      |              |  lệ               |
+--------------------+              +--------------------+

Ghost mesh: material overlay additive, không thay thế material gốc
Alpha: 60% (0.6)
```

### 10.2 Interaction Radius Ring

```
Ring trên mặt đất:
├─ Kiểu: dashed circle (đứt đoạn)
├─ Màu: trắng, alpha 50%
├─ Bán kính: 2.0 world units (= Interaction_Radius)
├─ Stroke width: 0.1 world units
└─ Shader: unshaded (không bị ánh sáng ảnh hưởng)
```

### 10.3 Invalid Placement Indicators

| Lý do không hợp lệ | Visual indicator |
|---|---|
| Slope > 15° | Icon ⛰ nhỏ floating phía trên building |
| Overlap với unit/building | Chỗ overlap highlight đỏ đậm hơn |
| Thiếu tài nguyên | Tooltip ngay lập tức hiện chi phí + thiếu |
| Terrain sai loại | Pulse đỏ nhẹ trên ghost mesh |

---

## 11. UI Asset Checklist Tổng Hợp

### 11.1 Icons — Resource & HUD (24×24px + 48×48px @2x)

- [ ] `icon_resource_food.png` — lúa mì / bánh mì
- [ ] `icon_resource_wood.png` — khúc gỗ
- [ ] `icon_resource_gold.png` — đồng tiền vàng
- [ ] `icon_resource_stone.png` — khối đá
- [ ] `icon_population.png` — hình người
- [ ] `icon_clock.png` — đồng hồ
- [ ] `icon_pause.png` — ▮▮
- [ ] `icon_play.png` — ▶ (khi đang pause)
- [ ] `icon_age_bronze.png` — khiên đồng
- [ ] `icon_age_feudal.png` — khiên sắt
- [ ] `icon_age_castle.png` — khiên bạc
- [ ] `icon_age_imperial.png` — khiên vàng ornate
- [ ] `icon_age_crown.png` — vương miện (max age)
- [ ] `icon_stat_damage.png` — ⚔ 14×14px
- [ ] `icon_stat_armor.png` — 🛡 14×14px
- [ ] `icon_stat_speed.png` — 🏃 14×14px
- [ ] `icon_stat_range.png` — 📏 14×14px
- [ ] `icon_stat_los.png` — 👁 14×14px
- [ ] `icon_builder.png` — 👷 14×14px
- [ ] `icon_villager_carry_food.png` — 14×14px
- [ ] `icon_villager_carry_wood.png` — 14×14px
- [ ] `icon_villager_carry_gold.png` — 14×14px
- [ ] `icon_villager_carry_stone.png` — 14×14px

### 11.2 Action Buttons (40×40px — 4 states: normal/hover/active/disabled)

**Unit actions:**
- [ ] `btn_move` — mũi tên / boot
- [ ] `btn_attack` — thanh kiếm
- [ ] `btn_stop` — bàn tay dừng / dấu ×
- [ ] `btn_patrol` — mũi tên 2 chiều
- [ ] `btn_hold` — mỏ neo / khiên
- [ ] `btn_build` — búa + tấm gỗ
- [ ] `btn_repair` — cờ lê
- [ ] `btn_formation` — grid hình chữ nhật nhỏ

**Train units (đủ cho P0 → P2):**
- [ ] `btn_train_villager`
- [ ] `btn_train_militiaman`
- [ ] `btn_train_spearman`
- [ ] `btn_train_archer`
- [ ] `btn_train_man_at_arms`
- [ ] `btn_train_scout`
- [ ] `btn_train_crossbowman`
- [ ] `btn_train_knight`
- [ ] `btn_train_long_swordsman`
- [ ] `btn_train_heavy_cav_archer`
- [ ] `btn_train_battering_ram`
- [ ] `btn_train_champion`
- [ ] `btn_train_paladin`
- [ ] `btn_train_trebuchet`

**Research buttons (×25 techs — placeholder đồng nhất có thể dùng shared template):**
- [ ] `btn_research_[tên tech]` × 25 — sử dụng template chung + text overlay nếu cần

**Special:**
- [ ] `btn_age_advance` — 120×40px, 4 states (normal/available/in_progress/hidden)
- [ ] `btn_formation_line` — 100×80px card, 2 states (normal/disabled)
- [ ] `btn_formation_box` — 100×80px card, 2 states
- [ ] `btn_formation_scatter` — 100×80px card, 2 states

### 11.3 Unit & Building Avatars (80×80px)

**Unit avatars (bust shot, 3/4 view, bo góc 4px):**
- [ ] `avatar_unit_villager`
- [ ] `avatar_unit_militiaman`
- [ ] `avatar_unit_spearman`
- [ ] `avatar_unit_archer`
- [ ] `avatar_unit_man_at_arms`
- [ ] `avatar_unit_scout_cavalry`
- [ ] `avatar_unit_crossbowman`
- [ ] `avatar_unit_knight`
- [ ] `avatar_unit_long_swordsman`
- [ ] `avatar_unit_heavy_cav_archer`
- [ ] `avatar_unit_battering_ram`
- [ ] `avatar_unit_champion`
- [ ] `avatar_unit_paladin`
- [ ] `avatar_unit_trebuchet`

**Building avatars (isometric thumbnail):**
- [ ] `avatar_building_town_center`
- [ ] `avatar_building_house`
- [ ] `avatar_building_barracks`
- [ ] `avatar_building_archery_range`
- [ ] `avatar_building_stable`
- [ ] `avatar_building_siege_workshop`
- [ ] `avatar_building_blacksmith`
- [ ] `avatar_building_university`
- [ ] `avatar_building_monastery`
- [ ] `avatar_building_market`
- [ ] `avatar_building_lumber_camp`
- [ ] `avatar_building_mining_camp`
- [ ] `avatar_building_mill`
- [ ] `avatar_building_watch_tower`
- [ ] `avatar_building_guard_tower`
- [ ] `avatar_building_castle`
- [ ] `avatar_building_wonder`
- [ ] `avatar_building_palisade_wall`
- [ ] `avatar_building_stone_wall`
- [ ] `avatar_building_gate`

**Unit icons (dùng cho multi-select panel, 48×48px):**
- [ ] `icon_unit_[name]` × tất cả units (scaled down từ avatar)

### 11.4 Panels & Frames (9-patch)

- [ ] `panel_hud_bg.9.png` — nền tối parchment 48px height, dùng cho resource bar
- [ ] `panel_selection_bg.9.png` — nền selection panel 160px height
- [ ] `panel_action_bar_bg.9.png` — nền action bar
- [ ] `panel_minimap_frame.9.png` — viền minimap medieval
- [ ] `panel_tooltip_bg.9.png` — nền tooltip, bo góc 4px
- [ ] `panel_menu_bg.9.png` — nền panel lớn cho menus (pause, settings)
- [ ] `panel_slot_empty.9.png` — ô slot trống (construction queue)
- [ ] `panel_slot_filled.9.png` — ô slot có item
- [ ] `panel_button_normal.9.png` — nền button normal
- [ ] `panel_button_hover.9.png` — nền button hover
- [ ] `panel_button_active.9.png` — nền button active/pressed
- [ ] `panel_button_disabled.9.png` — nền button disabled
- [ ] `panel_menu_button.9.png` — nền button menu lớn (240×50px style)
- [ ] `panel_alert_bg.9.png` — nền alert entry
- [ ] `panel_tab_active.9.png` — tab đang chọn (settings)
- [ ] `panel_tab_inactive.9.png` — tab không chọn

### 11.5 HP Bars & Progress Bars

- [ ] `hp_bar_bg.9.png` — track HP bar 12px height
- [ ] `hp_bar_fill_green.9.png` — fill >50%
- [ ] `hp_bar_fill_yellow.9.png` — fill 25-50%
- [ ] `hp_bar_fill_red.9.png` — fill <25%
- [ ] `hp_bar_mini_bg.png` — mini track 48×4px (multi-select)
- [ ] `hp_bar_mini_green.png` — mini fill xanh
- [ ] `hp_bar_mini_yellow.png` — mini fill vàng
- [ ] `hp_bar_mini_red.png` — mini fill đỏ
- [ ] `construction_progress_bg.9.png` — track tiến độ xây dựng 20px
- [ ] `construction_progress_fill.9.png` — fill xanh lam
- [ ] `age_progress_bg.9.png` — track tiến độ nâng age 8px
- [ ] `age_progress_fill.9.png` — fill vàng

### 11.6 Alert Icons (20×20px)

- [ ] `alert_icon_attack.png` — thanh kiếm / mũi tên đỏ
- [ ] `alert_icon_production.png` — check mark xanh lá
- [ ] `alert_icon_warning.png` — tam giác ⚠ vàng
- [ ] `alert_icon_blocked.png` — X đỏ / dấu chặn
- [ ] `alert_icon_resource.png` — túi tiền / kho trống

### 11.7 Gameplay Feedback

- [ ] `selection_ring.png` — 128×128px, circular glow, player color tint
- [ ] `move_order_ping.png` — 32×32px, animated spritesheet (3 frames blink)
- [ ] `attack_order_ping.png` — 32×32px, crosshair đỏ, animated
- [ ] `placement_ring_valid.png` — 256×256px texture dashed circle, xanh lá
- [ ] `placement_ring_invalid.png` — 256×256px texture, đỏ

### 11.8 Save/Load Screen Specifics

- [ ] `thumbnail_placeholder.png` — 128×72px, text "TRỐNG" centered, mờ
- [ ] `slot_autosave_badge.png` — badge "AUTO" nhỏ

---

## 12. Typography Spec

### 12.1 Font Assignments

| Sử dụng cho | Font | Weight | Size @1080p | Màu mặc định |
|---|---|---|---|---|
| Resource numbers | Roboto | Bold | 16px | `#F0ECD8` |
| Unit/Building tên | Roboto | Medium | 14px | `#F0ECD8` |
| HP values | Roboto Mono | Regular | 12px | `#F0ECD8` |
| Stats (DMG/ARM/SPD) | Roboto | Regular | 12px | `#C8C0A8` |
| Hotkey labels (button) | Roboto Mono | Regular | 10px | `#C0A860` |
| Menu button text | Cinzel | SemiBold | 18px | `#F0ECD8` |
| Menu titles / headers | Cinzel | Bold | 24px | `#D4A017` |
| Tooltip — tên | Roboto | Bold | 14px | `#F0ECD8` |
| Tooltip — stats | Roboto | Regular | 12px | `#C8C0A8` |
| Alert text | Roboto | Medium | 12px | `#F0ECD8` |
| Clock | Roboto Mono | Regular | 14px | `#C0A860` |
| Age name | Cinzel | Medium | 13px | `#D4A017` |
| Settings labels | Roboto | Regular | 14px | `#F0ECD8` |
| Keybind text | Roboto Mono | Regular | 13px | `#C0A860` |

### 12.2 Recommended Free Fonts

| Font | Nguồn | Dùng cho |
|---|---|---|
| **Roboto** | Google Fonts | Body text, numbers, labels |
| **Roboto Mono** | Google Fonts | HP values, clock, hotkeys, monospace |
| **Cinzel** | Google Fonts | Menu titles, headers, Age names — medieval feel |

**Download:** https://fonts.google.com — tìm "Roboto", "Roboto Mono", "Cinzel"

### 12.3 Minimum Font Size Rules

Theo Requirement 21.3, tại độ phân giải 1280×720 (UI_Scale = 0.667):

| Font size @1080p | Font size @720p | Có đạt 14px min? |
|---|---|---|
| 21px | 14px | ✅ Đạt |
| 16px | 10.7px | ❌ Quá nhỏ — dùng cho secondary text |
| 14px | 9.3px | ❌ — chỉ dùng cho hotkeys (accepted) |

**Quy tắc:** Body text và labels chính phải ≥ 21px @1080p để đảm bảo ≥ 14px sau scale.

### 12.4 Contrast Ratio (WCAG 2.1)

Tất cả text phải đạt tỷ lệ contrast ≥ 4.5:1 giữa text và nền:

| Text color | Background | Contrast | Đạt? |
|---|---|---|---|
| `#F0ECD8` (trắng ấm) on `#1A1008` (tối) | 12.8:1 | ✅ |
| `#C0A860` (vàng nhạt) on `#1A1008` | 6.2:1 | ✅ |
| `#D4A017` (vàng gold) on `#1A1008` | 5.8:1 | ✅ |
| `#C03020` (đỏ alert) on `#1A1008` | 4.7:1 | ✅ |

---

## 13. Thứ Tự Làm Việc Cho UI Artist

### Week 1 — P0: Prototype cần thiết

**Priority 1 (ngày 1-2) — Unblock developer:**
1. `panel_hud_bg.9.png` — nền HUD tối, dùng cho mọi component
2. `panel_button_normal/hover/active/disabled.9.png` — button states
3. `hp_bar_bg + fill (3 màu)` — HP bars

**Priority 2 (ngày 3-5) — Resource Bar & HUD:**
4. `icon_resource_food/wood/gold/stone.png` — 24px + 48px
5. `icon_population.png`
6. `icon_age_feudal.png` (test with Feudal first)
7. `icon_clock.png`, `icon_pause.png`, `icon_play.png`

**Priority 3 (ngày 5-7) — Unit actions:**
8. `btn_move, btn_attack, btn_stop, btn_hold` — 4 states mỗi nút
9. `avatar_unit_villager, militiaman, spearman, archer` — 80×80px
10. `icon_unit_villager, militiaman, spearman, archer` — 48×48px (cho multi-select)

---

### Week 2 — P0 tiếp theo

11. `panel_selection_bg.9.png` — hoàn thiện Selection Panel background
12. `panel_minimap_frame.9.png` — Minimap border
13. `hp_bar_mini (3 màu)` — mini HP bars cho multi-select
14. `avatar_building_town_center, barracks, house` — 80×80px
15. `panel_menu_bg.9.png`, `panel_menu_button.9.png` — Main Menu + Pause Menu
16. Main Menu background artwork (có thể placeholder painted backdrop)

---

### Week 3–4 — P1

17. Tất cả unit avatars còn lại (×10 units)
18. Tất cả building avatars còn lại (×17 buildings)
19. Tất cả btn_train_* (×14 unit types)
20. `panel_tooltip_bg.9.png` + tooltip design hoàn chỉnh
21. `alert_icon_*` (5 icons)
22. `panel_alert_bg.9.png`
23. `panel_slot_empty/filled.9.png` — construction queue
24. `age_progress_bg/fill.9.png` — age advance bar
25. Tất cả icon_age_* (4 ages + crown)

---

### Week 5–6 — P2

26. Settings Screen UI (tabs, sliders, dropdowns styling)
27. Save/Load Screen (slot rows, thumbnail placeholder)
28. Game Result Screen (victory/defeat panels)
29. `btn_formation_*` cards (3 cards × 2 states)
30. `selection_ring.png`, `move_order_ping.png`, `attack_order_ping.png`
31. `placement_ring_valid/invalid.png` — cho Building Placement
32. Animations: alert slide-in (Godot Tween), age advance fanfare particles
33. `btn_research_*` × 25 (có thể dùng template + text layer cho efficiency)

---

### Naming Convention

Tất cả assets tuân theo format:
```
[category]_[name]_[variant].[ext]
```

Ví dụ:
- `btn_train_archer_hover.png`
- `icon_resource_food_48.png` (nếu cần phân biệt size)
- `avatar_unit_knight.png`
- `panel_hud_bg.9.png` (suffix .9 = nine-patch)

---

*Tài liệu này cần được cập nhật khi game design thay đổi. Version tiếp theo sẽ bổ sung Tech Tree node visuals và Wonder Age specific UI.*

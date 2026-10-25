# Art Direction Document — [Tên Game TBD]
*RTS 3D | Godot 4 | Blender*

> **Phiên bản:** 0.1 — Draft
> **Dành cho:** Artist, Art Director, 3D Modeler, Animator
> **Không phải tài liệu kỹ thuật**

---

## Mục Lục

1. [Tầm Nhìn Visual](#1-tầm-nhìn-visual)
2. [Phong Cách Nghệ Thuật](#2-phong-cách-nghệ-thuật-art-style)
3. [Bảng Màu Chính](#3-bảng-màu-chính-color-palette)
4. [Nhân Vật Và Đơn Vị](#4-nhân-vật-và-đơn-vị-character--unit-design)
5. [Công Trình](#5-công-trình-building-design)
6. [Môi Trường và Địa Hình](#6-môi-trường-và-địa-hình-environment--terrain)
7. [Ánh Sáng](#7-ánh-sáng-lighting-direction)
8. [Camera và Framing](#8-camera-và-framing-camera-language)
9. [Hiệu Ứng Hình Ảnh](#9-hiệu-ứng-hình-ảnh-vfx)
10. [Giao Diện](#10-giao-diện-ui-visual-direction)
11. [Âm Thanh](#11-âm-thanh-sound-direction)
12. [Hướng Dẫn Blender Workflow](#12-hướng-dẫn-blender-workflow)
13. [Checklist Trước Khi Submit Asset](#checklist-trước-khi-submit-asset)

---

## 1. Tầm Nhìn Visual

**Câu mô tả aesthetic:** "Hùng tráng, chân thực nhưng không tối tăm — như nhìn qua ô cửa sổ của một lâu đài vào một buổi chiều thu đang diễn ra trận chiến vĩ đại nhất lịch sử."

**5 từ khóa cảm xúc (Mood Words):**
- **Grounded** — có trọng lượng, chân thực, không anime
- **Epic** — quy mô lớn, impactful, đáng nhớ
- **Warm** — ánh sáng vàng ấm, không lạnh lẽo hay grimdark
- **Readable** — mọi unit đều nhận ra được từ xa (camera RTS)
- **Timeless** — không quá trendy, phong cách classical RTS

**3 Reference:**
- **Age of Empires 4 (2021)** — Camera height, unit clarity, terrain texture quality. *Lý do: benchmark cho RTS 3D readability*
- **For Honor (2017)** — Armor detail, material quality, medieval authenticity. *Lý do: best-in-class medieval armor textures*
- **The Banner Saga (2014)** — Color palette discipline, painterly backgrounds. *Lý do: warm tones, không bị "gray and muddy"*

**Chúng ta LÀ / Chúng ta KHÔNG LÀ:**

| ✅ Chúng ta LÀ | ❌ Chúng ta KHÔNG LÀ |
|---|---|
| Semi-realistic, grounded | Hyper-realistic AAA (budget không cho phép) |
| Warm, golden-hour feel | Dark/grimdark/gothic |
| Bold silhouettes, readable | Detailed noise that reads as blur from camera |
| Clean, disciplined colors | Oversaturated, cartoony |
| Physically plausible materials | Stylized/toon/anime |
| Medieval Asia + Europe mix | Pure Western fantasy |

---

## 2. Phong Cách Nghệ Thuật (Art Style)

**Phong cách tổng thể:** **Semi-realistic với stylized clarity**

Không hoàn toàn photorealistic như Battlefield hay Call of Duty, nhưng cũng không stylized như Warcraft hay Clash of Clans. Hãy nghĩ đến **Age of Empires 4** nhưng với palette ấm hơn và unit scale rõ ràng hơn.

**Level of Detail và Camera Distance:**

Camera RTS nhìn từ 20–60 world units. Ở khoảng cách đó, chi tiết fine như lông mày hay buckle của belt không nhìn thấy được — là noise. Mọi detail phải readable từ LOD1 distance (20–60wu).

> **Quy tắc vàng:** Nếu không nhìn thấy detail khi zoom kéo ra default distance (40wu), đừng thêm detail đó.

**Silhouette Readability — quan trọng nhất trong RTS:**

Người chơi nhận dạng unit **trước** khi đọc HP bar. Mỗi unit type phải có silhouette khác biệt 100%:
- Villager: dáng cong, mang dụng cụ, không có vũ khí
- Spearman: giáo dài nhô lên cao
- Archer: cung vắt chéo lưng
- Knight: vai rộng, helm hình chóp, tấm khiên to
- Trebuchet: khung gỗ lớn, trục xoay rõ

**Color Philosophy:**

Thiên về **warm naturalistic** — xanh lá đậm, nâu đất, vàng thu. Tránh màu saturated thuần (255,0,0 là không cho phép). Mọi màu đều có một chút ấm hoặc đất trong đó.

**Form Language:**
- Buildings: rectangular masses, strong vertical elements (towers, spires)
- Units: humanoid proportions gần thực tế (1:7 head-to-body, không chibi)
- Terrain: organic, rounded hills; không có góc cạnh artificial

---

## 3. Bảng Màu Chính (Color Palette)

### 3.1 Môi Trường

**Terrain:**

| Vùng | Màu Chính | Hex | Ghi Chú |
|---|---|---|---|
| Cỏ base | Xanh lá đất | `#5A7A3A` | Không quá tươi, có yellow undertone |
| Cỏ highlight | Vàng xanh | `#7A9A4A` | Khi ánh sáng chiếu thẳng |
| Đất khô | Nâu vàng | `#A08050` | Vùng không có cỏ |
| Đá | Xám ấm | `#808070` | Có chút green undertone |
| Nước nông | Xanh lam nhạt | `#6090A0` | Trong suốt nhẹ |
| Nước sâu | Xanh đậm | `#3A6080` | Không reflective hoàn toàn |
| Đất rừng | Nâu tối | `#604030` | Dưới bóng cây |

**Vegetation:**

| Loại | Màu | Hex | Ghi Chú |
|---|---|---|---|
| Cây lá (mùa thu) | Xanh-vàng | `#6A8020` | Xanh là base, vàng là seasonal |
| Cây lá (highlight) | Vàng ấm | `#C0A030` | Phần nhận ánh sáng |
| Thân cây | Nâu trung | `#704020` | |
| Bụi cỏ | Xanh nhạt | `#90A050` | Ground cover |

**Sky:**

| Thời Điểm | Màu | Hex |
|---|---|---|
| Horizon | Xanh ấm nhạt | `#A0C8D0` |
| Zenith | Xanh đậm ấm | `#4080A0` |
| Golden hour horizon | Cam vàng | `#E0A040` |
| Atmosphere haze | Nhạt ấm | `#D0C8B0` |

---

### 3.2 Player Colors (Faction Identification)

Player color phải **nhận ra được** từ xa (minimap marker và unit armor tint):

| Player | Màu Chính | Hex | Tránh tint sang |
|---|---|---|---|
| Player 1 | Xanh Cobalt | `#2050D0` | Không quá tím |
| Player 2 | Đỏ Crimson | `#C02020` | Không quá orange |
| Player 3 | Vàng Amber | `#D08000` | Không quá pale |
| Player 4 | Xanh Teal | `#008080` | Không quá green |
| Gaia/Neutral | Nâu Tan | `#A09070` | Animals, resource nodes |

Player color được apply như **secondary color accent** lên armor/shield/banner — không repaint toàn bộ unit.

---

### 3.3 UI Colors

| Element | Màu | Hex | Dùng Khi |
|---|---|---|---|
| Background panel | Nâu tối, 85% opacity | `#1A1008` + alpha | HUD panels |
| Text chính | Trắng ấm | `#F0ECD8` | Mọi text |
| Text secondary | Vàng nhạt | `#C0A860` | Label, caption |
| Accent | Vàng Gold | `#D4A017` | Quan trọng, highlights |
| HP bar — full | Xanh lá | `#30A030` | >50% HP |
| HP bar — mid | Vàng | `#C0A030` | 25–50% HP |
| HP bar — low | Đỏ | `#C03020` | <25% HP |
| Success | Xanh lam | `#4080D0` | Confirmation, complete |
| Danger | Đỏ | `#C03020` | Warning, attack alert |
| Selection ring | Trắng xanh | `#80D0FF` | Unit được chọn |

---

### 3.4 Lighting Tones

**Thời Điểm Trong Ngày:** Buổi chiều muộn, khoảng 3–4 giờ chiều mùa thu.

| Light Type | Màu | Hex | Godot Setting |
|---|---|---|---|
| Sun (DirectionalLight3D) | Vàng ấm | `#FFF0C8` | Energy: 2.0, angle 45° |
| Sky ambient | Xanh ấm nhạt | `#C8D8E8` | Sky contribution: 0.4 |
| Shadow color | Tím xanh nhạt | `#303850` | Soft shadow blend |
| Fill light (bounce) | Cam đất nhạt | `#E8C880` | Weak fill from ground |

---

## 4. Nhân Vật Và Đơn Vị (Character & Unit Design)

### 4.1 Proportion và Scale

**Base scale:** 1 Villager ≈ 1.75m cao = 1.75 world units

| Unit | Chiều Cao (wu) | Ghi Chú |
|---|---|---|
| Villager | 1.75 | Reference height |
| Spearman/Militiaman | 1.85 | Helmet thêm cao |
| Knight | 2.0 | Armor bulk + horse posture |
| Archer | 1.75 | Slim profile |
| Scout Cavalry | 2.4 | Unit + horse height |
| Trebuchet | 4.0 | Tall frame |
| Town Center | 8.0 | Landmark, phải uy nghi |

**Head-to-body ratio:** 1:7 (gần thực tế) — không chibi, không elongated

### 4.2 Armor Style Theo Age

| Age | Armor Style | Vật Liệu | Màu Chủ Đạo |
|---|---|---|---|
| Thời Đồng | Leather, padded cloth, bronze helm | Leather nâu, bronze dulled | Earthy brown, dull bronze |
| Phong Kiến | Chain mail, simple plate shoulders | Iron gray, worn leather | Muted gray, deep brown |
| Lâu Đài | Full plate, heraldic surcoat | Polished steel, bright cloth | Silver, rich color accents |
| Đế Chế | Ornate plate, plumes, engravings | Mirror-polished + decorative | Chrome + gold trim |

**Key rule:** Mỗi Age nên nhận ra được chỉ qua silhouette và material quality — từ "scraggly peasant militia" đến "gleaming Imperial Knight".

### 4.3 Faction Visual Differentiation

| Civilization | Visual Identity | Key Visual Element |
|---|---|---|
| Việt Nam | Nón lá, áo dài chiến, bamboo spears | Warm yellow-green accent, bamboo motif |
| Mông Cổ | Laminar armor, fur trim, curved bow | Horse hair banner, arc shapes, dark red |
| Byzantine | Lamellar armor, cross motif, lorica | Gold Orthodox cross on shield, deep purple |
| Nhật Bản | Lamellar ô-yoroi, kabuto, katana | Lacquered black/red, mon (family crest) |

> **Từ xa 40wu:** Người chơi phải nhận ra Civilization từ shape của helm và color accent — không cần đọc text.

### 4.4 Animation Personality

| Unit | Tính Cách Animation |
|---|---|
| Villager | Bận rộn, hơi cong lưng khi mang đồ, chạy lạch bạch nhẹ |
| Militiaman | Bước đi nặng nề, cầm vũ khí thô, animation thô ráp |
| Knight | Đĩnh đạc, bước chân nặng có âm vang, pose tự tin |
| Archer | Nhanh nhẹn, nhẹ nhàng, animation loading bow rõ ràng |
| Scout Cavalry | Gallop hoạt lực, quay đầu linh hoạt |
| Trebuchet | Chậm rãi, mechanical, loading arm rõ ràng |

### 4.5 LOD Strategy

| LOD | Distance | Detail Level | Key Elements Giữ |
|---|---|---|---|
| LOD0 | <20wu | Full detail | Tất cả |
| LOD1 | 20–60wu | Mid detail | Silhouette + player color + weapon shape |
| LOD2 | >60wu | Low poly | Chỉ silhouette + color blob |

> LOD2 là quan trọng nhất vì 80% combat xảy ra ở distance này. Test LOD2 trước — nếu không recognizable ở LOD2, đổi silhouette, không phải tăng poly.

---

## 5. Công Trình (Building Design)

### 5.1 Architectural Style Theo Age

| Age | Style | Vật Liệu Chính | Mái | Ví Dụ Tham Khảo |
|---|---|---|---|---|
| Thời Đồng | Vernacular, rough-hewn | Log wood, wattle & daub | Thatch (rạ) | Early medieval village |
| Phong Kiến | Simple stone+wood hybrid | Cut stone base, wooden upper | Clay tile | Norman/Vietnamese communal house |
| Lâu Đài | Stone fortification, towers | Dressed stone | Slate/stone | French castle, Citadel Huế |
| Đế Chế | Grand civic architecture | Fine stone, decorative elements | Ornate tiles | Byzantine basilica, Đại Nội Huế |

### 5.2 Size và Proportion Rules

Town Center phải là landmark — to nhất trong base, nhìn phải biết đó là trung tâm quyền lực:
- **Town Center:** 8×8wu footprint, cao 5wu — phải lớn gần gấp đôi Barracks
- **Castle:** 10×10wu, cao 8wu — tòa nhà intimidating nhất trên map
- **House:** 4×4wu, nhỏ và khiêm tốn
- **Watch Tower:** 2×2wu nhưng cao 6wu — thin and tall

### 5.3 Material Palette cho Buildings

| Material | Texture Description | Roughness | Metallic |
|---|---|---|---|
| Thatch roof | Hand-woven, warm golden-brown | 0.95 | 0.0 |
| Old wood planks | Weathered, gray-brown, grain visible | 0.85 | 0.0 |
| Cut stone | Chiseled marks, slight green moss | 0.80 | 0.0 |
| Clay tile roof | Warm orange-red, slightly uneven | 0.70 | 0.0 |
| Iron fitting | Rusty, pitted, not shiny | 0.75 | 0.5 |
| Stone flag floor | Worn smooth, slight moss joints | 0.65 | 0.0 |

### 5.4 Construction Progress Visual

| Stage | HP % | Visual |
|---|---|---|
| Foundation | 1–20% | Chỉ có footprint marker + post holes |
| Frame | 20–50% | Khung gỗ, không có tường |
| Shell | 50–80% | Tường có nhưng không hoàn thiện, không có mái |
| Almost Done | 80–99% | Gần hoàn chỉnh, thiếu vài chi tiết cuối |
| Complete | 100% | Full building |

### 5.5 Damage States

| HP Level | Visual Damage | Effect |
|---|---|---|
| >50% | Không thay đổi | Normal |
| 25–50% | Vết nứt trên tường, một vài mảnh vỡ | Particle dust |
| <25% | Lửa nhỏ, khói, tường sụp một phần | Fire VFX loop |
| 0% | Rubble + embers | Collapse animation |

---

## 6. Môi Trường và Địa Hình (Environment & Terrain)

### 6.1 Terrain Biome

**Chủ đề chính:** **Temperate — Đồng bằng châu Á/châu Âu trung cổ**

- Cỏ xanh-vàng (mùa thu nhẹ) là base
- Có rừng lá rộng (không phải pine/tropical)
- Có sông, hồ nhỏ
- Đồi thoải — không có núi cao hay cliff đứng (camera RTS không phù hợp)

### 6.2 Vegetation Rules

| Loại Cây | Khi Nào Dùng | Density |
|---|---|---|
| Cây lá rộng (oak, elm style) | Resource nodes, forest | Medium-dense |
| Bụi thấp | Edge của rừng, fill | Scattered |
| Cỏ tall | Near water, swamp | Patches |
| Cây cụt (không có lá) | Vùng đã bị chặt hoặc đốt | After harvest |

**Density rule:** Forest phải đủ dày để block pathfinding nhìn có vẻ tự nhiên, nhưng artist vẫn phải leave "breathing room" (5–10wu gaps) để không quá oppressive.

### 6.3 Resource Node Visual Design

| Resource | Visual Description | Search Keywords |
|---|---|---|
| Gold mine | Rough stone outcrop với vein vàng, đất vàng xung quanh | "fantasy gold ore rock" |
| Stone mine | Large gray boulder cluster, jagged | "rock quarry fantasy" |
| Rừng gỗ | Oak tree cluster, autumn palette | "medieval forest tree sprite" |
| Berry bush | Low bush, red/dark berries visible | "medieval berry bush" |
| Deer | Slim, alert pose, brown | "medieval deer game asset" |

---

## 7. Ánh Sáng (Lighting Direction)

### 7.1 Setup Chuẩn Cho Game

**Primary Sun (DirectionalLight3D):**
- Màu: `#FFF0C8` (vàng ấm nhạt)
- Energy: 2.0
- Rotation: Pitch 45°, Yaw 30° (đến từ phía trước-phải của camera)
- Shadow: PCF soft, max distance 200wu

**Sky Ambient (WorldEnvironment):**
- Sky: ProceduralSky với sun color `#FFE080`, sky color `#4080A0`
- Ambient light contribution: 0.3
- Reflection contribution: 0.1

**Fill Light (Directional, no shadow):**
- Màu: `#C0D0E8` (xanh lạnh nhẹ — bounce từ sky)
- Energy: 0.5
- Direction: ngược với sun (từ dưới-trái)

> **Lý do 3-point light:** Prevents harsh shadows on unit underside, giữ detail readable.

### 7.2 Shadow Direction

Shadow đổ theo hướng gần với camera forward → người chơi thấy shadow unit đổ ra phía trước, giúp depth perception tốt hơn.

### 7.3 Fog và Atmosphere

- Depth fog: bắt đầu từ 100wu, max density ở 400wu
- Màu fog: `#C8D8E0` (xanh nhạt ấm — atmospheric perspective)
- Fog KHÔNG thể quá thick — người chơi phải thấy bản đồ rõ

---

## 8. Camera và Framing (Camera Language)

### 8.1 Default Camera Setup

| Parameter | Giá Trị | Lý Do |
|---|---|---|
| Pitch (góc dọc) | 50° từ horizontal | Nhìn thấy terrain + unit |
| Default zoom | 35wu arm length | Thấy ~20×20wu gameplay area |
| Zoom range | 10–80wu | Close-up cinematic đến full base view |
| FOV | 45° | Không quá wide (fish-eye) |

### 8.2 Screen Composition Rules

- **Khi zoom in (10–20wu):** Unit detail rõ, terrain texture đẹp, combat cinematic
- **Khi zoom out (40–60wu):** Base layout rõ, army movement rõ, economy flow thấy được
- **Khi zoom max (80wu):** Toàn bộ small map, chỉ thấy color blobs và building masses

> **Quy tắc:** Không bao giờ zoom out đến mức unit không distinguishable — LOD2 phải còn readable.

### 8.3 Post-Processing Recommendations

| Effect | Setting | Lý Do |
|---|---|---|
| Tone mapping | ACES Filmic | Giữ warm tone, prevent overblown highlights |
| Vignette | Rất nhẹ (0.1) | Frame focus về center |
| Bloom | Nhẹ (threshold 1.2) | Phát sáng highlight mà không glare |
| Sharpening | 0.3 | Counter-act distance blur |
| Color grading | Warm shadows, cool midtones | Signature look |

---

## 9. Hiệu Ứng Hình Ảnh (VFX)

### 9.1 Combat VFX

| Effect | Mô Tả | Màu | Duration |
|---|---|---|---|
| Sword clash | Metal spark burst, 5–8 particles | White + orange | 0.3s |
| Arrow in flight | Thin line particle với feather trail | Dark brown | Flight duration |
| Arrow impact | Thud impact, dust puff | Gray dust | 0.5s |
| Spell/fire arrow | Glow trail + fire burst | Orange-red | 0.8s |
| Unit death | Fall animation + blood pool (optional, toggle) | — | 3s fade |

### 9.2 Building VFX

| Effect | Mô Tả | Trigger |
|---|---|---|
| Construction | Dust motes, occasional hammer spark | While building |
| Completion | Brief shimmer/glow, fanfare particle | On complete |
| Building on fire | Looping fire + black smoke column | HP < 25% |
| Building collapse | Rubble explosion, dust cloud | HP = 0 |
| Wonder glow | Subtle golden aura | Wonder active |

### 9.3 Gameplay Feedback VFX

| Effect | Mô Tả | Color |
|---|---|---|
| Selection ring | Circular glow on ground, animated | Player color tint |
| Move order | Ping marker, nhấp nháy 3 lần | White + fade |
| Attack order | Red crosshair flash | Red |
| Formation move | Dotted line showing path | Faint white |
| Fog reveal | Smooth fade from black → visible | — |
| Age up fanfare | Screen edge golden glow + particle burst | Gold `#D4A017` |

---

## 10. Giao Diện (UI Visual Direction)

### 10.1 UI Style

**Hướng tiếp cận:** **Medieval Parchment meets Modern RTS Clarity**

Không phải scroll giấy thuần túy (too slow, không readable), cũng không phải flat modern (mất atmosphere). Hãy nghĩ: **Age of Empires 4 UI** với texture gỗ-stone nhẹ, góc hơi bo tròn.

### 10.2 Font Direction

| Dùng cho | Font Style | Kích Thước Tối Thiểu |
|---|---|---|
| Resource numbers | Bold sans-serif (legibility first) | 16px tại 1080p |
| Unit/Building names | Semi-serif, slightly medieval feel | 14px tại 1080p |
| HP numbers | Monospace cho consistent width | 12px tại 1080p |
| Menu titles | Display serif, strong | 24px |
| Flavor text | Italic serif | 12px |

**Font keywords để tìm:** "medieval readable UI font", "legible fantasy font free", "GFS Didot", "Almendra"

### 10.3 Icon Design Rules

**Mỗi icon phải đọc được ở 32×32 pixel trên màn hình 1080p:**
- Silhouette-based: 1 hình chính, không noise
- 2-color max per icon: foreground + background
- Consistent stroke weight: 2px tại 64×64 master size
- Test: nếu blur icon xuống 16×16 mà vẫn recognizable = pass

| Icon Category | Hình Thức |
|---|---|
| Unit icons | Bust shot từ 3/4 view, helm/face visible |
| Building icons | Isometric-style thumbnail |
| Resource icons | Stylized object (wheat, log, coin, rock) |
| Tech/Research icons | Abstract symbol + thin border |
| Action icons | Simple verb symbol (sword=attack, boot=move) |

### 10.4 HUD Layout Visual Weight

**Heavy bottom, light top** (giống AOE2):
- Top bar: Resource bar — mỏng, không che gameplay
- Bottom: Selection panel — chiếm 20–25% screen height
- Bottom-right: Minimap — square, compact
- Alerts: Top-right corner, slide in/out

### 10.5 Minimap Visual Direction

- Background: terrain color-coded (xanh = cỏ, nâu = đất, xanh = nước)
- Unit dots: màu player (xanh/đỏ)
- Building dots: màu player, slightly larger
- Fog: black overlay với opacity 0.8
- Camera indicator: white rectangle, 60% opacity

---

## 11. Âm Thanh (Sound Direction)

### 11.1 Music

**Genre:** **Epic Medieval Orchestral với Asian instruments blend**

| Phase | Mood | Instrumentation |
|---|---|---|
| Main Menu | Majestic, welcoming | Full orchestra, slow, memorable theme |
| Economy (peaceful) | Calm, industrious | Light strings, lute/erhu, distant percussion |
| Early combat | Alert, building tension | Tempo pickup, brass stabs |
| Major battle | Epic, intense | Full orchestra + war drums, brass |
| Victory | Triumphant, euphoric | Fanfare + choir |
| Defeat | Somber, respectful | Solo instrument, fading strings |

**Reference nhạc sĩ/track:**
- Jeremy Soule — Morrowind theme (ambient foundation)
- Ramin Djawadi — Game of Thrones score (epic battle feel)
- Joe Hisaishi — Mononoke Hime (Asian-meets-Western orchestral)

### 11.2 Unit Voice Lines

**Nguyên tắc:** Không cần full localized VO. Simple acknowledgment + personality.

| Unit | Khi Chọn | Khi Ra Lệnh | Khi Tấn Công |
|---|---|---|---|
| Villager | "Dạ?" / "Sai gì không?" | "Vâng!" / "Để tôi làm" | "Ối!" (defensive) |
| Spearman | "Sẵn sàng chiến đấu!" | "Tuân lệnh!" | "Tấn công!" |
| Knight | "Danh dự trên hết." | "Như lệnh." | "Vì đế chế!" |
| Archer | "Mắt tôi tinh như đại bàng." | "Ngắm bắn." | "Phóng!" |
| Trebuchet crew | "Máy đã nạp." | "Chuẩn bị bắn." | "Phóng!" |

**Voice style:** Không professional movie VO — casual, slightly dramatic, giống unit ack trong Warcraft III. Có thể dùng text-to-speech với post-processing cho placeholder.

### 11.3 Environmental & Gameplay Sounds

| Sound | Description |
|---|---|
| Background ambient | Gió, chim, cỏ rustling — tùy terrain |
| Water near river | Babbling brook loop |
| Forest | Bird calls, leaves, occasional owl |
| Swords clashing | Metallic ring, varies per hit |
| Arrow release | Quick twang + whoosh |
| Building construction | Hammer, saw, wood creak |
| Building complete | Satisfying completion bell |
| Age advance | Ceremonial fanfare, crowd cheer |
| Unit death | Single sound, not excessive |
| Alert (attack) | Sharp drum hit |
| Production complete | Soft bell tone |
| Low resources | Coin clinking empty sound |

---

## 12. Hướng Dẫn Blender Workflow

### 12.1 Shading Approach

**Workflow:** PBR Metallic-Roughness, Principled BSDF

- Material slots per unit: tối đa 3 materials (body, metal/armor, cloth/leather)
- UV: Single UV channel cho PBR, UV2 channel nếu cần lightmap (chỉ buildings)

### 12.2 Texture Philosophy trong Blender

**Warm bias:** Tất cả Albedo texture nên có slight warm tint. Daylight có color temperature khoảng 5500K.

| Material | Roughness Range | Metallic Range | Texture Note |
|---|---|---|---|
| Cloth/leather | 0.8–0.95 | 0.0 | Visible weave/grain |
| Iron/steel | 0.3–0.6 | 0.85–1.0 | Pitting, edge scratches |
| Wood (old) | 0.85–0.95 | 0.0 | Grain direction consistent |
| Stone | 0.75–0.90 | 0.0 | Chisel marks, slight moss |
| Gold/bronze | 0.2–0.4 | 0.9–1.0 | Dulled, not mirror-clean |

### 12.3 Hair và Villager Details

Villager hair: **Hair card technique** — flat planes với hair texture alpha. Không dùng Blender particles hair (quá phức tạp cho realtime). 3–5 card layers là đủ.

Beard cho medieval units: tương tự hair card, dày hơn.

### 12.4 Weapon Materials

| Vũ Khí | Roughness | Metallic | Ghi Chú |
|---|---|---|---|
| Iron sword | 0.4 | 0.9 | Slight edge highlight (bake AO-based edge wear) |
| Bronze helm | 0.35 | 0.85 | Warm golden tint `#C0850A` |
| Wooden shield | 0.85 | 0.0 | Visible grain + heraldic paint layer |
| Bow | 0.9 | 0.0 | Laminated wood with string detail |

### 12.5 ArtStation Reference Profiles

Để maintain visual consistency, team nên follow và reference:
1. **Renaud Galand** — Character art cho Age of Empires 4 (medieval unit quality benchmark)
2. **Alexander Laheij** — Medieval environment art (terrain, building textures)
3. **Anastasia Bulgakova** — RTS unit silhouette và readability examples

**Search keywords cho Pinterest/ArtStation:**
- "medieval RTS unit concept art"
- "age of empires 4 art style"
- "semi-realistic medieval 3D character"
- "RTS building design medieval"
- "medieval game environment concept"

---

## Checklist Trước Khi Submit Asset

Trước khi submit bất kỳ asset nào, artist tự kiểm tra:

- [ ] Silhouette nhận ra được từ 40wu camera distance?
- [ ] LOD2 (200 tris) vẫn giữ được essential shape?
- [ ] Albedo có warm bias (không màu flat/cool)?
- [ ] Player color có thể apply lên 1 material slot riêng?
- [ ] Origin đặt đúng (đáy chân với unit, center-bottom với building)?
- [ ] Apply Scale đã thực hiện?
- [ ] Naming convention theo format `[category]_[name]_[variant]_[lod].glb`?
- [ ] Chạy `python tools/validate_assets.py` → exit code 0?

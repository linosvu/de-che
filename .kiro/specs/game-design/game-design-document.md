# Game Design Document — [Tên Game TBD]
*RTS 3D lấy cảm hứng từ Age of Empires 2 | Godot 4*

> **Phiên bản:** 0.3 — Draft
> Số liệu và tên hệ thống phải khớp `../interface-contract.md`. Armor class, bonus ngoài v1, và khoảng cách tương tác đã được chỉnh cho khớp spec kỹ thuật.
> **Dành cho:** Game Designer, Balance Designer
> **Ngôn ngữ tài liệu:** Tiếng Việt hoàn toàn
> **Không phải tài liệu kỹ thuật** — xem `game-core/requirements.md` cho chi tiết kỹ thuật

---

## Mục Lục

1. [Tầm Nhìn & Trụ Cột Thiết Kế](#1-tầm-nhìn--trụ-cột-thiết-kế)
2. [Vòng Lặp Game](#2-vòng-lặp-game)
3. [Hệ Thống Thời Đại](#3-hệ-thống-thời-đại-age-system)
4. [Hệ Thống Tài Nguyên](#4-hệ-thống-tài-nguyên)
5. [Đơn Vị](#5-đơn-vị-unit-stats)
6. [Công Trình](#6-công-trình-building-stats)
7. [Cây Công Nghệ](#7-cây-công-nghệ-tech-tree)
8. [Nền Văn Minh](#8-nền-văn-minh-civilizations)
9. [Thiết Kế Bản Đồ](#9-thiết-kế-bản-đồ-map-design)
10. [Điều Kiện Thắng Thua](#10-điều-kiện-thắng-thua)
11. [Triết Lý Cân Bằng](#11-triết-lý-cân-bằng-balance-philosophy)
12. [Âm Thanh & Cảm Giác](#12-âm-thanh--cảm-giác)

---

## 1. Tầm Nhìn & Trụ Cột Thiết Kế

**Câu định vị:** "[Tên Game] là game chiến lược thời gian thực 3D nơi người chơi xây dựng văn minh từ thời sơ khai đến đế chế hùng mạnh, chinh phục kẻ thù qua kinh tế, công nghệ và sức mạnh quân sự."

**Design Pillars:**

1. **Chiều sâu có thể tiếp cận được** — Dễ học trong 10 phút đầu, nhưng mất hàng trăm giờ để thành thạo
2. **Chiến lược quan trọng hơn phản xạ** — Không yêu cầu APM cao như StarCraft; quyết định đúng thắng micro play sai
3. **Mỗi ván game kể một câu chuyện** — Từ Villager đầu tiên đến Trebuchet cuối cùng, mọi ván đều có kịch tính riêng
4. **3D có ý nghĩa chiến thuật** — Địa hình cao thấp ảnh hưởng chiến đấu, không chỉ là cosmetic
5. **Bản sắc văn minh thực sự** — Mỗi civilization có phong cách chơi riêng biệt, không chỉ khác nhau về số liệu

**Đối tượng người chơi:**
- **Core:** Người chơi 18–35 tuổi đã biết RTS (AOE2, StarCraft, Warcraft III)
- **Secondary:** Người chơi casual thích strategy nhưng không quen micro
- **NOT target:** Hardcore competitive esport (không thiết kế cho tournament meta)

**Khác biệt so với AOE2:**
- Không gian 3D đầy đủ — địa hình heightmap ảnh hưởng tầm nhìn và sát thương
- Thiếu naval combat (out of scope v1)
- Có 4 civilizations bản địa Đông Nam Á / Châu Á trong roster ban đầu
- Không có Dark Age — bắt đầu trực tiếp ở Thời Đồng

---

## 2. Vòng Lặp Game

**30-giây loop (Combat loop):**
Thu thập → Quyết định → Ra lệnh → Phản ứng

**5-phút loop (Economy loop):**
Sản xuất Villager → Thu tài nguyên → Xây công trình → Sản xuất quân → Tấn công / Phòng thủ

**30-phút loop (Progression loop):**
Thời Đồng (tích lũy) → Phong Kiến (mở rộng) → Lâu Đài (đỉnh điểm) → Đế Chế (kết thúc)

**Economy → Military cycle:**
```
Villager thu thập Food/Wood
    → Xây House (pop cap) + Barracks
    → Sản xuất quân
    → Quân tấn công hoặc bảo vệ Villager thu thập thêm
    → Nâng Age → unlock unit mạnh hơn
```

---

## 3. Hệ Thống Thời Đại (Age System)

| Age | Tên | Cảm Giác | Thời Gian Trung Bình |
|---|---|---|---|
| 1 | Thời Đồng (Bronze Age) | Sinh tồn, xây dựng nền tảng | 0–10 phút |
| 2 | Phong Kiến (Feudal Age) | Mở rộng, rush đầu tiên | 10–20 phút |
| 3 | Lâu Đài (Castle Age) | Đỉnh điểm chiến đấu, công thành | 20–35 phút |
| 4 | Đế Chế (Imperial Age) | Kết thúc, siege warfare | 35–50 phút |

**Điều kiện nâng cấp:**

| Từ | Lên | Yêu Cầu | Chi Phí | Thời Gian |
|---|---|---|---|---|
| Thời Đồng | Phong Kiến | Town Center | 500 Food | 60 giây |
| Phong Kiến | Lâu Đài | 2 buildings Phong Kiến | 800 Food + 200 Gold | 60 giây |
| Lâu Đài | Đế Chế | 3 buildings Lâu Đài | 1000 Food + 800 Gold | 60 giây |

**Unlocks khi nâng Age:**
- **Phong Kiến:** Man-at-Arms, Crossbowman, Scout Cavalry, Stable, Archery Range
- **Lâu Đài:** Knight, Heavy Cavalry Archer, Castle, University, Siege Workshop
- **Đế Chế:** Champion, Paladin, Trebuchet, Bombard Cannon, advanced techs

---

## 4. Hệ Thống Tài Nguyên

| Tài Nguyên | Vai Trò | Nguồn | Priority |
|---|---|---|---|
| 🌾 Food | Dân số, unit cơ bản, nâng Age | Farm, Berry bush, Deer, Boar | Early: cao nhất |
| 🪵 Wood | Công trình, Archer units | Rừng (chặt cây) | Early-Mid: cao |
| 💰 Gold | Unit nâng cao, nâng Age | Mỏ vàng, Trade | Mid-Late: tăng dần |
| 🪨 Stone | Defensive buildings, Castle | Mỏ đá | Late: khi cần phòng thủ |

**Tốc độ thu thập cơ bản (Villager base):**

| Tài Nguyên | Tốc Độ | Ghi Chú |
|---|---|---|
| Farm | 0.5 Food/giây | Cần xây Farm, vô hạn |
| Berry Bush | 0.7 Food/giây | Nhanh hơn nhưng cạn kiệt |
| Deer/Boar | 1.0 Food/giây | Nhanh nhất, cần hunting |
| Cây gỗ | 0.7 Wood/giây | Vô hạn tài nguyên |
| Mỏ vàng | 0.65 Gold/giây | Cạn kiệt |
| Mỏ đá | 0.5 Stone/giây | Cạn kiệt |

**Population Cap System:**

| Building | Cap Tăng Thêm | Ghi Chú |
|---|---|---|
| Town Center | +10 | Có sẵn từ đầu |
| House | +5 | Rẻ nhất để tăng pop |
| Castle | +20 | Đắt nhưng hiệu quả |
| **Tổng tối đa** | **200** | Hard cap toàn game |

**Design Note:** House (25W) cho 5 pop là deal tốt trong early game. Xây trước khi cần, vì bị block không sản xuất được là cực kỳ thiệt thòi.

---

## 5. Đơn Vị (Unit Stats)

### 5.1 Dân Sự

| Unit | HP | Damage | Armor | Speed (wu/s) | Attack Range | LOS | Cost | Thời Gian | ArmorClass |
|---|---|---|---|---|---|---|---|---|---|
| Villager | 25 | 3 | 0 | 3.5 | 0.5 (melee) | 4 | 50F | 25s | Infantry |

**Villager:** Đơn vị nền tảng của game. Thu thập mọi loại tài nguyên, xây và sửa công trình. Cực kỳ yếu về chiến đấu — phải bảo vệ bằng mọi giá. *Scout Cavalry đột kích Villager là mối đe dọa lớn nhất early game.*

Cột ArmorClass là lớp giáp của chính unit đó, dùng khi unit khác có bonus damage vào lớp này. Giá trị hợp lệ: Infantry, Cavalry, Siege, Building. Warship có trong enum nhưng không có unit ở v1. Xạ thủ đi bộ là Infantry. Xạ kỵ là Cavalry. Ram và Trebuchet là Siege. Khoảng cách thu thập và xây đo tới cạnh footprint, cộng thêm 2 wu, không đo tới tâm công trình.

---

### 5.2 Thời Đồng — Bộ Binh (Bronze Age Infantry)

| Unit | HP | Damage | Armor | Speed | Range | LOS | Cost | Train | ArmorClass | Mạnh | Yếu |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Militiaman | 40 | 4 | 0 | 4.0 | 0.5 | 4 | 60F | 21s | Infantry | Buildings | Cavalry |
| Spearman | 45 | 3 (+12 vs Cavalry) | 0 | 4.0 | 0.5 | 4 | 35F 25W | 22s | Infantry | Cavalry, Siege | Archer |

**Militiaman:** Unit quân sự đầu tiên. Rẻ, train nhanh. Dùng để rush sớm hoặc phòng thủ khi khẩn cấp. Nâng lên Man-at-Arms ở Phong Kiến.

**Spearman:** Counter cavalry cực mạnh (+12 damage). Rẻ, dễ spam. Yếu trước Archer. *Bộ ba cơ bản: Infantry → Cavalry → Archer → Infantry (Rock-Paper-Scissors).*

---

### 5.3 Thời Đồng — Xạ Thủ (Bronze Age Ranged)

| Unit | HP | Damage | Armor | Speed | Range | LOS | Cost | Train | ArmorClass | Mạnh | Yếu |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Archer | 30 | 4 | 0 | 4.5 | 6.0 wu | 7 | 25W 45G | 35s | Infantry | Infantry, Siege | Cavalry, Infantry (closed) |

**Archer:** Tấn công từ xa, LOS cao. Cần Gold — không thể spam nhiều. Yếu khi bị Cavalry đánh cận chiến vì không kịp kite. *Elevation bonus +25%/+50% khiến Archer trên đồi cực kỳ nguy hiểm.*

---

### 5.4 Phong Kiến (Feudal Age)

| Unit | HP | Damage | Armor | Speed | Range | LOS | Cost | Train | ArmorClass | Mạnh | Yếu |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Man-at-Arms | 60 | 7 | 2 | 4.0 | 0.5 | 4 | 60F 20G | 21s | Infantry | Infantry, Siege | Cavalry |
| Scout Cavalry | 45 | 3 | 0 | 7.5 | 0.5 | 6 | 80F | 30s | Cavalry | Villager, ranged | Spearman |
| Crossbowman | 35 | 5 | 0 | 4.5 | 7.0 wu | 7 | 25W 45G | 27s | Infantry | Infantry, Siege | Cavalry |

**Man-at-Arms:** Upgrade từ Militiaman. Bền hơn và có armor — sống sót qua đợt Archer tốt hơn.

**Scout Cavalry:** Unit fast nhất. Dùng để scout đầu game (LOS cao), raid Villager, kite Archer. *Yếu nhất trước Spearman — đừng đưa Scout vào nhóm Spearman.*

**Crossbowman:** Upgrade từ Archer, train nhanh hơn, range xa hơn.

---

### 5.5 Lâu Đài (Castle Age)

| Unit | HP | Damage | Armor | Speed | Range | LOS | Cost | Train | ArmorClass | Mạnh | Yếu |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Knight | 100 | 10 | 3 | 6.0 | 0.5 | 5 | 60F 75G | 30s | Cavalry | Infantry, Archer | Spearman, Pikeman |
| Long Swordsman | 70 | 9 | 2 | 4.0 | 0.5 | 4 | 60F 20G | 21s | Infantry | Infantry, Siege | Cavalry |
| Heavy Cav Archer | 50 | 6 | 1 | 6.5 | 6.5 wu | 7 | 70F 80G | 27s | Cavalry | Infantry | Spearman |
| Battering Ram | 175 | 40 vs Building | 7 | 3.0 | 0.5 | 4 | 160W | 36s | Siege | Buildings | Ranged units |

**Knight:** Unit mạnh nhất mid-game. 100HP + 3 armor + 6.0 wu/s — rất khó tiêu diệt nếu không có Spearman/Pikeman. *Gold intensive — counter bằng cách đánh kiệt gold của đối thủ.*

**Battering Ram:** Phá công trình cực mạnh (40 damage/hit vs buildings). Yếu trước ranged units — cần infantry bảo vệ khi push.

---

### 5.6 Đế Chế (Imperial Age)

| Unit | HP | Damage | Armor | Speed | Range | LOS | Cost | Train | ArmorClass | Mạnh | Yếu |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Champion | 80 | 13 | 3 | 4.0 | 0.5 | 4 | 60F 20G | 21s | Infantry | Infantry, Siege | Cavalry |
| Paladin | 120 | 14 | 5 | 6.5 | 0.5 | 5 | 60F 95G | 30s | Cavalry | Infantry, Archer | Spearman |
| Trebuchet | 150 | 200 vs Building | 2 | 2.0 | 20.0 wu | 12 | 200W 200G | 50s | Siege | Buildings (from far) | Any unit closing in |

**Trebuchet:** Kết thúc game. Range 20wu — tấn công building mà unit đối thủ không thể chạm tới nếu được bảo vệ tốt. Cực kỳ chậm — phải deploy trước khi bắn. *Trebuchet không bảo vệ mình được — cần wall of Knights/infantry xung quanh.*

---

## 6. Công Trình (Building Stats)

| Building | HP | Armor | Cost | Build Time | Size | Age | Chức Năng | Pop Cap |
|---|---|---|---|---|---|---|---|---|
| Town Center | 2400 | 3 | 200W 150S | 150s | 8×8 wu | Thời Đồng | Train Villager, drop-off all | +10 |
| House | 550 | 0 | 25W | 20s | 4×4 wu | Thời Đồng | Pop cap chỉ | +5 |
| Mill | 600 | 0 | 100W | 35s | 4×4 wu | Thời Đồng | Food drop-off, Farm research | 0 |
| Lumber Camp | 600 | 0 | 100W | 35s | 4×4 wu | Thời Đồng | Wood drop-off, Wood research | 0 |
| Mining Camp | 600 | 0 | 100W | 35s | 4×4 wu | Thời Đồng | Gold/Stone drop-off | 0 |
| Barracks | 1200 | 0 | 175W | 50s | 6×6 wu | Thời Đồng | Train infantry | 0 |
| Archery Range | 1200 | 0 | 175W | 50s | 6×6 wu | Phong Kiến | Train archers | 0 |
| Stable | 1200 | 0 | 175W | 50s | 6×6 wu | Phong Kiến | Train cavalry | 0 |
| Blacksmith | 1500 | 0 | 150W | 40s | 6×6 wu | Phong Kiến | Unit upgrades | 0 |
| Watch Tower | 500 | 3 | 125S | 80s | 2×2 wu | Phong Kiến | Defense (25 damage, range 8) | 0 |
| Castle | 4800 | 6 | 650S | 200s | 10×10 wu | Lâu Đài | Train special units, defense | +20 |
| Monastery | 900 | 0 | 175W | 40s | 6×6 wu | Lâu Đài | Relic collection (Relic win) | 0 |
| University | 1200 | 0 | 200W | 40s | 6×6 wu | Lâu Đài | Advanced research | 0 |
| Siege Workshop | 1200 | 0 | 200W | 40s | 6×6 wu | Lâu Đài | Train siege units | 0 |
| Market | 1200 | 0 | 150W | 45s | 6×6 wu | Phong Kiến | Trading | 0 |

**Design Notes về Buildings:**
- Town Center là trái tim của base — mất TC mà không còn Villager = thua
- House phải xây trước khi block pop — penalty lớn nếu quên
- Castle (650 Stone) là investment lớn — chỉ xây khi cần đặt forward base hoặc win condition Wonder
- Watch Tower là phòng thủ rẻ nhất — stack 3–4 cái ở chokepoint rất hiệu quả

---

## 7. Cây Công Nghệ (Tech Tree)

### 7.1 Economic Techs

| Research | Building | Age | Cost | Time | Effect |
|---|---|---|---|---|---|
| Crop Rotation | Mill | Thời Đồng | 150F 100W | 25s | Farm thu hoạch +10% |
| Heavy Plow | Mill | Phong Kiến | 125F 75W | 40s | Farm thu hoạch +15% |
| Lumber Camp Upgrade | Lumber Camp | Phong Kiến | 100F 75G | 35s | Wood gathering +15% |
| Mining Camp Upgrade | Mining Camp | Phong Kiến | 100F 75G | 35s | Gold/Stone gathering +15% |
| Gold Mining | Mining Camp | Thời Đồng | 100F | 30s | Gold gathering +10% |
| Wheelbarrow | Town Center | Phong Kiến | 175F 50W | 75s | Villager move speed +10%, carry +25% |
| Hand Cart | Town Center | Lâu Đài | 300F 200W | 55s | Villager move speed +15%, carry +50% |

### 7.2 Military Techs

| Research | Building | Age | Cost | Time | Effect |
|---|---|---|---|---|---|
| Man-at-Arms | Barracks | Phong Kiến | 100F 40G | 40s | Upgrade Militiaman → Man-at-Arms |
| Long Swordsman | Barracks | Lâu Đài | 150F 50G | 45s | Upgrade Man-at-Arms → Long Swordsman |
| Champion | Barracks | Đế Chế | 200F 100G | 45s | Upgrade Long Swordsman → Champion |
| Fletching | Blacksmith | Phong Kiến | 100F 75G | 30s | Archer attack +1, range +1 |
| Bodkin Arrow | Blacksmith | Lâu Đài | 150F 100G | 35s | Archer attack +1, range +1 |
| Scale Mail Armor | Blacksmith | Phong Kiến | 100F | 40s | Infantry armor +1 |
| Chain Mail Armor | Blacksmith | Lâu Đài | 200F 100G | 55s | Infantry armor +1 |
| Light Cavalry | Stable | Phong Kiến | 150F | 45s | Scout Cavalry upgrade, HP+10, speed+0.5 |
| Knight upgrade | Stable | Lâu Đài | 300F 100G | 40s | Knight HP+10, attack+1 |
| Paladin | Stable | Đế Chế | 250F 200G | 50s | Knight → Paladin |

### 7.3 Defensive Techs

| Research | Building | Age | Cost | Time | Effect |
|---|---|---|---|---|---|
| Tower Shield | Blacksmith | Lâu Đài | 150F 150G | 50s | Infantry armor +1 vs ranged |
| Fortified Wall | University | Đế Chế | 150S | 25s | Watch Tower HP ×2 |
| Siege Engineers | University | Lâu Đài | 400F 250G | 45s | Trebuchet/Ram attack +20%, speed +1 |

---

## 8. Nền Văn Minh (Civilizations)

### 8.1 Việt Nam 🇻🇳

**Lore:** Đất nước của đồng bằng màu mỡ và những người nông dân kiên cường, nền văn minh Việt Nam phát triển mạnh nhờ kinh tế nông nghiệp vượt trội và tinh thần đoàn kết cộng đồng.

**Bonuses:**
- Villager tốc độ thu thập tài nguyên +15%
- Villager HP +10 (35 thay vì 25)
- Farm chi phí giảm 30% (25W thay vì 35W)
- Town Center nâng Age không tốn Gold. Phần Gold trong chi phí nâng Age bằng 0. Food và điều kiện công trình giữ nguyên.

**Playstyle:** Fast-boom economy. Xây nhiều Villager cực nhanh, tích lũy tài nguyên để nâng Age sớm và train quân chất lượng cao. Yếu về military đặc trưng — cần bù bằng số lượng quân.

**Chiến thuật gợi ý:** Build order 20+Villager → Age up sớm → spam military → siege với tài nguyên dư thừa.

---

### 8.2 Mông Cổ 🇲🇳

**Lore:** Từ những thảo nguyên bát ngát, kỵ binh Mông Cổ tràn qua mọi biên giới với tốc độ không gì sánh kịp. Chiến thuật hit-and-run và tinh thần chiến binh làm rung chuyển mọi đế chế.

**Bonuses:**
- Cavalry tốc độ di chuyển +10%
- Cavalry Archer attack +1
- Scout Cavalry LOS +2 (8 wu, tốt nhất cho early scouting)
- Siege Workshop units train nhanh hơn 20%

**Playstyle:** Aggressive mobile warfare. Raid Villager liên tục, không cho đối thủ farm yên tĩnh. Scout tốt nhất game — biết map từ phút 2.

**Chiến thuật gợi ý:** Early Scout raids → Cavalry harassment → Heavy Cav Archer spam → Trebuchet finish.

---

### 8.3 Byzantine 🏛️

**Lore:** Đế chế La Mã Đông phương — kiên nhẫn, phòng thủ, và nghiền nát kẻ địch bằng sức mạnh lâu dài. Castle và tường thành của Byzantine là bất khả xâm phạm với tường đá bền vững.

**Bonuses:**
- Building HP +10%
- Unit gold cost giảm 15%
- Watch Tower và Castle attack +2
- Monk HP +5: ngoài v1, chưa có Monk, bonus không có hiệu lực

**Playstyle:** Turtle and boom. Xây Watch Tower ở chokepoint, tích lũy kinh tế sau tường thành, sau đó push bằng quân chất lượng cao với discount gold.

**Chiến thuật gợi ý:** Forward tower spam → Castle drop → nắm giữ chokepoint → Imperial push.

---

### 8.4 Nhật Bản ⛩️

**Lore:** Bushido spirit — kỷ luật, tốc độ và chính xác. Samurai Nhật Bản là đỉnh cao của bộ binh, kết hợp với nghệ thuật chiến tranh tinh tế từ thiền môn.

**Bonuses:**
- Infantry attack speed +20% (tấn công nhanh hơn — Cooldown thấp hơn 20%)
- Monastery research cost giảm 50%
- Blacksmith research giảm 30%
- Fishing ship gather +20%: ngoài v1, chưa có naval, bonus không có hiệu lực
- Monastery research −50% chỉ có hiệu lực khi Monastery có research. v1 chưa có research ở đó.

**Playstyle:** Infantry rush + tech advantage. Man-at-Arms train sớm và tấn công nhanh hơn bất kỳ civ nào. Blacksmith cheap → upgrade quân nhanh hơn, đạt power spike trước đối thủ.

**Chiến thuật gợi ý:** Fast Man-at-Arms rush → Blacksmith upgrade chain → Lâu Đài Long Swordsman push.

---

## 9. Thiết Kế Bản Đồ (Map Design)

### 9.1 Kích Thước

| Size | Kích Thước | Chế Độ | Cảm Giác |
|---|---|---|---|
| Nhỏ | 512×512 wu | 1v1 | Gặp nhau sớm, ít tài nguyên, aggressive |
| Vừa | 1024×1024 wu | 1v1, 2v2 | Cân bằng tốt nhất — khuyến nghị |
| Lớn | 1536×1536 wu | 2v2, 3v3 | Boom economy viable, late game epic |
| Khổng Lồ | 2048×2048 wu | Team game | Tài nguyên dồi dào, ít đụng độ sớm |
| Rộng | 2560×2560 wu | Team game | Mở rộng mid-game, ít áp lực sớm hơn |
| Rất Rộng | 3072×3072 wu | Team game lớn | Boom dài, nhiều mặt trận |
| Cực Đại | 4096×4096 wu | Team game lớn | Địa bàn cực rộng, gặp muộn |

### 9.2 Starting Conditions
- **Mỗi Player:** 3 Villager, 1 Town Center, 200 Food, 200 Wood, 100 Gold, 0 Stone
- **Town Center vị trí:** Góc map hoặc gần rìa, cách nhau ít nhất 300wu
- **Resource gần TC (Arabia-lite):** 6 berry (125 food/bụi), 3 woodline (~26 cây × 125 wood), 3 cụm vàng (5600 + 3200 + 3200), 2 cụm đá (1750 + 1400). Mặt trước TC thoáng về giữa map; rừng lệch mép/hông.
- **Hunt/sheep/scout lúc mở ván:** scout + herdable/hunt là phase sau; v1 berry đủ early food tĩnh.

### 9.3 Resource Placement Rules
- Mỗi player có fair share (symmetrical hoặc pseudo-symmetrical)
- Gold: 3 cụm/player (1 main gần + 2 side/far); mid map thêm cụm tranh chấp
- Stone: 2 cụm/player + mid tranh chấp
- Rừng: 3 woodline/player + vành đai; không block hành lang giữa
- Trần node: `clamp(200 + 120×players + size/8, 400, 2000)`
- Đồi/Thung lũng: tạo chokepoints chiến thuật (Terrain3D — sau phase flat)

### 9.4 Terrain Tactics

| Terrain | Tác Động Chiến Thuật |
|---|---|
| Đồi cao | Elevation bonus +25/+50% damage cho unit đứng trên; tầm nhìn xa hơn |
| Rừng | Chặn pathfinding, tạo corridor; LOS bị chặn |
| Nước | Chặn unit bộ binh; potential chokepoint bridges |
| Đồng bằng | Standard combat ground; không có advantage |
| Đầm lầy | Chậm unit 30% (movement penalty) |

---

## 10. Điều Kiện Thắng Thua

### 10.1 Annihilation (Default)

**Điều kiện thắng:** Phá hủy tất cả Town Center VÀ Villager của đối thủ.
**Lose condition:** Mất hết Town Center + Villager → thua ngay lập tức.

**Edge cases quan trọng:**
- Chỉ cần Villager còn sống thì chưa thua (có thể rebuild)
- Town Center mới có thể xây ở đất trống nếu còn Villager
- Allied players: mỗi người tự thua độc lập; team thua khi tất cả thành viên đều thua

### 10.2 Wonder Race

**Điều kiện:** Xây Wonder (8000W 8000S 5000G, 300s build time) và giữ nguyên vẹn **10 phút**.
**Timer:** Hiển thị trên HUD cho tất cả player.
**Counter-play:** Destroy Wonder trước khi timer hết — đây là kịch tính nhất của mode này.
**Chiến thuật:** Wonder cần castle defense + tường thành + patrol xung quanh.

### 10.3 Relics

**Điều kiện:** Kiểm soát đủ số Relic (mặc định 5 trong 9 available) trong **10 phút**.
**Cơ chế:** Relic là item có trên map (giống resource node). Monk hoặc Villager có thể "collect" Relic → mang về Monastery → Relic count +1.
**Timer:** Chỉ đếm khi đang giữ đủ số Relic, reset nếu mất bớt.

---

## 11. Triết Lý Cân Bằng (Balance Philosophy)

### 11.1 Counter System (Rock-Paper-Scissors)

```
Spearman/Pikeman → (strong vs) Knight/Cavalry
Knight/Cavalry    → (strong vs) Archer/Ranged
Archer/Ranged     → (strong vs) Spearman/Infantry
Siege             → (strong vs) Buildings
Siege             ← (weak vs) Cavalry/Infantry closing in
```

**Bonus damage làm rõ counter:**
- Spearman: +12 vs Cavalry
- Infantry: +2 vs Siege
- Scout: +2 vs Villager (cho phép early harassment)

### 11.2 Economy vs Military Balance

**Nguyên tắc:** 1 Knight ≈ giá trị của 2.5 Spearmen về Gold cost, nhưng bị hard-counter bởi Spearman.
**Anti-snowball:** Mất quân đắt không nên kết thúc game ngay; người bị tấn công có thể turtle và recover.
**Resource attrition:** Đánh kiệt Gold của đối thủ là win condition gián tiếp — sau đó chỉ có Infantry vs Infantry.

### 11.3 Strategy Archetypes

| Chiến Lược | Timing | Đặc Điểm |
|---|---|---|
| Early Rush | Phút 5–8 | Militiaman/Scout attack trước khi đối thủ có phòng thủ |
| Feudal Rush | Phút 10–13 | Man-at-Arms hoặc Archer rush sau nâng Age |
| Fast Castle | Phút 15–18 | Skip military, nâng Age nhanh để Knight |
| Boom | Phút 20+ | Economy focus, trade advantage, Imperial domination |
| Tower Rush | Any time | Forward towers ngay trong base đối thủ |

### 11.4 Power Spikes theo Civilization

- **Việt Nam:** Mạnh nhất giai đoạn boom → Late game
- **Mông Cổ:** Mạnh nhất Early-Mid (Scout + Cav Archer)
- **Byzantine:** Tương đối đều, mạnh Late game khi có nhiều Tower + discount Gold
- **Nhật Bản:** Power spike ở Phong Kiến (Man-at-Arms nhanh) và Lâu Đài (upgrade chain hoàn thành)

---

## 12. Âm Thanh & Cảm Giác

**Game pace:** Nhanh hơn AOE2 khoảng 15% — mỗi ván trung bình 35–45 phút thay vì 50–60 phút của AOE2.

**Combat feel:** Sát thương nhanh và rõ ràng — unit chết trong 3–5 giây giao tranh, không kéo dài. Cảm giác impactful mỗi đòn.

**Sound keywords:** `Grounded • Impactful • Epic but not overwhelming • Medieval authenticity`

**Music direction:**
- Economy phase: Ambient, nhẹ nhàng, Celtic/Asian medieval instruments
- Early combat: Tempo tăng, trống và strings
- Castle Age battle: Full orchestral, epic scale
- Imperial final push: Climactic, intense, memorable

**Unit voice lines:** Simple acknowledgment tones (không cần full VO), với accent phù hợp civilization. Villager: "Vâng!", Knight: "Tuân lệnh!", Trebuchet operator: "Nạp đạn!".

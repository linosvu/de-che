# Balance Spreadsheet
*RTS 3D — Dành cho Balance Designer*

> **Phiên bản:** 0.2 — Draft
> Errata 0.2: công thức damage có sàn 1, nên không có TTK vô cực. Spearman đánh Knight là 9 đòn / 18 giây (net 12), không phải 7 đòn / 14 giây. Các ô từng ghi ∞ và hàng counter của Spearman đã tính lại. Các ô khác giữ nguyên và vẫn cần playtest.
> **Dành cho:** Balance Designer
> **Ngôn ngữ tài liệu:** Tiếng Việt hoàn toàn
> **Tham chiếu:** `game-design-document.md` cho lore & thiết kế tổng thể

---

## Mục Lục

1. [Công Thức Tính Toán](#1-công-thức-tính-toán)
2. [Bảng Stats Cơ Bản](#2-bảng-stats-cơ-bản)
3. [DPS Calculations](#3-dps-calculations)
4. [EHP & TTK Calculations](#4-ehp-calculations-hits-to-kill--ttk)
5. [Cost Efficiency Analysis](#5-cost-efficiency-analysis)
6. [Counter Matchup Matrix](#6-counter-matchup-matrix)
7. [Building Stats & Durability](#7-building-stats--durability)
8. [Resource Economy Simulation](#8-resource-economy-simulation)
9. [Civilization Bonus Impact Analysis](#9-civilization-bonus-impact-analysis)
10. [Balance Issues & Tuning Notes](#10-balance-issues--tuning-notes)
11. [Scenario Testing Checklist](#11-scenario-testing-checklist)
12. [Glossary](#12-glossary-thuật-ngữ-balance)

---

## 1. Công Thức Tính Toán

### 1.1 DPS (Damage Per Second)
```
DPS = Damage / Cooldown
```

### 1.2 EHP (Effective HP — máu thực sự chịu đựng được)
EHP là lượng raw damage cần thiết để giết unit, tính đến armor:
```
EHP vs unit_type = HP / max(1, (1 - Armor/(Damage+Armor)))
```
*Lưu ý: Do hệ thống dùng flat armor reduction (không phải %), EHP tính theo damage của attacker cụ thể:*
```
EHP (vs attacker X) = HP × (Damage_X / max(1, Damage_X - Armor))
```

### 1.3 Time to Kill (TTK)
```
TTK = HP / max(1, DPS - Armor×(1/Cooldown))
  = EHP / DPS_gross
```
*Đơn giản hơn: TTK = số đòn cần thiết × Cooldown*
```
Hits to kill = ceil(HP / max(1, Damage - Armor))
TTK = Hits_to_kill × Cooldown
```

### 1.4 Gold Efficiency
```
Gold_Efficiency = DPS / Gold_cost  (DPS per gold spent)
HP_Efficiency   = HP  / Total_cost (HP per total resource)
```

### 1.5 Cost (đơn vị quy đổi)
Quy đổi mọi resource thành "equivalent gold" để so sánh:
```
Total_cost_equiv = Food×1.0 + Wood×0.8 + Gold×1.5 + Stone×0.5
```
*(Gold quý nhất, Wood ít quý nhất)*

---

## 2. Bảng Stats Cơ Bản

| Unit | HP | Damage | Armor | Cooldown(s) | Speed(wu/s) | Food | Wood | Gold | Train(s) |
|---|---|---|---|---|---|---|---|---|---|
| Villager | 25 | 3 | 0 | 2.0 | 3.5 | 50 | 0 | 0 | 25 |
| Militiaman | 40 | 4 | 0 | 2.0 | 4.0 | 60 | 0 | 0 | 21 |
| Spearman | 45 | 3 | 0 | 2.0 | 4.0 | 35 | 25 | 0 | 22 |
| Archer | 30 | 4 | 0 | 2.5 | 4.5 | 0 | 25 | 45 | 35 |
| Man-at-Arms | 60 | 7 | 2 | 2.0 | 4.0 | 60 | 0 | 20 | 21 |
| Scout Cavalry | 45 | 3 | 0 | 2.0 | 7.5 | 80 | 0 | 0 | 30 |
| Crossbowman | 35 | 5 | 0 | 2.0 | 4.5 | 0 | 25 | 45 | 27 |
| Knight | 100 | 10 | 3 | 2.0 | 6.0 | 60 | 0 | 75 | 30 |
| Long Swordsman | 70 | 9 | 2 | 2.0 | 4.0 | 60 | 0 | 20 | 21 |
| Heavy Cav Archer | 50 | 6 | 1 | 2.0 | 6.5 | 70 | 0 | 80 | 27 |
| Battering Ram | 175 | 40 | 7 | 3.0 | 3.0 | 0 | 160 | 0 | 36 |
| Champion | 80 | 13 | 3 | 2.0 | 4.0 | 60 | 0 | 20 | 21 |
| Paladin | 120 | 14 | 5 | 2.0 | 6.5 | 60 | 0 | 95 | 30 |
| Trebuchet | 150 | 200 | 2 | 8.0 | 2.0 | 0 | 200 | 200 | 50 |

---

## 3. DPS Calculations

| Unit | Damage | Cooldown | DPS (gross) | Ghi Chú |
|---|---|---|---|---|
| Villager | 3 | 2.0 | **1.50** | Không chiến đấu thực sự |
| Militiaman | 4 | 2.0 | **2.00** | |
| Spearman | 3 | 2.0 | **1.50** | +12 bonus vs Cavalry |
| Archer | 4 | 2.5 | **1.60** | Range 6wu |
| Man-at-Arms | 7 | 2.0 | **3.50** | |
| Scout Cavalry | 3 | 2.0 | **1.50** | Bù bằng speed và mobility |
| Crossbowman | 5 | 2.0 | **2.50** | Range 7wu |
| Knight | 10 | 2.0 | **5.00** | |
| Long Swordsman | 9 | 2.0 | **4.50** | |
| Heavy Cav Archer | 6 | 2.0 | **3.00** | Range 6.5wu + mobility |
| Battering Ram | 40 | 3.0 | **13.33** | Chỉ vs Buildings |
| Champion | 13 | 2.0 | **6.50** | |
| Paladin | 14 | 2.0 | **7.00** | |
| Trebuchet | 200 | 8.0 | **25.00** | Chỉ vs Buildings, deploy required |

---

## 4. EHP Calculations (Hits to Kill & TTK)

Tính theo **Spearman attacking Militiaman** và các matchup quan trọng:

### 4.1 EHP vs Different Attackers

| Defender | HP | Armor | vs Militiaman(4) | vs Archer(4) | vs Man-at-Arms(7) | vs Knight(10) |
|---|---|---|---|---|---|---|
| Villager | 25 | 0 | **25** EHP | **25** EHP | **25** EHP | **25** EHP |
| Militiaman | 40 | 0 | **40** | **40** | **40** | **40** |
| Spearman | 45 | 0 | **45** | **45** | **45** | **45** |
| Archer | 30 | 0 | **30** | **30** | **30** | **30** |
| Man-at-Arms | 60 | 2 | **80** (+33%) | **80** (+33%) | **60** (armor negated) | **60** |
| Scout | 45 | 0 | **45** | **45** | **45** | **45** |
| Crossbowman | 35 | 0 | **35** | **35** | **35** | **35** |
| Knight | 100 | 3 | **400** (+300%) | **400** | **140** (+40%) | **100** |
| Long Swordsman | 70 | 2 | **140** | **140** | **70** | **70** |
| Champion | 80 | 3 | **320** | **320** | **112** | **80** |
| Paladin | 120 | 5 | **480** | **480** | **420** | **240** |

*EHP = HP × Damage / max(1, Damage - Armor)*

### 4.2 Hits to Kill & TTK (các matchup quan trọng)

**Format: Hits | TTK (giây)**

| Attacker → | vs Militiaman | vs Spearman | vs Archer | vs Man-at-Arms | vs Knight |
|---|---|---|---|---|---|
| **Militiaman** (4 dmg, 2.0s) | 10h/20s | 12h/24s | 8h/16s | 20h/40s | 100h/200s |
| **Spearman** (3 dmg, 2.0s) | 14h/28s | 15h/30s | 10h/20s | 30h/60s | 100h/200s (*+12 vs cav*) |
| **Archer** (4 dmg, 2.5s) | 10h/25s | 12h/30s | 8h/20s | 20h/50s | 100h/250s |
| **Man-at-Arms** (7 dmg, 2.0s) | 6h/12s | 7h/14s | 5h/10s | 12h/24s | 34h/68s |
| **Knight** (10 dmg, 2.0s) | 4h/8s | 5h/10s | 3h/6s | 7h/14s | 20h/40s |
| **Spearman** (15 dmg vs cav, 2.0s) | — | — | — | — | **9h/18s** ← Counter |

**Kết luận từ bảng này:**
- Spearman đánh Knight: net = (3 + 12) − 3 = 12. ceil(100 / 12) = 9 đòn × 2.0s = **18 giây**.
- Knight vs Spearman: TTK = 10s (10-0=10 dmg, 5 hits × 2.0s) → Knight vẫn nhanh hơn vs Spearman nếu 1v1 nhưng Spearman rẻ hơn: 60F+75G = 135 equiv vs 60F = 60 food

---

## 5. Cost Efficiency Analysis

### 5.1 Cost Equivalent (tổng cost quy về 1 đơn vị)

Dùng quy đổi: Food×1.0 + Wood×0.8 + Gold×1.5 + Stone×0.5

| Unit | Food | Wood | Gold | Total Equiv | DPS | DPS/Equiv | HP | HP/Equiv |
|---|---|---|---|---|---|---|---|---|
| Militiaman | 60 | 0 | 0 | **60** | 2.00 | **0.033** | 40 | **0.667** |
| Spearman | 35 | 25 | 0 | **55** | 1.50 | **0.027** | 45 | **0.818** |
| Archer | 0 | 25 | 45 | **87.5** | 1.60 | **0.018** | 30 | **0.343** |
| Man-at-Arms | 60 | 0 | 20 | **90** | 3.50 | **0.039** | 60 | **0.667** |
| Scout Cavalry | 80 | 0 | 0 | **80** | 1.50 | **0.019** | 45 | **0.563** |
| Crossbowman | 0 | 25 | 45 | **87.5** | 2.50 | **0.029** | 35 | **0.400** |
| Knight | 60 | 0 | 75 | **172.5** | 5.00 | **0.029** | 100 | **0.580** |
| Long Swordsman | 60 | 0 | 20 | **90** | 4.50 | **0.050** | 70 | **0.778** |
| Heavy Cav Archer | 70 | 0 | 80 | **190** | 3.00 | **0.016** | 50 | **0.263** |
| Champion | 60 | 0 | 20 | **90** | 6.50 | **0.072** | 80 | **0.889** |
| Paladin | 60 | 0 | 95 | **202.5** | 7.00 | **0.035** | 120 | **0.593** |

### 5.2 Phân Tích Hiệu Quả

**DPS/Cost ranking (cao = hiệu quả):**
1. Champion: 0.072 — highest DPS per cost (nhưng cần Imperial)
2. Long Swordsman: 0.050 — rất hiệu quả cho Castle Age
3. Man-at-Arms: 0.039 — good value Feudal
4. Militiaman: 0.033 — decent for Bronze Age rush
5. Knight: 0.029 — moderate DPS efficiency nhưng có armor + speed
6. Crossbowman: 0.029 — tốt vì range
7. Spearman: 0.027 — low DPS nhưng counter bonus bù đắp
8. Scout: 0.019 — DPS thấp nhưng mobility value
9. Archer: 0.018 — range value bù đắp DPS thấp
10. Heavy Cav Archer: 0.016 — expensive, mobility+range là value

**HP/Cost ranking:**
1. Champion: 0.889 — best HP/cost among late game
2. Spearman: 0.818 — tankiest per cost (anti-cav bonus value)
3. Long Swordsman: 0.778 — very tanky per gold
4. Militiaman: 0.667 — solid tank value early

**Balance Observations:**
- Long Swordsman là unit **best value** Castle Age — cần confirm không quá mạnh
- Heavy Cavalry Archer **kém hiệu quả** về cost — bù bằng mobility và range
- Scout Cavalry có DPS/cost thấp nhưng **speed value** và raid potential không tính được bằng số

---

## 6. Counter Matchup Matrix

### 6.1 TTK Matrix (giây — attacker kills defender 1v1)

| | Villager | Militiaman | Spearman | Archer | Man-at-Arms | Scout | Crossbow | Knight | Long Sword | HCA | Champion | Paladin |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| **Militiaman** | 17s | 20s | 30s | 19s | 40s | 30s | 18s | 200s | 70s | 50s | 160s | 240s |
| **Spearman** | 17s | 30s | 30s | 20s | 60s | **6s** | 24s | **18s** | 140s | **8s** | 160s | **24s** |
| **Archer** | 19s | 25s | 38s | 19s | 50s | 38s | 22s | 250s | 88s | 63s | 200s | 300s |
| **Man-at-Arms** | 7s | 12s | 14s | 10s | 24s | 13s | 10s | 68s | 28s | 22s | 56s | 120s |
| **Knight** | 5s | 8s | 10s | 6s | 14s | 9s | 7s | 40s | 20s | 14s | 28s | 48s |
| **Champion** | 4s | 6s | 7s | 5s | 9s | 7s | 5s | 20s | 14s | 10s | 18s | 26s |
| **Paladin** | 4s | 6s | 8s | 5s | 10s | 7s | 5s | 17s | 12s | 9s | 15s | 21s |

*Không có ô vô cực: sát thương thực luôn ≥ 1. Paladin nhận 1 damage/đòn từ unit có damage ≤ 5 và không có bonus.*
*Bold = counter matchup rõ ràng (TTK thấp bất thường)*

---

## 7. Building Stats & Durability

| Building | HP | Armor | vs Ram (40-7=33) | vs Trebuchet (200-2=198) | Time for Ram to destroy |
|---|---|---|---|---|---|
| House | 550 | 0 | 17 hits / 51s | 3 hits / 24s | ~50s |
| Barracks | 1200 | 0 | 37 hits / 111s | 6 hits / 48s | ~1m50s |
| Watch Tower | 500 | 3 | 14 hits / 42s | 3 hits / 24s | ~42s |
| Town Center | 2400 | 3 | 73 hits / 219s | 13 hits / 104s | ~3m40s |
| Castle | 4800 | 6 | 141 hits / 423s | 25 hits / 200s | ~7m |

**Design Notes:**
- Town Center cần ~3m40s cho 1 Ram để phá với không có unit defend — đủ thời gian để react
- Watch Tower chết nhanh trước Trebuchet (24s) — không phải hard counter
- Castle cần 7 phút cho Ram — là defensive building đúng nghĩa

---

## 8. Resource Economy Simulation

### 8.1 Income Per Villager Per Minute

| Resource | Rate/s | Rate/min | Notes |
|---|---|---|---|
| Farm | 0.5 | 30 Food/min | Cần xây Farm 35W |
| Berry Bush | 0.7 | 42 Food/min | Cạn kiệt nhanh |
| Deer/Boar | 1.0 | 60 Food/min | Cần hunting + drop-off |
| Wood | 0.7 | 42 Wood/min | Vô hạn |
| Gold | 0.65 | 39 Gold/min | Cạn kiệt, cần mine |
| Stone | 0.5 | 30 Stone/min | Cạn kiệt |

### 8.2 Break-Even Analysis

**Militiaman (60F, 21s train) vs Villager income:**

1 Villager farm = 30 Food/min
Thời gian để farm đủ 1 Militiaman = 60F / 0.5 F/s = **120 giây = 2 phút**

Nếu 5 Villager farm: 150F/min → 60F mất **24 giây** food income để train 1 Militiaman

**Knight (60F + 75G, 30s train) opportunity cost:**

Food: 60F = 2 phút farm của 1 Villager
Gold: 75G = ~115 giây mining của 1 Villager
Total time cost: ~3.5 phút Villager time

**Ý nghĩa:** Mỗi Knight = 3.5 phút economy investment — phải dùng hiệu quả

### 8.3 Population Cap Milestones

| Pop Cap | Houses cần (ngoài TC) | Wood cost | Ghi Chú |
|---|---|---|---|
| 20 | 2 houses | 50W | Starting: TC=10 + 2 houses |
| 40 | 6 houses | 150W | Early military |
| 75 | 13 houses | 325W | Phong Kiến mid |
| 100 | 18 houses | 450W | Lâu Đài comfortable |
| 120 | 22 houses | 550W | Good army size |
| 150 | 28 houses | 700W | Late game |
| 200 (cap) | 38 houses | 950W | Max pop requires ~1000W for houses alone |

**Balance Note:** Reaching max 200 pop costs ~950W in houses — significant wood investment

---

## 9. Civilization Bonus Impact Analysis

### 9.1 Việt Nam (+15% gather rate, +10 Villager HP, -30% Farm cost, free TC upgrades)

**Gather rate impact:**
- Farm rate: 0.5 × 1.15 = **0.575 F/s** (+0.075 F/s per Villager)
- With 10 Villagers farming: +0.75 F/s extra = **+45 Food/min bonus**
- Over a 40-minute game: ~1,800 extra Food equivalent
- Translates to: ~30 extra Militiamen OR ~13 extra Knights over game duration

**Farm cost:** 35W → 25W saves **10W per Farm**
With 10 farms: saves 100W = ~2.4 extra Houses

**Balance verdict:** Strong late-game boom civ. Early advantage modest (+15% income); biggest edge is sustained economy over long games.

### 9.2 Mông Cổ (+10% cavalry speed, +1 Cavalry Archer attack, Scout LOS +2, Siege 20% faster train)

**Cavalry speed impact:**
- Scout: 7.5 × 1.1 = **8.25 wu/s** (fastest unit in game)
- Knight: 6.0 × 1.1 = **6.6 wu/s**
- Kite distance per second vs Archer (4.5 wu/s): Scout kites at 3.75 wu/s gap — very effective

**Cavalry Archer DPS:** 6+1 = 7 dmg / 2.0s = **3.5 DPS** (vs 3.0 base) — +17% DPS

**Balance verdict:** Strongest harassment civ. Scout raids extremely hard to catch. CA becomes viable unit. Best early-mid game pressure.

### 9.3 Byzantine (+10% building HP, -15% unit gold cost, Tower +2 attack)

**Building HP impact:**
- Town Center: 2400 × 1.1 = **2640 HP** — 13 extra seconds vs Battering Ram
- Castle: 4800 × 1.1 = **5280 HP** — significant increase

**Gold discount impact:**
- Knight: 75G × 0.85 = **63.75G** — saves 11.25G per Knight
- With 20 Knights: saves 225G ≈ 6 extra Militiamen worth of income
- Crossbowman: 45G → 38.25G per unit

**Tower attack:** 25+2 = 27 dmg — kills Archer in 2 hits instead of 3 (marginally better)

**Balance verdict:** Defensive/economic civ. Best late-game gold efficiency. Tower rushes more effective.

### 9.4 Nhật Bản (-20% infantry attack cooldown, -30% Blacksmith research, -50% Monastery research)

**Infantry cooldown impact:**
- Militiaman: 2.0s → **1.6s** Cooldown → DPS: 4/1.6 = **2.5** (was 2.0, +25% DPS)
- Man-at-Arms: 7/1.6 = **4.375 DPS** (was 3.50, +25% DPS)
- Long Swordsman: 9/1.6 = **5.625 DPS** (was 4.50, +25% DPS)
- Champion: 13/1.6 = **8.125 DPS** (was 6.50, +25% DPS)

**Blacksmith discount:** Research costs ~30% cheaper → faster tech advancement
Average Blacksmith research: ~150F+100G → 105F+70G (saves 75 resources)
All Blacksmith researches: saves ~400 resources total

**Balance verdict:** Strongest infantry civ. 25% DPS boost to ALL infantry is very powerful. Must ensure not dominant in every matchup.

---

## 10. Balance Issues & Tuning Notes

### 10.1 Potential Issues (cần playtest verify)

| Issue | Severity | Description | Proposed Fix |
|---|---|---|---|
| Paladin vs everything | ⚠️ HIGH | 14 dmg + 5 armor + 6.5 speed — beats almost every unit | Consider reducing speed to 6.0 or armor to 4 |
| Champion too gold efficient | ⚠️ MEDIUM | Best DPS/cost in game (0.072) while only needing 20G | Monitor — may need +10G or slight HP reduction |
| Nhật Bản infantry DPS | ⚠️ HIGH | 25% DPS boost to all infantry is very strong | Consider reducing to 15% or limiting to specific unit types |
| Archer low EHP | ℹ️ LOW | 30 HP, 0 armor — dies very fast | Intentional glass cannon — acceptable |
| Battering Ram near-invincible | ℹ️ MEDIUM | 7 armor means most range units deal 1–3 dmg | Need mixed force to kill — correct design |
| Scout vs Spearman 1v1 | ℹ️ LOW | Scout dies in 14s — but should flee, not fight | Counter is working as intended |

### 10.2 Tuning Levers

Khi cần điều chỉnh balance, đây là các lever an toàn nhất:

| Muốn | Lever | Ảnh hưởng |
|---|---|---|
| Buff unit damage | +1 Damage | Thay đổi nhỏ, ít side effect |
| Nerf tank unit | -1 Armor | Lớn hơn dự kiến vs low-dmg units |
| Speed adjustment | ±0.5 wu/s | Ảnh hưởng kite và chase |
| Cost adjustment | ±5–10 per resource | Ảnh hưởng spam potential |
| Cooldown tweak | ±0.2s | DPS change = Damage/new_CD |
| Train time | ±5s | Ảnh hưởng flood rush |

---

## 11. Scenario Testing Checklist

Trước khi confirm balance, test các scenario sau:

### 11.1 Standard Tests (1v1 scenarios)
- [ ] 10 Militiaman vs 10 Militiaman → expect ~equal losses
- [ ] 10 Spearman vs 10 Scout Cavalry → Spearman win easily (counter check)
- [ ] 10 Archer vs 10 Spearman → Archer win if kiting, lose if closed
- [ ] 5 Knight vs 10 Spearman → Spearman should win (economy check)
- [ ] 3 Knight vs 10 Militiaman → Knight should win (power spike check)
- [ ] 2 Trebuchet (guarded) vs Town Center → TC should die in ~2 minutes
- [ ] Scout rush at minute 5 (4 Scouts) vs 3 Villagers → Scouts should threaten but not instantly win

### 11.2 Economic Tests
- [ ] Vietnam civ: at minute 20, should have ~15% more units than baseline civ with same strategy
- [ ] Mongolia civ: Scout at minute 6 should be unkillable by enemy archers unless out of position
- [ ] Japan civ: Man-at-Arms rush at minute 10 should outfight same-cost Militiamen

### 11.3 Building Defense Tests
- [ ] 1 Watch Tower should kill 3 Archers if they don't move (range check)
- [ ] Castle should survive 5 minutes under sustained Trebuchet fire from 1 Trebuchet
- [ ] Town Center should kill 5 unguarded Militiamen trying to destroy it

---

## 12. Glossary (thuật ngữ balance)

| Thuật ngữ | Định nghĩa |
|---|---|
| DPS | Damage Per Second — sát thương mỗi giây |
| EHP | Effective HP — máu thực sau khi tính armor |
| TTK | Time to Kill — thời gian để giết 1 unit |
| Gold Efficiency | DPS hoặc HP chia cho tổng cost quy đổi |
| Hard Counter | Unit A luôn thắng Unit B dù số lượng bằng nhau |
| Soft Counter | Unit A thường thắng Unit B nhưng có thể thua nếu số lượng không đủ |
| Kite | Di chuyển để duy trì tầm bắn trong khi tránh bị đánh cận chiến |
| Flood | Spam nhiều unit giá rẻ áp đảo unit đắt tiền bằng số lượng |
| Boom | Tập trung phát triển kinh tế (Villager + Farm) thay vì quân sự |
| Rush | Tấn công sớm (trước phút 15) với quân số nhỏ |
| Power Spike | Thời điểm một civ/unit đặc biệt mạnh trong game |

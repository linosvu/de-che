# Danh Sách Asset Sản Xuất Chi Tiết
*RTS 3D — Godot 4 + Blender | Dành cho Artist*

> **Phiên bản:** 0.1 — Draft
> **Tham chiếu:** `art-pipeline/requirements.md`, `game-design/art-direction-document.md`, `game-design/game-design-document.md`
> **Quy ước tên file:** `[category]_[name]_[variant]_[lod].glb`

---

## Mục Lục

- [Units (UNIT-001 → UNIT-014)](#units)
- [Buildings (BLDG-001 → BLDG-015)](#buildings)
- [Resource Nodes (RES-001 → RES-005)](#resource-nodes)
- [Terrain Props (PROP-001 → PROP-005)](#terrain-props)
- [VFX Meshes (VFX-001 → VFX-003)](#vfx-meshes)
- [Bảng Tổng Hợp Workload](#bảng-tổng-hợp-workload)
- [Thứ Tự Sản Xuất Khuyến Nghị](#thứ-tự-sản-xuất-khuyến-nghị)

---

## Units

---

### UNIT-001 — Villager

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-001 |
| **Tên & Loại** | Villager — Đơn vị dân sự, không chiến đấu |
| **File GLB** | `unit_villager_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Data Config** | `res://data/units/villager.json` — `"can_attack": false`, `"is_gatherer": true` |
| **Priority** | **P0** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Một nông dân trung cổ đơn giản, dáng người gầy và hơi cong lưng — thể hiện sự vất vả lao động. Chiều cao 1.75wu. Không mang vũ khí chiến đấu; thay vào đó cầm dụng cụ lao động (rìu nhỏ, búa, cuốc) thay đổi tùy animation. Dáng đứng khiêm tốn, vai hơi xuôi. Trang phục nông dân trung cổ đơn sơ — tunic vải thô màu nâu đất, quần vải, giày da đơn giản. Mũ nón lá đặc trưng cho variant Việt Nam.

**2D Concept:**
- **Palette chính:** Nâu đất `#7A5C3A`, kem bẩn `#C8B090`, da sạm `#9A7A5A`
- **Pattern/Detail:** Vải thô có grain texture; miếng vá ở khuỷu tay và đầu gối thể hiện đời sống nghèo; dây thắt lưng da giữ túi đồ nhỏ
- **Variant 4 civs:**
  - 🇻🇳 Việt Nam: Nón lá, áo nâu-xanh rêu, quần đen; cầm cuốc tre
  - 🇲🇳 Mông Cổ: Mũ da thấp, áo da cừu xám-nâu; cầm rìu
  - 🏛️ Byzantine: Mũ vải đỏ thấp, tunic xanh bẩn, áo khoác; cầm búa
  - ⛩️ Nhật Bản: Kimono công việc xanh đậm, thắt đầu bằng hachimaki; cầm dao rựa
- **Player color accent:** Dải vải ở cánh tay hoặc mũ; không quá 15% diện tích visible

**3D Model Spec:**
- **LOD0** (≤ 2,500 tris): Full detail — tất cả fold vải, túi đồ, dụng cụ cầm tay, tóc/mũ
- **LOD1** (≤ 800 tris): Giữ silhouette rõ, trang phục simplified, loại bỏ túi nhỏ và chi tiết tóc
- **LOD2** (≤ 200 tris): Chỉ hình người với mũ/nón đặc trưng đủ nhận dạng
- **Proportions:** 1.75wu cao, head:body = 1:7, dáng hơi cong (không đứng thẳng hoàn toàn)
- **Origin:** Đáy chân, giữa 2 bàn chân
- **Materials:** 3 slots — body (tunic+quần), accessories (túi, dây đai), dụng cụ (rìu/búa/cuốc)
- **Key features:** Silhouette phân biệt rõ bằng dụng cụ nhô lên, không nhầm với unit chiến đấu

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_villager_body_albedo.png` | 512×512 | Warm bias, vải nâu đất với grain texture |
| `unit_villager_body_normal.png` | 512×512 | Fold vải, wrinkle da giày |
| `unit_villager_body_orm.png` | 512×512 | Roughness cao (0.85–0.95) cho vải; metallic = 0 |
| `unit_villager_tool_albedo.png` | 256×256 | Dụng cụ (rìu/búa/cuốc) — có thể share atlas với units khác |
| `ui_icon_villager.png` | 64×64 | Bust 3/4 view, nón lá hoặc mũ nổi bật |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Thở nhẹ, cúi đầu nhìn xuống, tay cầm dụng cụ thả tự nhiên |
| `anim_walk` | 24 | ✅ Loop | Đi nhanh hơi cong lưng, cánh tay vung nhẹ; walk cycle tại chỗ, bone_root không tịnh tiến |
| `anim_die` | 24 | ❌ One-shot | Ngã khuỵu xuống về phía trước, không quá dramatic |
| `anim_gather` | 24 | ✅ Loop | Chặt cây/đào mỏ — vung rìu/cuốc theo nhịp đều |
| `anim_carry` | 24 | ✅ Loop | Đi với tư thế cong hơn, 2 tay ôm trước ngực như mang vật nặng |

---

### UNIT-002 — Militiaman

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-002 |
| **Tên & Loại** | Militiaman — Bộ binh Bronze Age, unit quân sự đầu tiên |
| **File GLB** | `unit_militiaman_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Data Config** | `res://data/units/militiaman.json` — `"can_attack": true`, `"is_gatherer": false` |
| **Priority** | **P0** |
| **Dependencies** | UNIT-001 (share texture atlas materials) |

**Sketch / Phác Thảo:**
Dân quân vội vàng được trang bị — trông như nông dân cầm vũ khí, không phải lính chuyên nghiệp. Chiều cao 1.85wu (với helm). Cầm kiếm ngắn (shortsword) tay phải, không có khiên hoặc khiên gỗ nhỏ tay trái. Mũ bảo hộ đơn giản: nón sắt đơn giản hoặc leather coif. Trang phục: padded gambeson nâu-xám, không có armor cứng. Dáng đứng không chuyên, tay cầm kiếm hơi vụng.

**2D Concept:**
- **Palette chính:** Nâu-xám gambeson `#6A6050`, sắt dull `#808080`, leather nâu `#705040`
- **Pattern/Detail:** Gambeson có đường khâu dọc nổi bật; mũ sắt đơn giản không trang trí; giày da cao đến cổ chân
- **Variant 4 civs:**
  - 🇻🇳 Việt Nam: Khăn đầu vải buộc chéo + áo giáp vải nhiều lớp; cầm đao ngắn
  - 🇲🇳 Mông Cổ: Mũ da lót lông; áo da thô; cầm kiếm cong ngắn
  - 🏛️ Byzantine: Leather coif + tunic xanh; cầm spatha ngắn
  - ⛩️ Nhật Bản: Hachimaki đỏ, áo do-maru đơn giản; cầm tanto dài
- **Player color:** Dải vải hoặc miếng vải trên cánh tay

**3D Model Spec:**
- **LOD0** (≤ 2,500 tris): Full detail — gambeson folds, helm rivets, shortsword blade
- **LOD1** (≤ 800 tris): Simplified body, giữ helm + weapon shape
- **LOD2** (≤ 200 tris): Silhouette người đứng, weapon stub đủ nhận dạng
- **Proportions:** 1.85wu cao, dáng hơi vững hơn Villager nhưng không oai phong
- **Origin:** Đáy chân
- **Key features:** Phân biệt với Villager bằng helm và vũ khí; trông rõ là "armed" không phải "working"

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_militiaman_body_albedo.png` | 512×512 | Gambeson nâu xám, leather details |
| `unit_militiaman_body_normal.png` | 512×512 | Quilted pattern trên gambeson |
| `unit_militiaman_body_orm.png` | 512×512 | Metal helm metallic 0.7, cloth roughness 0.9 |
| `unit_militiaman_weapon_albedo.png` | 256×256 | Shortsword + scabbard |
| `ui_icon_militiaman.png` | 64×64 | Bust với helm, kiếm trên vai |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Đứng thủ thế sơ sài, tay cầm kiếm chỉ xuống đất, thỉnh thoảng liếc ngang |
| `anim_walk` | 24 | ✅ Loop | Đi kiểu lính không được huấn luyện bài bản; walk cycle tại chỗ |
| `anim_attack` | 24 | ❌ One-shot | Wind-up → chém xuống đơn giản → recover; Impact_Frame tại khung chém xuống |
| `anim_die` | 24 | ❌ One-shot | Ngã lăn ra sau hoặc sang ngang |

---

### UNIT-003 — Spearman

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-003 |
| **Tên & Loại** | Spearman — Bộ binh Bronze Age, counter cavalry |
| **File GLB** | `unit_spearman_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Data Config** | `res://data/units/spearman.json` — `"can_attack": true` |
| **Priority** | **P0** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Lính giáo dài — silhouette cực kỳ đặc trưng nhờ cây giáo dài nhô lên phía trên đầu. Chiều cao 1.85wu; giáo dài ~3.0wu (nhô lên ~1.15wu so với đầu unit). Cầm giáo bằng 2 tay, tư thế thủ thế — giáo chỉ lên góc ~70°. Không có giáp nặng — leather hoặc padded cloth. Có thể có khiên tròn gỗ nhỏ đeo lưng.

**2D Concept:**
- **Palette chính:** Nâu đất `#7A5C3A`, bronze dull `#C8903A`, gỗ giáo `#8A6A40`
- **Pattern/Detail:** Giáo đầu bronze sáng nhưng không bóng (dulled); khiên gỗ có dấu vân gỗ
- **Variant 4 civs:**
  - 🇻🇳 Việt Nam: Giáo tre dài, đầu sắt nhọn; mũ nón lá cải tiến; áo giáp vải nhiều lớp
  - 🇲🇳 Mông Cổ: Giáo ngắn hơn với lá cờ nhỏ dưới đầu; mũ sắt tròn
  - 🏛️ Byzantine: Kontos (giáo Byzantine dài); helm với cheekguards
  - ⛩️ Nhật Bản: Yari (giáo thẳng dài), áo do-maru
- **Player color:** Dải vải trên cán giáo hoặc khiên

**3D Model Spec:**
- **LOD0** (≤ 2,500 tris): Full detail — cán giáo có grain, đầu giáo sắc nét, khiên gỗ sau lưng
- **LOD1** (≤ 800 tris): Simplified body, GIỮ giáo dài rõ ràng — đây là key silhouette
- **LOD2** (≤ 200 tris): Blob người + line giáo dài — nhận dạng ngay lập tức
- **Key features:** Giáo DÀI là silhouette định nghĩa unit này; không được bị LOD cắt mất

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_spearman_body_albedo.png` | 512×512 | Leather/cloth nâu, shield gỗ |
| `unit_spearman_body_normal.png` | 512×512 | Leather grain, wood grain trên khiên |
| `unit_spearman_body_orm.png` | 512×512 | Bronze metallic 0.8 cho đầu giáo |
| `unit_spearman_weapon_albedo.png` | 256×256 | Cán gỗ + đầu bronze |
| `ui_icon_spearman.png` | 64×64 | Bust với giáo chéo nổi bật |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Đứng thủ thế, giáo dựng thẳng, 2 tay cầm nhẹ |
| `anim_walk` | 24 | ✅ Loop | Đi bộ cầm giáo theo chiều dọc; walk cycle tại chỗ |
| `anim_attack` | 24 | ❌ One-shot | Wind-up: giáo kéo lại → đâm thẳng về phía trước → rút về; Impact_Frame tại điểm đâm |
| `anim_die` | 24 | ❌ One-shot | Thả giáo, ngã chậm về sau |

---

### UNIT-004 — Archer

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-004 |
| **Tên & Loại** | Archer — Xạ thủ Bronze Age, range unit đầu tiên |
| **File GLB** | `unit_archer_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Data Config** | `res://data/units/archer.json` — `"can_attack": true` |
| **Priority** | **P0** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Cung thủ nhẹ nhàng, dáng nhanh nhẹn — trái ngược hoàn toàn với bộ binh nặng nề. Chiều cao 1.75wu. Cung dài (longbow ~1.6wu) đeo chéo lưng khi đi, cầm cung khi bắn. Không có giáp nặng — leather jerkin nhẹ. Túi tên (quiver) đeo hông phải. Silhouette: cung chéo lưng + dáng mảnh mai.

**2D Concept:**
- **Palette chính:** Green-brown leather `#6A7A40`, da sạm `#9A8060`, gỗ cung `#9A7040`
- **Pattern/Detail:** Leather có texture grain; lông tên rõ trong quiver; cung có string detail
- **Variant 4 civs:**
  - 🇻🇳 Việt Nam: Cung tre, quiver tre; áo vải xanh đậm nhẹ; không có helm
  - 🇲🇳 Mông Cổ: Composite bow cong (shorter, more powerful looking); mũ da; áo da fur-lined
  - 🏛️ Byzantine: Recurve bow; leather lamellar nhẹ; helm thấp
  - ⛩️ Nhật Bản: Yumi (cung dài bất đối xứng đặc trưng Nhật); kimono chiến đấu; không helm
- **Player color:** Dải trên cánh tay/quiver

**3D Model Spec:**
- **LOD0** (≤ 2,500 tris): Full detail — cung với string, quiver với tên, leather folds
- **LOD1** (≤ 800 tris): Simplified, giữ cung rõ ràng (là silhouette key)
- **LOD2** (≤ 200 tris): Dáng người mảnh + shape cung đủ nhận ra
- **Key features:** Cung + quiver = silhouette nhận dạng; dáng người MẢNH khác với bộ binh

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_archer_body_albedo.png` | 512×512 | Green-brown leather, muted tones |
| `unit_archer_body_normal.png` | 512×512 | Leather grain, quiver texture |
| `unit_archer_body_orm.png` | 512×512 | Leather roughness 0.85 |
| `unit_archer_weapon_albedo.png` | 256×256 | Cung + mũi tên |
| `ui_icon_archer.png` | 64×64 | Bust, cung rõ trên vai |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Đứng nhẹ, tay phải thả lỏng, mắt hướng về phía trước |
| `anim_walk` | 24 | ✅ Loop | Bước nhanh nhẹn, cung đeo lưng hoặc cầm tay; walk cycle tại chỗ |
| `anim_attack` | 24 | ❌ One-shot | Rút tên → kéo dây cung → nhắm → thả → lower bow; Impact_Frame tại thả dây |
| `anim_die` | 24 | ❌ One-shot | Ngã nhẹ sang bên, cung rơi |

---

### UNIT-005 — Man-at-Arms

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-005 |
| **Tên & Loại** | Man-at-Arms — Bộ binh Feudal Age, upgrade từ Militiaman |
| **File GLB** | `unit_man_at_arms_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Data Config** | `res://data/units/man_at_arms.json` — `"can_attack": true` |
| **Priority** | **P1** |
| **Dependencies** | UNIT-002 (có thể reuse một số texture patterns) |

**Sketch / Phác Thảo:**
Lính chuyên nghiệp cấp độ trung — rõ ràng đã được huấn luyện. Chiều cao 1.85wu. Chainmail coif + simple plate helm. Áo chainmail dài đến đùi, với surcoat màu civ trên ngoài. Cầm kiếm một tay + khiên hình giọt nước (kite shield) gỗ + metal rim.

**2D Concept:**
- **Palette chính:** Chainmail iron gray `#7A8090`, surcoat màu civ, khiên gỗ/iron `#5A6070`
- **Pattern/Detail:** Chainmail có pattern ring-link; surcoat có heraldic color; khiên gỗ có metal boss trung tâm
- **Variant 4 civs:**
  - 🇻🇳 Việt Nam: Áo giáp vảy đồng (lamellar bronze), nón chiến vàng-xanh; kiếm thẳng
  - 🇲🇳 Mông Cổ: Lamellar iron, helm tròn với cheek guards, khiên tròn
  - 🏛️ Byzantine: Klivanion (lamellar breastplate), helm với crest nhỏ; mace thay kiếm
  - ⛩️ Nhật Bản: Ô-yoroi đơn giản, kabuto cơ bản, tachi

**3D Model Spec:**
- **LOD0** (≤ 2,500 tris): Chainmail detail, surcoat folds, kite shield heraldry area
- **LOD1** (≤ 800 tris): Silhouette rõ: helm + khiên to + kiếm
- **LOD2** (≤ 200 tris): Người với khiên rõ ràng bên trái

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_man_at_arms_body_albedo.png` | 512×512 | Chainmail gray, surcoat color area |
| `unit_man_at_arms_body_normal.png` | 512×512 | Ring pattern chainmail nổi |
| `unit_man_at_arms_body_orm.png` | 512×512 | Metal metallic 0.8, cloth 0.0 |
| `unit_man_at_arms_shield_albedo.png` | 256×256 | Kite shield gỗ + metal rim |
| `ui_icon_man_at_arms.png` | 64×64 | Bust với helm và khiên |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Đứng thủ thế chuyên nghiệp, khiên trước ngực, kiếm bên hông |
| `anim_walk` | 24 | ✅ Loop | Bước chân nặng hơn Militiaman nhờ armor; walk cycle tại chỗ |
| `anim_attack` | 24 | ❌ One-shot | Đâm kiếm hoặc chém ngang có kiểm soát; Impact_Frame rõ |
| `anim_die` | 24 | ❌ One-shot | Ngã nặng nề do armor |

---

### UNIT-006 — Scout Cavalry

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-006 |
| **Tên & Loại** | Scout Cavalry — Kỵ binh trinh thám Feudal Age, horse + rider |
| **File GLB** | `unit_scout_cavalry_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Data Config** | `res://data/units/scout_cavalry.json` — `"can_attack": true` |
| **Priority** | **P1** |
| **Dependencies** | Không có (horse+rider trong 1 file) |

**Sketch / Phác Thảo:**
Kỵ binh nhẹ, nhanh nhất game. Ngựa tầm trung (không phải destrier chiến mã lớn), dáng mảnh để nhấn mạnh tốc độ. Rider: áo da nhẹ, không có heavy armor, cầm giáo ngắn hoặc kiếm. Chiều cao tổng 2.4wu (ngựa + rider). Horse và rider là 1 mesh nhưng có bone riêng biệt.

**2D Concept:**
- **Palette chính:** Ngựa nâu hạt dẻ `#8A5A30` hoặc xám nhạt, rider leather brown
- **Pattern/Detail:** Yên ngựa đơn giản, không có barding (armor ngựa); rider áo da mỏng
- **Variant 4 civs:**
  - 🇻🇳 Việt Nam: Ngựa nhỏ địa phương, rider áo vải, không helm
  - 🇲🇳 Mông Cổ: **Ngựa thảo nguyên nhỏ**, rider áo fur-lined, cung đeo lưng — MOST ICONIC
  - 🏛️ Byzantine: Ngựa trung bình, rider light lamellar, helm cơ bản
  - ⛩️ Nhật Bản: Ngựa nhỏ, rider áo do-maru nhẹ, cờ sashimono nhỏ sau lưng

**3D Model Spec:**
- **Horse rig:** Bones riêng: `bone_horse_root`, `bone_horse_neck`, `bone_horse_head`, `bone_horse_fl`, `bone_horse_fr`, `bone_horse_bl`, `bone_horse_br`, `bone_horse_tail`
- **Rider rig:** Standard humanoid bones với `bone_root` mount point khớp với saddle của ngựa
- **LOD0** (≤ 2,500 tris): Horse full detail (mane, tail, saddle) + rider detail
- **LOD1** (≤ 800 tris): Horse simplified silhouette + rider basic shape
- **LOD2** (≤ 200 tris): Horse+rider blob — nhận dạng là cavalry ngay
- **Key features:** Ngựa phải trông NHANH — thân thon, kaki dài; khác hẳn Knight horse (to, nặng)

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_scout_cavalry_horse_albedo.png` | 512×512 | Horse coat, mane, tail |
| `unit_scout_cavalry_horse_normal.png` | 512×512 | Muscle definition, hair normal |
| `unit_scout_cavalry_horse_orm.png` | 512×512 | Skin roughness 0.7 |
| `unit_scout_cavalry_rider_albedo.png` | 512×512 | Leather rider outfit |
| `unit_scout_cavalry_rider_orm.png` | 512×512 | |
| `ui_icon_scout_cavalry.png` | 64×64 | Side view, ngựa + rider rõ |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Ngựa đứng yên, nhấc chân trước nhẹ, đuôi vẫy |
| `anim_walk` | 24 | ✅ Loop | Trot nhanh — 4 chân nhịp nhàng; walk cycle tại chỗ, `bone_horse_root` không tịnh tiến |
| `anim_attack` | 24 | ❌ One-shot | Rider chém xuống khi phi qua mục tiêu; Impact_Frame tại điểm chém |
| `anim_die` | 24 | ❌ One-shot | Ngựa khuỵu chân trước, rider bị hất ra hoặc cùng ngã |

---

### UNIT-007 — Crossbowman

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-007 |
| **Tên & Loại** | Crossbowman — Xạ thủ nỏ Feudal Age, upgrade từ Archer |
| **File GLB** | `unit_crossbowman_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Data Config** | `res://data/units/crossbowman.json` — `"can_attack": true` |
| **Priority** | **P1** |
| **Dependencies** | UNIT-004 (có thể reuse body base) |

**Sketch / Phác Thảo:**
Cung thủ nỏ — trông dày dặn hơn Archer thường. Chiều cao 1.75wu. Cầm nỏ nằm ngang (crossbow) to hơn cung thường. Có padding/leather armor nhẹ hơn Man-at-Arms. Silhouette: nỏ nằm ngang là key — khác hẳn cung dọc của Archer.

**2D Concept:**
- **Palette:** Leather brown đậm hơn Archer, metal crossbow frame
- **Detail:** Crossbow frame gỗ + metal trigger mechanism; quiver bolt đeo hông
- **Variant civs:** Tương tự Archer nhưng với crossbow thay cung; Nhật Bản dùng design nỏ kiểu Nhật (yumi-style crossbow)

**3D Model Spec:**
- **LOD0** (≤ 2,500 tris): Crossbow full detail — limbs, string, stirrup, trigger housing
- **LOD1** (≤ 800 tris): Simplified body + crossbow horizontal shape rõ
- **LOD2** (≤ 200 tris): Người + horizontal T-shape của crossbow
- **Key features:** Nỏ NẰM NGANG là silhouette phân biệt với Archer

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_crossbowman_body_albedo.png` | 512×512 | Leather darker than archer |
| `unit_crossbowman_body_normal.png` | 512×512 | |
| `unit_crossbowman_body_orm.png` | 512×512 | Metal crossbow frame metallic 0.75 |
| `unit_crossbowman_weapon_albedo.png` | 256×256 | Crossbow gỗ + metal parts |
| `ui_icon_crossbowman.png` | 64×64 | Bust với crossbow ngang rõ ràng |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Cầm nỏ chỉ xuống đất, đứng thủ thế |
| `anim_walk` | 24 | ✅ Loop | Đi với nỏ cầm 2 tay; walk cycle tại chỗ |
| `anim_attack` | 24 | ❌ One-shot | Nâng nỏ, nhắm (ngắn), bắn, lower; Impact_Frame tại bắn |
| `anim_die` | 24 | ❌ One-shot | Ngã với nỏ rơi |

---

### UNIT-008 — Knight

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-008 |
| **Tên & Loại** | Knight — Kỵ binh Castle Age, unit mạnh nhất mid-game, horse + rider |
| **File GLB** | `unit_knight_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Data Config** | `res://data/units/knight.json` — `"can_attack": true` |
| **Priority** | **P1** |
| **Dependencies** | UNIT-006 (horse rig tương tự, có thể adapt) |

**Sketch / Phác Thảo:**
Hiệp sĩ hùng mạnh nhất Castle Age — phải trông uy nghi và đáng sợ. Chiều cao tổng 2.4–2.5wu. Ngựa to hơn Scout (destrier — ngực rộng, chân to). Rider: full plate armor, helm hình chóp với visor, lance (giáo dài) hoặc sword. Áo tabard trên armor với heraldic color. Barding nhẹ cho ngựa (caparison vải màu civ).

**2D Concept:**
- **Palette chính:** Polished steel `#A0B0C0`, tabard màu civ, ngựa đen hoặc nâu đậm
- **Pattern/Detail:** Plate armor có rivets và edge trim mạ vàng nhẹ; helm chóp; caparison ngựa có heraldic
- **Variant 4 civs:**
  - 🇻🇳 Việt Nam: Áo giáp lamellar bronze-gold nhiều lớp, helm trang trí; ngựa nhỏ hơn
  - 🇲🇳 Mông Cổ: Lamellar armor hoàn chỉnh, helm sắt với feather plume; ngựa thảo nguyên khoẻ
  - 🏛️ Byzantine: Cataphract — ngựa và rider đều mặc lamellar armor; helm với cheek guards
  - ⛩️ Nhật Bản: Ô-yoroi hoàn chỉnh, kabuto với kuwagata (sừng), ngựa nhỏ nhưng mạnh

**3D Model Spec:**
- **Horse:** To hơn Scout horse — ngực rộng, cổ dày; caparison vải che phần thân
- **Rider:** Full plate — nhiều poly hơn Scout rider; helm chóp là key silhouette
- **LOD0** (≤ 2,500 tris): Plate detail, horse muscle, caparison folds, lance
- **LOD1** (≤ 800 tris): Helm chóp + horse mass — instant recognition
- **LOD2** (≤ 200 tris): Large horse+rider blob với helm spike rõ ràng
- **Key features:** PHẢI lớn hơn Scout rõ rệt — người chơi cần phân biệt ngay

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_knight_horse_albedo.png` | 512×512 | Dark horse + caparison color area |
| `unit_knight_horse_normal.png` | 512×512 | Muscle definition |
| `unit_knight_horse_orm.png` | 512×512 | |
| `unit_knight_rider_albedo.png` | 512×512 | Polished plate, tabard color area |
| `unit_knight_rider_normal.png` | 512×512 | Plate rivets, edge detail |
| `unit_knight_rider_orm.png` | 512×512 | Metallic 0.9 cho armor |
| `ui_icon_knight.png` | 64×64 | Bust với helm chóp rất rõ |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Ngựa đứng oai phong, thỉnh thoảng cúi đầu; rider đĩnh đạc |
| `anim_walk` | 24 | ✅ Loop | Canter trung bình — khác với Scout trot; walk cycle tại chỗ |
| `anim_attack` | 24 | ❌ One-shot | Lance charge thrust hoặc sword swing từ trên ngựa; Impact_Frame mạnh |
| `anim_die` | 24 | ❌ One-shot | Ngựa và rider đổ nặng nề — dramatic hơn Scout |

---

### UNIT-009 — Long Swordsman

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-009 |
| **Tên & Loại** | Long Swordsman — Bộ binh Castle Age, upgrade từ Man-at-Arms |
| **File GLB** | `unit_long_swordsman_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Data Config** | `res://data/units/long_swordsman.json` — `"can_attack": true` |
| **Priority** | **P1** |
| **Dependencies** | UNIT-005 (adapt từ Man-at-Arms) |

**Sketch / Phác Thảo:**
Lính kiếm dài — bước tiến rõ ràng từ Man-at-Arms. Chiều cao 1.9wu. Full plate trên thân, chainmail ở tay/chân. Cầm longsword 2 tay (blade dài hơn, ~1.4wu). Khiên kite shield lớn hơn. Helmet nửa mặt hoặc bascinet.

**2D Concept:**
- **Palette:** Steel sáng hơn Man-at-Arms, surcoat màu rõ hơn với heraldic
- **Detail:** Plate chest có ridge detail; longsword blade bắt sáng; khiên kite có heraldic painting area

**3D Model Spec:**
- **LOD0** (≤ 2,500 tris): Plate detail full, longsword elegant
- **LOD1** (≤ 800 tris): Plate bulk + long sword visible
- **LOD2** (≤ 200 tris): Armored figure với sword dài rõ

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_long_swordsman_body_albedo.png` | 512×512 | Brighter steel than Man-at-Arms |
| `unit_long_swordsman_body_normal.png` | 512×512 | Plate detail |
| `unit_long_swordsman_body_orm.png` | 512×512 | High metallic 0.85 |
| `unit_long_swordsman_shield_albedo.png` | 256×256 | Kite shield |
| `ui_icon_long_swordsman.png` | 64×64 | Bust với longsword và helmet rõ |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Đứng tự tin, kiếm cầm 2 tay chỉ xuống |
| `anim_walk` | 24 | ✅ Loop | Bước nặng nề đĩnh đạc; walk cycle tại chỗ |
| `anim_attack` | 24 | ❌ One-shot | Chém ngang 2 tay có lực — arc rộng; Impact_Frame tại giao điểm |
| `anim_die` | 24 | ❌ One-shot | Ngã nặng nề, armor va đất |

---

### UNIT-010 — Heavy Cavalry Archer

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-010 |
| **Tên & Loại** | Heavy Cavalry Archer — Kỵ binh xạ thủ Castle Age, horse + rider |
| **File GLB** | `unit_heavy_cav_archer_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Data Config** | `res://data/units/heavy_cav_archer.json` — `"can_attack": true` |
| **Priority** | **P1** |
| **Dependencies** | UNIT-006, UNIT-004 (blend của 2 units) |

**Sketch / Phác Thảo:**
Kết hợp sức mạnh của cavalry và tầm xa của archer. Ngựa tầm trung (giữa Scout và Knight). Rider mặc lamellar armor hạng trung, cầm cung cong (composite bow). Không có khiên. Silhouette: cavalry nhưng với cung trong tay.

**2D Concept:**
- **Palette:** Lamellar armor iron-gray, ngựa nâu-đen, cung composite ngắn
- **Variant Mông Cổ đặc biệt nổi bật:** Fur-lined armor, horse với battle flag nhỏ

**3D Model Spec:**
- **LOD0** (≤ 2,500 tris): Lamellar armor detail, composite bow, horse tầm trung
- **LOD1** (≤ 800 tris): Cavalry silhouette với bow rõ
- **LOD2** (≤ 200 tris): Cavalry blob + bow shape

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_heavy_cav_archer_horse_albedo.png` | 512×512 | Mid-tone horse |
| `unit_heavy_cav_archer_horse_orm.png` | 512×512 | |
| `unit_heavy_cav_archer_rider_albedo.png` | 512×512 | Lamellar armor |
| `unit_heavy_cav_archer_rider_orm.png` | 512×512 | |
| `ui_icon_heavy_cav_archer.png` | 64×64 | Cavalry + cung rõ |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Ngựa đứng, rider cầm cung thả lỏng |
| `anim_walk` | 24 | ✅ Loop | Canter, rider một tay giữ dây cương; walk cycle tại chỗ |
| `anim_attack` | 24 | ❌ One-shot | Bắn cung từ trên ngựa — kéo dây, nhắm, thả; Impact_Frame tại thả |
| `anim_die` | 24 | ❌ One-shot | Cavalry ngã |

---

### UNIT-011 — Battering Ram

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-011 |
| **Tên & Loại** | Battering Ram — Công thành cụ Castle Age, siege unit |
| **File GLB** | `unit_battering_ram_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Data Config** | `res://data/units/battering_ram.json` — `"can_attack": true`, built with crew |
| **Priority** | **P1** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Xe công thành lớn — khung gỗ che phủ với mái gỗ/da bảo vệ người đẩy. Log ram treo bên trong từ dây thừng. Crew 2–4 người đẩy (có thể là low-poly baked figures). Chiều cao 3.0wu (khung + mái), dài ~2.5wu, rộng 1.5wu.

**2D Concept:**
- **Palette:** Gỗ cũ nâu `#704020`, da bọc tối `#504030`, metal clamps rỉ sét
- **Detail:** Mái che bằng da hoặc planks; log ram đầu có metal tip; bánh xe gỗ to

**3D Model Spec:**
- **LOD0** (≤ 2,500 tris): Khung gỗ full, log ram, bánh xe, crew figures baked
- **LOD1** (≤ 800 tris): Box shape với ram log rõ
- **LOD2** (≤ 200 tris): Rectangular vehicle với ram stick out
- **Key features:** Đây là VEHICLE không phải humanoid — không cần biped rig; chỉ cần wheel rotation và ram swing

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_battering_ram_body_albedo.png` | 512×512 | Old wood, leather cover |
| `unit_battering_ram_body_normal.png` | 512×512 | Wood grain, rope detail |
| `unit_battering_ram_body_orm.png` | 512×512 | Metal clamps metallic 0.6 |
| `ui_icon_battering_ram.png` | 64×64 | Side profile rõ shape |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Crew đứng sau xe, thỉnh thoảng nhúc nhích |
| `anim_walk` | 24 | ✅ Loop | Bánh xe quay, crew đẩy — chậm rãi; walk cycle tại chỗ |
| `anim_attack` | 24 | ❌ One-shot | Ram swing về sau → forward crash vào gate; Impact_Frame tại va chạm |
| `anim_die` | 24 | ❌ One-shot | Khung sụp đổ, crew chạy tán loạn |

---

### UNIT-012 — Champion

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-012 |
| **Tên & Loại** | Champion — Bộ binh ưu tú Imperial Age, upgrade từ Long Swordsman |
| **File GLB** | `unit_champion_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Data Config** | `res://data/units/champion.json` — `"can_attack": true` |
| **Priority** | **P1** |
| **Dependencies** | UNIT-009 (heavy adaptation) |

**Sketch / Phác Thảo:**
Chiến binh ưu tú nhất bộ binh — trang bị hoàn hảo, dáng tự tin và đáng sợ. Chiều cao 1.95wu. Full plate ornate — không phải fancy nhưng chất lượng cao nhất. Longsword 2 tay đặc sắc, helm với visor đóng. Khác Long Swordsman ở quality armor (brighter, more polished, edge trim vàng nhẹ).

**2D Concept:**
- **Palette:** Mirror-polished steel `#C0C8D0`, gold trim `#C0900A`, civ color accent rõ hơn
- **Detail:** Plate armor engravings nhẹ; helm visor đóng; longsword blade rộng hơn

**3D Model Spec:**
- **LOD0** (≤ 2,500 tris): Ornate plate detail, longsword premium quality
- **LOD1** (≤ 800 tris): Rõ ràng khác Long Swordsman bằng helm đóng + armor bulk
- **LOD2** (≤ 200 tris): Figure với sword hai tay rõ ràng

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_champion_body_albedo.png` | 512×512 | Mirror steel, gold trim area |
| `unit_champion_body_normal.png` | 512×512 | Engraving detail trên plate |
| `unit_champion_body_orm.png` | 512×512 | Metallic 0.95 — highest of infantry |
| `ui_icon_champion.png` | 64×64 | Helm đóng + longsword thể hiện "elite" |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Đứng cực kỳ tự tin, kiếm trước mặt tư thế chiến binh |
| `anim_walk` | 24 | ✅ Loop | Bước mạnh mẽ, nặng; walk cycle tại chỗ |
| `anim_attack` | 24 | ❌ One-shot | Combo 2 nhát chém (overhead + horizontal); Impact_Frame tại mỗi nhát |
| `anim_die` | 24 | ❌ One-shot | Ngã chậm với dignity — không ngã lăn lộn |

---

### UNIT-013 — Paladin

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-013 |
| **Tên & Loại** | Paladin — Kỵ binh ưu tú Imperial Age, upgrade từ Knight, horse + rider |
| **File GLB** | `unit_paladin_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Data Config** | `res://data/units/paladin.json` — `"can_attack": true` |
| **Priority** | **P1** |
| **Dependencies** | UNIT-008 (heavy adaptation) |

**Sketch / Phác Thảo:**
Unit mạnh nhất cavalry — đỉnh cao của kỵ binh. Chiều cao 2.5–2.6wu. Ngựa destrier to nhất game, barding đầy đủ (barding armor cho ngựa). Rider: ornate full plate, helm với plume, lance dài + khiên lớn. Trông như một "juggernaut" trên lưng ngựa.

**2D Concept:**
- **Palette:** Mirror steel rider, ngựa đen với barding steel, plume màu civ
- **Detail:** Barding armor với engravings; rider armor có gold embossing; lance với pennant civ color
- **Phải trông BIGGER và MORE INTIMIDATING hơn Knight**

**3D Model Spec:**
- **LOD0** (≤ 2,500 tris): Ornate plate full detail, horse barding, plume, pennant
- **LOD1** (≤ 800 tris): Clearly larger than Knight at same distance
- **LOD2** (≤ 200 tris): Large cavalry blob với plume rõ ràng

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_paladin_horse_albedo.png` | 512×512 | Black horse + steel barding |
| `unit_paladin_horse_normal.png` | 512×512 | Barding plate detail |
| `unit_paladin_horse_orm.png` | 512×512 | Barding metallic 0.85 |
| `unit_paladin_rider_albedo.png` | 512×512 | Ornate plate + gold accents |
| `unit_paladin_rider_normal.png` | 512×512 | Engraving detail |
| `unit_paladin_rider_orm.png` | 512×512 | Near mirror metallic 0.95 |
| `ui_icon_paladin.png` | 64×64 | Helm với plume, barding visible |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Ngựa đứng hoàng tráng, nhấc chân trước theo nhịp |
| `anim_walk` | 24 | ✅ Loop | Canter nhanh và mạnh mẽ hơn Knight; walk cycle tại chỗ |
| `anim_attack` | 24 | ❌ One-shot | Lance thrust hoặc sword sweep có lực — animation sweeping và epic; Impact_Frame mạnh |
| `anim_die` | 24 | ❌ One-shot | Epic fall — ngựa và rider đổ theo slow motion cảm giác |

---

### UNIT-014 — Trebuchet

| Mục | Chi Tiết |
|---|---|
| **ID** | UNIT-014 |
| **Tên & Loại** | Trebuchet — Máy công thành tầm xa Imperial Age, 2 states |
| **File GLB** | `unit_trebuchet_packed_lod0.glb`, `unit_trebuchet_deployed_lod0.glb` (và lod1, lod2 cho cả 2) |
| **Data Config** | `res://data/units/trebuchet.json` — `"can_attack": true` |
| **Priority** | **P2** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Máy bắn đá lớn nhất game — phải trông EPIC và đáng sợ. **2 states riêng biệt:**
- **Packed state:** Gọn để di chuyển — arm hạ xuống, counterweight gần đất; trông như xe chở gỗ lớn; kéo bởi crew
- **Deployed state:** Sẵn sàng bắn — arm dựng thẳng 4.0wu cao; counterweight là hộp đá lớn; sling treo trên đầu arm
Crew 3–4 người vận hành (có thể baked geometry không có rigging riêng).

**2D Concept:**
- **Palette:** Gỗ already-old `#6A4020`, metal bindings rỉ `#6A5040`, dây thừng nâu
- **Detail:** Heavy timber frame với metal joint brackets; counterweight là cage gỗ chứa đá; sling là vải/da dày
- **Scale:** Khi deployed, trebuchet cao nhất trong toàn bộ unit roster

**3D Model Spec:**
- **Packed LOD0** (≤ 2,500 tris): Heavy timber cart, arm folded, crew positions
- **Deployed LOD0** (≤ 2,500 tris): Full arm up, counterweight, sling, all detail
- **LOD1** (≤ 800 tris cả 2 states): Shape đặc trưng vẫn rõ
- **LOD2** (≤ 200 tris cả 2 states): Silhouette đặc trưng — không thể nhầm
- **Rigging:** Arm bone (`bone_trebuchet_arm`), counterweight bone, sling bone
- **Key features:** Arm dài phải rõ ở mọi LOD; deployed state phải trông KHÁC HẲN packed

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `unit_trebuchet_frame_albedo.png` | 512×512 | Heavy old timber, metal joints |
| `unit_trebuchet_frame_normal.png` | 512×512 | Wood grain deep, metal surface |
| `unit_trebuchet_frame_orm.png` | 512×512 | Wood roughness 0.9, metal 0.6 metallic |
| `ui_icon_trebuchet.png` | 64×64 | Deployed state side view |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Deployed state: crew đứng chờ, sling đu đưa nhẹ |
| `anim_walk` | 24 | ✅ Loop | Packed state: crew kéo, bánh xe quay; walk cycle tại chỗ |
| `anim_deploy` | 24 | ❌ One-shot | Từ packed → deployed: crew dựng arm lên, kéo counterweight xuống |
| `anim_undeploy` | 24 | ❌ One-shot | Ngược lại anim_deploy |
| `anim_attack` | 24 | ❌ One-shot | Counterweight drop → arm swing → sling release → đá bay; Impact_Frame tại release |
| `anim_die` | 24 | ❌ One-shot | Frame sụp đổ, arm rơi, gỗ vỡ |

---

## Buildings

> **Lưu ý chung cho tất cả Buildings:**
> - Mỗi building cần **4 Construction Stages** và **2 Damage States** (nứt 25–50% HP, bốc lửa <25% HP)
> - LOD không bắt buộc cho buildings — một mesh là đủ
> - Origin: center-bottom của bounding box
> - Size class xác định poly budget

---

### BLDG-001 — Town Center

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-001 |
| **Tên & Loại** | Town Center — Công trình trung tâm, Large building |
| **File GLB** | `building_town_center_base.glb` |
| **Data Config** | `res://data/buildings/town_center.json` — `"size_class": "large"` |
| **Size** | 8×8wu footprint, 5wu cao |
| **Priority** | **P0** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Trung tâm quyền lực của base — phải là công trình TO và uy nghi nhất. Kiến trúc hỗn hợp theo age: Thời Đồng là communal hall gỗ lớn, tiến dần đến stone manor có tháp canh nhỏ ở Imperial. Có cổng vào rõ ràng, cờ hiệu trên mái. Nên có cảm giác "đây là nơi người dân tập trung".

**2D Concept:**
- **Palette:** Gỗ + stone theo age progression; mái ngói đỏ hoặc thatch; cờ màu civ
- **Detail:** Bậc thềm đá trước cửa; cửa sổ rộng; tường có texture distinct; cờ trên đỉnh phất theo gió (animation)
- **Variant civs:**
  - 🇻🇳 Việt Nam: Kiến trúc đình làng — mái cong đặc trưng, cột gỗ to, sân rộng
  - 🇲🇳 Mông Cổ: Ger lớn (yurt khổng lồ) với tường gỗ/đá bao quanh
  - 🏛️ Byzantine: Stone basilica style — arches, columns, domed element nhỏ
  - ⛩️ Nhật Bản: Cổng torii + hall kiểu minka lớn, mái ngói vảy

**3D Model Spec (Large ≤ 6,000 tris):**
- Main structure: ~3,000 tris — stone/wood walls, windows, door arch
- Roof: ~1,500 tris — complex roof với ridge tiles
- Details: ~1,500 tris — flags, steps, decorative elements

**Construction Stages:**

| Stage | HP % | Mô Tả Visual |
|---|---|---|
| Foundation | 1–20% | Cọc móng + outline footprint trên đất |
| Frame | 20–50% | Khung gỗ chính + cột góc |
| Shell | 50–80% | Tường có nhưng không có mái hoàn thiện |
| Complete | 80–100% | Full building, cờ bay |

**Damage States:**

| HP % | Mô Tả Visual |
|---|---|
| 25–50% | Vết nứt trên tường, một số cửa sổ vỡ, khói nhẹ |
| < 25% | Tường sụp một góc, lửa bùng từ bên trong, khói dày |

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `building_town_center_walls_albedo.png` | 1024×1024 | Stone + wood mix, warm tones |
| `building_town_center_walls_normal.png` | 1024×1024 | Stone mortar lines, wood grain |
| `building_town_center_walls_orm.png` | 1024×1024 | Stone roughness 0.8 |
| `building_town_center_roof_albedo.png` | 1024×1024 | Clay tiles hoặc thatch theo age |
| `building_town_center_roof_normal.png` | 1024×1024 | Tile pattern |
| `building_town_center_roof_orm.png` | 1024×1024 | |
| `ui_icon_town_center.png` | 64×64 | Isometric view, cờ nổi bật |

---

### BLDG-002 — House

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-002 |
| **Tên & Loại** | House — Nhà dân, Small building, tăng pop cap |
| **File GLB** | `building_house_base.glb` |
| **Data Config** | `res://data/buildings/house.json` — `"size_class": "small"` |
| **Size** | 4×4wu footprint, 2.5wu cao |
| **Priority** | **P0** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Nhà nhỏ khiêm tốn — rất simple. Nhà dân trung cổ: một tầng, mái thatch, cửa gỗ, một cửa sổ nhỏ. Trông "dân sự" rõ ràng, không phải military hay production building.

**2D Concept:**
- **Palette:** Wattle & daub cream `#C8B090`, thatch vàng `#C0A040`, gỗ nâu `#704020`
- **Detail:** Ống khói đất nung nhỏ trên mái, vườn nhỏ xung quanh (optional), cửa gỗ đơn giản

**3D Model Spec (Small ≤ 1,500 tris):**
- Simple box với mái — đừng quá phức tạp
- Chimney, door, 1-2 windows là đủ

**Construction/Damage:** Đơn giản hóa so với Town Center — ít stage hơn, damage chỉ cần crack + fire

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `building_house_body_albedo.png` | 1024×1024 | Wattle daub + thatch (có thể share với BLDG-003/004/005) |
| `building_house_body_normal.png` | 1024×1024 | |
| `building_house_body_orm.png` | 1024×1024 | |
| `ui_icon_house.png` | 64×64 | Simple thatched house |

---

### BLDG-003 — Mill

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-003 |
| **Tên & Loại** | Mill — Nhà kho lương thực, Small building |
| **File GLB** | `building_mill_base.glb` |
| **Data Config** | `res://data/buildings/mill.json` — `"size_class": "small"` |
| **Size** | 4×4wu footprint, 3.0wu cao |
| **Priority** | **P0** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Cối xay gió nhỏ hoặc nhà kho nông trại. Variant đề xuất: Water mill (cối xay nước) với bánh xe nước quay bên cạnh — distinctive và đẹp hơn cối xay gió. Có bao lúa mì đặt ngoài trước cửa.

**2D Concept:**
- **Palette:** Gỗ nâu đỏ `#8A4020`, đá xám `#7A7060`, bánh xe gỗ ẩm
- **Animated element:** Bánh xe nước quay (hoặc cánh cối xay gió quay)

**3D Model Spec (Small ≤ 1,500 tris):**
- Main mill building: ~800 tris
- Waterwheel: ~400 tris (rotating element)
- Props (bags, barrels): ~300 tris

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `building_mill_body_albedo.png` | 1024×1024 | Old wood, stone base |
| `building_mill_body_normal.png` | 1024×1024 | |
| `building_mill_body_orm.png` | 1024×1024 | |
| `ui_icon_mill.png` | 64×64 | Waterwheel hoặc windmill visible |

---

### BLDG-004 — Lumber Camp

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-004 |
| **Tên & Loại** | Lumber Camp — Trại gỗ, Small building |
| **File GLB** | `building_lumber_camp_base.glb` |
| **Data Config** | `res://data/buildings/lumber_camp.json` — `"size_class": "small"` |
| **Size** | 4×4wu footprint, 2.5wu cao |
| **Priority** | **P0** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Khu tập kết gỗ — log pile lớn và mái che đơn giản. Có cưa và rìu treo tường. Đống gỗ (log pile) là visual marker chính. Không phải nhà kín — open-sided shelter.

**2D Concept:**
- **Palette:** Gỗ tươi `#8A7050`, mái che da/vải `#7A6040`, gỗ cưa fresh `#C0A070`

**3D Model Spec (Small ≤ 1,500 tris):**
- Shelter structure: ~600 tris
- Log pile asset (stacked logs): ~500 tris
- Tools và props: ~400 tris

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `building_lumber_camp_body_albedo.png` | 1024×1024 | Fresh wood + old shelter wood |
| `building_lumber_camp_body_normal.png` | 1024×1024 | |
| `building_lumber_camp_body_orm.png` | 1024×1024 | |
| `ui_icon_lumber_camp.png` | 64×64 | Log pile + axe visible |

---

### BLDG-005 — Mining Camp

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-005 |
| **Tên & Loại** | Mining Camp — Trại khai mỏ, Small building |
| **File GLB** | `building_mining_camp_base.glb` |
| **Data Config** | `res://data/buildings/mining_camp.json` — `"size_class": "small"` |
| **Size** | 4×4wu footprint, 2.5wu cao |
| **Priority** | **P1** |
| **Dependencies** | BLDG-004 (similar shelter structure, share texture) |

**Sketch / Phác Thảo:**
Trại khai mỏ — tương tự Lumber Camp nhưng với vật liệu mỏ. Có xe goòng nhỏ, thùng chứa quặng, đèn dầu. Mái che phủ khu vực drop-off.

**2D Concept:**
- **Palette:** Đất nâu đỏ, kim loại dull, vải bụi bặm
- **Detail:** Ore nuggets trong thùng; xe goòng gỗ; pickaxe + shovel

**3D Model Spec (Small ≤ 1,500 tris):** Tương tự BLDG-004 nhưng props khác

**Texture List:** Tương tự BLDG-004, có thể share base atlas; `ui_icon_mining_camp.png` 64×64

---

### BLDG-006 — Barracks

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-006 |
| **Tên & Loại** | Barracks — Doanh trại, Medium building |
| **File GLB** | `building_barracks_base.glb` |
| **Data Config** | `res://data/buildings/barracks.json` — `"size_class": "medium"` |
| **Size** | 6×6wu footprint, 3.5wu cao |
| **Priority** | **P0** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Doanh trại quân đội — trông functional và militaristic. Mái thấp, tường dày, cửa to đủ cho lính ra vào. Có dây phơi quân trang, bảng mộc binh, võ khí giá (weapon rack) ở ngoài.

**2D Concept:**
- **Palette:** Stone thô + timber `#6A7060`, metal reinforced door `#5A5A5A`
- **Detail:** Biển hiệu kiếm/khiên trên cửa; weapon racks ở ngoài; cờ hiệu nhỏ

**3D Model Spec (Medium ≤ 3,000 tris):**
- Main hall: ~1,800 tris
- Details/props: ~1,200 tris

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `building_barracks_body_albedo.png` | 1024×1024 | Rough stone + timber |
| `building_barracks_body_normal.png` | 1024×1024 | |
| `building_barracks_body_orm.png` | 1024×1024 | |
| `ui_icon_barracks.png` | 64×64 | Sword/shield symbol visible |

---

### BLDG-007 — Archery Range

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-007 |
| **Tên & Loại** | Archery Range — Trường bắn, Medium building |
| **File GLB** | `building_archery_range_base.glb` |
| **Data Config** | `res://data/buildings/archery_range.json` — `"size_class": "medium"` |
| **Size** | 6×6wu footprint, 3.0wu cao |
| **Priority** | **P1** |
| **Dependencies** | BLDG-006 (similar building type) |

**Sketch / Phác Thảo:**
Trường bắn cung — open-sided structure với mái che. Có archery targets (bia bắn) ở ngoài, quiver racks. Trông lighter và more open hơn Barracks.

**2D Concept:**
- **Palette:** Gỗ nhẹ hơn Barracks, mái thấp, targets có màu đỏ/vàng
- **Detail:** Bow rack treo ngoài, target burlap với vòng tròn, mái dạng lean-to

**3D Model Spec (Medium ≤ 3,000 tris):** Open-sided hall + props

**Texture List:** `building_archery_range_body_albedo/normal/orm.png` 1024×1024; `ui_icon_archery_range.png` 64×64 với bow symbol

---

### BLDG-008 — Stable

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-008 |
| **Tên & Loại** | Stable — Chuồng ngựa, Medium building |
| **File GLB** | `building_stable_base.glb` |
| **Data Config** | `res://data/buildings/stable.json` — `"size_class": "medium"` |
| **Size** | 6×6wu footprint, 4.0wu cao |
| **Priority** | **P1** |
| **Dependencies** | BLDG-006 |

**Sketch / Phác Thảo:**
Chuồng ngựa lớn — mái cao để ngựa vừa, ô ngựa riêng biệt. Có cỏ khô (hay bales), máng nước trước cửa, móng ngựa treo tường. Rộng hơn các buildings cùng size class.

**2D Concept:**
- **Palette:** Gỗ ấm `#8A6040`, cỏ khô vàng, đất màu `#8A6050`
- **Detail:** Stall doors (nửa-doors), horseshoe deco, hay bales, water trough

**3D Model Spec (Medium ≤ 3,000 tris):** Wide barn với stalls

**Texture List:** `building_stable_body_albedo/normal/orm.png` 1024×1024; `ui_icon_stable.png` 64×64 với horseshoe/horse symbol

---

### BLDG-009 — Blacksmith

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-009 |
| **Tên & Loại** | Blacksmith — Lò rèn, Medium building |
| **File GLB** | `building_blacksmith_base.glb` |
| **Data Config** | `res://data/buildings/blacksmith.json` — `"size_class": "medium"` |
| **Size** | 6×6wu footprint, 3.5wu cao |
| **Priority** | **P1** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Lò rèn — có ống khói lớn, ánh lửa từ lò nung. Đe (anvil) ngoài trời, weapons trên giá. Emissive map cho lò lửa.

**2D Concept:**
- **Palette:** Stone soot-stained `#5A5450`, metal dark `#4A4A4A`, lửa emissive `#FF8020`
- **Emissive:** Lò lửa glow từ cửa lò; glow nhẹ từ ống khói

**3D Model Spec (Medium ≤ 3,000 tris):** Stone forge building với chimney

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `building_blacksmith_body_albedo.png` | 1024×1024 | Soot-stained stone |
| `building_blacksmith_body_normal.png` | 1024×1024 | |
| `building_blacksmith_body_orm.png` | 1024×1024 | |
| `building_blacksmith_body_emissive.png` | 1024×1024 | Forge glow orange |
| `ui_icon_blacksmith.png` | 64×64 | Hammer + anvil |

---

### BLDG-010 — Watch Tower

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-010 |
| **Tên & Loại** | Watch Tower — Tháp canh, Medium building |
| **File GLB** | `building_watch_tower_base.glb` |
| **Data Config** | `res://data/buildings/watch_tower.json` — `"size_class": "medium"` |
| **Size** | 2×2wu footprint, 6.0wu cao |
| **Priority** | **P1** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Tháp canh hình trụ hoặc vuông cao — MỎNG VÀ CAO là silhouette key. Stone tháp với lỗ châu mai, mái nhọn. Có cung thủ hoặc lính đứng trên đỉnh (baked).

**2D Concept:**
- **Palette:** Stone gray `#7A7870`, mái ngói đỏ hoặc đen, lỗ châu mai tối
- **Detail:** Battlements (răng cưa) trên đỉnh; bậc thang ngoài hoặc ẩn; torch bracket có thể emissive

**3D Model Spec (Medium ≤ 3,000 tris):** Tall cylindrical/square tower, may share stone textures

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `building_watch_tower_body_albedo.png` | 1024×1024 | Cut stone |
| `building_watch_tower_body_normal.png` | 1024×1024 | Stone block mortar lines |
| `building_watch_tower_body_orm.png` | 1024×1024 | |
| `ui_icon_watch_tower.png` | 64×64 | Tall tower profile |

---

### BLDG-011 — Castle

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-011 |
| **Tên & Loại** | Castle — Lâu đài, Large building, công trình đắt nhất |
| **File GLB** | `building_castle_base.glb` |
| **Data Config** | `res://data/buildings/castle.json` — `"size_class": "large"` |
| **Size** | 10×10wu footprint, 8.0wu cao |
| **Priority** | **P2** |
| **Dependencies** | BLDG-010 (reuse tower elements) |

**Sketch / Phác Thảo:**
Lâu đài hùng vĩ — công trình IMPOSING nhất trong game. Nhiều tháp canh tại 4 góc, tường thành cao, cổng lớn với portcullis. Phải nhìn thấy từ minimap khi zoom out. Cờ civ bay trên đỉnh tháp chính.

**2D Concept:**
- **Palette:** Dressed stone sáng hơn Watch Tower, cờ màu civ nổi bật
- **Detail:** Cổng thành lớn, portcullis sắt, machicolations (lỗ đổ dầu), banner poles

**3D Model Spec (Large ≤ 6,000 tris):**
- Keep (tháp chính): ~2,000 tris
- Outer walls: ~1,500 tris
- Corner towers (4): ~1,500 tris total
- Gate + details: ~1,000 tris

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `building_castle_walls_albedo.png` | 1024×1024 | Dressed stone, aged |
| `building_castle_walls_normal.png` | 1024×1024 | Block patterns |
| `building_castle_walls_orm.png` | 1024×1024 | |
| `building_castle_gate_albedo.png` | 1024×1024 | Gate + portcullis iron |
| `building_castle_gate_normal.png` | 1024×1024 | |
| `building_castle_gate_orm.png` | 1024×1024 | Iron metallic 0.7 |
| `ui_icon_castle.png` | 64×64 | Isometric castle silhouette |

---

### BLDG-012 — Monastery

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-012 |
| **Tên & Loại** | Monastery — Tu viện, Relic win condition, Medium building |
| **File GLB** | `building_monastery_base.glb` |
| **Data Config** | `res://data/buildings/monastery.json` — `"size_class": "medium"` |
| **Size** | 6×6wu footprint, 5.0wu cao |
| **Priority** | **P2** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Tu viện yên tĩnh, tinh tế — khác hẳn military buildings. Cross motif (Byzantine) hoặc pagoda (Việt Nam/Nhật) hoặc stupa (Mông Cổ). Có sân trong nhỏ, cửa sổ kính màu đơn giản (subtle emissive), chuông tháp nhỏ.

**2D Concept:**
- **Palette:** Stone sáng hơn military buildings, có vàng nhẹ ở trang trí
- **Emissive:** Kính màu glow mờ, nến bên trong
- **Variant:** Mỗi civ có architectural style riêng biệt

**3D Model Spec (Medium ≤ 3,000 tris):** Religious building với bell tower

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `building_monastery_body_albedo.png` | 1024×1024 | Light stone + decorative elements |
| `building_monastery_body_normal.png` | 1024×1024 | |
| `building_monastery_body_orm.png` | 1024×1024 | |
| `building_monastery_body_emissive.png` | 1024×1024 | Candles + stained glass glow |
| `ui_icon_monastery.png` | 64×64 | Cross/pagoda/stupa icon |

---

### BLDG-013 — University

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-013 |
| **Tên & Loại** | University — Đại học/thư viện, Large building |
| **File GLB** | `building_university_base.glb` |
| **Data Config** | `res://data/buildings/university.json` — `"size_class": "large"` |
| **Size** | 6×6wu footprint, 4.5wu cao |
| **Priority** | **P2** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Thư viện/học viện — trông prestigious và intellectual. Columns hoặc arched windows. Có globe/astrolabe decoration bên ngoài. Bookshelf thấp thoáng qua cửa sổ.

**2D Concept:**
- **Palette:** Fine white-gray stone, bronze fixtures, warm interior light emissive
- **Detail:** Astronomical instruments (astrolabe, globe) as props; open book motif

**3D Model Spec (Large ≤ 6,000 tris):** Academic building với đặc trưng arched windows

**Texture List:** `building_university_body_albedo/normal/orm/emissive.png` 1024×1024; `ui_icon_university.png` 64×64 với open book icon

---

### BLDG-014 — Siege Workshop

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-014 |
| **Tên & Loại** | Siege Workshop — Xưởng công thành, Medium building |
| **File GLB** | `building_siege_workshop_base.glb` |
| **Data Config** | `res://data/buildings/siege_workshop.json` — `"size_class": "medium"` |
| **Size** | 6×6wu footprint, 4.0wu cao |
| **Priority** | **P1** |
| **Dependencies** | BLDG-006 |

**Sketch / Phác Thảo:**
Xưởng chế tạo công thành — có workshop feel lớn với mái cao. Gỗ lớn (timber) đặt xung quanh, wheel và rope props. Có hình nhỏ trebu mini hoặc ram đang được chế tác.

**2D Concept:**
- **Palette:** Heavy timber dark `#5A4020`, metal dark, sawdust/wood chips trên đất
- **Detail:** Oversized workbenches, heavy rope, catapult arm đang chế tác

**3D Model Spec (Medium ≤ 3,000 tris):** Large workshop hall với props

**Texture List:** `building_siege_workshop_body_albedo/normal/orm.png` 1024×1024; `ui_icon_siege_workshop.png` 64×64 với trebuchet mini icon

---

### BLDG-015 — Market

| Mục | Chi Tiết |
|---|---|
| **ID** | BLDG-015 |
| **Tên & Loại** | Market — Chợ thương mại, Medium building |
| **File GLB** | `building_market_base.glb` |
| **Data Config** | `res://data/buildings/market.json` — `"size_class": "medium"` |
| **Size** | 6×6wu footprint, 3.5wu cao |
| **Priority** | **P1** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Chợ sầm uất — open market với mái che. Có nhiều stalls, hàng hóa (thùng, túi, vải màu), banner quảng cáo. Màu sắc ĐA DẠNG nhất trong tất cả buildings — trông vui vẻ và thịnh vượng.

**2D Concept:**
- **Palette:** Vải màu phong phú — đỏ, vàng, xanh dương cho awnings; stone base
- **Detail:** Merchant stalls với hàng hóa; đèn lồng; coins/scales as props

**3D Model Spec (Medium ≤ 3,000 tris):** Open market hall với stalls và props

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `building_market_body_albedo.png` | 1024×1024 | Colorful awnings, stone base |
| `building_market_body_normal.png` | 1024×1024 | |
| `building_market_body_orm.png` | 1024×1024 | Fabric roughness 0.9 |
| `ui_icon_market.png` | 64×64 | Coin + scale icon |

---

## Resource Nodes

> **Lưu ý chung:** Mỗi resource node cần **3 depletion states**: Full (100%), Half (~50%), Depleted (<10%). Tối đa 500 tris/mesh.

---

### RES-001 — Gold Mine

| Mục | Chi Tiết |
|---|---|
| **ID** | RES-001 |
| **Tên & Loại** | Gold Mine — Mỏ vàng, resource node |
| **File GLB** | `resource_gold_mine_full.glb`, `resource_gold_mine_half.glb`, `resource_gold_mine_depleted.glb` |
| **Priority** | **P0** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Cụm đá nhô lên với vein vàng lóng lánh — không quá fantasy, giữ naturalistic. Có đất vàng xung quanh gốc.

**2D Concept:**
- **Full:** Rock cluster với nhiều vein vàng, tươi sáng
- **Half:** Vein vàng ít hơn, đá bắt đầu có vết khai thác
- **Depleted:** Rock nhạt, vein vàng gần hết, nhiều vết đào

**3D Model Spec (≤ 500 tris mỗi state):** Rock cluster organic với vein geometry

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `resource_gold_mine_albedo.png` | 512×512 | Rock + gold vein color |
| `resource_gold_mine_normal.png` | 512×512 | Jagged rock normal |
| `resource_gold_mine_orm.png` | 512×512 | Gold vein metallic 0.9 |

---

### RES-002 — Stone Mine

| Mục | Chi Tiết |
|---|---|
| **ID** | RES-002 |
| **Tên & Loại** | Stone Mine — Mỏ đá, resource node |
| **File GLB** | `resource_stone_mine_full.glb`, `_half.glb`, `_depleted.glb` |
| **Priority** | **P1** |
| **Dependencies** | RES-001 (share rock base texture) |

**Sketch / Phác Thảo:**
Boulder cluster lớn màu xám — to hơn Gold Mine. Có vết đục và mảnh đá vỡ xung quanh.

**2D Concept:**
- **Palette:** Warm gray `#808070`, moss green spots `#506040`
- **Depletion:** Boulder ngày càng nhỏ hơn và có nhiều vết cắt thẳng

**3D Model Spec (≤ 500 tris):** Large boulder cluster, progressively smaller

**Texture List:** `resource_stone_mine_albedo/normal/orm.png` 512×512 — có thể share với RES-001 rock base

---

### RES-003 — Tree (Lá + Trụi)

| Mục | Chi Tiết |
|---|---|
| **ID** | RES-003 |
| **Tên & Loại** | Tree — Cây gỗ (đầy đủ và trụi lá), resource node + terrain |
| **File GLB** | `resource_tree_full.glb`, `resource_tree_half.glb`, `resource_tree_stump.glb` |
| **Priority** | **P0** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Cây lá rộng kiểu oak/elm — không phải pine hay tropical. Có 2 LOD hướng:
- **Full tree:** Tán lá full, thân cây to
- **Half chopped:** Cành lá thưa, thân có vết chặt
- **Stump:** Chỉ còn gốc cây với vết chặt

**2D Concept:**
- **Palette:** Tán lá autumn palette `#6A8020` base, `#C0A030` highlights; thân `#704020`
- **Lá:** Billboard planes (không phải geometry dense) — alpha cutout leaves

**3D Model Spec (≤ 500 tris):**
- Trunk: ~150 tris — organic, không perfect cylinder
- Branch structure: ~100 tris
- Leaf planes (billboards): ~250 tris — alpha cutout

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `resource_tree_trunk_albedo.png` | 512×512 | Bark texture, warm brown |
| `resource_tree_trunk_normal.png` | 512×512 | Deep bark grain |
| `resource_tree_trunk_orm.png` | 512×512 | |
| `resource_tree_leaves_albedo.png` | 512×512 | Leaf color + alpha channel cutout |
| `resource_tree_leaves_normal.png` | 512×512 | Leaf surface normal |

---

### RES-004 — Berry Bush

| Mục | Chi Tiết |
|---|---|
| **ID** | RES-004 |
| **Tên & Loại** | Berry Bush — Bụi berry, food resource node |
| **File GLB** | `resource_berry_bush_full.glb`, `_half.glb`, `_depleted.glb` |
| **Priority** | **P1** |
| **Dependencies** | RES-003 (share leaf billboard technique) |

**Sketch / Phác Thảo:**
Bụi thấp rậm rạp với berries đỏ/tím rõ ràng. Phải nhận ra là "food source" ngay lập tức nhờ màu berry nổi bật. Depletion: berries ít dần, lá bắt đầu héo.

**2D Concept:**
- **Palette:** Lá xanh đậm `#406030`, berries đỏ/tím `#8A2040` — contrast cao để đọc được
- **Full state:** Berry clusters dày đặc

**3D Model Spec (≤ 500 tris):** Low bush với berry particle planes

**Texture List:** `resource_berry_bush_albedo/normal/orm.png` 512×512; berries alpha planes

---

### RES-005 — Deer

| Mục | Chi Tiết |
|---|---|
| **ID** | RES-005 |
| **Tên & Loại** | Deer — Hươu, food resource, animated |
| **File GLB** | `resource_deer_base_lod0.glb`, `_lod1.glb`, `_lod2.glb` |
| **Priority** | **P1** |
| **Dependencies** | Không có |

**Sketch / Phác Thảo:**
Hươu trung bình (không phải elk — nhỏ hơn) — dáng mảnh mai, cảnh giác. Trông như "prey animal" — mắt to, tai dựng. Đực có sừng nhỏ. Khi bị tấn công chạy trước khi chết.

**2D Concept:**
- **Palette:** Nâu ấm `#9A7040`, bụng kem `#D0B090`, sừng muted brown
- **Detail:** Texture fur spotted nhẹ; mắt dark và expressive

**3D Model Spec (≤ 500 tris, treat như unit):**
- LOD0: 450 tris — full deer anatomy
- LOD1: 200 tris — simplified
- LOD2: 80 tris — deer blob với sừng stub

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `resource_deer_body_albedo.png` | 512×512 | Fur texture, warm brown |
| `resource_deer_body_normal.png` | 512×512 | Fur direction normal |
| `resource_deer_body_orm.png` | 512×512 | |

**Animation List:**

| Clip | FPS | Loop | Mô Tả |
|---|---|---|---|
| `anim_idle` | 30 | ✅ Loop | Ăn cỏ, ngẩng đầu cảnh giác |
| `anim_walk` | 24 | ✅ Loop | Trot nhẹ nhàng; walk cycle tại chỗ |
| `anim_die` | 24 | ❌ One-shot | Khuỵu xuống, đổ sang bên |

---

## Terrain Props

> Terrain props là static meshes — không có LOD bắt buộc, không có animation. Poly budget flexible (ưu tiên thấp).

---

### PROP-001 — Grass Base

| Mục | Chi Tiết |
|---|---|
| **ID** | PROP-001 |
| **Tên & Loại** | Grass Base — Texture terrain cỏ base |
| **File GLB** | `terrain_grass_base.glb` (hoặc texture-only) |
| **Priority** | **P0** |
| **Dependencies** | Không có |

**Sketch:** Terrain grass texture tile — seamless, không nổi texture seam. Màu `#5A7A3A` base với variation nhẹ.

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `terrain_grass_base_albedo.png` | 2048×2048 | Seamless grass tile, warm green |
| `terrain_grass_base_normal.png` | 2048×2048 | Blade normals subtle |
| `terrain_grass_base_orm.png` | 2048×2048 | Roughness cao 0.9 |

---

### PROP-002 — Rocky Terrain

| Mục | Chi Tiết |
|---|---|
| **ID** | PROP-002 |
| **Tên & Loại** | Rocky Terrain — Đất đá cho terrain variation |
| **File GLB** | `terrain_rocky_base.glb` |
| **Priority** | **P2** |
| **Dependencies** | PROP-001 |

**Sketch:** Rock outcrop small — dùng để break up monotonous terrain. 3–5 small rock variants.

**Texture List:** `terrain_rocky_albedo/normal/orm.png` 2048×2048; share với RES-001/002 rock textures nếu phù hợp

---

### PROP-003 — Water Plane

| Mục | Chi Tiết |
|---|---|
| **ID** | PROP-003 |
| **Tên & Loại** | Water Plane — Mặt nước (river/lake) |
| **File GLB** | `terrain_water_plane.glb` |
| **Priority** | **P1** |
| **Dependencies** | Không có |

**Sketch:** Flat plane với animated scroll shader — không phải geometry waves. Có reflection nhẹ.

**Texture List:**

| Map | Kích Thước | Ghi Chú |
|---|---|---|
| `terrain_water_normal.png` | 512×512 | Ripple normal map, dùng UV scroll animation |
| `terrain_water_foam_albedo.png` | 256×256 | Foam texture cho edge |

---

### PROP-004 — Fallen Log

| Mục | Chi Tiết |
|---|---|
| **ID** | PROP-004 |
| **Tên & Loại** | Fallen Log — Cây đổ, terrain decoration |
| **File GLB** | `terrain_fallen_log_base.glb` |
| **Priority** | **P2** |
| **Dependencies** | RES-003 (share bark texture) |

**Sketch:** Log nằm ngang, có rễ cây lộ ra, moss mọc lên. Dùng để decoration terrain và làm chokepoint nhỏ.

**3D Model Spec:** ≤ 300 tris; share bark texture với cây

---

### PROP-005 — Boulder

| Mục | Chi Tiết |
|---|---|
| **ID** | PROP-005 |
| **Tên & Loại** | Boulder — Tảng đá lớn, terrain obstacle |
| **File GLB** | `terrain_boulder_base.glb` |
| **Priority** | **P2** |
| **Dependencies** | RES-002 (share stone texture) |

**Sketch:** Tảng đá tròn lớn — organic shape, không geometric. Dùng làm natural obstacle trên map.

**3D Model Spec:** ≤ 300 tris; share stone texture với mining nodes

---

## VFX Meshes

> VFX meshes là geometry đơn giản dùng với particle systems hoặc làm base projectile. Không cần LOD; poly count tự do (nhỏ nhất có thể).

---

### VFX-001 — Arrow Projectile

| Mục | Chi Tiết |
|---|---|
| **ID** | VFX-001 |
| **Tên & Loại** | Arrow Projectile — Mũi tên bay |
| **File GLB** | `vfx_arrow_projectile.glb` |
| **Priority** | **P2** |
| **Dependencies** | UNIT-004, UNIT-007 |

**Sketch:** Mũi tên đơn giản — shaft dài, arrowhead nhỏ, feathers phía sau. Poly count cực thấp vì có thể hàng chục arrows trên màn hình cùng lúc.

**3D Model Spec:** ≤ 50 tris — cylinder shaft + cone tip + flat planes cho feathers

**Texture List:** `vfx_arrow_albedo.png` 128×128 — wood shaft + metal tip

---

### VFX-002 — Trebuchet Stone

| Mục | Chi Tiết |
|---|---|
| **ID** | VFX-002 |
| **Tên & Loại** | Trebuchet Stone — Đá bắn từ máy trebuchet |
| **File GLB** | `vfx_trebuchet_stone.glb` |
| **Priority** | **P2** |
| **Dependencies** | UNIT-014 |

**Sketch:** Tảng đá tròn irregular — không perfect sphere. Đủ to để nhìn thấy khi bay.

**3D Model Spec:** ≤ 100 tris — lumpy sphere với texture đá thô

**Texture List:** `vfx_trebuchet_stone_albedo.png` 128×128 — rough rock

---

### VFX-003 — Construction Scaffold

| Mục | Chi Tiết |
|---|---|
| **ID** | VFX-003 |
| **Tên & Loại** | Construction Scaffold — Giàn giáo công trường |
| **File GLB** | `vfx_construction_scaffold.glb` |
| **Priority** | **P2** |
| **Dependencies** | Tất cả buildings |

**Sketch:** Giàn giáo gỗ modular — dùng overlay lên buildings đang xây. Có thể là single mesh wrap around building, hoặc corner post system.

**3D Model Spec:** ≤ 200 tris — simple timber frame scaffold; share lumber texture

**Texture List:** Share với BLDG-004 lumber texture

---

## Bảng Tổng Hợp Workload

### Tổng Số Assets Theo Category

| Category | Số Lượng Assets | Số File GLB | Notes |
|---|---|---|---|
| Units | 14 | 42 (14 × 3 LODs) + 2 extra cho Trebuchet | Cavalry cần horse+rider |
| Buildings | 15 | 15 | Không bắt buộc LOD |
| Resource Nodes | 5 | 13 (Deer 3 LOD + 4 nodes × 3 depletion states) | |
| Terrain Props | 5 | 5 | Static meshes |
| VFX Meshes | 3 | 3 | |
| **TỔNG** | **42** | **~80 file GLB** | |

---

### Tổng Số Animation Clips Ước Tính

| Category | Clips/Asset | Tổng Clips |
|---|---|---|
| Infantry units (non-cavalry, non-siege) | 4 clips/unit × 9 units | ~36 |
| Villager | 5 clips | 5 |
| Cavalry units (Scout, Knight, HeavyCavArcher, Paladin) | 4 clips × 4 | 16 |
| Battering Ram | 4 clips | 4 |
| Trebuchet | 6 clips | 6 |
| Deer | 3 clips | 3 |
| **TỔNG** | | **~70 animation clips** |

---

### Tổng Số Texture Maps

| Category | Maps/Asset | Tổng Maps |
|---|---|---|
| Units (infantry) — 4 maps avg | ~4 × 10 | ~40 |
| Units (cavalry) — 6 maps avg | ~6 × 4 | ~24 |
| Units (siege) | ~4 + ~4 | ~8 |
| Buildings — 3–4 maps avg | ~3.5 × 15 | ~52 |
| Resource nodes — 3 maps avg | ~3 × 5 | ~15 |
| Terrain + VFX — misc | ~12 | ~12 |
| UI Icons (64×64 PNG) | 1/asset | ~42 |
| **TỔNG** | | **~193 texture files** |

---

### Ước Tính Giờ Làm Theo Role

| Role | Task | Giờ/Asset | Tổng Giờ Ước Tính |
|---|---|---|---|
| **Concept Artist** | 2D concept + variant cho 4 civs | 4h/unit, 2h/building | ~120h |
| **3D Modeler** | Model LOD0–2 (units) hoặc single mesh (buildings) | 12h/unit, 8h/building | ~300h |
| **Texture Artist** | PBR textures (Albedo + Normal + ORM + optional Emissive) | 6h/unit, 5h/building | ~200h |
| **Animator** | Tất cả animation clips | 4h/clip | ~280h |
| **Technical Artist** | Export, import settings, validate, scene setup | 2h/asset | ~84h |
| **UI Artist** | Icons 64×64 cho atlas | 1h/icon | ~42h |
| **TỔNG** | | | **~1,026h (~6 tháng 1 artist, ~3 tháng team 2)** |

---

### Production Schedule 8 Tuần Gợi Ý

| Tuần | Focus | Deliverables |
|---|---|---|
| **Tuần 1–2** | P0 Units — Prototype | Villager, Militiaman, Spearman, Archer hoàn chỉnh LOD0 + textures + anim. Establish style guide. |
| **Tuần 3–4** | P0 Buildings + Resources | Town Center, Barracks, House, Tree, Gold Mine. Icon atlas bắt đầu. |
| **Tuần 5–6** | P1 Units — Feudal/Castle | Man-at-Arms, Scout Cavalry, Crossbowman, Knight, Long Swordsman. Horse rig template. |
| **Tuần 7** | P1 Buildings + Remaining Resources | Archery Range, Stable, Blacksmith, Watch Tower, Siege Workshop, Market, Stone Mine, Berry Bush, Deer. |
| **Tuần 8** | Polish + P2 bắt đầu + Validation | LOD1/LOD2 cho tất cả P0/P1. Chạy Asset Validator toàn bộ. Bắt đầu P2 (Champion, Paladin nếu còn thời gian). |

> **Sau 8 tuần:** P2 assets (Trebuchet, Castle, University, Monastery, terrain props, VFX meshes) tiếp tục trong sprint tiếp theo.

---

## Thứ Tự Sản Xuất Khuyến Nghị

### P0 — Làm Ngay (Prototype Playable)

> Mục tiêu: Có đủ assets để chạy 1 ván game prototype cơ bản (spawn → gather → build → fight).

| Asset ID | Tên | Lý Do |
|---|---|---|
| UNIT-001 | Villager | Unit đầu tiên spawn, thiếu không chơi được |
| UNIT-002 | Militiaman | Unit quân sự đầu tiên |
| UNIT-003 | Spearman | Counter cavalry, cần cho rock-paper-scissors |
| UNIT-004 | Archer | Ranged unit, không thể thiếu |
| BLDG-001 | Town Center | Không có TC = không có game |
| BLDG-002 | House | Cần cho population cap |
| BLDG-006 | Barracks | Train unit đầu tiên |
| RES-003 | Tree | Nguồn Wood đầu tiên |
| RES-001 | Gold Mine | Nguồn Gold cần thiết từ mid-game |
| PROP-001 | Grass Base | Terrain base, bắt buộc |

**Ưu tiên trong P0:** Villager và Town Center trước tất cả — không có 2 asset này game không chạy được dù một giây.

---

### P1 — Phase 2 (Game Có Chiều Sâu)

> Mục tiêu: Full unit roster Feudal + Castle Age, buildings đủ cho economy và military cơ bản.

| Assets | Ghi Chú |
|---|---|
| UNIT-005 Man-at-Arms | Upgrade path |
| UNIT-006 Scout Cavalry | Fast unit, early scouting |
| UNIT-007 Crossbowman | Range upgrade |
| UNIT-008 Knight | Mid-game power spike |
| UNIT-009 Long Swordsman | Infantry upgrade |
| UNIT-010 Heavy Cav Archer | Cavalry range |
| UNIT-011 Battering Ram | Siege necessary |
| UNIT-012 Champion | Imperial infantry |
| UNIT-013 Paladin | Imperial cavalry |
| BLDG-003 Mill | Food economy |
| BLDG-004 Lumber Camp | Wood economy |
| BLDG-007 Archery Range | Train archers |
| BLDG-008 Stable | Train cavalry |
| BLDG-009 Blacksmith | Upgrades |
| BLDG-010 Watch Tower | Defense |
| BLDG-014 Siege Workshop | Siege units |
| BLDG-015 Market | Trade system |
| BLDG-005 Mining Camp | Resource economy |
| RES-002 Stone Mine | Stone resource |
| RES-004 Berry Bush | Food resource |
| RES-005 Deer | Food resource |
| PROP-003 Water Plane | Terrain feature |

---

### P2 — Có Thể Làm Sau Khi Gameplay Chạy Được

> Mục tiêu: Polish và các features nâng cao (Relic win, Wonder race, Imperial endgame).

| Assets | Ghi Chú |
|---|---|
| UNIT-014 Trebuchet | Imperial siege — complex nhất |
| BLDG-011 Castle | Tốn 650 Stone, xuất hiện muộn |
| BLDG-012 Monastery | Chỉ cần cho Relic win condition |
| BLDG-013 University | Late-game research |
| PROP-002 Rocky Terrain | Terrain variation — nice to have |
| PROP-004 Fallen Log | Terrain decoration |
| PROP-005 Boulder | Terrain obstacle |
| VFX-001 Arrow Projectile | VFX polish |
| VFX-002 Trebuchet Stone | VFX polish |
| VFX-003 Construction Scaffold | Construction VFX |

---

*Tài liệu này là living document — cập nhật khi có thêm yêu cầu từ game design hoặc khi schedule thay đổi.*
*Mọi câu hỏi về pipeline validation: xem `art-pipeline/requirements.md` Requirement 14 (Asset Validator).*

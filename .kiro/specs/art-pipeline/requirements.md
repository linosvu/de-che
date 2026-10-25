# Requirements Document

## Introduction

**art-pipeline** định nghĩa toàn bộ quy trình sản xuất và tích hợp asset 3D cho game Chiến Lược Thời Gian Thực (RTS) 3D lấy cảm hứng từ Age of Empires 2, xây dựng trên **Godot 4**. Quy trình bắt đầu từ **Blender** (modeling, rigging, texturing, animation) và kết thúc khi asset hoạt động đúng trong engine Godot 4 dưới scene tree của game-core.

Camera nhìn từ trên xuống nghiêng ~45–60° và yêu cầu tối đa 500 Unit + 200 Building trên màn hình cùng lúc đòi hỏi pipeline quản lý chặt chẽ polygon budget, LOD, texture size và convention đặt tên để đảm bảo hiệu năng ≥30 FPS và pipeline tự động hóa được.

Spec này bao gồm: naming convention, polygon budget theo LOD, texture specification, animation requirements, export settings Blender → Godot 4, cấu trúc tích hợp scene, và checklist chất lượng. Schema JSON dùng chung với gameplay nằm ở `../interface-contract.md` mục 6. Multiplayer networking và gameplay logic là các spec riêng biệt. Node scene không điều khiển vị trí unit.

---

## Glossary

- **Asset_Pipeline**: Toàn bộ quy trình tạo ra, kiểm tra chất lượng, export, và tích hợp asset 3D từ Blender vào Godot 4.
- **Blender_Scene**: File `.blend` là nguồn chính (source of truth) cho mọi mesh, rig, và animation; không chỉnh sửa trực tiếp `.glb` sau khi export.
- **GLB_File**: File nhị phân định dạng GLTF 2.0 (`.glb`) — định dạng export duy nhất được chấp nhận từ Blender sang Godot 4.
- **LOD** (Level of Detail): Phiên bản mesh với mức độ chi tiết khác nhau dựa trên khoảng cách camera; LOD0 là chi tiết nhất, LOD2 là đơn giản nhất.
- **LOD0**: Mesh chất lượng cao, dùng khi Unit/Building cách camera dưới 20 world units.
- **LOD1**: Mesh trung bình, dùng khi khoảng cách camera từ 20 đến 60 world units.
- **LOD2**: Mesh đơn giản nhất, dùng khi khoảng cách camera trên 60 world units.
- **Tris**: Tam giác (triangle) — đơn vị đo độ phức tạp của mesh; polygon budget tính bằng tris.
- **PBR** (Physically Based Rendering): Workflow kết xuất dựa trên vật lý, sử dụng Albedo, Normal, và ORM map.
- **Albedo_Map**: Texture màu cơ bản của vật liệu, không chứa thông tin ánh sáng.
- **Normal_Map**: Texture mã hóa thông tin pháp tuyến bề mặt (bump detail), định dạng OpenGL.
- **ORM_Map**: Texture kết hợp 3 kênh: R = Occlusion (che khuất môi trường), G = Roughness (độ nhám), B = Metallic (độ kim loại).
- **Emissive_Map**: Texture định nghĩa vùng tự phát sáng của vật liệu (đèn, lửa, phép thuật).
- **Texture_Atlas**: Một texture lớn ghép nhiều icon/sprite nhỏ lại để giảm draw calls.
- **UV_Map**: Tọa độ 2D ánh xạ texture lên bề mặt mesh 3D.
- **UV2_Map**: Kênh UV phụ dùng riêng cho lightmap baking; cho phép overlap không cùng vùng với UV1.
- **Root_Motion**: Không dùng trong v1. `anim_walk` đứng tại chỗ. Simulation ghi vị trí; `WorldRenderer` gán lên node.
- **AnimationPlayer**: Node Godot 4 phát animation; được đặt trong scene `.tscn` của mỗi Unit/Building.
- **Impact_Frame**: Frame trong animation tấn công tại đó sát thương được áp dụng; phải được đánh dấu rõ bằng Animation Track trong Godot.
- **Asset_Validator**: Script GDScript hoặc công cụ Python chạy kiểm tra tự động các tiêu chuẩn pipeline (tên file, tris count, UV, scale) trước khi commit asset vào repository.
- **Godot_Import_Settings**: Cấu hình trong file `.import` của Godot kiểm soát cách engine xử lý `.glb` (LOD generation, shadow, compression).
- **CollisionShape3D**: Node Godot 4 định nghĩa vùng va chạm vật lý; luôn được tạo thủ công trong Godot scene, không export từ Blender.
- **Origin_Point**: Điểm gốc (pivot) của mesh trong Blender, tương ứng với vị trí `position` của node trong Godot.
- **Apply_Scale**: Thao tác `Ctrl+A → Scale` trong Blender để reset scale về (1,1,1) trước khi export, tránh scale bất thường trong Godot.
- **Hard_Edge**: Cạnh mesh có pháp tuyến không được làm mượt (creased/marked sharp), tạo ra góc cứng rõ ràng trong kết xuất.
- **Smooth_Normal**: Pháp tuyến được nội suy giữa các đỉnh liền kề, tạo bề mặt trông mượt hơn số polygon thực.
- **UV_Island_Padding**: Khoảng cách tối thiểu (tính bằng pixel) giữa các UV island trong texture atlas để tránh bleeding khi mip-map.
- **N-gon**: Polygon có từ 5 cạnh trở lên; N-gon nhiều hơn 6 cạnh bị cấm vì có thể tạo artifact khi triangulate.
- **Loose_Geometry**: Các đỉnh, cạnh, hoặc face không kết nối với mesh chính; gây lãng phí và artifact rendering.
- **Duplicate_Vertex**: Hai đỉnh tại cùng tọa độ — gây lỗi normals và tăng tris không cần thiết.
- **World_Unit**: Đơn vị đo khoảng cách trong Godot (= 1 meter Godot = 1 Blender unit sau Apply Scale).
- **DDS_BC7**: Định dạng texture nén GPU (Block Compression 7) — chất lượng cao, dùng khi đóng gói game export.
- **Forward_Axis**: Trục xác định hướng "phía trước" của mesh khi export; pipeline dùng `-Z` (Blender default).
- **Asset_Category**: Nhóm phân loại asset trong tên file: `unit`, `building`, `resource`, `terrain`, `vfx`, `ui_icon`.

---

## Requirements

### Requirement 1: Naming Convention — File Asset

**User Story:** Là một artist hoặc lập trình viên, tôi muốn mọi file asset tuân theo cùng một quy ước đặt tên, để tự động hóa import, tìm kiếm asset, và phát hiện lỗi naming bằng script mà không cần review thủ công từng file.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL yêu cầu mọi file `.glb` tuân theo mẫu tên: `[category]_[name]_[variant]_[lod].glb`, trong đó `category` thuộc tập {`unit`, `building`, `resource`, `terrain`, `vfx`, `ui_icon`}, `name` và `variant` là chuỗi chữ thường không dấu chỉ gồm ký tự `[a-z0-9_]`, và `lod` thuộc tập {`lod0`, `lod1`, `lod2`} — trường `lod` bắt buộc với asset có nhiều cấp LOD, tùy chọn với asset không dùng LOD.
2. THE Asset_Pipeline SHALL yêu cầu file icon UI (PNG 64×64 cho HUD) theo mẫu: `ui_icon_[name].png`, đặt tại `res://assets/ui/icons/`.
3. THE Asset_Pipeline SHALL yêu cầu file texture theo mẫu: `[asset_name]_[map_type].png`, trong đó `map_type` thuộc tập {`albedo`, `normal`, `orm`, `emissive`}.
4. IF tên file `.glb` không khớp với mẫu quy định, THEN THE Asset_Validator SHALL ghi nhận lỗi định dạng tên, liệt kê tên file vi phạm và mẫu mong đợi, không cho phép file đó vào thư mục `res://assets/` của repository.
5. THE Asset_Pipeline SHALL phân biệt hoa-thường trong tên file: tất cả ký tự phải là chữ thường; IF phát hiện ký tự hoa trong tên file asset, THEN THE Asset_Validator SHALL báo lỗi.

---

### Requirement 2: Naming Convention — Bone và Animation

**User Story:** Là một animator và lập trình viên, tôi muốn tên bone và animation theo quy ước nhất quán, để code GDScript tham chiếu đến đúng tên khi điều khiển animation từ `AnimationPlayer` mà không bị lỗi node-not-found.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL yêu cầu mọi bone trong rig Unit tuân theo mẫu: `bone_[body_part]`, trong đó `body_part` là chuỗi chữ thường, ví dụ: `bone_root`, `bone_spine`, `bone_chest`, `bone_head`, `bone_r_upper_arm`, `bone_r_lower_arm`, `bone_r_hand`, `bone_l_upper_arm`, `bone_l_lower_arm`, `bone_l_hand`, `bone_r_upper_leg`, `bone_r_lower_leg`, `bone_r_foot`, `bone_l_upper_leg`, `bone_l_lower_leg`, `bone_l_foot`.
2. THE Asset_Pipeline SHALL yêu cầu mọi animation clip trong `.glb` tuân theo mẫu: `anim_[state]`, trong đó `state` là chuỗi chữ thường, ví dụ: `anim_idle`, `anim_walk`, `anim_attack`, `anim_die`, `anim_gather`, `anim_carry`.
3. IF một bone trong file `.glb` không theo mẫu `bone_[body_part]`, THEN THE Asset_Validator SHALL báo lỗi tên bone sai quy ước, liệt kê tên bone vi phạm và tên file chứa bone đó.
4. IF một animation clip không theo mẫu `anim_[state]`, THEN THE Asset_Validator SHALL báo lỗi tên animation sai quy ước, liệt kê clip vi phạm và file chứa clip đó.

---

### Requirement 3: Polygon Budget — Unit

**User Story:** Là một artist, tôi muốn biết giới hạn tris cụ thể cho từng LOD của Unit, để mô hình hóa đúng mức chi tiết cần thiết mà không ảnh hưởng đến mục tiêu hiệu năng 500 Unit ≥30 FPS.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL giới hạn tris của Unit LOD0 ở mức tối đa 2,500 tris; LOD0 được dùng khi khoảng cách 3D từ camera đến Unit nhỏ hơn 20 world units.
2. THE Asset_Pipeline SHALL giới hạn tris của Unit LOD1 ở mức tối đa 800 tris; LOD1 được dùng khi khoảng cách 3D từ camera đến Unit từ 20 đến 60 world units (bao gồm cả hai đầu).
3. THE Asset_Pipeline SHALL giới hạn tris của Unit LOD2 ở mức tối đa 200 tris; LOD2 được dùng khi khoảng cách 3D từ camera đến Unit lớn hơn 60 world units.
4. IF tris count của bất kỳ LOD nào vượt quá giới hạn quy định, THEN THE Asset_Validator SHALL báo lỗi vượt budget, ghi nhận tên file, LOD level, số tris thực tế, và giới hạn tối đa, không cho phép file đó pass validation.
5. THE Asset_Pipeline SHALL yêu cầu mỗi Unit type phải có đủ cả ba file LOD (lod0, lod1, lod2) trước khi được tích hợp vào scene `.tscn`; IF thiếu bất kỳ file LOD nào, THEN THE Asset_Validator SHALL báo lỗi thiếu LOD.

---

### Requirement 4: Polygon Budget — Building và Resource

**User Story:** Là một artist, tôi muốn biết giới hạn tris cho Building theo kích thước và Resource node, để tối ưu chi tiết phù hợp với tầm quan trọng và tần suất xuất hiện của từng loại asset.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL phân loại Building theo kích thước và giới hạn tris tương ứng: Building nhỏ (Lumber Camp, Mining Camp, Mill, House) tối đa 1,500 tris; Building vừa (Barracks, Stable, Archery Range, Blacksmith) tối đa 3,000 tris; Building lớn (Town Center, Castle, Cathedral, University) tối đa 6,000 tris.
2. THE Asset_Pipeline SHALL định nghĩa kích thước Building trong file data config `res://data/buildings/[building_name].json` với trường `"size_class": "small" | "medium" | "large"`, dùng làm cơ sở kiểm tra budget.
3. THE Asset_Pipeline SHALL giới hạn tris của Resource node (cây, mỏ vàng, mỏ đá, bụi lúa) ở mức tối đa 500 tris.
4. IF tris count của Building hoặc Resource node vượt quá giới hạn quy định theo size_class, THEN THE Asset_Validator SHALL báo lỗi tương tự Requirement 3.4, bao gồm size_class áp dụng.
5. THE Asset_Pipeline SHALL không bắt buộc LOD cho Building và Resource node; một mesh duy nhất không có LOD suffix là hợp lệ cho Building và Resource.

---

### Requirement 5: Texture Specification — Định Dạng và Kích Thước

**User Story:** Là một artist, tôi muốn biết định dạng và kích thước texture tối đa cho từng loại asset, để tạo texture đủ chi tiết mà không vượt quá ngân sách VRAM cho scene tối đa 500 Unit + 200 Building.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL yêu cầu texture nguồn (working format) lưu dưới dạng PNG; WHEN texture được đóng gói vào bản export cuối, THE Asset_Pipeline SHALL convert sang định dạng DDS/BC7 để nén GPU.
2. THE Asset_Pipeline SHALL sử dụng workflow PBR Metallic-Roughness với 3 loại map bắt buộc: Albedo_Map (RGB, không alpha trừ khi có transparency), Normal_Map (RGB, định dạng OpenGL — Y không bị flip), ORM_Map (R=Occlusion, G=Roughness, B=Metallic).
3. THE Asset_Pipeline SHALL cho phép Emissive_Map là tùy chọn, chỉ dùng cho asset có vùng tự phát sáng (đuốc, cờ hiệu phát sáng, phép thuật).
4. THE Asset_Pipeline SHALL giới hạn kích thước texture Unit ở mức tối đa 512×512 pixel cho mọi loại map (Albedo, Normal, ORM, Emissive).
5. THE Asset_Pipeline SHALL giới hạn kích thước texture Building ở mức tối đa 1024×1024 pixel cho mọi loại map.
6. THE Asset_Pipeline SHALL giới hạn kích thước texture terrain ở mức tối đa 2048×2048 pixel mỗi layer.
7. IF kích thước texture vượt quá giới hạn quy định theo loại asset, THEN THE Asset_Validator SHALL báo lỗi, ghi nhận tên file texture, kích thước thực tế, và giới hạn tối đa.
8. THE Asset_Pipeline SHALL yêu cầu kích thước texture phải là lũy thừa của 2 (512, 1024, 2048) để đảm bảo mip-map generation đúng; IF kích thước không phải lũy thừa 2, THEN THE Asset_Validator SHALL báo lỗi.

---

### Requirement 6: Texture Specification — Unit Icon Atlas

**User Story:** Là một lập trình viên UI, tôi muốn tất cả icon Unit và Building cho HUD nằm trong một texture atlas duy nhất, để giảm thiểu draw calls khi render Selection Panel và Action Bar.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL tạo đúng một Texture_Atlas kích thước 2048×2048 pixel chứa tất cả icon Unit và Building, mỗi icon chiếm ô 64×64 pixel trong atlas.
2. THE Asset_Pipeline SHALL đặt file atlas tại `res://assets/ui/icons/icon_atlas.png` và file JSON metadata đi kèm tại `res://assets/ui/icons/icon_atlas.json`, trong đó JSON liệt kê tên icon và tọa độ UV (x, y, width, height) của từng ô.
3. THE Asset_Pipeline SHALL đặt tên từng icon trong atlas theo mẫu: `ui_icon_[asset_name]` (ví dụ: `ui_icon_militiaman`, `ui_icon_town_center`), khớp với trường `"icon"` trong data config của Unit/Building tương ứng.
4. IF tổng số icon vượt quá số ô tối đa trong atlas 2048×2048 (tối đa 1,024 ô 64×64), THEN THE Asset_Pipeline SHALL tạo thêm atlas bổ sung theo mẫu `icon_atlas_2.png`, `icon_atlas_3.png` và cập nhật JSON metadata tương ứng.
5. WHEN atlas được rebuild (thêm/xóa icon), THE Asset_Pipeline SHALL tự động cập nhật file JSON metadata để tọa độ UV luôn đồng bộ với layout atlas mới nhất; IF JSON không đồng bộ với PNG, THEN THE Asset_Validator SHALL báo lỗi.

---

### Requirement 7: Animation Requirements — Bắt Buộc Cho Mọi Unit

**User Story:** Là một animator, tôi muốn biết chính xác những animation nào bắt buộc phải có cho mỗi loại Unit, để không bỏ sót clip cần thiết và tránh lỗi runtime khi `AnimationPlayer` cố phát animation không tồn tại.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL yêu cầu mọi Unit type có đủ 3 animation bắt buộc: `anim_idle` (looping), `anim_walk` (looping), `anim_die` (one-shot, không loop); IF thiếu bất kỳ clip nào trong ba clip này, THEN THE Asset_Validator SHALL báo lỗi thiếu animation bắt buộc, liệt kê tên clip và tên file `.glb` vi phạm.
2. THE Asset_Pipeline SHALL yêu cầu Unit có khả năng tấn công (Militiaman, Archer, Knight, Trebuchet, v.v.) có thêm animation `anim_attack` (one-shot, không loop); IF thiếu `anim_attack` đối với Unit có trường `"can_attack": true` trong data config, THEN THE Asset_Validator SHALL báo lỗi.
3. THE Asset_Pipeline SHALL yêu cầu Gatherer (Villager khi thu thập tài nguyên) có thêm `anim_gather` (looping) và `anim_carry` (looping khi đang mang tài nguyên); IF thiếu một trong hai clip này đối với Unit có trường `"is_gatherer": true` trong data config, THEN THE Asset_Validator SHALL báo lỗi.
4. THE Asset_Pipeline SHALL yêu cầu animation `anim_idle` và `anim_walk` được đánh dấu `loop = true` trong Godot `AnimationPlayer`; animation `anim_die`, `anim_attack` phải được đánh dấu `loop = false`.
5. WHEN code GDScript của `UnitNode3D` gọi `AnimationPlayer.play("anim_die")`, THE AnimationPlayer SHALL phát đúng animation die của Unit đó mà không báo lỗi `Animation not found`, nghĩa là tên animation trong `.glb` phải khớp chính xác với tên được gọi trong code.

---

### Requirement 8: Animation Requirements — FPS và Root Motion

**User Story:** Là một animator và lập trình viên, tôi muốn animation chạy đúng FPS và walk cycle đứng tại chỗ, để simulation quyết định vị trí unit mà không bị root motion kéo lệch.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL yêu cầu animation `anim_idle` được export tại 30 FPS; animation `anim_walk`, `anim_attack`, `anim_die` được export tại 24 FPS; IF FPS của animation clip sai quy định, THEN THE Asset_Validator SHALL báo lỗi, liệt kê tên clip, FPS thực tế, và FPS yêu cầu.
2. THE Asset_Pipeline SHALL yêu cầu `anim_walk` đứng tại chỗ: `bone_root` không có kênh dịch chuyển. IF clip walk có root translation khác 0, THEN THE Asset_Validator SHALL báo lỗi.
3. THE UnitNode3D SHALL NOT gọi `move_and_slide()` và SHALL NOT đọc root motion để đổi vị trí. `WorldRenderer` gán vị trí từ simulation.
4. THE Asset_Pipeline SHALL cho phép `anim_attack` đánh dấu Impact_Frame để phát VFX. Impact_Frame SHALL NOT gây sát thương và SHALL NOT nằm ở frame 0.
5. THE Asset_Pipeline SHALL yêu cầu toàn bộ animation được export cùng trong một file `.glb` với mesh và rig của Unit đó; không tách animation sang file `.glb` riêng trừ khi được phê duyệt rõ ràng.

---

### Requirement 9: Export Settings — Blender sang Godot 4

**User Story:** Là một artist, tôi muốn có cấu hình export Blender chuẩn để file `.glb` luôn import đúng trong Godot 4 mà không cần chỉnh thủ công sau khi import.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL sử dụng duy nhất định dạng `.glb` (GLTF 2.0 Binary) khi export từ Blender; việc dùng FBX, OBJ, hoặc định dạng khác bị cấm và THE Asset_Validator SHALL từ chối file không phải `.glb`.
2. THE Asset_Pipeline SHALL yêu cầu tỷ lệ đơn vị 1:1: 1 Blender unit = 1 Godot world unit; tỷ lệ export trong Blender GLTF Exporter phải để mặc định `1.0` (không scale khi export).
3. THE Asset_Pipeline SHALL yêu cầu trục forward là `-Z` (Blender default GLTF export); sau khi import vào Godot, mesh Unit phải hướng về phía `+Z` của scene (hướng camera nhìn xuống mặc định).
4. THE Asset_Pipeline SHALL yêu cầu Godot import settings (file `.import`) cho mỗi `.glb` Unit phải đặt `generate_lods = false` (LOD là file riêng lod0/lod1/lod2), `create_shadow_meshes = true` trên lod0 và `false` trên lod1/lod2, `import_as_skeleton_bones_only = false`.
5. THE Asset_Pipeline SHALL yêu cầu Godot import settings cho `.glb` Building phải bật: `create_shadow_meshes = true`, `generate_lods = false` (Building không dùng LOD tự động — LOD đã quản lý bằng file riêng nếu cần).
6. IF file `.glb` sau khi import vào Godot có scale khác (1, 1, 1) trên node gốc, THEN THE Asset_Validator SHALL báo lỗi scale sai, yêu cầu artist thực hiện Apply Scale trong Blender trước khi export lại.
7. THE Asset_Pipeline SHALL không export CollisionShape từ Blender; mọi `CollisionShape3D` phải được tạo thủ công trong Godot scene `.tscn` tương ứng.

---

### Requirement 10: Chất Lượng Mesh — UV và Normals

**User Story:** Là một artist, tôi muốn có tiêu chuẩn rõ ràng về UV và normals để tránh artifact rendering khi texture được áp dụng và khi engine tạo mip-map.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL yêu cầu UV1 (kênh UV chính dùng cho PBR texture) không có island overlap: không có hai UV island nào chiếm cùng vùng không gian trong khoảng [0,1]×[0,1], trừ các trường hợp đối xứng có chủ đích (mirrored UV) được ghi chú trong comment Blender.
2. THE Asset_Pipeline SHALL yêu cầu UV island padding tối thiểu 2 pixel tại kích thước texture tối đa của loại asset đó (512px cho Unit, 1024px cho Building); IF padding nhỏ hơn 2 pixel, THEN THE Asset_Validator SHALL báo cảnh báo nguy cơ texture bleeding.
3. THE Asset_Pipeline SHALL cho phép UV2 (kênh lightmap) có overlap vì lightmap baking yêu cầu UV2 riêng biệt; UV2 chỉ bắt buộc với Building khi dùng baked lighting.
4. THE Asset_Pipeline SHALL yêu cầu normals mặc định là smooth normals trên toàn bộ bề mặt mesh; hard edge (Mark Sharp trong Blender) chỉ được áp dụng tại các cạnh có góc mở vượt quá 60° (góc giữa hai face normal liền kề > 60°).
5. IF mesh có Normal_Map nhưng không có tangent data (Blender không bật `Export Tangents`), THEN THE Asset_Validator SHALL báo lỗi thiếu tangent, vì Normal_Map trong Godot yêu cầu tangent space để render đúng.

---

### Requirement 11: Chất Lượng Mesh — Origin, Scale, và Topology

**User Story:** Là một artist và lập trình viên, tôi muốn origin point và scale được chuẩn hóa để Unit snap đúng vào NavigationMesh và Building snap đúng xuống terrain mà không cần offset thủ công trong code.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL yêu cầu Origin_Point của mọi Unit đặt tại đáy chân (foot) của mesh, tại điểm giữa hai bàn chân theo trục X và Z; IF origin Unit không ở đáy chân, THEN THE Asset_Validator SHALL báo cảnh báo vị trí origin sai.
2. THE Asset_Pipeline SHALL yêu cầu Origin_Point của mọi Building đặt tại trung tâm đáy (center-bottom) của bounding box mesh, sao cho Building snap xuống terrain surface tại đúng WorldPosition khi đặt.
3. THE Asset_Pipeline SHALL yêu cầu Apply_Scale (Ctrl+A → Scale) phải được thực hiện trong Blender trước mỗi lần export: scale của object trong Blender phải là (1.0, 1.0, 1.0) tại thời điểm export; IF scale khác (1,1,1) sau import, THEN THE Asset_Validator SHALL báo lỗi như mô tả tại Requirement 9.6.
4. THE Asset_Pipeline SHALL cấm các vấn đề topology sau trong mesh được submit: Loose_Geometry (đỉnh/cạnh/face không kết nối), Duplicate_Vertex (hai đỉnh trùng tọa độ trong phạm vi 0.0001 world units), và N-gon có nhiều hơn 6 cạnh; IF phát hiện vi phạm, THEN THE Asset_Validator SHALL báo lỗi topology, liệt kê loại vi phạm, số lượng, và tên mesh.
5. THE Asset_Pipeline SHALL yêu cầu mọi face của mesh hướng outward (normal hướng ra ngoài); IF có face với inward normal (back-face) không thuộc cấu trúc double-sided có chủ đích, THEN THE Asset_Validator SHALL báo cảnh báo flipped normals.

---

### Requirement 12: Cấu Trúc Scene Tích Hợp Godot — Unit

**User Story:** Là một lập trình viên, tôi muốn mỗi Unit type có một scene `.tscn` chuẩn hóa với đầy đủ node cần thiết theo game-core spec, để không phải thiết lập lại scene structure mỗi khi thêm Unit type mới.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL yêu cầu mỗi Unit type có đúng một file scene tại `res://scenes/units/[unit_name].tscn`, trong đó `[unit_name]` khớp với tên trong data config (`res://data/units/[unit_name].json`).
2. THE Asset_Pipeline SHALL yêu cầu root node của scene Unit là `Node3D` đặt tên là `[UnitName]` (PascalCase), với các node con bắt buộc: `MeshInstance3D`, `AnimationPlayer`, `PickArea` (`Area3D` chứa `CollisionShape3D`), `SelectionIndicator` (MeshInstance3D). Không có `NavigationAgent3D`, `DetectionRange`, hay `AttackRange`.
3. THE Asset_Pipeline SHALL đặt file `.glb` Unit tại `res://assets/units/[unit_name]/`; scene `.tscn` nhúng `.glb` qua instance hoặc `MeshInstance3D.mesh` resource, không copy mesh data trực tiếp vào `.tscn`.
4. WHEN một Unit type mới được thêm vào project, THE Asset_Pipeline SHALL yêu cầu artist/programmer kiểm tra checklist tích hợp: (1) `.glb` file tại đúng thư mục, (2) file `.tscn` có đủ node, (3) `AnimationPlayer` đã gắn đúng animation resource, (4) `CollisionShape3D` đã được tạo thủ công và khớp với silhouette Unit.
5. THE Asset_Pipeline SHALL yêu cầu `CollisionShape3D` của Unit sử dụng `CapsuleShape3D` với radius và height lấy từ trường `"collision_radius"` và `"collision_height"` trong data config JSON tương ứng, không dùng ConvexPolygonShape3D hoặc ConcavePolygonShape3D cho Unit (quá phức tạp).

---

### Requirement 13: Cấu Trúc Scene Tích Hợp Godot — Building

**User Story:** Là một lập trình viên, tôi muốn mỗi Building type có scene `.tscn` chuẩn hóa với collision và interaction radius đúng, để logic game-core snap Building xuống terrain và Villager tiếp cận đúng Interaction_Radius.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL yêu cầu mỗi Building type có đúng một file scene tại `res://scenes/buildings/[building_name].tscn`.
2. THE Asset_Pipeline SHALL yêu cầu root node của scene Building là `StaticBody3D` đặt tên là `[BuildingName]` (PascalCase), với các node con bắt buộc: `MeshInstance3D`, `AnimationPlayer`, `CollisionShape3D`, `NavigationObstacle3D`. Không có Area3D nào quyết định Villager có được xây hay nộp tài nguyên.
3. THE Asset_Pipeline SHALL đặt file `.glb` Building tại `res://assets/buildings/[building_name]/`; scene `.tscn` nhúng `.glb` qua instance, không nhúng mesh data trực tiếp.
4. THE Asset_Pipeline SHALL yêu cầu `CollisionShape3D` của Building sử dụng `BoxShape3D` với kích thước lấy từ trường `"collision_size"` (Vector3) trong data config JSON; không dùng ConvexPolygonShape3D.
5. THE Asset_Pipeline SHALL yêu cầu `interaction_radius` trong JSON là margin bên ngoài footprint, mặc định 2.0. Simulation đo tới cạnh footprint. Scene không dùng `SphereShape3D` bán kính 2.0 quanh tâm để thay cho phép đo đó.

---

### Requirement 14: Asset Validator — Công Cụ Kiểm Tra Tự Động

**User Story:** Là một artist hoặc technical director, tôi muốn có script validator chạy tự động để kiểm tra toàn bộ tiêu chuẩn pipeline, để phát hiện vi phạm ngay trước khi commit asset vào repository mà không cần review thủ công từng file.

#### Acceptance Criteria

1. THE Asset_Validator SHALL là script Python (Python 3.10+) hoặc GDScript chạy được từ command line, đặt tại `tools/validate_assets.py`, nhận đường dẫn thư mục asset làm đối số và trả về exit code `0` nếu pass, exit code `1` nếu có lỗi.
2. THE Asset_Validator SHALL kiểm tra đầy đủ các quy tắc sau trong một lần chạy: (a) naming convention file và texture (Req 1, 2); (b) polygon budget theo loại asset và LOD (Req 3, 4); (c) kích thước texture và định dạng PNG (Req 5); (d) sự có mặt của animation bắt buộc (Req 7.1, 7.2, 7.3); (e) FPS của animation clip (Req 8.1); (f) scale = (1,1,1) trên root node (Req 9.6); (g) topology: loose geometry, duplicate vertex, N-gon >6 (Req 11.4).
3. WHEN THE Asset_Validator phát hiện lỗi, THE Asset_Validator SHALL in ra stderr theo định dạng: `[ERROR] <tên_file>: <mô tả lỗi> (rule: Req <X.Y>)`, sao cho output có thể parse bằng script CI/CD.
4. WHEN THE Asset_Validator phát hiện cảnh báo (không phải lỗi), THE Asset_Validator SHALL in ra stdout theo định dạng: `[WARN] <tên_file>: <mô tả cảnh báo> (rule: Req <X.Y>)`.
5. THE Asset_Validator SHALL xử lý đồng thời nhiều file trong thư mục bằng cách lặp đệ quy (`glob **/*.glb`, `glob **/*.png`); kết quả cuối phải hiển thị tóm tắt: tổng file kiểm tra, số file pass, số file lỗi, số cảnh báo.
6. IF THE Asset_Validator được chạy với flag `--strict`, THEN cảnh báo (WARN) sẽ được nâng lên thành lỗi (ERROR) và exit code trả về `1` nếu có bất kỳ cảnh báo nào, dùng cho môi trường CI/CD yêu cầu zero-warning.

---

### Requirement 15: Serialization Dữ Liệu Asset Metadata

**User Story:** Là một lập trình viên, tôi muốn metadata của asset (tên icon, kích thước collision, animation FPS) được lưu trong data config JSON nhất quán, để code GDScript có thể đọc và validate đúng mà không cần hard-code giá trị trong script.

#### Acceptance Criteria

1. THE Asset_Pipeline SHALL yêu cầu mỗi Unit type có file data config tại `res://data/units/[unit_name].json` đúng schema ở `interface-contract.md` mục 6, gồm cả trường gameplay (`max_hp`, `damage`, `armor`, `speed`, `cost`, `carry_capacity`, `armor_class`, …) và trường art (`icon`, `collision_radius`, `collision_height`, `can_attack`, `is_gatherer`, `animations`, `glb_paths`).
2. THE Asset_Pipeline SHALL yêu cầu mỗi Building type có file data config tại `res://data/buildings/[building_name].json` đúng schema đó, gồm `size_class`, `footprint`, `collision_size`, `interaction_radius`, `population_cap`, `cost`, `max_hp`.
3. FOR ALL data config JSON hợp lệ, đọc file JSON rồi serialize lại SHALL tạo ra chuỗi JSON với giá trị giống hệt ban đầu (round-trip property) — không mất field, không đổi kiểu dữ liệu.
4. IF một trường bắt buộc trong data config bị thiếu hoặc sai kiểu dữ liệu, THEN THE Asset_Validator SHALL báo lỗi schema, liệt kê tên trường bị thiếu/sai và tên file JSON vi phạm.
5. THE Asset_Pipeline SHALL yêu cầu trường `"icon"` trong data config khớp chính xác với tên icon tương ứng trong `icon_atlas.json`; IF không tìm thấy tên icon trong atlas metadata, THEN THE Asset_Validator SHALL báo lỗi icon không tồn tại trong atlas.

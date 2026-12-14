# Kỳ Quan — đại điện ba tầng mái, v1

**Cập nhật 01/11/2026: đã tích hợp vào DeChe.** Runtime ở `de-che/assets/buildings/wonder`, catalog/renderer dùng đủ ba LOD và màu đội. Kiểm tra build, gameplay, picking và LOD đã qua; xem [báo cáo tích hợp](../../../docs/art/wonder-game/report.md). Các đoạn dưới mô tả bộ nguồn và quy trình chuẩn bị ban đầu.

Thiết kế nguyên bản lấy cảm hứng kiến trúc Việt, dành cho nền văn minh Việt Nam hiện có. Không phải bản sao một di tích cụ thể. Có bệ đá bốn lớp, cầu thang chính, hiên cột đỏ, ba tầng mái hông với góc mái cong, chóp vàng, hai lư hương trang trí và cờ màu đội. Màu đất/ngói/gỗ đồng bộ palette công trình của project.

## File nguồn và đầu ra

- **`wonder_prepared.blend`**: file Blender thông thường, mở độc lập được; chỉ chứa scene `Wonder_Ceremonial_v1`, ba LOD, footprint guide, camera và đèn. Chỉ LOD0 hiện mặc định. Không chứa berry, mỏ hay nhân vật.
- `wonder_lod0.glb`: **2.664 tam giác**, **5.310 đỉnh render**, **187.180 byte**.
- `wonder_lod1.glb`: **2.152 tam giác**, **4.304 đỉnh render**, **151.912 byte**. Bỏ trang trí nhỏ nhưng giữ mái cong/viền mái và cột.
- `wonder_lod2.glb`: **812 tam giác**, **1.644 đỉnh render**, **58.748 byte**. Giữ ba tầng mái, chóp, hiên và cờ; chỉ dùng khi công trình nhỏ trên màn hình.
- Mỗi LOD có một mesh/primitive/material opaque, backface culling, không texture, không UV, không rig/modifier runtime. Cạnh sắc làm số đỉnh render cao hơn số đỉnh mesh Blender; số liệu trên được đọc trực tiếp từ GLB.
- Kích thước **9,35 × 8,98 × 9,98 m** theo Blender X/Y/Z, nằm trong footprint **10 × 10** của `de-che/data/buildings/wonder.json`. Pivot ở tâm chân, đáy Z=0, scale object `(1,1,1)`. Export glTF chuyển sang Y-up.
- Không có nền đất hình vuông trong model. Phần bệ đá là kiến trúc của công trình.

## Màu đội và game

Vertex color `HousePalette` / `COLOR_0`: RGB là albedo linear; alpha 0/1 là mask màu đội, **không phải độ trong suốt**. Cờ và biển trước cửa đổi màu; mái, đá và chóp vàng giữ màu riêng. Bảng màu và quy ước mask tương thích shader nhà hiện có trong project.

`godot-kit/project.godot` là project xem thử riêng. Chạy scene mặc định, phím **1/2/3** đổi LOD; **T** đổi đội xanh/đỏ. Shader mẫu giữ các tham số instance `building_progress` và `damage_amount` theo công trình hiện có. Đây chỉ là đổi màu tiến độ/hư hại, chưa có mesh khung dựng hoặc đổ sập riêng. Vầng sáng chiến thắng, timer, lửa/khói thuộc engine, không bake vào asset.

Để tích hợp về sau:

1. Copy `godot-kit/assets/buildings/wonder` sang `de-che/assets/buildings/wonder`. Chỉ lấy GLB/shader/import settings, không copy project demo hay cache `.godot`.
2. Thêm `WONDER_SCENES`, cache mesh và material vào `StaticVisualCatalog.gd` theo mẫu castle/university. Dùng material cache theo đội, không duplicate mesh cho từng instance.
3. Thêm nhánh `wonder` vào renderer: đặt mesh ở chân, giữ footprint/picking/occlusion/construction/damage theo hệ thống hiện tại. Cập nhật `glb_path` tới `wonder_lod0.glb` hoặc chọn rõ alias; dữ liệu game hiện đang trỏ `wonder.glb` chưa tồn tại.
4. Chuyển LOD theo kích thước chiếu trên màn hình và hysteresis giống các nhà khác. Không tự chốt khoảng cách khi chưa nhìn camera game thật. Bộ import mẫu đã tắt tự sinh LOD/tangent/animation, giữ normals/vertex colors và shadow mesh.
5. Navigation/collision dùng footprint 10 × 10 hoặc một proxy đơn giản. Không tạo collider theo từng cột, bậc thang hoặc mái. Giữ nguyên giá, HP, thời gian xây và luật Wonder Race.

**Model đã được gắn vào DeChe ngày 01/11/2026** theo quy trình trên; số liệu runtime mới ở báo cáo tích hợp. Không có benchmark FPS tổng thể mới; preview riêng vẫn giữ để xem nguồn độc lập.

## Kiểm tra đã làm

- Cả ba mesh: không cạnh hở/non-manifold, mặt diện tích 0, đỉnh rời hoặc hướng mặt không nhất quán tại cạnh nối. Các phần kiến trúc là các khối kín giao nhau có chủ ý, không boolean/remesh.
- GLB: một node/mesh/material/primitive, màu đội tồn tại, không texture/UV và không dùng alpha blending. Nhập lại cả ba GLB vào Blender thành công, mask màu đội giữ nguyên.
- `wonder_prepared.blend` được mở lại bằng tiến trình Blender riêng để kiểm tra scene nguồn độc lập.
- **Godot 4.7.2 / GPU Forward+ Vulkan**: import, shader và mask của cả ba LOD qua kiểm tra; render ba LOD và hai màu đội thành công. `wonder_godot_lod0/1/2.png`, `wonder_godot_team_red.png` là ảnh từ Godot thật; `wonder_lodN_preview.png` là ảnh Blender render sau nhập lại GLB.
- Báo cáo số liệu: `manifest.json`; log: `godot-import.log`, `godot-validation.log`.

## Lưu và dựng lại

Script tạo: `../../tools/build_wonder.py`; đóng gói file mở độc lập: `../../tools/finalize_wonder_file.py`. Các script chỉ ghi `model3d/wonder/runtime-prepared`, không ghi asset game. `wonder_scene_library.blend` là bước đóng gói trung gian. `previous_scene_snapshot.blend` giữ scene đang mở nhưng chưa lưu trước tác vụ (nhân vật Sample2), không phải model Kỳ Quan.

Các scene hiện có trong Blender được giữ nguyên trong bộ nhớ; nguồn berry, mỏ và các công trình khác không bị ghi đè. Khi chỉnh tiếp, mở **`wonder_prepared.blend`** để Ctrl+S lưu đúng nguồn Kỳ Quan. Nếu đã có chỉnh sửa tay, lưu phiên bản mới trước khi chạy lại generator; generator mặc định không ghi đè nguồn đã tồn tại.

# Mỏ đá và mỏ vàng — bộ chuẩn bị v1

Được dựng trong Blender theo ảnh tham khảo ngày 31/10/2026. Mỏ đá có màu xám ấm, mỏ vàng giữ nền đá xám và các mảng vàng trên bề mặt. Mục tiêu là silhouette có một trụ chính cao và các khối đá thấp quanh chân, dễ đọc từ camera RTS.

## File và thông số

- Mở `minerals_prepared.blend`: chỉ chứa scene mỏ mới cùng material/camera/đèn và footprint guide; không chứa texture hoặc các scene tài nguyên khác. Hai object LOD0 được đặt cạnh nhau để xem. Các độ dời X ±2,3 m chỉ dành cho preview; GLB đã xuất có transform gốc tại `(0,0,0)`.
- `mineral_stone_lod0.glb`, `mineral_gold_lod0.glb`: **194 tam giác, 117 đỉnh Blender, 526 đỉnh render**, 10 khối đá, khoảng **19,6 KB** mỗi file. Số đỉnh render tăng do các cạnh sắc/màu mặt, đã đo trực tiếp từ GLB.
- LOD1: **86 tam giác / 238 đỉnh render**, bảy khối đá. LOD2: **44 tam giác / 128 đỉnh render**, năm khối đá. Các khối chính vẫn giữ vị trí; chi tiết nhỏ được bỏ khi xa.
- `mineral_stone_depleted.glb`: đá vụn sau khai thác, **24 tam giác / 72 đỉnh render**. Đây là tùy chọn hình ảnh; game quyết định có giữ đá vụn hay ẩn mỏ.
- Mỗi GLB có **một mesh, một primitive, một material opaque**, không texture/UV, không animation, không modifier runtime. Backface culling được bật. Các khối đá là các component kín giao nhau có chủ ý; không thực hiện boolean/remesh làm tăng hình học.
- Kích thước LOD0 khoảng **3,59 × 2,58 × 3,19 m** theo Blender X/Y/Z; toàn bộ đá nằm trong footprint gameplay **4 × 4** của project. Pivot ở tâm chân, đáy Z=0, scale `(1,1,1)`. Exporter chuyển Z-up của Blender thành Y-up của glTF/Godot.
- Footprint guide là box 4 × 4, cao 0,5 m, được ẩn và không đi vào GLB hình ảnh. Navigation/picking nên tiếp tục dùng dữ liệu footprint của game.

Không dùng dòng “28 triangles / 16 vertices” trong ảnh làm số liệu cho toàn cụm: hình tham khảo không phải mesh có thể đo. Các con số ở đây đều đo từ mô hình đã dựng và GLB.

## Nên dựng màu trong Blender hay trong Godot?

**Khuyến nghị: dựng hình và vị trí quặng trong Blender, chọn loại/màu và hành vi trong Godot.** Không cần dựng lại đá bằng code lúc chạy game.

Ba mesh đá xám đã chứa mask quặng trong vertex color: `COLOR_0.rgb` là màu đá, `COLOR_0.a` là vùng quặng 0/1. Alpha này là **dữ liệu**, không phải độ trong suốt. Material luôn opaque. Shader không ghi `ALPHA`.

`godot-kit/assets/resources/minerals` là bộ nên dùng khi tích hợp:

- `ore_cluster_lod0/1/2.glb`: chỉ một bộ hình học dùng chung cho cả đá và vàng.
- `ore_cluster_depleted.glb`: đá vụn, không quặng.
- `ore.gdshader`: dùng màu nền và mask để tô vùng vàng, không cần texture hoặc mesh quặng thứ hai.
- `stone.tres`: `gold_amount=0`; `gold.tres`: `gold_amount=1`. Hai material dùng chung shader. Điều chỉnh `rock_tint`, `gold_tint`, roughness trong các resource này; không tạo material riêng cho từng mỏ.
- Các file `.glb.import` đã tắt tự sinh LOD, tangent và animation: bộ này dùng ba LOD thủ công. Giữ import normals/vertex colors. Shadow mesh tự sinh vẫn được giữ.

Hai bộ GLB đá/vàng có màu sẵn ở thư mục ngoài là phương án dùng ngay nếu không muốn shader riêng. Chúng có geometry hash giống nhau từng LOD, nhưng nạp cả hai bộ sẽ tạo các mesh resource riêng; bộ shader dùng chung tránh việc đó. Không áp shader đổi màu lên GLB đã tô vàng; dùng mesh đá xám trong kit.

## Xem trước và mức kiểm tra

Mở `godot-kit/project.godot` như một project riêng, chạy `Preview.tscn`. Nhấn **1 / 2 / 3** để đổi LOD. Hai loại mỏ trong preview chia sẻ cùng mesh, dùng hai MultiMesh/material. Preview dùng Forward+ và AgX; ánh sáng/tone mapping của DeChe có thể cho màu hơi khác, nên chốt palette trong ánh sáng thật của game.

Đã kiểm tra:

- Bảy mesh: không cạnh hở/non-manifold, hướng mặt không nhất quán, mặt diện tích bằng 0 hoặc đỉnh rời.
- GLB: số tam giác/đỉnh render, một material/primitive, không ảnh/UV, RGBA nằm trong `[0,1]`, material opaque, mask quặng còn nguyên.
- Hai loại có cùng geometry hash ở từng LOD. Cả bảy GLB được nhập lại Blender và đối chiếu mask/geometry; các ảnh `*_preview.png` và `*_rts.png` được render từ các bản đã nhập lại.
- **Godot 4.7.2**: nhập bộ mesh chia sẻ, giữ mask ở cả ba LOD, shader được parse và hai loại thật sự chia sẻ mesh; đã render bằng GPU trong Compatibility và Forward+ thành công. `mineral_godot_preview.png` là ảnh Forward+ thật. Xem `godot-validation.log`, `godot-gpu-validation.log`, `godot-forward-validation.log` và `godot_validation.json`.

Chưa thay asset của DeChe, chưa benchmark FPS/số mỏ tối đa và chưa chốt ngưỡng chuyển LOD. LOD2 chỉ dành cho mỏ nhỏ trên màn hình; không đánh giá độ đẹp bằng cách phóng toàn màn hình.

## Cách đưa vào DeChe phù hợp với code hiện tại

1. Copy **chỉ** thư mục `godot-kit/assets/resources/minerals` sang `de-che/assets/resources/minerals`, giữ đường dẫn để các `.tres` tìm thấy shader. Không copy `.godot`, file `project.godot` demo, hoặc `.blend` vào thư mục runtime. Giữ `.blend` làm nguồn trong `model3d`.
2. Mở rộng `de-che/nodes/visuals/StaticVisualCatalog.gd`: load ba GLB dùng chung một lần, lấy mesh giống cách `_extract()` đang làm với berry/pine; load hai material `stone.tres` và `gold.tres` một lần. Không instantiate cả scene cho từng mỏ.
3. Trong `_ensure_resource_batch()` của `de-che/nodes/WorldRenderer.gd`, thêm nhánh `stone/gold`: chọn mesh từ catalog và material theo loại, tiếp tục batch theo `(kind, sector)`. Giữ picking/marker và cơ chế occlusion đang có; `_resource_material()` cũ gắn một `next_pass`, nên cần giữ chức năng đó có chủ ý khi thay material.
4. Trong `_write_resource_transform()`, nhánh mỏ phải đặt `Transform3D(basis, pos)` tại mặt đất. **Không dùng offset Y=1,45 m của mesh cầu mẫu**, và không dùng scale `amount/100` của prototype để biểu diễn lượng quặng. Giữ lượng tài nguyên/khai thác trong simulation; khi cạn thì ẩn hoặc đổi đá vụn theo quy tắc gameplay.
5. Mở rộng `_update_static_lods()` cho mỏ, tiếp tục dùng chiều cao chiếu lên màn hình và hysteresis theo mẫu có sẵn. Dùng chiều cao asset khoảng 3,19 m khi tính kích thước. Chọn ngưỡng bằng camera gần/thường/xa thực tế; chưa có số pixel đã được benchmark cho asset này.
6. Giữ `ResourceNodePlacer.MineFootprint = 4f`, WalkabilityGrid và điểm đứng khai thác hiện có. Không tạo MeshCollider/NavObstacle/Node riêng cho từng viên đá. Nếu có nhu cầu physics thật, dùng một box/cylinder đơn giản cho cả mỏ, độc lập hình học render.
7. So sánh cảnh game trước/sau với nhiều mỏ: hình dáng, palette đá/vàng, đứng trên đất dốc, picking, chọn lệnh khai thác, cạn mỏ, bóng đổ, chuyển LOD và frame time. Có thể xoay yaw/biến thiên scale nhẹ theo ID ổn định để giảm lặp; dùng cùng transform cho mọi LOD và trạng thái cạn.

Đây là hướng dẫn tích hợp cụ thể, chưa phải thay đổi đã áp dụng vào `de-che`.

## Nguồn và dựng lại

`before_minerals.blend` là snapshot toàn bộ trạng thái Blender trước tác vụ; có thể lớn vì giữ cả các scene/import khác của người dùng. `minerals_prepared.blend` được ghi riêng chỉ với scene mới và dependency của nó. Không xóa dữ liệu nguồn hoặc dọn orphan toàn cục.

Script dựng: `../../tools/build_mineral_clusters.py`. Để dựng phiên bản tiếp theo, đổi `OUT` và `SCENE` sang tên mới rồi chạy trong Blender. Script bảo vệ file chuẩn bị đã có, chỉ export selection trong scene đang hoạt động và bỏ offset preview khi xuất. Kit shader/preset/preview được giữ dưới source control bên cạnh các GLB, không sinh shader riêng cho từng mỏ.

Tài liệu tham khảo chính thức:

- [Godot: định dạng 3D, khuyến nghị glTF và lưu ý vertex color/backface culling](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/available_formats.html).
- [Godot: MultiMesh và chia batch theo vùng để culling](https://docs.godotengine.org/en/stable/tutorials/performance/using_multimesh.html).
- [Godot: COLOR và pipeline opaque/transparent của spatial shader](https://docs.godotengine.org/en/stable/tutorials/shaders/shader_reference/spatial_shader.html).

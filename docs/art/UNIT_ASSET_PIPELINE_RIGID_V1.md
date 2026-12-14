# Quy chuẩn nhân vật Deche — human crowd v1

Áp dụng đầu tiên cho farmer/villager ngày 30/10/2026. Đây là hướng dẫn tái sử dụng cho nhân vật người trong renderer hiện tại, không mặc định áp dụng khớp/pivot của người cho ngựa, công trình hay máy công thành.

## Kiến trúc cần giữ

Simulation/Core giữ vị trí, hành vi, chiến đấu và tài nguyên. Asset và shader chỉ trình bày; không dùng root motion thay vị trí gameplay, không tăng collision radius để vừa silhouette của vũ khí.

`WorldRenderer.gd` gom unit theo `(unit_type, player_id)` trong MultiMesh. `UnitRenderRegistry.cs` nhận state từ proxy ở mỗi tick; `UnitRenderBuffer.cs` gửi một buffer gộp. Nhân vật human v1 dùng animation cứng trên GPU, không tạo Skeleton3D, AnimationPlayer, Area3D hoặc Node cho từng người. Chỉ ring/HP của số ít unit được chọn dùng overlay node.

`nodes/visuals/UnitVisualCatalog.gd` là nơi nạp mesh và tạo material dùng chung. Muốn thêm model mới, thêm mapping loại unit tại đây và ở nhánh tạo batch; không thay mesh của mọi loại quân bằng model mới. Capsule tiếp tục là fallback cho các loại chưa được duyệt.

## Hình khối, màu và ngân sách

- Duyệt từ camera RTS trước, sau đó mới duyệt cận cảnh. Hướng hình khối theo bản vẽ riêng của Deche; dùng DINO làm tham khảo mức độ đơn giản và khả năng đọc đám đông.
- Một material/surface mỗi model là mục tiêu mặc định. Vertex color cho màu vải/da/tóc; ưu tiên không texture với nhân vật đơn giản. Không thêm normal map hoặc chi tiết nhỏ nếu không nhìn thấy ở zoom chơi thật.
- Màu đội phải đọc được cả trước, sau và góc cao; farmer có vạt trước/sau và dải vai. Chỉ vùng mask đổi màu; không nhuộm toàn bộ da và áo theo đội.
- Farmer hiện có LOD0 800 / LOD1 340 / LOD2 220 tam giác; đây là mốc thực tế cho dân thường. Không bắt tất cả unit dùng cùng ngân sách: kỵ binh/máy công thành cần ngân sách riêng và phải đo.
- Giữ bề rộng, chiều cao và điểm gắn của LOD; không chỉ decimate rồi chấp nhận mất silhouette. Đếm cả công cụ nằm trong mesh, kể cả lúc shader ẩn.
- Đếm vertex đã xuất, không chỉ vertex tác giả: normal phẳng, seam màu và UV có thể tăng số vertex GPU. Farmer: 452/206/140 vertex tác giả, 1496/660/440 vertex đã xuất.

## Tọa độ và hợp đồng vertex

Chiều cao dân thường 1,75 world unit, scale (1,1,1), pivot tại chân Y=0 trong game. GLB: Y-up, mặt nhìn +Z; FacingY=0 của Deche nhìn +Z vì movement tính `atan2(dx,dz)`. Trong Blender tác giả Z-up, nhìn -Y; glTF exporter đổi trục khi `export_yup=True`.

Farmer không cần offset tâm capsule 0,875. Nhánh model chân chạm đất cấu hình `buffer.configure(0.0, true)`; fallback capsule giữ `0.875` và stride cũ. Không thay offset chung cho toàn bộ game.

Hợp đồng `human crowd v1` trong GLB:

- `COLOR_0.rgb`: albedo tuyến tính. Material và shader opaque; alpha không dùng làm team mask.
- `TEXCOORD_1` / UV2.x: ID phần cứng; 0 thân/đầu, 1 chân trái, 2 chân phải, 3 tay trái, 4 tay phải, 5 cuốc, 6 rìu.
- UV2.y: team mask, 0 màu gốc, 1 màu đội. Blender glTF exporter lật V: trong Blender đặt UV2.y = `1 - mask`.
- UV0 có thể là dummy; UV2 đã dành cho vertex contract, không được unwrap lại thành lightmap hoặc atlas.
- Pivot chân ở ±0,13 / Y0,79 và vai ở ±0,28 / Y1,29, local Z0. Nhân vật khác tỷ lệ cần shader/profile pivot riêng; không gán ID rồi dùng sai pivot.

Mỗi batch farmer bật `MultiMesh.use_custom_data` trước khi đặt `instance_count`. Stride 16 float: 12 float transform, 4 float custom. Các batch khác vẫn 12 float. Không bật `use_colors` nếu chưa cập nhật hợp đồng buffer.

Custom data theo thứ tự: R tốc độ chuẩn hóa (displacement mỗi tick / 0,05 / 1,6); G phase riêng theo unit ID; B hành động (0 nghỉ, 1 gather, 2 build, 3 attack); A công cụ (0 không, 1 cuốc, 2 rìu). Giá trị hành động/công cụ có thể lớn hơn 1, không clamp như ảnh màu. Khi swap remove phải chuyển cả dữ liệu visual; khi tăng capacity phải giữ đủ 16 float mỗi record.

`UnitRenderRegistry` chọn hành động từ `UnitBehavior`; cuốc cho Food, rìu cho Wood. Gold/Stone chưa có cuốc chim; các nghề đó vẫn dùng model người với tay không. LOD1/2 bỏ công cụ để giảm hình học. Công cụ ẩn được co về một điểm trong vertex shader, vẫn tính vào ngân sách vertex.

`crowd_time` do renderer tăng theo `delta * game_speed_multiplier`, nên dừng khi pause và theo tốc độ game. Không thay bằng shader TIME vì TIME tiếp tục chạy khi pause mô phỏng. Chuyển động hiện tại là walk/work đơn giản, không phải bộ clip xương đầy đủ, không dùng shader để quyết định thời điểm gây damage.

## Xuất và import

Nguồn sửa được và script để ở `model3d/<asset>` / `model3d/tools`. Chỉ đặt GLB và tài nguyên cần runtime trong project `de-che/assets/units/<unit_type>`.

Xuất đúng selection và active scene, tránh kéo model đang chọn ở scene khác vào GLB. Bật normals, vertex colors, UV; không animation xương với pipeline rigid hiện tại; scale đã apply. Chỉ một mesh, một primitive, một material, không nhúng ảnh nếu dùng vertex palette. Material bật backface culling.

Giữ các `.glb.import` cùng asset:

- `meshes/ensure_tangents=false`: không có normal map.
- `meshes/generate_lods=false`: đang dùng ba LOD được author riêng và cần giữ ID phần cứng.
- `meshes/create_shadow_meshes=false`: shadow mesh tối giản có thể bỏ UV2, làm shader không còn biết tay/chân; cần dùng đầy đủ vertex channels khi đổ bóng.
- `animation/import=false`: chuyển động do shader, không import clip rỗng.

Sửa topology trước khi rig hoặc xuất. Các shell quần áo chồng nhẹ có chủ ý được phép; không giữ face degenerate hoặc cạnh không manifold vô tình. Farmer v1 chỉ có 8 cạnh biên ở hai miếng mắt phẳng cho LOD0/1; LOD2 không cạnh biên; không face degenerate. Không weld toàn bộ seam UV/normal sau khi đã xuất.

## LOD hiện tại

Đánh giá 4 lần/giây theo chiều cao nhân vật tại điểm camera nhìn xuống mặt đất. Tính trên pixel render thật, có bù hệ số stretch/HiDPI. LOD0 xuống LOD1 khi dưới 48 px; LOD1 lên LOD0 trên 56 px. LOD1 xuống LOD2 dưới 20 px; LOD2 lên LOD1 trên 26 px. Hysteresis giảm đổi qua lại gần ngưỡng.

Đổi mesh ngay trên MultiMesh, không di chuyển slot, không tạo batch mới. Tại 1080p, pitch50/FOV30: zoom18 chọn LOD0, zoom70 chọn LOD1, zoom140 chọn LOD2 trong kiểm tra chuẩn.

Đây là LOD chung theo zoom cho toàn bộ batch. Chưa có LOD khoảng cách riêng từng unit, sector culling cho unit hoặc blending giữa LOD. Nếu mở rộng sang camera gần mặt đất hoặc bản đồ dốc lớn, cần đánh giá lại thay vì coi cách đo ở mặt phẳng Y=0 là đủ.

## Quy trình duyệt model tiếp theo

1. Xem reference và chọn vai trò/silhouette; chốt tỷ lệ và phạm vi chuyển động. Giữ bản nguồn, tạo tên phiên bản mới.
2. Làm LOD0, màu đội đủ 8 hướng và shader contract. Kiểm tra normals, mặt chồng/lỗ và khớp; tạo LOD1/2 giữ silhouette.
3. Xuất vào project, duyệt bằng shader thật. Không kết luận từ Blender material preview vì shader runtime mới xử lý team mask/công cụ/chuyển động.
4. Kiểm tra chân, forward, stop/move, đổi đội, rebatch/swap/growth, pause/game speed, shadow và các ngưỡng LOD.
5. Chạy A/B cùng máy, độ phân giải, camera, shadow và số lượng. Đo frame time, p99, draw calls, primitives, số node và chi phí tick/emit. Không benchmark hai phiên cùng lúc.
6. Chạy gameplay công việc/chiến đấu phù hợp và regression renderer. Ghi rõ phần nào đã đo và phần nào còn giới hạn, rồi mới thêm loại model tiếp theo.

## Các scene và lệnh kiểm chứng

`FarmerShowcase.tscn`: xem tám hướng, ba màu đội, ba LOD và các pose nghỉ/đi/làm việc. Có thể dùng `-- --capture=<absolute.png>` để lưu ảnh rồi thoát; thêm `--hero` để xem cận cảnh trước/sau/làm việc của LOD0.

`FarmerVisualChecks.tscn`: xác minh kênh vertex, ngân sách, team mask, pivot, stride, swap/growth, fallback capsule, forward, stop, pause và đổi LOD. Phải dùng GPU thật, bỏ `--headless`; renderer giả không đọc lại được MultiMesh buffer. Scene cố định render 1920×1080.

`FarmerCrowdBenchmark.tscn`: 5.000 dân, camera xa, ba giây warmup + tám giây đo; 25 dân nhận lệnh move. Chạy mặc định với farmer, thêm `-- --capsules` để baseline hoặc `-- --lod=0` để ép trường hợp 800 tam giác cho mọi người. Log ghi kích thước texture render thực. Đây là fixture renderer + simulation, không đại diện toàn bộ trận có HUD, terrain phức tạp, quân đội đánh nhau và tài nguyên.

Ví dụ PowerShell, thay đường dẫn Godot theo máy:

```powershell
& '<Godot_console.exe>' --path D:\APP\GAME1\de-che res://scenes/benchmark/FarmerVisualChecks.tscn
& '<Godot_console.exe>' --path D:\APP\GAME1\de-che res://scenes/benchmark/FarmerShowcase.tscn
& '<Godot_console.exe>' --path D:\APP\GAME1\de-che res://scenes/benchmark/FarmerCrowdBenchmark.tscn
```

Chạy thêm `PresentationChecks.tscn`, `WorkerGameplayChecks.tscn`; build C# và `dotnet test tests/simulation/DeChe.Core.Tests.csproj --no-restore` khi thay đổi bridge/buffer. Cập nhật manifest, ảnh và báo cáo cùng phiên bản.

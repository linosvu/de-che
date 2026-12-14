# Quy chuẩn nhân vật Deche — prepared-v3 / VAT đang dùng

**Điều chỉnh hiển thị chặt gỗ (31/10/2026):** `farmer_vertex.gdshaderinc` dùng `wood_chop_playback_speed=4.0` chỉ khi đứng Gathering/Wood (activity1/tool2). Clip nguồn10 giây được phát4 lần trong lượt làm việc10 giây: vòng hiển thị2,5 giây, khoảng8 nhát theo clip hiện tại. Chỉ tốc độ playback đổi; economy, carry, tốc độ di chuyển, clip/mẫu bake và idle/walk/run/build/gather khác giữ nguyên. Include dùng chung cho pass thường/che khuất/bóng nên chuyển động khớp nhau. Không retime nguồn Blender hoặc giảm thời gian gameplay để tăng nhịp vung rìu.

**Runtime hiện tại (31/10/2026):** `farmer_v3_chop10s.blend`, build `chop10s-runtime-build`. Chu kỳ chop10 giây ở1×, độc lập số nhát; nhịp lấy gỗ cơ bản1 gỗ/giây, đầy10 sau10 giây. Nguồn lấy từ preview đã duyệt rồi retime toàn bộ action. Script build mặc định đã đổi sang nguồn10 giây/prefix `Chop10s_`. Không còn dùng bộ5 giây bên dưới. [Báo cáo](farmer-chop10s-report.md).

Cập nhật31/10/2026: dùng `farmer_v3_chop5s.blend` và `chop5s-runtime-build` cho chu kỳ chặt5 giây. [Chi tiết](farmer-chop5s/report.md). `INSTANCE_CUSTOM.g` vẫn là phase seed cho idle/walk/run/các việc khác; khi chặt Wood nó chứa `-start_game_time-1`. Shader giải mã elapsed từ lúc tới cây, tránh bắt đầu giữa nhát. Registry giữ mốc qua update/LOD/rebatch, xóa khi ngắt công việc hoặc xóa unit. Buffer swap/growth phải giữ nguyên cả bốn custom float. Clip 5 giây tính theo thời gian game: 1× là5 giây thực, 2× khoảng2,5 giây thực; pause dừng clock.

Cập nhật 30/10/2026: nguồn hiện tại là `model3d/farmer/farmer_v3_prepared.blend`, build bằng `model3d/tools/build_farmer_prepared_v3.py`. Xem [báo cáo tích hợp](farmer-v3-game/report.md).

- Runtime vẫn MultiMesh theo `(unit_type, player_id)`, không Skeleton3D/AnimationPlayer trên từng dân. Simulation giữ vị trí và gameplay.
- Gait hiện tại: dân không mang tài nguyên di chuyển nhanh gấp đôi tốc độ nền; có tài nguyên giữ tốc độ nền. `INSTANCE_CUSTOM.x` là tốc độ chuẩn hóa có dấu: âm chọn run, dương chọn walk, 0 nghỉ; độ lớn chuẩn hóa theo 1,6 wu/s. Buffer/registry giữ cờ cargo qua swap/growth. Shader không suy gait từ ngưỡng tốc độ nữa.
- LOD0/1/2: 1132/346/204 tam giác; LOD0 có thêm 48 tam giác cuốc/rìu. Vertex GPU: 1645/667/435.
- LOD0 dùng albedo 1024×1024 có mipmap; LOD1/2 dùng palette. Một surface/material mỗi mesh.
- `COLOR_0.rgb`: palette tuyến tính. `UV0.xy`: UV albedo; U âm đánh dấu công cụ (-1 cuốc, -2 rìu). Không dùng quy tắc U dương của FBX-v3 cũ.
- `UV2.x`: `(vertex_index+0.5)/vat_width`; `UV2.y`: team mask sau export glTF. Trong Blender đặt V=1-mask.
- Shader đổi màu vạt trước/sau và vai theo `WorldRenderer.TEAM_COLORS`, đủ tám đội. Với LOD0, màu vải xanh trong albedo cũng được nhận diện để không sót dải xanh ở mép mask hình học. Khi thay texture phải duyệt lại quy tắc này.
- VAT RGBAH position+normal: tổng 353 frame dữ liệu, normal offset 353, gồm rest 1, idle 184, walk 48, run 24, chop 96. Rest chỉ phục vụ đối chiếu, đứng nghỉ dùng idle thật. Tổng pixel VAT 4.829.040 byte (~4,61 MiB), dùng chung cho mọi dân.
- Thứ tự clip và width/height/bounds lấy từ manifest, không sửa bằng tay. Mỗi LOD phải bake riêng đúng vertex mapping; không reindex mesh sau bake.
- Build staging ở `model3d/farmer/prepared-v3-runtime-build`. Duyệt rồi copy ba GLB và albedo vào thư mục asset hiện hành. `build_farmer_vat.gd` mặc định đọc staging mới; có thể truyền `-- --build-dir=<absolute path>`.
- Giữ `.glb.import`: không generate LOD, không shadow mesh, không import animation. Texture albedo bật mipmap; VAT không mipmap, không sRGB.
- Kiểm tra `FarmerVisualChecks`, `PresentationChecks`, `WorkerGameplayChecks`, ảnh `FarmerShowcase -- --teams`, và benchmark tuần tự trước khi chốt.
- Backup bản trước ở `model3d/farmer/runtime-before-prepared-v3`. Giữ nguyên các file nguồn Blender. Chưa có carry/death, clip build/attack riêng hoặc transition blending.

## Pipeline FBX-v3 trước đó — tham khảo lịch sử

Phần bên dưới mô tả bộ FBX cũ, không phải hợp đồng UV0/clip hay lệnh build mặc định đang áp dụng. Không chạy generator FBX cũ vào asset hiện hành để dựng lại prepared-v3.

Cập nhật 30/10/2026 khi thay farmer v1 bằng nguồn `tripo_convert_c2efe26b-8094-4e47-bfc5-3871190405b0.fbx`. [Pipeline rigid v1 đã lưu riêng](UNIT_ASSET_PIPELINE_RIGID_V1.md); không dùng hợp đồng UV2 cũ cho model VAT mới.

## Nguyên tắc hệ thống

Simulation/Core giữ vị trí, hướng, công việc và damage. Asset chỉ trình bày, không điều khiển gameplay bằng root motion. Renderer giữ MultiMesh theo `(unit_type, player_id)`, buffer 16 float cho farmer và 12 float cho capsule fallback. Không tạo Skeleton3D/AnimationPlayer/Area3D cho mỗi dân.

Nguồn có rig và ba clip được bake offline thành vertex animation texture (VAT). Runtime dùng một mesh/surface/material mỗi batch và một texture vị trí + normal dùng chung theo LOD. `UnitVisualCatalog` cache material theo cả player và LOD; mỗi lần đổi mesh phải đổi đúng material/texture đi kèm, giữ thời gian animation đang chạy.

Các unit chưa có model vẫn dùng capsule. Không thay toàn bộ loại quân bằng farmer, không sửa collision radius vì silhouette tay/công cụ lớn hơn thân.

## Bản farmer hiện tại

- Nguồn FBX có 544 vertex, 1.084 tam giác, rig 65 bone, ba action walk/run/chop; không có màu/texture. Giữ nguyên FBX và `farmer_v2.blend`.
- Bản runtime thêm vertex palette, vùng màu đội ở trước/sau/vai, mắt và hai công cụ có thể ẩn. Không dùng texture màu.
- LOD0 1.136 tam giác / 2.422 vertex xuất; LOD1 348 / 878; LOD2 206 / 532. LOD0 gồm cả hai công cụ, dù shader chỉ hiện công cụ được chọn; LOD1/2 không có công cụ.
- Chiều cao thân 1,75, chân Y0, forward +Z trong Godot; Blender tác giả Z-up, nhìn -Y. Chuẩn hóa từng LOD sau decimate để chân/đầu không lệch khi đổi zoom.
- Các loại ngân sách này là cho farmer, không bắt ngựa hoặc máy công thành dùng cùng hình khối hay số tam giác.

## Hợp đồng vertex VAT

- `COLOR_0.rgb`: albedo tuyến tính, một palette nhất quán cho áo, da, tóc, quần và giày.
- UV0.x: công cụ, 0 thân/không, 1 cuốc, 2 rìu. UV0.y không dùng.
- UV2.x: `(vertex_index + 0,5) / vat_width`, mỗi LOD có mapping riêng. Không dùng làm ID tay/chân kiểu v1.
- UV2.y: team mask (0 màu gốc, 1 màu đội). Trong Blender đặt V=1-mask vì glTF exporter lật V.
- Không unwrap UV2 làm lightmap, không tối ưu/reindex mesh sau bake nếu không bake lại toàn bộ VAT tương ứng. glTF có thể tách vertex ở seam màu/normal, nhưng phải giữ UV2 chỉ về vertex tác giả đúng.
- GLB runtime không chứa skeleton hoặc skin. Skeleton giữ trong file nguồn, không xóa rig trước khi bake.

MultiMesh custom data không đổi: R tốc độ chuẩn hóa, G phase theo ID, B hành động (0 nghỉ, 1 gather, 2 build, 3 attack), A công cụ (0 không, 1 cuốc, 2 rìu). Stride 12 transform +4 custom float. Khi swap remove hoặc tăng capacity, phải giữ đúng custom data. Không clamp các chỉ số hành động/công cụ về dải0–1.

## Texture và clip

Texture `.res` lưu ImageTexture RGBAH, filter nearest, không sRGB, không mipmap. Đầu texture là vị trí theo tọa độ local Godot; nửa sau là normal. Mỗi row một frame. Texture từng LOD: 584×338, 182×338 và 109×338; tổng dữ liệu pixel 2.366.000 byte (~2,26 MiB), chia sẻ giữa mọi instance.

169 frame bake: idle/rest1, walk48, run24, chop96. `FarmerAssetData.gd` được sinh tự động, giữ offset/count/duration/bounds; không sửa số row trong shader bằng tay. Shader lấy hai frame gần nhau và nội suy vị trí/normal. Mỗi vertex dùng bốn lần đọc texture.

Root motion ngang bị loại khỏi bake; chuyển động theo bản đồ vẫn do simulation. Giữ nhấp nhô dọc của nguồn và bù các frame có chân xuống dưới mặt đất. Đây không phải foot IK hoặc bảo đảm hết trượt chân trong mọi tình huống.

Shader chọn walk khi đang di chuyển; run khi R>1,25; chop khi đứng làm việc; nghỉ dùng rest pose. Tốc độ time lấy từ `delta * game_speed_multiplier`, dừng khi pause. Ngưỡng run chỉ là biểu diễn theo tốc độ hiện có, không thêm nút sprint hay thay stat của dân. Build/attack dùng lại chop vì nguồn chưa có clip riêng; timing damage vẫn theo simulation.

## Build và xuất lại

1. Lưu nguồn mới dưới `model3d`; kiểm tra topology, bone weights, scale, hướng và các action trước.
2. Chạy `model3d/tools/build_farmer_fbx.py` trong Blender. Script nhập FBX vào scene mới, thêm palette/công cụ, làm LOD, chuẩn hóa, bake binary và ghi ba GLB vào project. Script đọc FBX, không tự đọc chỉnh sửa tay ở `.blend`; sửa nguồn FBX hoặc script nếu muốn tái tạo thay đổi.
3. Script lưu `model3d/farmer/farmer_fbx_ready.blend`, gồm cả ba action để chỉnh/tham khảo; binary VAT và manifest ở `model3d/farmer/fbx-runtime-build`.
4. Chạy Godot `--headless --path <de-che> --script res://tools/build_farmer_vat.gd`. Bước này chuyển binary thành ba `.res` runtime và sinh `FarmerAssetData.gd`.
5. Chạy editor import rồi kiểm tra bằng GPU thật. Đồng bộ `model3d/farmer/manifest.json` với manifest build sau khi duyệt. Không đưa bản đang dang dở vào nhánh asset được phát hành mà chưa kiểm tra.

Giữ `.glb.import`: `ensure_tangents=false`, `generate_lods=false`, `create_shadow_meshes=false`, `animation/import=false`. Mesh bóng tối giản có thể bỏ UV2 làm sai bóng animation; dùng đầy đủ vertex channels. Material opaque, bật cull back. Dùng cull margin cho đầy đủ vùng chuyển động, hiện farmer1,1 unit.

## Duyệt và benchmark

`FarmerVisualChecks.tscn` kiểm tra ngân sách, kênh màu/mask trước/sau, pivot, VAT rest khớp vertex ID, clip thật sự biến dạng, material đúng texture từng LOD, buffer swap/growth, forward, stop, pause và fallback. Phải bỏ `--headless` để đọc lại MultiMesh buffer. Các gate LOD hiện1200/400/250 tam giác.

`FarmerShowcase.tscn` hiển thị tám hướng/ba LOD; không có `--capture` thì animation chạy trực tiếp. `--hero` cho cận cảnh trước/sau/chop, `--capture=<path.png>` chụp rồi thoát.

`FarmerCrowdBenchmark.tscn` cố định render1920×1080. Mặc định5000 dân với simulation, 25 dân nhận move; `--capsules` là đối chứng. `--lod=2 --animate-all` hoặc `--lod=0 --animate-all` đo render 5000 clip cùng lúc bằng batch thật, nhưng đóng băng simulation và tắt cập nhật buffer sau setup. Vì vậy không dùng tick/emit của ca animate-all để suy ra tải mô phỏng.

Chạy benchmark tuần tự, cùng GPU/camera/shadow/resolution, 3 giây warmup +8 giây đo. Không kết luận hiệu năng toàn bộ trận từ cảnh không HUD/terrain/tài nguyên/AI chiến đấu. Chạy thêm PresentationChecks và WorkerGameplayChecks trước khi thay model chính.

LOD chọn theo pixel render tại điểm camera nhìn mặt đất, có bù stretch/HiDPI và hysteresis: 48/56 px giữa LOD0–1, 20/26 giữa LOD1–2. Đây vẫn là LOD theo zoom chung của batch; chưa chia sector hoặc khoảng cách từng dân.

## Khi làm nhân vật tiếp theo

Giữ nguồn riêng và backup bản runtime hiện hành. Chốt silhouette, màu đội tám hướng và tỷ lệ trước; bake cả ba LOD với cùng thứ tự clip và phase. Kiểm tra giá trị hữu hạn, bounds, chân/hướng, mask và texture–mesh alignment sau import. Không copy VAT farmer sang mesh khác dù số vertex giống nhau.

Clip mới cần duyệt loop seam, vùng nách/hông/gối, tay/công cụ, root motion và cull bounds. Muốn có blend giữa các action, carry/death hoặc tương tác công cụ chính xác cần bổ sung pipeline/clip và đo lại; bản hiện tại chỉ nội suy các frame trong cùng clip.

Bản trước được giữ tại `model3d/farmer/runtime-v1-backup`; script dựng v1 giờ xuất vào `model3d/farmer/legacy-v1-build`, không ghi đè farmer FBX đang dùng.

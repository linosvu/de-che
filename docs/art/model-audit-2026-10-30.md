# Deche — kiểm tra nhân vật 3D đầu tiên

Ngày: 30/10/2026. Nguồn: `model3d/low-poly human model.glb`.

## Kết luận

**Đạt để làm mẫu định hướng nhân vật dân làng; chưa đạt để nhân bản thành đội quân trong bản game chính.** Dáng người, áo sáng, quần nâu, tóc và bàn tay đơn giản phù hợp hướng medieval stylized. Cần sửa nhận diện đội, cấu trúc mesh, chuẩn kích thước và pipeline animation trước khi coi đây là asset sản xuất.

Đánh giá phong cách là nhận xét mỹ thuật từ ảnh Blender và tư liệu chính thức DINO, không phải xác nhận dùng cùng thông số kỹ thuật hoặc asset của DINO. Không có ngân sách polygon nội bộ của DINO trong dữ liệu kiểm tra. Tham chiếu: [trang chính thức trên Steam](https://store.steampowered.com/app/1272320/Diplomacy_is_Not_an_Option/).

## Phạm vi và bằng chứng

- Dùng Blender MCP kết nối Blender 5.2.2 LTS; kiểm tra dữ liệu mesh, shader, topology và quan sát trước/phải/chéo/trên trước/trên sau.
- Nhập GLB vào scene tạm để đối chiếu với mesh đang mở: số vertex/face giống nhau, sai lệch vị trí vertex theo thứ tự bằng 0. Đã gỡ bản nhập kiểm tra.
- Nguồn GLB: 590.280 byte, generator Tripo, SHA-256 `0cc11443c3e04b5bd2efe42dd1f1eea51fdab421e3e24831bfc51c1fc61180b1`.
- Scene đang mở chưa lưu và đã có thay đổi từ trước. Không ghi đè GLB, không lưu scene gốc, không sửa mã game. Ảnh bằng chứng được render bằng scene riêng rồi gỡ scene đó.
- Chưa benchmark GPU, chưa đưa model vào Godot, chưa kiểm tra biến dạng animation. Không kết luận FPS hoặc chất lượng animation từ viewport Blender.
- Add-on báo protocol 14 trong khi server mong đợi 15; các thao tác kiểm tra/render đã chạy được. Khi thuận tiện có thể cập nhật bằng `uvx mcp-for-blender install-addon`, sau đó bật lại add-on và Start MCP Server.

## Số liệu đo trực tiếp

- 1 mesh, 1 primitive/material; 6.785 vertex nhập vào Blender, 5.258 tam giác, không có quad.
- Kích thước Blender: rộng 0,566 × sâu 0,231 × cao 1,000 đơn vị; scale object (1,1,1); chân thấp nhất Z=0, origin (0,0,0). GLB dùng Y-up, Blender hiển thị Z-up.
- 1 UV map; 1 texture base color JPEG 1024×1024 nhúng trong GLB. Shader chỉ dùng base color; metallic 0; roughness 0,5; alpha 1. GLB bật `doubleSided`.
- Tất cả 5.258 face dùng smooth shading. Không có modifier, armature, vertex group, skin hoặc animation trong GLB.
- Nếu toàn bộ 5.000 nhân vật cùng dùng mesh này, tổng hình học là 26.290.000 tam giác cho một lượt vẽ hình học; shadow pass có thể thêm chi phí. Đây là phép nhân số học, không phải số tam giác đã đo trong GPU hoặc dự báo FPS. MultiMesh giảm chi phí gửi lệnh, không tự giảm hình học.

## Đánh giá hiển thị theo hướng DINO

**Nên giữ:** silhouette người rõ, đầu/tóc dễ đọc, tay và giày đủ lớn, ít nhóm màu, áo trắng ngà tách khỏi quần tối. Hợp làm bộ khung dân làng; công cụ cầm tay và dáng hoạt động sẽ giúp phân biệt nghề.

**Cần chỉnh:**

1. Màu xanh chủ yếu nằm ở vạt trước. Ảnh nhìn từ trên sau gần như chỉ còn trắng/nâu. Thêm vùng màu đội ở vai, lưng hoặc khăn/mũ, kiểm tra đủ 8 hướng. Dùng team mask trong cùng material để đổi màu vùng vải mà vẫn giữ da/tóc/quần. Không chỉ đổi toàn bộ albedo sang màu đội.
2. Bề mặt khá mềm vì smooth shading và màu texture. Cần các mặt phẳng lớn sạch, sắc cạnh có chọn lọc ở tóc/giày/vạt áo; giảm mảng loang và nếp nhỏ. Không chuyển toàn bộ mesh sang flat shading một cách máy móc vì sẽ lộ lưới tam giác dày.
3. Chi tiết mặt và nếp quần sẽ ít có ích ở khoảng cách RTS; ưu tiên đầu, vai, màu đội, công cụ và tư thế. Ảnh kiểm tra Blender là góc nhìn xấp xỉ 50°, không mô phỏng chính xác pixel trong game.
4. Texture 1K không phải vấn đề lớn nếu được chia sẻ giữa các instance. Có thể thử 512 sau khi đơn giản hóa màu, nhưng phải so ở camera thật; không giảm chất lượng chỉ vì file gốc nhỏ.

Ảnh bằng chứng:

- [Nhìn chéo](model-audit-2026-10-30/three-quarter.png)
- [RTS nhìn trước](model-audit-2026-10-30/rts-front.png)
- [RTS nhìn sau — thiếu màu đội](model-audit-2026-10-30/rts-back.png)

## Topology: cần làm sạch trước khi rig

Mesh nhập có 6.752 cạnh biên và 6.760 cạnh không manifold (bao gồm cạnh biên). Vertex tách ở seam UV/normal có thể làm số này cao; không được coi mọi seam là lỗi hay weld trực tiếp file nguồn.

Kiểm tra trên **bản BMesh trong bộ nhớ**, merge theo vị trí ở ngưỡng 0,00001 đơn vị, không áp dụng lên model:

- Còn 2.319 vertex, chia thành 10 thành phần liên thông: 925, 690, 214, 212, 109, 109, 16, 16, 14, 14 vertex.
- Còn 209 cạnh biên; 876 cạnh không manifold tính cả cạnh biên; 1 face diện tích dưới 1e-12; không có vertex rời không nối cạnh.

Kết quả cho thấy việc tách vertex không chỉ do seam. Các lớp quần áo/miếng rời có thể là chủ ý và mesh game không bắt buộc kín hoàn toàn. Tuy vậy cần kiểm tra mặt chồng, mặt bên trong, hướng normal, lỗ thật và kết nối vùng vai/nách/hông/gối. Sửa hoặc retopology các khớp trước khi skin; không tự động weld/decimate toàn bộ vì có thể hỏng UV và biên quần áo.

`doubleSided` có thể đang che mặt sai hướng/lỗ từ góc ngược. Sau khi sửa topology, thử backface culling; giữ hai mặt chỉ ở phần thật sự cần như vạt vải. Chưa xác nhận tất cả các mặt hiện đã có winding đúng.

## Các điểm tích hợp bắt buộc với Deche

Đã đọc `de-che/nodes/WorldRenderer.gd`, `de-che/nodes/UnitRenderBuffer.cs` và camera profile:

1. `_ensure_batch()` gán `mm.mesh = _capsule`, gom theo loại unit và player; model chưa được dùng ở đây. GLB hiện nằm ngoài thư mục project `de-che`, nên cần đưa bản xuất duyệt vào thư mục asset bên trong project để Godot import.
2. Renderer đặt `material_override = _team_material(player_id)`, hiện chỉ tô albedo theo đội. Nếu giữ cách này sẽ thay shader/texture gốc. Cần material dùng base texture + team mask, chia sẻ theo batch; giữ nguyên cơ chế batch khi thử model mới.
3. `UnitRenderBuffer.render()` cộng `0.875 * scale.Y` vào độ cao để đặt capsule. Model nguồn đã có pivot ở chân; dùng nguyên offset sẽ làm nổi nhân vật. Cần chuẩn hóa pivot hoặc thêm quy ước offset theo loại mesh, và cập nhật cả đường hiển thị khác nếu có.
4. Model cao khoảng 1 đơn vị, trong khi offset hiện gợi ý capsule cao 1,75. Chốt chuẩn chiều cao dân làng (đề xuất khởi đầu 1,75 đơn vị), vòng chọn và điểm gắn công cụ; đây là quyết định pipeline cần thử, không phải chiều cao thực của nhân vật DINO.
5. Kiểm tra hướng tiến khi chuyển Y-up/Z-up và quy ước forward của renderer; thử lệnh đi theo các hướng trước khi chốt xoay model.
6. MultiMesh hiện chỉ cập nhật transform; không cung cấp animation xương độc lập cho từng instance. Cần thử một nhân vật rig bằng Skeleton3D/AnimationPlayer để duyệt chuyển động, sau đó chọn pipeline đám đông qua benchmark (ví dụ animation bake/VAT hoặc skinning qua shader). Không tạo hàng nghìn Skeleton3D trước khi đo chi phí.
7. Camera mặc định pitch 50°, yaw 45°, FOV 30°, distance 70; khoảng zoom 18–140. Phải duyệt ở min/default/max zoom và camera xoay, không chỉ ảnh cận Blender.

## Bước tiếp theo nên làm

**Mốc đầu tiên: hoàn thiện một dân làng mẫu đi lại được trong Godot, rồi mới mở rộng bộ nhân vật.**

1. Lưu bản nguồn riêng. Tạo bản làm việc `villager_base_v01.blend`; làm sạch/retopology vùng khớp, giữ silhouette và UV cần thiết.
2. Chốt hình khối và thêm màu đội đọc được cả mặt sau; làm team mask. Duyệt ở độ cao nhân vật trên màn hình 24, 48, 96 pixel để tìm chi tiết thừa. Đây là các mức thử, không phải kết quả kiểm tra đã đạt.
3. Tạo LOD theo ngân sách thử ban đầu: LOD0 1.500–2.500 tam giác; LOD1 600–1.000; LOD2 200–400. Giữ bản 5.258 tam giác để đối chiếu. Các mức này là đề xuất cho Deche, cần điều chỉnh theo phần cứng mục tiêu và độ cao pixel; không phải tiêu chuẩn DINO hoặc bảo đảm hiệu năng.
4. Rig đơn giản, skin thử vai/hông/gối; tạo idle và walk trước. Duyệt chân chạm đất, tay không xuyên thân, không nứt seam, chuyển idle/walk không giật. Sau đó mới làm work/carry/attack/death theo vai trò.
5. Xuất GLB vào project; sửa material, chiều cao, pivot và forward như các điểm tích hợp bên trên. Làm scene duyệt riêng gồm 1, 100 rồi 1.000 và 5.000 unit, không thay toàn bộ màn chơi ngay.
6. Đo CPU/GPU frame time, draw calls, memory và chi phí shadow với số unit thực sự nhìn thấy; so cùng camera 1080p với capsule hiện tại. Nếu mục tiêu là 60 FPS, tổng frame budget là 16,67 ms; phải dành phần cho mô phỏng/UI/terrain, không giao toàn bộ cho nhân vật.

Điều kiện chuyển sang làm thêm quân lính: model đứng đúng mặt đất và đúng hướng, giữ texture khi đổi đội, nhận diện được đội từ 8 hướng ở zoom mặc định, idle/walk không lỗi khớp, LOD không làm đổi silhouette rõ rệt và đạt ngân sách frame đã thống nhất trên máy mục tiêu.

## Trạng thái bàn giao

Hoàn tất kiểm tra và lưu ảnh bằng chứng. **Chưa chỉnh sửa hay xuất bản asset tối ưu; chưa có LOD, rig hoặc benchmark runtime.** Không nên đánh dấu model là production-ready. Bước ưu tiên là làm sạch một dân làng mẫu + màu đội + kiểm tra tích hợp, trước khi sản xuất thêm biến thể.

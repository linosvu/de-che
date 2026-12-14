# Nền địa hình DeChe

Ngày30/10/2026. Đã áp dụng vào scene chơi `Playground` và benchmark mặc định.

![Cỏ và đất quanh nhà trong Godot](village.png)

![Chuyển tiếp cỏ–cát–nước ở rìa bản đồ](coast.png)

## Nội dung

- Grass Base: cỏ xanh olive, thay đổi sắc độ rộng và nhỏ, lấy tọa độ worldXZ nên không thay tỷ lệ khi đổi kích thước bản đồ.
- Grass Details: nét/đốm cỏ ngắn và normal nhẹ nằm trong texture; không sinh thêm hàng nghìn mesh cỏ.
- Dirt/Sand: đất nâu mềm quanh footprint công trình và một ít mảng đất tự nhiên; cát vàng nhạt gần rìa, thêm dải cát ẩm sát nước.
- Blending: trộn liên tục bằng mask và texture nhiễu seamless. Nước chuyển từ xanh nông sang xanh sâu, có gợn nhẹ và vệt bọt ven bờ. Không dùng alpha transparency cho toàn mặt nền.

## Texture seamless

Asset ở `de-che/assets/terrain`: ba cặp albedo/normal512×512 và một blend noise512×512. Generator `model3d/tools/build_terrain_tiles.py` dùng lattice tuần hoàn, nội suy mượt và đạo hàm quấn biên để tạo normal. Seed83017 có thể tái tạo. Các điểm mép là mẫu kề nhau của một hàm tuần hoàn, không phải viền bị copy lặp.

Đã xem [cỏ ghép3×3](grass-repeat-3x3.png) và ảnh render gần/xa, không thấy đường nối tile. Độ biến thiên trung bình khi đi qua biên: grass0,00562, dirt0,00487, sand0,00346; trong ảnh tương ứng0,00623/0,00911/0,00611. Biên không có bước nhảy lớn hơn phần bên trong. Shader bật repeat, mipmap và anisotropic filtering; albedo dùng source_color, normal và blend noise dùng dữ liệu tuyến tính. Mọi texture đã import kèm mipmap.

Tile cơ sở phủ8đơn vị thế giới. Một mẫu cỏ xoay90độ với tỷ lệ khác và nhiễu quy mô lớn giảm dấu hiệu lặp dễ nhận ra. Các mảng nền/chunk dùng cùng worldXZ nên không tự tạo đường nối do UV riêng.

## Tích hợp và giới hạn

`de-che/nodes/visuals/TerrainVisual.gd` gắn vào mesh Ground hiện có, dùng `terrain.gdshader`. Nền là một plane, không thay collider/navmesh hay độ cao mô phỏng. Mask đất chỉ dựng lại khi vị trí/loại/góc xoay công trình thay đổi hoặc công trình bị xóa; HP, animation và tick thông thường không gây bake lại. Mask được xóa ở trận mới và giới hạn2048×2048 trên map4096.

Bản đồ hiện không có schema nước nội địa. Cát ở sát rìa vùng chơi hình chữ nhật; biển là phần visual bên ngoài collider/grid gốc. GameInputHandler bỏ qua điểm đất nằm ngoài vùng chơi, ngăn click ra lệnh di chuyển/đặt nhà giữa phần biển trang trí. Chưa có sông, hồ, đảo bất quy tắc hoặc gameplay tàu thuyền. Minimap giữ nền chiến thuật hiện có. Không thay model hoặc hitbox chọn đã sửa trước đó.

## Xác minh

- `TerrainChecks.tscn`: PASS trên Godot4.7.2 Mono/D3D12/RTX5060. Kiểm tra mask quanh nhà, không có stamp ở cỏ xa, HP không tái dựng mask, mipmap của sáu texture albedo/normal, reset trận, giới hạn mask map4096 và loại phần nước khỏi tọa độ đất.
- `Playground --self-test`: PASS,0 lỗi; chọn quân, lấy gỗ, di chuyển và xây nhà trong scene chơi với terrain mới.
- Shader chạy trên GPU thật; đã kiểm tra ảnh [làng](village.png), [bờ cát](coast.png), [vùng rộng](large-area.png), [bản đồ có HUD](game-map.png).
- Import không có lỗi parser; `git diff --check` đạt.

Đo ngắn cùng seed42, map512,506 quân thực tế,5000 tài nguyên, HUD, warmup3giây và đo8giây. Viewport thực tế2223×1250 do DPI. Nền phẳng: frame trung vị0,954ms, p99=4,572ms; nền mới:0,950ms và4,437ms. Cả hai đạt gate FPS/tick/path và p99/realtime; sai khác nhỏ giữa hai lượt không đủ để kết luận tăng tốc. Terrain thêm một node trong fixture benchmark; scene chơi dùng mesh Ground hiện có.

Log: `docs/terrain-import.log`, `docs/terrain-check.log`, `docs/terrain-playground.log`, `docs/terrain-bench-flat.log`, `docs/terrain-bench-new.log`. Benchmark hỗ trợ `--flat-terrain` để đối chiếu nền cũ. Hướng dẫn chỉnh tile, độ rộng bãi cát và tái tạo: `de-che/assets/terrain/README.md`.

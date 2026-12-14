# Relic trong game — 01/11/2026

Đã thay khối cầu tím placeholder bằng hộp bảo vật đồng–vàng, ngọc xanh và đế đá. Model giữ màu trung lập cho mọi người chơi; không thêm nguồn sáng hoặc vật liệu trong suốt.

![Relic trong renderer Godot](relic-in-game.png)

## Asset

- Nguồn độc lập: `model3d/relic/runtime-prepared/relic_prepared.blend`.
- Runtime: `de-che/assets/resources/relic/relic_lod0.glb`, `relic_lod1.glb`, `relic_lod2.glb`.
- Ba LOD **360 / 192 / 96 tam giác**, **756 / 408 / 216 đỉnh render**; tổng GLB 51.884 byte.
- Mỗi LOD một mesh/surface/material, màu vertex RGB, alpha=1, không texture/UV/rig/animation.
- Kích thước 0,94 × 0,72 × 1,46 m. Origin giữa chân, scale đơn vị, đáy sát đất.
- Blender kiểm tra không cạnh hở/non-manifold, mặt diện tích 0, cạnh sai hướng hoặc đỉnh rời. Import ngược ba GLB xác nhận topology, bảng màu và opacity.
- File nguồn berry, mỏ, dân và Kỳ Quan không bị ghi đè. Các scene cũ trong phiên Blender đang mở được giữ nguyên.

## Tích hợp

`StaticVisualCatalog.gd` nạp ba mesh và chia sẻ một `StandardMaterial3D`. `WorldRenderer.gd` dùng MultiMesh theo sector có sẵn; không tạo node/physics collider cho từng relic. Mesh hiển thị cũng là mesh dùng để ray-pick.

Các ngưỡng LOD là 64/22 pixel với hysteresis có sẵn. Import Godot tắt automatic LOD, tangent, animation và light baking cho bộ GLB này. Số lượng relic thông thường ít; chưa đo một trận lớn nên không suy ra FPS từ kiểm tra asset.

Relic có amount=1 được hiển thị đúng kích thước, không dùng quy tắc amount/100 hoặc độ nâng 1,45 m của sphere placeholder. Amount=0 ẩn hình ngay, rồi dọn slot/selection khi nhận sự kiện xóa. Relic do map sinh, save tải lại hay người mang chết đều dùng catalog theo type=`relic`, không cần lưu đường dẫn model trong trạng thái gameplay.

Model mới dành cho relic trên mặt đất. Lớp hiển thị vật cầm trên tay tu sĩ chưa được bổ sung trong thay đổi này.

## Kiểm chứng

- Build project: thành công, 0 warning/error.
- `RelicAssetChecks.tscn`: **44 kiểm tra PASS**, cả ba LOD, palette, shared material, pivot, kích thước amount=1, picking, selection, tu sĩ nhặt/nộp vào tu viện, dọn hình sau nhặt, chiến đấu làm người mang chết rồi sinh relic rơi xuống đất, reset scene. Log `docs/relic-game-check.log`.
- Core `WonderRelicTests` + `ResourceSearchTests`: **31/31 PASS**.
- Kiểm tra hồi quy renderer dâu và mỏ: xem `docs/relic-BerryAssetChecks.log`, `docs/relic-MineralAssetChecks.log`.

Để dùng: chạy lại project. Mọi tài nguyên `relic` hiện có tự dùng model mới; không cần chỉnh bản đồ hoặc dữ liệu khai thác.

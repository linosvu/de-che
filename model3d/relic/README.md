# Relic — hộp bảo vật đồng–vàng

Nguồn riêng: [runtime-prepared/relic_prepared.blend](runtime-prepared/relic_prepared.blend). File mở độc lập, chỉ chứa scene `Relic_GildedCasket_v1` với ba LOD và camera/đèn preview. Những scene đang mở trước đó trong Blender được giữ nguyên.

- Model trung lập: thân đồng, viền/nắp vàng, ngọc xanh, đế đá nhỏ; không đổi màu theo đội.
- LOD0/1/2: **360 / 192 / 96 tam giác**, **756 / 408 / 216 đỉnh render**.
- Mỗi LOD một mesh, một material opaque, vertex color `RelicPalette`; không texture, rig, animation hay modifier.
- Kích thước 0,94 × 0,72 × 1,46 m; origin giữa chân, đáy Z=0, scale=(1,1,1). GLB tự chuyển sang Y-up.
- Runtime trong `de-che/assets/resources/relic`; tổng ba GLB khoảng 51 KiB.

`model3d/tools/build_relic.py` dựng trong một scene mới và xuất staging; script từ chối ghi đè nguồn relic đã có. `finalize_relic_file.py` chạy bằng Blender `--background --factory-startup` để lưu riêng `.blend`, không dùng Save As trên project Blender đang mở. Chỉ dùng cờ `--refresh-generated-relic` khi chủ động cập nhật chính nguồn relic được tạo bởi script này.

Game dùng catalog và MultiMesh hiện hữu theo sector, ba LOD theo kích thước trên màn hình. Relic amount=1 giữ đủ kích thước và đặt sát đất. Nhặt relic xóa hình cùng selection, không để lại phần trang trí; relic rơi do tử trận cũng tự dùng model này.

[Báo cáo và ảnh trong game](../../docs/art/relic-game/report.md).

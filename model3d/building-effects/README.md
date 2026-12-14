# Building effects V2 — 01/11/2026

Phiên bản đang dùng: **V2**, trong `de-che/assets/building_effects/v2`.

- Lò rèn: khói xám mềm từ ống khói, 12 hạt CPU, shader không texture, không đổ bóng, ngừng phát khi camera cách trên 100 wu. Hiệu ứng theo trạng thái hoàn thành công trình.
- Cối xay: tách thân và rotor từ ba mesh LOD hiện có một lần, cache dùng chung; rotor xoay 0,55 rad/s, giữ vật liệu màu đội. Không thêm tam giác và không nhân bản mesh theo từng nhà. Khi xây dựng dùng model tĩnh đầy đủ; hoàn thành mới quay. Cánh thật được ray-pick theo vị trí xoay.
- Tốc độ theo game; pause dừng hiệu ứng. Thay LOD giữ góc cánh; xóa/reset công trình dọn node hiệu ứng.
- Nguồn `.blend` và GLB của mill/blacksmith giữ nguyên. Đây là version hiệu ứng runtime, không phải bản dựng hình Blender mới.

`v1-backup/` lưu renderer/catalog và hai script dựng model trước thay đổi. `v2/` lưu snapshot renderer, script, shader và manifest SHA-256 của bản bàn giao. Những chỉnh sửa tiếp theo sau bản bàn giao này cần thư mục V3 trở lên, giữ V1/V2.

Kiểm chứng bằng renderer OpenGL thật: `BuildingEffectsV2Checks.tscn`, **20 kiểm tra PASS** (khói, vị trí, xoay, pause, ba LOD, giữ số tam giác, màu đội, trạng thái xây dựng, picking và reset). Log: `docs/building-effects-v2-check.log`. Chưa đo hiệu năng nhiều lò rèn cùng lúc.

![Hiệu ứng V2 trong game](effects-v2.png)

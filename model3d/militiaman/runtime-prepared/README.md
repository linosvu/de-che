# Dân quân v1

Lưu trữ: game hiện dùng model người dùng đã sửa/tối ưu tại
`../user-rework-v2/militiaman_optimized.blend`. Các số liệu bên dưới là bản v1.

Model nguyên bản, đồng bộ palette RTS hiện tại: áo vải màu phe, tay áo
vải thô, đai/mũ da, kiếm ngắn và khiên gỗ. Không dùng asset ngoài.
Cao 1,77 m, pivot chân; Blender Z-up nhìn -Y, GLB Y-up nhìn +Z.

- LOD0: 664 tam giác / 1240 đỉnh render / 69924 byte.
- LOD1: 452 tam giác / 876 đỉnh render / 49716 byte.
- LOD2: 304 tam giác / 596 đỉnh render / 34264 byte.

Mỗi LOD một mesh/material opaque, không texture, skeleton hoặc node riêng
cho từng quân khi chạy. Vertex RGB là palette; UV2.x là ID phần cứng
(0 thân, 1/2 chân, 3 tay khiên, 4 tay kiếm), UV2.y là mask màu phe.
Shader GPU tạo đứng thở, đi, chém; kiếm/khiên chuyển động theo tay.
Đây là animation thủ tục, GLB không chứa clip skeletal. Chu kỳ chém trang trí
hai giây không điều khiển sát thương/thời điểm impact của simulation.
Chưa thêm chuyển động chết/lưu xác; giữ vòng đời unit hiện có.

Renderer MultiMesh dùng chung mesh/material theo phe, custom data lấy từ
UnitRenderRegistry/UnitRenderBuffer hiện có; không tăng số node theo quân.
LOD dùng cùng phép đo chiều cao trên màn hình và hysteresis với Dân làng.
Màu áo/khiên theo phe, pass xuyên vật cản chỉ cho phe người chơi cục bộ.
Không đổi giá, chỉ số, va chạm hoặc luật huấn luyện.

Nguồn: militiaman_prepared.blend; script ../../tools/build_militiaman.py.
Game: de-che/assets/units/militiaman. Ảnh Blender:
docs/militiaman-blender-preview.png. Ảnh game: docs/militiaman-game-preview.png.

Kiểm tra:
- Blender nhập lại cả ba GLB: đúng tam giác, material, UV2, ID phần, mask, chiều cao.
- dotnet build: 0 warning, 0 error.
- Godot import: thành công khi được quyền đọc GodotSharp và cấu hình người dùng.
- MilitiaVisualChecks.tscn: PASS (LOD, grounding, màu phe, idle/move/stop,
  kênh attack custom data, chọn quân, pause/reset, fallback và Dân làng).
- FarmerVisualChecks.tscn: PASS sau khi chuyển quân fallback của fixture sang man_at_arms.

Log: docs/militia-import.log, docs/militia-check.log,
docs/militia-farmer-regression.log. Bài kiểm tra attack hiện xác nhận kênh GPU;
không phải bài kiểm tra thời điểm sát thương hoặc cân bằng giao chiến.

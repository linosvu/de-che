# Nhìn và chọn quân bị che

Ngày30/10/2026. Đã áp dụng vào WorldRenderer và input/HUD của project.

![Dân sau cây và nhà hiện bóng; vòng chọn nằm trên mặt đất](after.png)

## Hành vi

- Quân của người chơi có silhouette bán trong suốt theo màu đội chỉ ở phần bị công trình/tài nguyên che. Unit che unit không kích hoạt hiệu ứng. Phần nhìn thấy giữ material gốc. Không thêm silhouette cho quân địch.
- Vòng chọn nằm sát mặt đất: phần nhìn thấy xanh rõ, phần bị công trình/tài nguyên che hiện xanh mờ(alpha0,20). Unit che vòng không kích hoạt pass mờ. Chỉ đơn vị đang chọn/được đánh dấu có vòng. Thanh máu vẫn chỉ hiện khi bị thương theo quy tắc cũ.
- Alt+click trái chọn quân mình qua vật cản. Shift+Alt+click thêm quân vào nhóm. Kéo khung chọn giữ hành vi hiện có. Click thường và chuột phải vẫn dùng giao điểm gần camera nhất để tránh chọn xuyên cây ngoài ý muốn.
- Bảng thông tin quân có gợi ý phím; hướng dẫn đầu trận và tooltip có bản tiếng Việt/Anh.

## Cách triển khai

Thêm một material next_pass theo batch của quân người chơi. Farmer dùng chung `farmer_vertex.gdshaderinc` cho cả pass thường và silhouette: cùng VAT texture, frame, gait chạy/đi bộ/chặt và thời gian. Các unit capsule dùng shader silhouette chung. Không tạo node hoặc raycast vật cản riêng cho từng quân mỗi frame.

Fragment so sánh độ sâu view-space tái dựng từ depth texture của Forward+/reverse-Z. Công trình và tài nguyên có một pass trong suốt ghi stencil1, priority-20, chỉ tại pixel mà chính bề mặt đó khớp depth gần nhất(sai số0,035). Unit/terrain/gốc cây trang trí không ghi stencil. Một cây nằm sau unit không đánh dấu pixel của unit phía trước. Pass silhouette đọc stencil==1 rồi kiểm tra phần quân nằm sau vật cản(sai số0,08). Pass vòng chọn mờ cũng đọc stencil==1 và dùng alpha0,20; vòng chính vẫn bật depth test. Không ghi depth/bóng hoặc thay collider.

Không nhân đôi scene/node theo từng cây; pass đánh dấu dùng chung resource `static_occluder.tres` trên material nhà và các batch tài nguyên. Thêm một lượt vẽ geometry cho nhóm vật cản; không thêm raycast CPU mỗi frame. Tham khảo API [stencil của Godot](https://docs.godotengine.org/en/latest/tutorials/shaders/shader_reference/spatial_shader.html#stencil-modes).

Material được làm mới khi khởi tạo trận để quyền hiển thị bám đúng local_player_id. Alt+click chỉ truy vấn body quân mình, không chọn quân địch xuyên vật cản. Body picking vẫn dùng capsule nội suy đã có; không raycast từng công cụ/chi tiết VAT.

## Kiểm tra

- `OcclusionChecks.tscn`: PASS. So ảnh GPU trước/sau trên scene cố định: vùng dân sau cây thay đổi855pixel, sau nhà746pixel; dân đứng ngoài0pixel đổi màu, vùng quân địch0pixel đổi màu. Các số này là mẫu ảnh trong fixture, không phải cam kết mọi góc nhìn.
- Kiểm tra click thường vẫn chọn đúng cây phía trước; sự kiện Alt+click thật chọn dân bị che; Shift+Alt thêm dân sau nhà; bộ lọc xuyên vật cản loại quân địch; VAT/time khớp qua baLOD.
- Kiểm tra ảnh sau yêu cầu cuối: unit chồng unit có0pixel thay đổi khi bật silhouette, fixture xác nhận unit phía trước thực sự che unit sau. Vòng bị nhà che hiện450pixel, độ tương phản kênh xanh khoảng33% so với vòng ép vẽ đậm; vòng bị unit che có0pixel thay đổi khi bật pass mờ. Vòng ngoài đất trống vẫn hiện rõ. OcclusionChecks: PASS; ảnh sau đã cập nhật.
- `FarmerVisualChecks`: PASS. `PickingChecks`: PASS,49411 điểm qua ba khoảng cách/hai chế độ co giãn, không sai vùng click; lấy gỗ và di chuyển đạt.
- `Playground --self-test`: PASS,0 lỗi, có HUD mới. `git diff --check`: đạt.
- Benchmark map512/seed42,506 quân thực tế/5000 tài nguyên/HUD, viewport2223×1250, đo8giây: frame trung vị1,214ms, p99=6,202ms; các gate FPS/tick/path và p99/realtime đều đạt. Pass depth/transparent có thêm chi phí GPU; không tuyên bố tăng FPS. Node tối đa234, không tăng so với fixture terrain trước đó.

Logs: `docs/occlusion-{check,farmer,picking,playground,bench}.log`. Ảnh đối chiếu: [trước](before.png), [sau](after.png). Test GPU dùng Godot4.7.2 Mono, D3D12 Forward+, RTX5060; chưa kiểm chứng renderer Compatibility/Mobile.

Log lượt sửa stencil cuối: `docs/occlusion-static-mask.log`, `docs/occlusion-static-mask-bench.log`. Benchmark cùng cấu hình506quân/5000tài nguyên tiếp tục đạt gate FPS/tick/path và p99/realtime. Số đo ở đoạn benchmark phía trên thuộc bản trước khi thêm bộ lọc loại vật cản.

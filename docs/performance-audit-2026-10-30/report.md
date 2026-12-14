# Kiểm tra hiệu năng project DeChe

Đợt đo30/10/2026; cập nhật trạng thái31/10/2026. Phạm vi: scene chơi thật, render/VAT/LOD/terrain/stencil, HUD/minimap, cấu hình hiển thị, simulation/pathfinding/separation, kiểm tra gameplay và tải lớn.

## Kết luận hiện có

**Chưa tái hiện được mức100FPS đầu trận trong phép đo độc lập. Chưa đủ bằng chứng để kết luận đã sửa đúng nguyên nhân giảm FPS mà người chơi gặp.** Máy đo i5-12400F/RTX5060, Godot4.7.2 Mono/D3D12 Forward+. Cần thu trace ngay lúc game thật chậm; đã thêm F10 để ghi8giây cùng độ phân giải thực, render scale, MSAA, VSync, giới hạnFPS, trạng thái debugger, wall-frame p50/p99 và timestamp GPU/CPU render.

Đường dẫn ghi khi nhấnF10: `user://diagnostics`, trên máy này là `C:/Users/Linios/AppData/Roaming/Godot/app_userdata/DeChe/diagnostics`. File JSON tự có timestamp. Việc ghi không thay đổi save hoặc cấu hình đồ họa.

## Dữ liệu đã xác nhận

- Scene Playground thật, map `skirmish2`,6unit/2867tài nguyên, buffer1920×1080/High4×MSAA: các lượt độc lập dao động khoảng800–930FPS, p99 khoảng2,0–2,9ms; GPU trung vị khoảng0,85–0,89ms. Đây là benchmark uncapped với camera cố định, không phải đo trực tiếp phiên game100FPS.
- Cùng camera, buffer3840×2160/Ultra8×MSAA: khoảng240–264FPS, GPU trung vị3,56–3,78ms ở các lượt reference. Các lượt khác nhau có dao động; không lấy một cặp ngắn để tuyên bố mức tăngFPS.
- Thử tắt riêng HUD, terrain và occlusion ở1080p cho thấy tất cả đều có chi phí. HUD/minimap và pass che khuất đáng theo dõi; terrain trong cảnh này không giải thích được một mình việc từ144xuống100.
- Có lượt Windows thay đổi kích thước cửa sổ thành2560×1369 hoặc3840×2208. Các log này giữ để kiểm toán nhưng **loại khỏi so sánh cùng độ phân giải**. Harness sau đó khóa kích thước buffer render độc lập kích thước cửa sổ/DPI.
- Thử gắn remote debugger không kết nối được vào editor; lượt đó không chứng minh overhead của debugger. Godot MCP cũng không kết nối bridge, nên dùng CLI/GPU và dữ liệu cục bộ.

## Thay đổi giữ lại

- Minimap cache dữ liệu marker khi quân và camera đứng yên, cập nhật mỗi render frame khi đang nội suy di chuyển. Giữ cache tài nguyên tĩnh; kiểm tra unit, pan/yaw/zoom và invalidation đã đạt.
- Bật tối ưu IL cho lớp Godot C# trình bày, giữ portable debug symbols; core đã tối ưu từ trước. Không thay bước mô phỏng50ms hoặc giảm số tick để nâng FPS.
- Giảm truy vấn láng giềng chắc chắn không thể va chạm trong solver, giữ thứ tự xác định và giới hạn dịch chuyển. Phần tách đứng nghỉ được bổ sung ở lượt sửa sau: [báo cáo khoảng cách](../art/unit-spacing/report.md).
- ProfileLow tắt bóng mặt trời; Medium giới hạn khoảng cách bóng; Low/Medium bỏ ba lần lấy mẫu normal chi tiết của terrain. Giữ texture màu, seamless/blending và hiệu ứng nhận diện. High/Ultra giữ mức MSAA và chất lượng hình hiện có. Áp dụng profile nhất quán khi chưa có file settings.
- Benchmark ghi rõ MSAA/render scale, khóa buffer1080p và trả mã lỗi nếu p99 hoặc nhịp mô phỏng không đạt. Trước đó các gate này chỉ in ra nhưng không tham gia exit code: FPS trung bình cao có thể che một lượt chạy bị giật.
- Thêm `PROFILE_SLOW_TICK` chỉ khi bật profiling, chỉ rõ thời gian từng stage và các bộ đếm GC.

Một thử nghiệm dùng hardware depth bias để ghi stencil không cho thấy cải thiện đáng tin cậy ở cặpA/B, đã bỏ. Bản game giữ stencil phân loại công trình/tài nguyên như trước; không đổi roughness để mã hóa loại đối tượng, không sao chép scene hoặc tạo node riêng cho từng cây.

## Tải lớn và rủi ro còn lại

Tải3006unit/5000tài nguyên trên map512, HUD, buffer1080p, đo20giây: lượt trước khoảng400FPS trung bình nhưng p99=18,006ms, tick trung bình11,571ms và một tick104,592ms. Lượt sau tối ưu C#/láng giềng: khoảng418FPS, p99=16,492ms, tick trung bình11,114ms, tick đỉnh80,678ms. Cả hai vẫn giữ nhịp gần20tick/s; **gate tick đỉnh vẫn thất bại**. Các số này được đo trước lượt bổ sung khoảng cách đứng nghỉ, không đại diện cho benchmark cuối của thay đổi đó.

Stage chậm tập trung ở movement/separation, thỉnh thoảng có GC/cold-path spike. FPS trung bình cao không đủ để kết luận mượt ở quy mô này. Cần tiếp tục giảm tail latency của lập đường/va chạm, dự trữ workspace/cấp phát và đo lại đợt lệnh đông quân; nếu chuyển simulation sang worker thread phải tách snapshot/command/UI để không đọc dictionary đồng thời.

Chưa thử trên GPU/CPU yếu thực tế. Low ở cùng buffer4K đạt khoảng805FPS trên RTX5060 với render3D70%; kết quả đó chỉ xác nhận profile hoạt động, không mô phỏng được máy yếu. Chưa có phép đo từ bản export Release độc lập; cấu hình export chưa được thiết lập trong project.

## Kiểm tra và tái lập

- Core trước thay đổi spacing:594test đạt. Sau spacing:602test đạt. Godot build thành công.
- `MinimapMotionChecks` và `PerformanceDiagnosticsChecks`: PASS. Các log/testTRX nằm trong thư mục này và `docs/test-results/unit-spacing`.
- Harness scene chơi thật: `res://scenes/benchmark/StartupPerformance.tscn`, đối số `--map=skirmish2 --quality=2 --distance=70 --width=1920 --height=1080 --measure=10 --out=<path>`.
- Các tùy chọn phân rã: `--no-hud`, `--no-terrain`, `--no-occlusion`, `--reference`. Reference chỉ dành benchmark, không được dùng trong scene game.
- Tải lớn: `res://scenes/benchmark/Benchmark.tscn -- --map=random --map_size=512 --units=3000 --resources=5000 --players=2 --measure=20 --hud`.
- Chạy từng benchmark nối tiếp, không chạy cùng test CPU hoặc game khác; luôn xem trường viewport/MSAA/scale. Một lượt `stress-3000.log` và `optimized-high-repeat.json` có thời gian chạy chồng nhau, đã loại khỏi kết luận.

Không xác nhận nguyên nhân100FPS cho đến khi có capture của đúng phiên chậm. F10 đã có trong game để lấy bằng chứng này mà không cần đoán từ ảnh chụp chỉ số trung bình.

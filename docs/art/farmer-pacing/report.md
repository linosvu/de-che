# Nhịp thu gỗ và chạy tay không

Ngày 30/10/2026. Thay đổi đã áp dụng trong simulation và renderer.

- Gỗ cơ bản tăng +1 trong lượng mang theo mỗi 10 tick, tương ứng 0,5 giây game ở tốc độ1x. Dân thường đầy10 gỗ sau5 giây đứng chặt, thay cho0,5 giây trước đó. Kho chỉ nhận gỗ khi dân nộp tại điểm nhận, bảo toàn tổng gỗ. Nghiên cứu vẫn nhân tốc độ thu và tăng sức chứa như trước; các tài nguyên khác giữ nhịp cũ.
- Farmer di chuyển khi CarriedAmount=0 dùng hệ số2 trên tốc độ tuyến hiện hành; đi một mình không nâng cấp đạt3,2 wu/s thay vì1,6. Khi mang bất cứ loại tài nguyên nào, kể cả relic, dùng tốc độ nền. Hệ số được tính mỗi tick, không ghi đè Speed nên không cộng dồn qua lệnh hoặc save/load.
- Renderer chọn run/walk theo trạng thái mang hàng thay vì suy từ ngưỡng vận tốc. Tốc độ chuẩn hóa trong custom data mang dấu âm cho run, dương cho walk; khi đứng yên vẫn idle/chop theo hoạt động. Run được chuẩn hóa animation rate theo tốc độ nền3,2, giữ buffer16 float và tám màu đội.
- Không sửa clip Blender/VAT lần này: thời gian đứng chặt kéo dài do nhịp lấy gỗ chậm hơn, không kéo chậm các clip build/attack chung.

## Kiểm chứng

- Build Godot C#: PASS, không warning/error trong build ứng dụng.
- Toàn bộ core tests: **594 passed**, không fail. Thêm ca kiểm tra +1 gỗ từng0,5 giây, bảo toàn gỗ, tốc độ chạy gấp đôi, mọi loại hàng, đổi cargo giữa tuyến và quân khác không nhận bonus. Cập nhật thời gian chờ ở các test sức chứa/nghiên cứu/save theo nhịp thu mới; không hạ kỳ vọng kết quả.
- FarmerVisualChecks: PASS, gồm cờ run/walk trong buffer, registry tay không, LOD, bốn clip, swap/growth, màu đội và pause/stop.
- WorkerGameplayChecks: PASS; wood1329, food1240, nhà hoàn thành, UI rebuild0. Đây là fixture chức năng time_scale4, không phải benchmark hiệu năng.
- FarmerPacingChecks: PASS trên renderer thật. Sau20 tick: tay không đi3,200 đơn vị, mang gỗ đi1,600. Xác nhận đổi cargo đổi gait trên tuyến; gỗ mang theo qua các mốc10 tick là `[1,2,3,4,5,6,7,8,9,10]`.
- Không chạy lại benchmark5000: lần này cần kiểm chứng cân bằng gameplay/đổi gait; không thay mesh, VAT hoặc số draw.

Trong fixture, thay cargo trực tiếp ngoài tick cần một lệnh stance để xuất bản metadata mà không thay tuyến. Pickup/deposit thật đánh dấu thay đổi ngay trong ResourceSystem.

![Scene kiểm tra chạy, đi bộ và chặt gỗ](runtime.png)

Log: `docs/farmer-pacing-runtime.log`, `farmer-pacing-worker.log`, `farmer-pacing-visual-check.log`; kết quả core ở `docs/test-results/farmer-pacing.trx`.

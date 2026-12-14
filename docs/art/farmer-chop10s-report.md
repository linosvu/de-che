# Farmer — cập nhật chu kỳ chặt gỗ10 giây (31/10/2026)

## Cập nhật sau khi duyệt nhịp trong game

Theo yêu cầu chỉ tăng tốc hoạt ảnh, playback riêng Gathering/Wood đã tăng **4×** trong shader dùng chung. Một lượt lấy gỗ cơ bản vẫn10 giây; clip nguồn10 giây phát một vòng trong2,5 giây và lặp, nên nhìn thấy khoảng8 nhát thay vì2 nhát trong một lượt. Các animation công việc khác, tốc độ đi/chạy, lượng gỗ và thời gian mang về giữ nguyên.

Kiểm tra shader/LOD (FarmerVisualChecks) PASS; kiểm tra tốc độ di chuyển và thu10 gỗ/10 giây (FarmerPacingChecks) PASS. Log `docs/farmer-chop4x-{visual,pacing}.log`. Đối chiếu SHA-256 xác nhận core economy, villager stats, registry/buffer/renderer, GLB, VAT và metadata clip không thay đổi trong lần tăng playback này. Không build lại model/Blender hoặc cân bằng lại kinh tế.

Đã đưa bản preview Blender được duyệt vào runtime, giãn toàn chu kỳ thành **10 giây game**, không dùng số nhát để điều khiển thời gian hoặc trả tài nguyên.

## Nguồn và animation

- Nguồn đang dùng: [farmer_v3_chop10s.blend](../../model3d/farmer/farmer_v3_chop10s.blend), action `Chop10s_chop`, frame1–241 ở24fps =10 giây.
- Tạo từ `farmer_v3_chop5s_2hits_preview.blend` đã duyệt, scale trục thời gian2×; giữ rig, mesh, albedo và idle/walk/run. Nhịp hai động tác đã duyệt vẫn nằm trong clip, nhưng simulation không đếm nhát hoặc phụ thuộc marker hit.
- Script nguồn: `model3d/tools/prepare_farmer_chop10s.py`. Nguồn preview và các bản5 giây giữ nguyên.
- Build staging: `model3d/farmer/chop10s-runtime-build`. Ba LOD1132/346/204 tam giác; giữ96 mẫu chop, nội suy vị trí/normal trên GPU. Texture kích thước như trước, không thêm vertex/skeleton/node hay tăng bộ nhớ VAT.
- Bộ runtime trước được sao lưu ở `model3d/farmer/runtime-before-chop10s`.

## Trình tự gameplay

Nhận lệnh → đi/chạy tới cây → bắt đầu clip từ đầu → chặt10 giây cơ bản → mang gỗ về kho. Di chuyển không nằm trong10 giây. Cơ chế reset clock/giữ phase khi update cargo/ngắt lệnh/pause đã có được giữ lại.

Để dân không rời cây ở giây thứ5 và bỏ nửa clip, tốc độ thu Wood cơ bản đổi từ +1 mỗi0,5s thành **+1 mỗi1s**, đầy10 gỗ sau200 tick/10s. Thức ăn/vàng/đá và tốc độ chạy/đi không đổi. Đây là thay đổi tốc độ kinh tế gỗ, không chỉ đổi tốc độ shader. Công nghệ vẫn áp dụng qua accumulator/multiplier hiện tại; khi tăng carry/gather bằng nghiên cứu, thời gian đầy hàng có thể khác10s. Không ép mọi nâng cấp thành một lượt10s cố định.

Chu kỳ tính bằng thời gian game:1×=10 giây thực,0,5×≈20 giây thực,2×≈5 giây thực. Pause đóng băng phase. Mốc bắt đầu là lúc Gathering/Wood, không phải khi người chơi click.

## Kiểm chứng engine

- Build DeChe: thành công,0 warning/error.
- FarmerChopTimingChecks: PASS; di chuyển59 tick trước lúc chặt trong fixture, chỉ khởi động chop khi tới cây, giữ clock qua hơn5 giây sang nửa sau chu kỳ10s; ngắt/quay lại đúng, pause và2× đúng.
- FarmerVisualChecks: PASS; VAT khớp vertex, duration10, LOD/material/mask/pivot/buffer không lỗi.
- FarmerPacingChecks: PASS; lượng gỗ sau mỗi giây tăng1…10 qua200 tick, chạy3,2wu/s và đi khi mang hàng1,6wu/s như trước.
- WorkerGameplayChecks: PASS; lấy gỗ/thức ăn/xây nhà hoàn thành, kho cuối1215 gỗ/1260 thức ăn, UI rebuild0. Ca time_scale4 để kiểm tra chức năng, không dùng FPS làm benchmark trận lớn.
- PresentationChecks: PASS.

Log: `docs/farmer-chop10s-{build,import,timing,visual,pacing,worker,presentation}.log`.

## Regression kinh tế và trận AI

Các test thu gỗ, carry sau nghiên cứu và tiếp tục save được cập nhật thời gian chờ theo tốc độ mới, giữ nguyên các assertion về số lượng, giới hạn carry, bảo toàn tài nguyên và hành vi trả kho. Test riêng kiểm tra từng tick +1/20 tick, không chỉ kiểm tra số cuối.

Lần chạy giới hạn30 phút game có một seed AI chưa kết thúc (601/602 qua). Đối chiếu riêng cùng test với tốc độ thu gỗ cũ đã qua, xác nhận nhịp kinh tế mới làm thay đổi thời gian/diễn biến trận. Ngân sách soak được tăng từ30 lên60 phút game để phù hợp nhịp gỗ chậm hơn; vẫn yêu cầu đủ10 seed thắng bằng annihilation, không bỏ seed hoặc bỏ assertion. Thay đổi này không phải chứng minh mọi trận đều kết thúc trong30 phút như trước.

**Kết quả cuối:602/602 PASS,0 skipped**, thời gian chạy58s. Kết quả chi tiết tại `de-che/tests/simulation/TestResults/chop10s-regression.trx`; đối chứng tốc độ cũ tại `chop10s-old-rate-soak.trx`. Project test vẫn có warning nullable có sẵn ở `StockpileTests.cs:92`; build game0 warning/error.

## Build lại và nạp game

`build_farmer_prepared_v3.py` và Godot `build_farmer_vat.gd` mặc định đã trỏ nguồn/bộ10 giây. Chạy Blender build staging, copy ba GLB, chạy Godot build VAT và editor import, đồng bộ manifest. Không dùng nguồn5 giây để ghi đè tài nguyên đang chạy.

File `model3d/farmer/manifest.json` và `FarmerAssetData.gd` đã ghi source `farmer_v3_chop10s.blend`, chop duration10. Chạy lại game để nạp assembly và bộ animation mới.

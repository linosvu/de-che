# Sửa nhịp chặt gỗ farmer — 31/10/2026

Đã kiểm tra bộ farmer thực tế đang dùng: prepared-v3 textured, bốn clip bake VAT, rig nguồn65 bone, model chính544 vertex với tối đa4 ảnh hưởng/vertex và không vertex bỏ weights. Các LOD giảm lưới có thể nhiều hơn4 ảnh hưởng ở nguồn, nhưng runtime dùng vertex bake nên không làm tăng số bone/skin trên GPU.

## Phân tích

Clip chop nguồn dài159 frame, từ1 đến159 ở24fps (~6,58s). Nhát vung xuống chủ yếu nằm quanh frame45–57; đoạn rơi nhanh nhất45–53 chỉ0,33s, trong khi phần lớn thời lượng là chờ/hồi. Shader trước đây lấy phase từ clock toàn cục và seed unit, nên tới cây có thể bắt đầu ở giữa nhát chặt. Chỉ đổi duration shader về5s sẽ làm nhát vung đó nhanh hơn nữa.

Không phát hiện vấn đề rest rig cần sửa cấu trúc xương. Giữ rig/bind/weights và mesh, chỉnh các đường keyframe chuyển động trong bản Blender riêng rồi mới bake lại. Nguồn `farmer_v3_prepared.blend` được giữ nguyên.

## Bản nguồn mới

[farmer_v3_chop5s.blend](../../../model3d/farmer/farmer_v3_chop5s.blend), action `Chop5s_chop`, frame1–121 ở24fps: đúng120 khoảng frame =5 giây. Script tái tạo: [retime_farmer_chop.py](../../../model3d/tools/retime_farmer_chop.py).

Retime lấy mẫu lại toàn bộ đường chuyển động của rig, không chỉ đổi FPS toàn scene hoặc duration ở Godot:

- 0–0,5s: chuẩn bị, đi từ frame nguồn1 tới29.
- 0,5–2s: nâng tay/rìu, tới frame45.
- 2–3,3s: vung/hạ, tới frame57.
- 3,3–4,4s: hồi về, tới frame81.
- 4,4–5s: ổn định, tới frame159 và lặp.

Giữ các clip idle/walk/run. Ảnh kiểm tra skeletal source chưa kèm công cụ runtime: [chuẩn bị](ready.png), [nâng tay](raised.png), [hạ tay](strike.png), [hồi về](recover.png). Không tạo IK hoặc sửa vị trí va chạm rìu/cây trong lần này; đây là sửa nhịp và đồng bộ trình tự từ clip gốc.

## Áp dụng trong game

Build staging tại `model3d/farmer/chop5s-runtime-build`, bake lại96 mẫu chop cho mỗi LOD; metadata duration5s. GLB/texture và các clip còn lại vẫn theo bộ prepared-v3:1132/346/204 tam giác, không thêm node/skeleton trên từng dân.

Registry nhận clock game từ WorldRenderer và ghi thời điểm bắt đầu khi chuyển sang Gathering/Wood. Custom G âm chứa `-start_time-1`; shader giải mã để chạy từ frame đầu. Khi đang di chuyển, shader ưu tiên walk/run. Các tick cập nhật cargo giữ nguyên thời điểm bắt đầu, không restart clip mỗi lần tăng gỗ. Move/stop/đổi hành động xóa mốc; quay lại chặt tạo mốc mới. Dữ liệu vẫn nằm trong buffer16 float và được giữ qua swap/growth/LOD. Pass bóng/che khuất dùng chung include nên cùng chuyển động.

5 giây là thời gian làm việc, **không gồm thời gian chạy tới cây**. Tốc độ1× tương ứng5 giây thực;2× tương ứng khoảng2,5 giây thực; pause dừng animation. Nhịp thu tài nguyên cơ bản có sẵn vẫn +1 gỗ/0,5s và đầy10 gỗ sau5s, không sửa luật kinh tế hoặc nghiên cứu trong lần này. Nâng cấp thu thập có thể làm đầy hàng sớm hơn một vòng animation; chưa ánh xạ riêng tốc độ chop theo từng công nghệ.

## Kiểm chứng

- Build C#: PASS,0 warning/error.
- FarmerChopTimingChecks: PASS. Fixture có58 tick di chuyển trước lúc Gathering, mốc bắt đầu gần frame0, giữ mốc suốt quá trình làm việc, ngắt khi nhận move, quay lại thì restart, pause đứng yên và2× tăng clock đúng thời gian game.
- FarmerVisualChecks: PASS, cả ba LOD, VAT alignment, texture/material, buffer, pivot và pause.
- FarmerPacingChecks: PASS; dân không mang hàng chạy3,2wu/s, có hàng đi1,6wu/s; gỗ tăng từng đơn vị1…10 trong100 tick/5s.
- PresentationChecks: PASS.
- WorkerGameplayChecks: PASS; lấy gỗ/thức ăn, xây nhà hoàn thành, UI rebuild0. Ca chạy time_scale4 phục vụ regression chức năng, không dùng số khung hình để kết luận hiệu năng trận lớn.

Log lưu tại `docs/farmer-chop5s-{timing,visual,pacing,presentation,worker}.log`. Kiểm tra trực tiếp Blender nguồn và Godot GPU, không dùng headless để chứng minh hình ảnh hoặc MultiMesh readback.

Runtime asset trước được giữ ở `model3d/farmer/runtime-before-chop5s`; khi rollback cần khôi phục mesh/VAT/metadata cùng nhau và hoàn tác thay đổi clock trong registry/shader tương ứng. Chạy lại game đang mở để nạp assembly và resource mới.

## Tái tạo bản build

Chạy retime script trong Blender, rồi thực thi `build_farmer_prepared_v3.py` với `FARMER_SOURCE=<farmer_v3_chop5s.blend>`, `FARMER_BUILD=<chop5s-runtime-build>`, `FARMER_ACTION_PREFIX='Chop5s_'`. Sau duyệt copy GLB staging, chạy Godot `res://tools/build_farmer_vat.gd -- --build-dir=<absolute chop5s-runtime-build>` và import lại. Không chạy mặc định nguồn prepared-v3 cũ để ghi đè clip5s.

# Sample2 — sửa trọng số chân và tiếp xúc nền

Nguồn: scene Sample2_Structure_Repaired, không ghi đè nguồn hoặc FBX.
File mới: sample2-feet-corrected.blend, scene Sample2_Feet_Checked.
Script: ../structure-review/fix_sample2_feet.py.

Nguyên nhân biến dạng: trọng số một số đỉnh giày/cẳng chân bị lẫn ảnh hưởng
LeftLeg/LeftFoot và RightLeg/RightFoot. Hai chân đi ngược chiều làm kéo méo
mesh; cạnh dài hơn 5 mm có thời điểm giãn khoảng 15 lần ở bản trước.

Sửa 86 đỉnh: xác định bên theo mảnh giày và vị trí phần cẳng chân thấp,
chuyển trọng số sai bên về xương tương ứng đúng bên, chuẩn hóa tổng bằng 1.
Không đổi vị trí đỉnh, topology, số đa giác hoặc UV. Vẫn rig 65 xương.
Action được copy riêng tên Sample2_Walk_Feet_Corrected. Bổ sung chỉnh
root Hips theo chiều đứng để bù xuyên nền; không đổi nhịp hoặc root ngang.
Giữ nguyên scene và action trước sửa để so sánh.

Kiểm tra Blender: 449 mẫu (mỗi 1/8 frame trong 1–57), weight bleed vùng
giày về chân đối diện bằng 0, không cạnh non-manifold, không đỉnh thiếu
trọng số. Khoảng cách thấp nhất chân đến nền 0,000387–0,000673 đơn vị nguồn.
Giãn cạnh lớn nhất vùng giày khoảng 1,171 lần, không còn mức 15 lần.

Kiểm tra Godot thực tế sau export, qua 57 frame native Skeleton3D:
- 65 bone, clip 2,375 giây, có chuyển động.
- Tính lại vị trí vertex qua Skin bind matrices và bone poses.
- Giãn cạnh giày tối đa 1,15085 lần.
- Min ground -0,000253 m ở tỷ lệ thử cao 1,75 m; sai lệch khoảng 0,25 mm.
- SAMPLE2_TRIAL PASS. Đây không phải chứng nhận mọi animation/pose tương lai.

Đối chiếu bật/tắt bóng cho thấy mảng xám phẳng còn có nguyên nhân từ vùng
khuất ánh sáng trong cảnh single-sun. Cảnh thử được thêm đèn fill energy .45,
giữ bóng chính, chỉnh shadow range 40 m/camera far 80 m và bias. Không dùng
đèn fill làm bằng chứng sửa skinning; skinning được kiểm tra độc lập ở trên.
Tắt shadow mesh tự sinh cho riêng GLB thử không tự giải quyết vùng xám;
thiết lập này vẫn để false cho cảnh kiểm tra. Không thay ánh sáng game chính.

Đã cập nhật CHỈ asset và scene trong de-che/scenes/benchmark/sample2_trial.
Asset cũ thử lưu sample2-trial-before-feet-fix.glb.
Hash asset Dân/Dân quân, renderer, catalog, định nghĩa unit và project.godot
vẫn khớp production-before.json từ lượt thử đầu. Chưa thay vào game chính.

Cảnh thử: phím 1 gần, 2 RTS, 3 cận chân; Space pause, Esc thoát.
Log: docs/sample2-feet-check.log. Ảnh: docs/sample2-feet-fixed-7.png,
docs/sample2-feet-fixed-21.png; đối chiếu không bóng: *-no-shadows.png.

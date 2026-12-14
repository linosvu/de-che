# Sample2 — thư viện 14 module theo phân vùng được duyệt

Nguồn: ../foot-fix/sample2-feet-corrected.blend. Không dùng bản giảm LOD.
Phương án dựa trên ../partition-analysis/uv-topology-audit.json và bản xem
trước đã được người dùng duyệt. Gộp các đảo UV theo bộ phận/trang phục;
không coi mỗi đảo UV là một module và không dùng ngưỡng vị trí cũ để cắt.

File chính: sample2-modular-library.blend.
Scene Sample2_Modules_V2_Assembled: 14 module editable cùng rig 65 xương.
Mở ở REST/T-pose để xem phần. Chọn rig, chuyển Pose Position sang Pose,
phát frame 1–57 để xem clip Sample2_Modular_V2_Walk đã copy từ nguồn.
Scene Sample2_Modules_V2_Exploded: bản xem rời tô màu theo phần, không rig
và không dùng làm nguồn xuất animation. Màu preview không phải màu phe.

14 slot (object có tiền tố S2V2_):
- Hair: tóc (202 tam giác).
- HeadNeck: đầu, cổ và tai (206).
- ShirtSleeves: thân áo kèm hai tay áo (404).
- Skirt: vạt áo dưới đai (93).
- Belt: đai kèm khóa (93).
- Pants: quần nguyên đôi (280).
- UpperArm_L/R: hai phần da tay giữa mép áo và bao cẳng tay (60 mỗi bên).
- Bracer_L/R: hai bao cẳng tay (115 mỗi bên).
- Hand_L/R: hai bàn tay (129 mỗi bên).
- Boot_L/R: nguyên từng chiếc ủng gồm cổ, thân và đế (316 mỗi bên).
L/R theo rig Mixamo, Left ở +X khi T-pose.

Không thêm hoặc bỏ face: tổng 2518 tam giác bằng bản nguồn đã sửa chân.
Tổng đỉnh authoring trên module là 1364 thay vì 1271 do nhân đôi 93 đỉnh
ở đường nối. Không giảm tải render bằng việc tách; đây là thư viện authoring.
Không thêm mặt nắp vào các mép nối; các cạnh biên ở cổ/áo/tay là có chủ đích.
Giày/quần/tóc vốn là shell riêng vẫn giữ nguyên.

Kiểm tra:
- Có đủ 14 module, mỗi source face thuộc đúng một module.
- 93 cạnh chung bị chia đều trùng UV seam (93/93), khác cách tách v1.
- Không cạnh có hơn hai mặt trong từng module.
- Vị trí vertex đã biến dạng qua 57 frame đi khớp nguồn hoàn toàn (max 0).
- Weight và UV trên source corners giữ nguyên (max sai khác 0).
- Normal corner nguồn được giữ, max sai khác khoảng 0,000106 do lưu normal.
- Không thay xương/rest pose/tỷ lệ, không sửa clip nguồn hoặc UV nguồn.

SourceVertex/SourceFace lưu trong mesh; seam-contract.json ghi tọa độ và
weights của đỉnh đường nối. Biến thể mới phải giữ biên, weights và normal
khớp để ráp kín, hoặc có thiết kế che mối nối. Không bảo đảm module bất kỳ
từ model khác ghép được ngay. Chưa phải body trần dưới áo/quần.

Để dùng lại: append scene Assembled, chọn bộ phận cần sửa và giữ rig chung.
Sau khi chốt mẫu quân, tạo bản ghép -> xử lý hình học bị che -> tạo LOD ->
bake/export cho game. Chưa tách ba LOD vì đây là nguồn editable full-detail.
Không chạy 14 object/rig riêng cho mỗi quân trong hệ thống đám đông.

Chưa cập nhật game hoặc cảnh thử, chưa tạo texture/Smart UV/màu phe.
modules-v1 giữ để đối chiếu, không là bản module chuẩn mới.
Script: ../build_sample2_modules_v2.py.
Số liệu: manifest.json. Ảnh: modules-v2-exploded.png.

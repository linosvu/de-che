# Sample2 — thư viện bộ phận v1

TRẠNG THÁI: bản tách thử theo vị trí, chưa chốt thiết kế tái sử dụng.
Đã có bản thay thế theo phương án được duyệt: ../modules-v2/sample2-modular-library.blend.
Người dùng yêu cầu phân tích lại ranh giới; xem ../partition-analysis/README.md
và ảnh phân vùng UV trước khi dùng v1 làm chuẩn cho module mới.

Nguồn nguyên vẹn: ../foot-fix/sample2-feet-corrected.blend.
File chính: sample2-modular-library.blend.
Script: ../build_sample2_modules.py.

Scene Sample2_Modules_Assembled: bản ráp chuẩn cùng rig 65 xương.
Rig để REST/T-pose khi mở; đổi Armature Pose Position sang Pose và phát
timeline 1–57 để xem action Sample2_Modular_Walk đã copy từ nguồn sửa chân.
Không sửa action hoặc scene nguồn. Scene Sample2_Modules_Exploded_Preview
là bản bố trí rời chỉ để nhìn các phần; các mesh preview không có modifier
và không dùng làm nguồn animation/export.

11 module:
- S2_Hair: tóc.
- S2_Head: đầu/cổ theo biên face sẵn có.
- S2_Torso: thân áo và vạt áo.
- S2_Belt: đai/khóa cùng các mặt eo phân loại theo vùng nguồn.
- S2_Pants: quần hai chân trong một module.
- S2_Arm_L, S2_Arm_R: tay cùng tay áo/bao tay hiện có.
- S2_Hand_L, S2_Hand_R: bàn tay.
- S2_Boot_L, S2_Boot_R: hai giày/ủng.
L/R theo giải phẫu rig Mixamo, Left ở +X khi T-pose nhìn từ trước.

Đây là tách theo face của mesh đầy đủ, không decimate hoặc cắt qua polygon,
không thêm mặt nắp vào cổ/vai/cổ tay. Các module rời có cạnh biên tại chỗ
nối là chủ đích; khi ráp đúng bộ, chúng khớp vị trí. Không vá kín từng module
vì sẽ tăng mặt nội bộ và có thể gây chồng mặt khi ráp.
Giữ màu trắng/material nguồn, UV nguồn và normal corner tại đường nối.
Các phần đều dùng chung rig/rest pose/tọa độ gốc, không đặt lại origin theo
từng bộ phận. SourceVertex/SourceFace trong mesh và seam-contract.json ghi
các ID đỉnh/face để tạo biến thể giữ đúng giao diện nối.

Kết quả kiểm tra:
- Tổng 2518 tam giác như nguồn; không thêm/bỏ face khi ráp.
- Tổng đỉnh trên các module 1349 so với 1271 nguồn vì nhân đôi 78 đỉnh biên.
  Không đồng nghĩa tăng hình dạng hoặc lợi ích render; đây là asset authoring.
- Không cạnh nối hơn hai mặt trong từng module.
- Weight và UV trên mọi đỉnh/corner giữ lại không sai lệch.
- Kiểm tra đủ 57 frame đi: ghép tọa độ vertex theo SourceVertex khớp chính
  xác bản nguồn sau biến dạng (max animated assembly error 0).
- Normal nguồn được copy theo corner, tránh seam sáng tối do tính lại riêng.

Quy tắc dùng lại:
1. Copy module từ scene Assembled và giữ rig tương thích, rest pose và scale.
2. Khi làm biến thể, giữ đỉnh đường nối đúng tọa độ, weight và normal trong
   seam-contract.json; thay hình bên trong module tùy thiết kế.
3. Module không cùng đường nối cần chỉnh lại biên hoặc che bằng cổ áo,
   tay áo/găng, đai hoặc ủng. Không tự bảo đảm ghép kín với mọi model khác.
4. Body nền hiện đã mặc áo/quần, chưa phải cơ thể trần đa dụng. Thay giáp
   toàn thân cần xử lý phần bên dưới và kiểm tra xuyên lớp.
5. Sau khi chọn bộ trang bị hoàn chỉnh, tạo bản ghép để xuất/bake/LOD cho
   game theo pipeline. Không chạy 11 node rời mỗi lính hàng loạt từ bản này.

Chưa tách lại ba LOD: nguồn full-detail dành cho chỉnh sửa; LOD nên tạo
sau khi chốt hình dạng mẫu quân để tránh không khớp đường nối giữa mức.
Chưa thêm màu phe, texture, Smart UV, vũ khí hoặc cập nhật game/cảnh thử.

Chi tiết: manifest.json; seam-contract.json. Ảnh: modules-exploded-preview.png.

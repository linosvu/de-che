# Sample2 — phân tích lại cách phân tách, chưa thực hiện tách v2

Mục đích: quyết định đường tách sau khi bản modules-v1 chưa đúng ý người dùng.
Không sửa nguồn, rig, weights, UV, model game hoặc bộ module v1 trong lượt này.
File sample2-partition-review.blend chỉ chứa hai mesh nguyên khối tô màu
theo các vùng UV (mặt trước/sau) để xem thiết kế. Không phải kết quả phân tách.
Màu là chú giải phân vùng, không phải texture/màu phe đã áp dụng cho game.

Nguồn audit: Sample2_Feet_Corrected từ sample2-feet-corrected.blend.
UV trước sửa từng có 41 đảo. Mesh sau vá được audit có 37 đảo theo liên tục
UV trên các cạnh chung (dung sai 1e-6); không quy đổi một đảo thành một object.
Các mặt nắp mới có UV nội suy nên có thể nối các miền UV trước đó.

Vấn đề xác nhận ở v1:
- Tách dựa component và ngưỡng tâm mặt x/z, không quyết định biên theo UV.
- 78 cạnh chung bị chia thành các module, chỉ 7 trùng biên đảo UV, 71 cắt
  bên trong đảo. Đây không tự động chứng minh đường tách sai; bằng chứng
  quan trọng là đường tách đi qua vùng vật liệu/trang phục không phù hợp.
- Tám đảo UV bị cắt giữa các module (ID trong uv-topology-audit.json):
  2 vạt áo, 3 thân áo, 10/11 tay áo, 12/13 bao cẳng tay,
  14 mặt/đầu, 24 vùng cổ.
- Đai cũ lấy 8 face từ đảo vạt áo và 12 face từ đảo thân áo.
- Ngưỡng vai cũ .155 cắt tay áo: mỗi bên lấy 10 face vào Arm và 24 face
  còn lại vào Torso của cùng đảo tay áo.
- Ngưỡng bàn tay cũ .363 lấy 10 face bao cẳng tay mỗi bên vào Hand.
- Đầu/cổ cũ bị chia tại z .84, làm 9 face từ đảo đầu còn ở Torso và
  6 face từ đảo cổ sang Head.
- Kiểm tra v1 khớp source trong 57 frame chứng minh bảo toàn hình học khi
  ráp cùng bộ, không chứng minh ranh giới có ý nghĩa tái sử dụng.

UV chỉ là cách trải texture; seam có thể ở mặt sau, giữa mặt đầu hoặc đế
giày, không phải nơi cần đổi module. Mỗi module có thể chứa nhiều đảo UV.
Smart UV tạo/đổi đảo texture, không tự hiểu quần áo/da/khớp và không tự tạo
module tốt. Cần ưu tiên: mục đích thay đồ -> ranh giới vật liệu/quần áo ->
topology/edge loop -> skinning và vùng gập -> seam/UV phù hợp.

Đề xuất 14 module (CHƯA TÁCH):
1 tóc, 1 đầu kèm cổ/tai, 1 thân áo kèm hai tay áo, 1 vạt áo dưới đai,
1 đai kèm khóa, 1 quần nguyên đôi, 2 vùng da cánh tay từ mép áo đến bao tay,
2 bao cẳng tay, 2 bàn tay, 2 ủng nguyên chiếc.

Các nhóm UV được gộp khi xem hình:
- Hair: 4,37.
- HeadNeck: 14,24,31–36.
- ShirtSleeves: 3,10,11,28,29.
- Skirt: 2.
- Belt: 7,19,27,30.
- SkinArm: 15,16.
- Bracer: 12,13.
- Hands: 17,18.
- Pants: 1.
- Boots: 5,6,8,9,20–23,25,26.
ID chỉ ổn định trong audit này, không là quy ước universal cho nguồn khác.

Lợi ích của đề xuất: cổ đi với đầu để đổi mặt không mất cổ; tay áo đi với
áo; vạt dưới đai có thể đổi chiều dài; da tay không đi chung bao tay/giáp;
bàn tay giữ điểm cầm vũ khí; giày giữ cả cổ/đế không tách theo từng đảo.
Không cắt ngay vai/khuỷu/gối chỉ vì có bone tương ứng.

Phương án ít module hơn: 10 phần, gộp mỗi cụm da tay+bao cẳng tay+bàn tay
thành một cánh tay. Ít đường nối hơn nhưng đổi bao tay phải thay cả cụm.

Cần quyết định trước khi làm: vạt áo là đồ có thể đổi riêng hay luôn theo
áo; cần thay bao cẳng tay độc lập không; muốn giữ đầu+kèm cổ hay cần chuẩn
cổ mới cho nhiều kiểu đầu. Chỉ sau khi chốt mới đánh dấu vòng biên cụ thể,
đối chiếu UV gốc và các mặt vá, kiểm tra seam normals/weights, rồi tách v2.
Model đã mặc quần áo, không đủ cơ thể trần dưới áo; muốn bỏ áo hoàn toàn
phải dựng body nền, không chỉ ẩn module. Ranh giới thay áo/giáp cần che lớp
hoặc đồng bộ biên; không hứa module mới bất kỳ sẽ ghép khít ngay.

Các số lượng và face cụ thể nằm trong uv-topology-audit.json.
proposed-region-map.json và uv-region-review.png chỉ là phân vùng dự kiến.

# Farmer v2 — kiểm tra trước khi import

Ngày kiểm tra: 30/10/2026. File: `model3d/farmer/farmer_v2.blend`.

## Kết luận

**Nên giữ v2 làm nguồn model có rig và hoàn thiện tiếp; chưa nên import để thay farmer v1 trực tiếp. Không cần dựng lại mesh từ đầu.** Topology của v2 sạch và phù hợp phát triển animation hơn nguồn Tripo đầu tiên. Trở ngại chính hiện tại là thiếu màu/dữ liệu shader, tỷ lệ, LOD và khác biệt giữa rig Mixamo với renderer MultiMesh đang dùng.

Đây là kiểm tra bằng Blender MCP và đọc pipeline Deche, chưa xuất GLB v2, chưa chạy import Godot, chưa sửa renderer hay thay asset runtime. File v2 và các file runtime được kiểm tra SHA-256 trước/sau và giữ nguyên. Không chạy script nhúng trong file Blender.

## Tình trạng file và hình học

- File 153.995 byte; SHA-256 `bf32c3ee1d2d8fcfb799eb305c8966ba0a4f4aaa7290a01dec9ff43e8485e4ba`.
- Blender đang mở đúng đường dẫn v2, không có thay đổi chưa lưu khi bắt đầu kiểm tra. Một mesh, một armature, một camera và một light trong scene; không có mesh LOD khác.
- Mesh có **544 vertex tác giả, 622 polygon, 1.084 tam giác sau triangulation**: 462 quad và 160 triangle, không ngon. Một material được gán cho mesh. Số vertex GPU sau xuất chưa đo vì chưa xuất.
- Một thành phần liên thông, **0 cạnh biên, 0 cạnh non-manifold, 0 cạnh có winding không nhất quán, 0 face diện tích gần 0, 0 vertex rời**, không phát hiện vertex trùng vị trí ở ngưỡng 1e-6. Signed volume dương. Các kiểm tra này không thay thế kiểm tra mọi mặt tự giao nhau hoặc chất lượng biến dạng trong clip thật.
- Toàn bộ 622 face dùng smooth shading. Hình khối tóc, đầu, thân, tay và giày đơn giản, có silhouette rõ; phù hợp làm nền nhân vật RTS. Bề mặt hiện mềm hơn hướng faceted của reference; có thể tinh chỉnh hard edges có chọn lọc trên bản làm việc.

So với v1: 1.084 tam giác cao hơn LOD0 800 khoảng **35,5%**, cao hơn mục tiêu 900 của model sheet khoảng **20,4%**. Đây chưa phải mức quá lớn cho một nhân vật đơn lẻ; không cần giảm mesh bằng mọi giá trước khi xác định chất lượng camera. Tuy nhiên v2 chưa có LOD1/LOD2, nên chưa đủ cho đám đông xa.

Nếu 5.000 dân cùng dùng 1.084 tam giác thì hình học cơ sở là 5.420.000 tam giác mỗi lượt, so với 1.100.000 ở farmer v1 LOD2. Đây là phép tính ngân sách, không phải benchmark FPS và chưa cộng chi phí skinning/shadow. Kết quả benchmark v1 không tự áp dụng cho v2.

## Material, màu đội và phong cách

Mesh không có UV map, không có color attribute/vertex color, không có texture ảnh. Material gán cho mesh là `tripo_mat_def653d0`: base color xám 0,8, metallic0, roughness0,5, alpha1, backface culling tắt. Có node Normal Map nối vào shader nhưng không có texture/UV phục vụ normal map.

Vì vậy ảnh kiểm tra hiện là **model trắng/xám**: chưa có màu da, tóc, áo, quần hay vùng màu đội. Đây là dữ liệu đang thiếu trong file, không chỉ là chế độ viewport đang tắt texture.

Vạt áo trước và sau có hình khối để phát triển nhận diện đội. Cần thêm vertex palette theo reference, mask ở trước/sau và vùng vai khi nhìn cao, đồng thời duyệt lại từ tám hướng. Có thể tiếp tục dùng một material và không cần texture. Trên bản chuẩn bị xuất, bỏ Normal Map không sử dụng và thử bật backface culling sau kiểm tra hiển thị.

## Tỷ lệ và pivot

Kích thước mesh trong Blender: rộng **0,5903 × sâu 0,2290 × cao 0,9995**. Scale object (1,1,1). Origin và chân thấp nhất gần Z0, sai số khoảng 1e-7: quy ước chân chạm đất tốt.

Deche dùng dân cao **1,75**. Cần scale đồng bộ mesh và armature khoảng **1,75085 lần**, giữ pivot tại chân, kiểm tra bind/rest pose sau apply transform. Không chỉ scale riêng mesh rồi bỏ rig lệch tỷ lệ. Với bộ nguồn này chiều rộng sau chuẩn hóa khoảng1,034; phải duyệt độ đọc ở camera và vòng chọn, không tự thay collision gameplay để vừa tay đang dang.

Qua ảnh trước/phải, mặt đang hướng -Y trong Blender, phù hợp quy đổi glTF Y-up sang +Z của Deche khi xuất đúng. Chưa kiểm chứng forward sau xuất bằng engine vì chưa thực hiện import.

## Rig và weights

- Có **65 bone**, đều bật deform, tên/hierarchy dạng `mixamorig:*`. Đây là nhận diện cấu trúc rig, không phải xác minh nguồn gốc hay bảo đảm retarget mọi clip Mixamo.
- Có **23 vertex group** gắn với bone; 42 deform bone không có group tương ứng, phần lớn thuộc ngón tay và bone đầu mút. Không có constraint; rig ở rest pose, không có pose offset khi kiểm tra.
- Cả 544 vertex có trọng số deform, không có vertex bỏ sót. Tổng trọng số trong sai số 0,001 đều chuẩn hóa.
- Số ảnh hưởng trên vertex: 25 vertex có1, 209 có2, 123 có3, 187 có4; tối đa4.
- `LeftHandPinky2` có16 vertex với trọng số rất nhỏ khoảng0,000018–0,000107. Có thể prune và chuẩn hóa trên bản xuất nếu giảm rig; không coi đây là lỗi biến dạng đáng kể ở hiện trạng.
- **Không có Action/clip animation** trong file. Có skeleton và skin weights không đồng nghĩa đã có idle/walk/gather/carry/death.

Nên giữ rig đầy đủ trong bản nguồn để thử retarget. Nếu làm bản rig gọn hoặc bake runtime, có thể giảm bone không sử dụng sau khi đã xác minh dependency/hierarchy. Không xóa 42 bone trực tiếp ở nguồn duy nhất vì thao tác đó có thể ảnh hưởng khả năng nhận animation về sau.

## Thử biến dạng hạn chế

Tạo bản sao riêng của mesh, armature và scene trong bộ nhớ; áp góc quay local lên từng bone, render rồi gỡ bản sao. Không chỉnh pose hoặc lưu file nguồn. Ba phép thử:

- Khuỷu trái60°: cạnh bị kéo dài lớn nhất khoảng1,56 lần rest, không có cạnh trên2 lần.
- Gối trái60°: lớn nhất khoảng1,40 lần, không có cạnh trên2 lần.
- Vai trái45°: lớn nhất khoảng1,54 lần, không có cạnh trên2 lần.

Ảnh không cho thấy rách mesh hoặc vertex bay xa rõ rệt. Vùng vai/nách có thay đổi thể tích khi nâng tay, cần xem tiếp với clip thật. Các góc local này chỉ là stress pose kỹ thuật, không phải walk cycle đúng giải phẫu. Chưa duyệt hai bên đối xứng, vạt áo khi bước dài/ngồi, tay cầm công cụ, tự xuyên thân hay foot sliding trong animation.

Ảnh: [RTS](farmer-v2-audit/rts.png), [trước](farmer-v2-audit/front.png), [sau](farmer-v2-audit/back.png), [khuỷu](farmer-v2-audit/elbow_60.png), [gối](farmer-v2-audit/knee_60.png), [vai](farmer-v2-audit/shoulder_45.png).

## Tương thích với renderer hiện tại

Farmer v1 chạy bằng `UnitVisualCatalog` + MultiMesh và shader `farmer_crowd.gdshader`. Shader cần `COLOR_0.rgb` làm màu, UV2.x làm ID phần cơ thể/công cụ, UV2.y làm team mask; các khớp xoay có pivot quy định theo tỷ lệ v1. **V2 thiếu toàn bộ các kênh này và dùng skinning xương với tối đa4 ảnh hưởng, nên chưa tương thích trực tiếp.**

Catalog hiện lấy Mesh ra khỏi PackedScene rồi giải phóng node nguồn; không giữ Skeleton3D hay AnimationPlayer cho từng instance. Vì vậy chỉ thay đường dẫn GLB bằng bản rigged v2 sẽ không tạo ra animation xương cho 5.000 dân. Thiếu UV2 cũng làm mất ID tay/chân và vùng màu đội mà shader hiện đang đọc. Không nên import rồi dựa vào mặc định của các kênh thiếu.

Hai hướng có thể chuẩn bị sau báo cáo:

1. **Ưu tiên ít thay đổi hệ thống:** giữ rig ở nguồn, tạo bản runtime có vertex palette, team mask, rigid-part IDs và ba LOD. Điều chỉnh pivot shader theo tỷ lệ v2; mesh liền và có vùng chuyển tiếp nhiều trọng số nên cần kiểm tra kỹ khi chuyển sang chuyển động cứng, không chỉ gán mỗi vertex theo bone lớn nhất rồi coi là xong.
2. **Ưu tiên tận dụng chất lượng rig:** làm và duyệt clip trước, sau đó nghiên cứu bake/VAT hoặc shader skinning cho đám đông. Vẫn dùng batching, nhưng đây là nâng cấp pipeline và phải benchmark riêng. Không mặc định tạo hàng nghìn Skeleton3D vì file đã có rig.

Tôi khuyến nghị giữ v2 làm nguồn có rig, hoàn thiện màu/tỷ lệ/LOD trước, rồi thử một nhân vật với hướng runtime phù hợp. Chưa có dữ liệu để khẳng định VAT hoặc rig rút gọn chắc chắn nhanh hơn pipeline v1 trên máy mục tiêu.

## Điều kiện trước khi import vào dự án

1. Bổ sung màu và team mask; kiểm tra đọc được đội từ trước, sau, góc cao và đủ tám hướng.
2. Chuẩn hóa chiều cao1,75 đồng bộ rig/mesh, chân0, scale1; kiểm tra hướng +Z sau xuất trên bản staging ngoài thư mục asset đang dùng.
3. Tạo LOD1 khoảng300–400 và LOD2 khoảng180–250 tam giác làm ngân sách thử; giữ silhouette. Có thể giữ LOD0 1.084 nếu chất lượng tốt và benchmark cho phép, hoặc giảm có chọn lọc về800–900.
4. Chốt cách chuyển động runtime: chuyển sang vertex contract hiện tại hoặc bake rig/clip theo pipeline mới. Duyệt nách, khuỷu, hông/gối, vạt áo và tay/công cụ.
5. Sau khi duyệt các bước trên mới đưa GLB staging vào scene kiểm tra riêng; giữ farmer v1 làm bản đối chứng, chạy kiểm tra asset, gameplay và A/B5000 unit cùng điều kiện trước khi thay asset chính.

## Bàn giao lần kiểm tra này

Chỉ tạo báo cáo, ảnh, [số liệu JSON](farmer-v2-audit/audit.json) và [script kiểm tra có thể chạy lại](../../model3d/tools/audit_farmer_v2.py). Không chỉnh `farmer_v2.blend`, không xuất GLB v2, không import vào Godot, không sửa mã game hoặc asset đang dùng.

**Trạng thái đề xuất: mesh/skin đạt làm nguồn; mỹ thuật màu, LOD, clip và tương thích runtime cần hoàn thiện trước import.**

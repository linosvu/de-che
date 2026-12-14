# Phân tích khả năng module hóa farmer — 03/11/2026

## Kết luận

Có thể dùng farmer làm nguồn tạo các unit người mới. Nên module hóa ở Blender, lắp thành từng mẫu quân hoàn chỉnh rồi tạo LOD và bake VAT riêng. Farmer hiện chưa phải thư viện thay thế bộ phận; renderer cũng chưa hỗ trợ lắp nhiều mesh bộ phận cho một unit.

Nếu mục tiêu là làm lính mới ngay, thư viện `model3d/sample2/modules-v2/sample2-modular-library.blend` đang có 14 module là điểm xuất phát thuận lợi hơn. Farmer vẫn có giá trị làm nguồn ngoại hình khác, rig và animation. Không mặc định hai bộ module lắp thẳng vào nhau.

## Nguồn đã xác minh

- `de-che/nodes/visuals/UnitVisualCatalog.gd` nạp `de-che/assets/units/villager/villager_lod0/1/2.glb` cùng ba texture VAT và FarmerAssetData.
- Cả ba GLB hiện tại khớp byte với `model3d/farmer/building-v2/runtime-build/`.
- Nguồn được manifest chỉ định: `model3d/farmer/building-v2/farmer_building_v2.blend`. SHA256 thực tế khớp manifest: `5ca2b4b36594c72739a753e94c7ae3ea7b55a449bc59ebf65e5fab04b4d755d3`.
- Blender tương tác đang mở `farmer_v2.blend`, là bản cũ khác nguồn xuất game. Audit nguồn Building V2 được chạy trong một tiến trình Blender nền riêng.
- Kết quả máy đọc: `docs/farmer-modularity-audit-2026-11-03.json`. Script tái kiểm tra: `model3d/tools/audit_farmer_modularity.py`.

## Cấu trúc thực tế

Phần người LOD0 có 544 đỉnh, 1084 tam giác và đúng một thành phần liên thông theo cạnh. Có một material, một lớp UV và các lớp Col/TeamMask. Không có cạnh biên hoặc cạnh có hơn hai mặt; không có đỉnh thiếu weight. Rig nguồn có 68 xương. Những kết quả này cho thấy mesh và skinning có nền tảng để tái sử dụng, nhưng không chứng minh mọi pose đều biến dạng đẹp.

Phần người LOD1 có 175 đỉnh/346 tam giác; LOD2 có 104 đỉnh/204 tam giác. Mỗi LOD vẫn là một khối liên thông. Nên phân vùng trên LOD0 trước, tạo lại LOD sau khi chốt mẫu quân; không cắt ba LOD độc lập rồi kỳ vọng đường ráp trùng nhau.

Nguồn có bảy object đạo cụ riêng, cùng dùng Armature modifier trỏ về rig chung:

- CarryWoodV1_Bundle_Source: bó gỗ, 60 tam giác.
- BerryV1_Basket_Source: giỏ và quả, 84 tam giác.
- MiningV2_Pick_Source: cuốc chim, 40 tam giác.
- MiningV2_OreSack_Source: túi và quặng, 56 tam giác.
- FarmingV1_Hoe_Source: cuốc làm ruộng, 24 tam giác.
- FarmingV1_Grain_Source: lúa, 60 tam giác.
- BuildingV2_Hammer_Source: búa, 24 tam giác.

Cuốc/rìu cũ còn được script build tạo bổ sung. Khi export, script gộp cơ thể và đạo cụ, lấy mẫu biến dạng rồi bỏ rig/weights. LOD runtime gồm 1480/612/430 tam giác; mỗi GLB chỉ có một mesh, một primitive, không skin và không animation glTF. Chuyển động nằm ở VAT, không nằm trong GLB.

## Các phần nên chia để làm lính

Đây là đề xuất slot, chưa phải bộ phận đã cắt hoặc đã kiểm tra đường ráp:

- Đầu và cổ: có thể giữ khuôn mặt, đổi tóc/mũ hoặc tạo đầu biến thể. Cần kiểm tra đường cắt quanh cổ và chân tóc.
- Tóc hoặc mũ: nên tách vùng tóc nếu topology/UV cho phép, tạo mũ mới gắn theo xương Head. Không coi tóc đang là shell riêng vì toàn bộ người liên thông.
- Thân áo kèm tay áo: phù hợp làm áo quân, áo giáp hoặc áo đổi màu phe. Đầu tiên nên giữ thân và tay áo chung để giảm rủi ro hở vai.
- Vạt áo/tấm vải màu phe và đai: có thể thành module trang phục sau khi chọn biên mặt chính xác; hiện chỉ có một material nên không thể tách đủ phần bằng material slot.
- Tay trái/phải, bàn tay trái/phải: có thể dùng lại skinning; găng, bao tay và giáp tay cần hình học mới hoặc chỉnh mesh. Tránh đường cắt giữa vùng khớp khuỷu.
- Quần nguyên đôi: thuận lợi hơn tách riêng từng đùi; giữ cách biến dạng ở hông và háng.
- Giày trái/phải: có thể thay bằng ủng sau khi chuẩn hóa đường nối ở cổ giày.
- Vũ khí tay phải, khiên tay trái, mũ và đồ đeo: tạo object mới dùng rig chung; gắn cứng theo xương phù hợp hoặc weight khi cần biến dạng.

Phần người hiện là bề mặt đã mặc quần áo. Chưa có bằng chứng về body trần đầy đủ dưới áo/quần; đổi thành lính cởi trần hoặc trang phục hở hơn có thể phải dựng thêm hình học. Phân nhóm theo xương lớn nhất chỉ phù hợp hỗ trợ chọn vùng, không đủ chính xác để tự cắt mép áo, đai và giày.

## Điều kiện ráp module

Ở đường nối cổ, vai, cổ tay, eo và cổ giày, các biến thể cần giữ cùng vị trí biên, rest pose, hệ tọa độ, weights và normal. Khi tách face sang object riêng phải bảo toàn UV và dữ liệu màu. Đổi màu phe cần cập nhật TeamMask; nếu đổi texture UV phải kiểm tra lại mask. Có thể dùng cổ áo, đai hoặc ủng che đường ráp nhưng vẫn phải kiểm tra trong animation.

Tái sử dụng rig và chuyển động idle/walk/run là khả thi; tư thế cầm kiếm, giáo, cung hoặc khiên cần chỉnh riêng. Farmer không có clip chiến đấu chuyên dụng trong bộ clip hiện tại. Dùng động tác chặt cây làm nhát kiếm chỉ nên là thử nghiệm chuyển động.

## Tích hợp game

Phương án phù hợp với renderer hiện tại:

1. Tạo thư viện Blender từ nguồn đã xác minh, cùng một skeleton và chuẩn chiều cao/gốc chân.
2. Chọn module đầu/trang phục/chân/vũ khí cho từng loại quân; chỉnh grip và animation.
3. Gộp mẫu quân, loại mặt bị che nếu phù hợp, tạo ba LOD.
4. Bake lại vị trí/normal VAT và metadata cho từng LOD; xuất GLB tương ứng.
5. Thêm loại visual vào catalog/renderer và ánh xạ trạng thái animation của unit mới.
6. Kiểm tra idle/walk/run/attack, grip, mép ráp, màu phe, LOD, chọn quân và bóng.

Shader farmer ghi đè VERTEX từ texture bằng cột lấy từ UV2.x. Vì vậy không thể thay topology hoặc sửa hình dáng trong GLB rồi giữ VAT cũ và kỳ vọng thay đổi có hiệu lực đúng. Phải bake lại mesh đã lắp, hoặc thiết kế lại hợp đồng VAT cho module.

Đổi module ngay trong trận là một hạng mục khác: catalog hiện chỉ lấy mesh đầu tiên, renderer dùng MultiMesh theo visual/phe và shader dùng mã đạo cụ từ UV âm. Cơ chế ẩn/hiện đạo cụ có sẵn là chọn hình học đã bake chung, chưa phải cơ chế gắn mesh bất kỳ theo xương. Muốn module runtime cần thêm batch cho bộ phận, đồng bộ clip/LOD và dữ liệu biến dạng hoặc attachment; chi phí phụ thuộc số tổ hợp/batch, cần benchmark trước khi chọn kiến trúc đó.

## Tận dụng phần đã có cho lính mới

`model3d/sample2/modules-v2/README.md` mô tả 14 module: Hair, HeadNeck, ShirtSleeves, Skirt, Belt, Pants, UpperArm_L/R, Bracer_L/R, Hand_L/R, Boot_L/R. Có seam-contract để giữ đường ráp và rig 65 xương. Đây là thư viện authoring, không phải 14 object render riêng mỗi lính.

`de-che/assets/units/militiaman/MilitiaAssetData.gd` hiện trỏ nguồn về thư viện đó. Theo script và README production, idle/run của dân quân đã retarget từ farmer, có walk riêng và attack một tay. Điều này cung cấp một đường triển khai sẵn cho tái sử dụng chuyển động giữa hai nguồn; không chứng minh hình học hoặc weights của hai nguồn tương thích trực tiếp, nhất là khi rig có số xương khác nhau.

## Phạm vi kiểm tra

Đã đọc cấu trúc nguồn, đếm topology/weights, kiểm tra GLB và đường nạp/render. Chưa tạo/cắt module farmer, chưa sửa asset game, chưa benchmark module runtime và chưa kiểm chứng biến dạng của một mẫu lính mới. Bước tạo thư viện nên bắt đầu bằng bản phân vùng xem trước để duyệt đường cắt trước khi tách.

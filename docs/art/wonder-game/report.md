# Kỳ Quan trong game và dọn dấu tích tài nguyên — 01/11/2026

## Kết quả

Kỳ Quan dùng model đại điện ba tầng mái từ `model3d/wonder/runtime-prepared` thay cho khối hộp mẫu. Tích hợp vào catalog `extra_meshes` hiện có nên dùng cùng hệ thống màu đội, tiến độ xây/hư hại, occlusion, picking và LOD của các công trình khác. Ba LOD 2664/2152/812 tam giác, một surface/material, không texture. Giữ nguyên footprint 10×10, giá 8000 gỗ/5000 vàng/8000 đá, thời gian xây và luật chiến thắng.

Nguồn Blender vẫn lưu riêng tại `model3d/wonder/runtime-prepared/wonder_prepared.blend`. Không sửa file berry, mỏ đá/vàng hoặc nguồn nhân vật. GLB runtime ở `de-che/assets/buildings/wonder`; `wonder.json` trỏ `wonder_lod0.glb`.

## Dấu tích gốc cây/bụi dâu

Nguyên nhân: các batch gốc cây và bụi dâu hết quả trước đây chỉ append, không có ID/slot map hay bước kiểm tra footprint khi công trình xuất hiện. Bụi zero-amount còn có thể tạm nằm trong batch tài nguyên sống nên khó dọn nhất quán.

`ResourceRemnantBatches.gd` quản lý dấu tích trang trí bằng MultiMesh theo sector, có ID và slot cho từng dấu tích. Khi công trình đặt móng, lấy ứng viên từ spatial hash ô 8wu và kiểm tra vòng bao của dấu tích với footprint có xoay. Các LOD của bụi được tính vào vòng bao, tránh mặt lá ở mép móng xuyên qua sau đổi LOD.

- Chỉ xóa dấu tích trang trí, không xóa tài nguyên còn lượng khai thác hoặc thay gameplay.
- Xóa slot bằng cách chuyển phần tử cuối vào chỗ trống; cập nhật ID, visible count và tổng vị trí dùng chọn LOD. Batch rỗng được giải phóng.
- Khi nhận tài nguyên wood/food zero-amount, bỏ slot sống và đưa vào cùng lifecycle dấu tích; phần update/remove nhận trễ được deduplicate.
- Footprint công trình cũng có chỉ mục theo ô, chặn dấu tích mới nhận dưới công trình đã tồn tại. ID đã dọn được nhớ trong trận để không tái xuất hiện khi phá/hủy công trình.
- Khi công trình mất đi, bỏ chỉ mục footprint để tài nguyên ID mới sau này có thể để lại dấu tích ở vùng đã trống. Khi reset trận, xóa toàn bộ record/index/ID đã dọn.
- HP, tiến độ và production không làm quét lại dấu tích nếu vị trí/kích thước/xoay không đổi. Không thêm vòng quét dấu tích trong `_process`, Node/collider riêng cho từng gốc cây hoặc shader ẩn còn giữ slot. Bụi hết quả chỉ là trang trí nên không đổ bóng.

## Kiểm tra

Chạy bằng Godot 4.7.2 / D3D12 Forward+ trên GPU thật:

- `WonderAssetChecks.tscn` **PASS**: model trong renderer thật, material chia sẻ theo đội, occlusion pass, box collider, LOD gần/vừa/xa `[0,1,2]`, pivot, xoay, xây dựng/hư hại/đổi chủ; lệnh build thực sự đặt móng và trừ đúng tài nguyên; dân hoàn tất giai đoạn xây cuối; cung thủ phá hủy công trình; mesh picking và reset trận. Fixture chỉ đưa HP/build credit của nhà kiểm thử gần hoàn thành để không phải chờ 300 giây, không đổi luật/tốc độ xây của game.
- `ResourceRemnantChecks.tscn` **PASS**: xóa đúng phần trong/giao mép móng, giữ phần ngoài; swap slot/transform/tâm LOD; cập nhật zero-resource trễ; ID không hồi sinh khi phá nhà; footprint xoay và ranh sector/ô âm; không xóa tài nguyên đang khai thác; 2.000 dấu tích xa không bị xóa khi dọn cục bộ; reset giải phóng toàn bộ chỉ mục.
- `BerryAssetChecks.tscn` **PASS**: ray input, gathering/deposit 6 food, bụi hết quả không thể chọn, slot còn sống và reset. Fixture thu hoạch được dời cách các bụi trang trí hơn 48wu: gameplay hiện tại tự chuyển sang bụi tiếp theo trong 48wu, nên vị trí cũ khiến dân nộp 10 thay vì 6. Không đổi cơ chế thu hoạch để làm test qua.
- `StaticAssetChecks.tscn` **PASS**: chặt cây và gốc cây thật, swap ID tài nguyên, LOD `[0,1,2]`, picking, town production và reset.
- `dotnet build de-che/DeChe.csproj --no-restore`: **0 lỗi, 0 cảnh báo**.
- `dotnet test ... --filter FullyQualifiedName~WonderRelicTests|FullyQualifiedName~ConstructionTests|FullyQualifiedName~ResourceSystemTests`: **18/18 PASS**.

Log: `docs/wonder-game-check.log`, `docs/wonder-remnants-check.log`, `docs/wonder-berry-regression.log`, `docs/wonder-static-regression.log`. Không có benchmark FPS tổng thể mới; tối ưu ở đây được xác nhận bằng cấu trúc và kiểm tra slot/batch, không suy ra phần trăm FPS.

## Ảnh trong renderer DeChe

![Kỳ Quan hai màu đội](wonder-in-game.png)

![Dấu tích trước khi đặt nhà](remnants-before.png)

![Sau khi xây: vùng móng sạch, dấu tích ngoài giữ lại](remnants-after.png)

# Đại học runtime v1

Thiết kế RTS nguyên bản: sảnh hai tầng, hai cánh phòng học, hiên cột,
tháp học giả nhỏ, sách mở và cuộn giấy. Palette đá/gỗ/ngói đồng bộ
các công trình hiện tại. Không nền đất vuông, không dùng asset ngoài.

Footprint gameplay 6×6; model 5,76×5,005×4,955 m, pivot chân.
- LOD0: 662 tam giác, 1312 đỉnh render, GLB 47144 byte.
- LOD1: 582 tam giác, 1156 đỉnh render, GLB 41672 byte.
- LOD2: 426 tam giác, 844 đỉnh render, GLB 30748 byte.

Một mesh/material opaque mỗi LOD, không texture hoặc animation runtime.
Vertex alpha lưu mask phe; renderer dùng shader palette hiện có cùng
material cache, hiệu ứng xây dựng/hư hại và LOD theo kích thước màn hình.
Không thay giá, nghiên cứu, footprint hoặc luật gameplay.

Nguồn Blender: university_prepared.blend. Script: ../../tools/build_university.py.
Asset game: de-che/assets/buildings/university/university_lod0/1/2.glb.
Catalog, renderer và glb_path đã cập nhật.

Đã nhập lại cả ba GLB vào Blender kiểm tra hình học, material, kích thước
và mask phe. dotnet build thành công, 0 cảnh báo, 0 lỗi.
Ảnh docs/university-blender-preview.png được render bằng Blender.

UniversityAssetChecks.tscn chuẩn bị kiểm tra LOD, màu phe, chọn, xây dựng,
hư hại, xoay và nghiên cứu siege_engineers; chưa chạy trong Godot.
Godot import/runtime chưa được xác nhận: lần duyệt tự động trước bị chặn
do hạn mức. C# build không thay thế kiểm tra GDScript hoặc gameplay.

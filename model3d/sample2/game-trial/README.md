# Sample2 — thử trong Godot, chưa thay asset chính

Scene riêng: de-che/scenes/benchmark/sample2_trial/Sample2Trial.tscn.
Asset thử đặt cùng thư mục scene, không trong assets/units.
Nguồn xuất từ bản sample2 đã sửa trên một scene Blender tạm; model,
UV, rig và action nguồn giữ nguyên. Không giảm đa giác hoặc làm LOD.

GLB giữ rig 65 xương, clip walk native Godot dài 2,375 giây sau export
(khác khoảng 2,333 giây của frame-range nguồn do cách lấy mẫu xuất/import).
Hai mẫu trắng ở giữa: pose đầu cố định và clip đi tại chỗ. Hai bên là
mesh Dân/Dân quân chính để so tỷ lệ. Chiều cao thử chuẩn hóa khoảng 1,75 m.
Giữ material trắng gốc, chưa tạo màu phe hoặc texture.

Điều khiển: 1 nhìn gần, 2 góc RTS, Space tạm dừng/tiếp tục, Esc thoát.
Có thể mở scene trong Godot và F6 để chạy lại. Không đổi main scene.

Kiểm tra thực tế: Godot import thành công; SAMPLE2_TRIAL PASS.
Hai instance nạp được rig và clip; skeleton có chuyển động khi seek,
không vị trí xương không hữu hạn. Đã chụp ảnh góc gần và RTS:
docs/sample2-trial-close.png, docs/sample2-trial-rts.png.
Log: docs/sample2-trial-import.log, docs/sample2-trial-check.log.

Đây là thử hiển thị và clip native skeleton, chưa phải tích hợp unit vào
simulation, chưa thử giao chiến/LOD, chưa phải benchmark đám đông MultiMesh/VAT.
Không suy ra từ cảnh này rằng hiệu năng nhiều quân đã được nghiệm thu.

Đã chụp SHA256 trước thử và đối chiếu sau thử cho asset Dân/Dân quân,
WorldRenderer.gd, UnitVisualCatalog.gd, định nghĩa militiaman và project.godot:
không thay đổi. Danh sách hash: production-before.json.

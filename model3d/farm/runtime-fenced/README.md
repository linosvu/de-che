# Ruộng có hàng rào thấp

Hàng rào gỗ cao 0,48 m, cọc nhỏ và một thanh ngang. Hai khoảng mở trước/sau
rộng 1,30 m thẳng đường giữa. Nằm trong footprint 6×6, không thêm collider.

Gộp trực tiếp vào mesh, một material chung; không node riêng cho cọc/thanh.
LOD0/1 có hàng rào; LOD2 lược bỏ hàng rào. Tam giác 392 / 256 / 48.
Vertex alpha: đất=0, hàng rào=.5, rau=1; shader opaque giữ màu/hình rào
độc lập hiệu ứng cây mọc. Rào xuất hiện ở đầu quá trình xây và giữ khi hoàn tất.

Nguồn `farm_fenced.blend`; script `../../tools/add_farm_fence.py`.
Bản không có hàng rào vẫn ở `../runtime-v2`. Runtime game dùng bộ này.

# Động vật trang trí ngẫu nhiên

Hệ thống tự khởi tạo khi vào `Vung1` hoặc `Vung2`, dùng sprite gốc tại
`Assets/animal-notcrop/critters..png`. Không cần kéo thêm component vào map.

- Sóc và thỏ: xuất hiện ngoài khung nhìn, chạy vào vùng lân cận, luân phiên chạy/nghỉ.
- Chim xanh: vỗ cánh theo đúng hướng bay; có thể đáp xuống đất trống, kiếm ăn,
  nhảy ngắn rồi cất cánh. Xem [chi tiết và ảnh kiểm thử](Birds/README.md).
- Bướm: bay chậm, dao động theo chiều dọc và có hoạt ảnh cánh.
- Khoảng cách giữa các đợt: 6–13 giây; đợt đầu sau 1,5–3,5 giây.
- Tối đa 8 con; từng loài có giới hạn riêng. Chim/bướm có thể xuất hiện theo nhóm nhỏ.
- Thời gian tồn tại: 22–38 giây, hiện/ẩn dần. Con bay đã đi khỏi vùng nhìn sẽ được dọn sớm.
- Không có collider, Rigidbody, vật phẩm thu nhặt hay thành phần tương tác.
- Động vật mặt đất kiểm tra tile mặt đất, nước, collider tĩnh và toàn bộ đường đi.
- Khi `Time.timeScale = 0`, hoạt ảnh, di chuyển, tuổi và lịch xuất hiện đều dừng.
- Đổi map sẽ dọn toàn bộ động vật thuộc map cũ; không dùng `DontDestroyOnLoad`.

## Chỉnh thông số

Chọn `Assets/Resources/AmbientWildlife.asset` trong Inspector để chỉnh danh sách
map ngoài trời, tần suất, thời gian tồn tại, giới hạn, tốc độ, trọng số và sprite
của từng loài. Map mới cần thêm tên vào `outdoorScenes`. Các tilemap mặt đất
hiện nhận tên `Background`, `Ground`, `Ground2`; tilemap nước nhận tên có
`water`, `pond`, `stream`. Collider trigger không chặn đường.

## Kiểm thử

Chạy `AmbientWildlifeTests` trong Unity Test Runner, tab PlayMode. Bộ kiểm thử
kiểm tra riêng từng loài trên hai map thật, liên kết sprite, vị trí xuất hiện,
giới hạn tổng/từng loài, di chuyển, tạm dừng, hết tuổi, đổi map và các trường hợp
nước, khoảng trống, vật cản tĩnh, trigger trên map kiểm thử.

Khi chạy với thiết bị đồ họa, kiểm thử cũng chụp ảnh camera của hai map vào
`Docs/Wildlife`. Kết quả NUnit được ghi ở `playmode-results.xml` khi chạy bằng CLI.

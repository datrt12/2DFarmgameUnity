# Chim bay, hạ cánh và kiếm ăn

Đã kiểm tra trực tiếp sheet `Assets/animal-notcrop/critters..png` bằng đường dẫn
đầy đủ. Sprite chim xanh quay mặt sang trái. Cấu hình cũ vừa lật theo quy ước
quay phải, vừa dùng frame đi bộ/mổ thức ăn cho chuyển động bay.

## Frame đã sửa

- Bay: 80 → 81 → 82 → 81 (cánh nâng → ngang → hạ → ngang).
- Hạ cánh: 80 → 81 → 82 → 79 → 74, gập cánh khi gần chạm đất.
- Đứng/nhảy ngắn: 74, 75, 76.
- Kiếm ăn: xen kẽ đứng nhìn và các frame 77, 78 cúi đầu mổ.
- `framesFaceLeft = true`: đi sang phải thì lật sprite; sang trái thì giữ sprite.
- Cũng đã sửa nhầm lẫn frame thỏ: thỏ dùng 83–88, không còn đổi thành chim
  khi nghỉ (frame 79–80 là chim).

## Hành vi

Chim có thể bay xuyên qua map hoặc chọn một điểm đất trống trong khung nhìn,
bay đến phía trên điểm đó, hạ xuống trong 1,25 giây, kiếm ăn 4–7 giây, rồi cất
cánh trong 1,1 giây và bay đi. Khi kiếm ăn, chim luân phiên cúi mổ và nhảy ngắn
trong bán kính 1,5 đơn vị. Mọi bước nhảy đều kiểm tra đường đi.

Điểm đáp phải có đất, không có nước hay vật cản tĩnh. Nếu điểm đáp bị chặn sau
khi đã chọn, chim hủy hạ cánh và bay lên. Chim dưới đất được sắp lớp theo vị trí
chân; chim trên không vẽ phía trên cảnh. Các frame được căn theo ô nguồn 32px
để việc cúi đầu/gập cánh không làm giật thân do sprite đã được cắt sát khác nhau.

Không thêm collider, Rigidbody, vật phẩm hay tương tác. Tạm dừng, giới hạn số
lượng, thời gian tồn tại và dọn khi đổi scene vẫn theo hệ thống động vật cũ.

Chỉnh các thuộc tính Bird landing and feeding trong
`Assets/Resources/AmbientWildlife.asset`, mục Bluebird. Mặc định xác suất tìm
điểm đáp là 85%; nếu không có đất phù hợp, chim tiếp tục bay ngang.

## Kiểm thử

`BirdBehaviorTests` mô phỏng cả hai hướng bay qua toàn bộ chu trình và kiểm tra
hướng nhìn theo dịch chuyển từng bước, sprite vỗ cánh, cúi mổ, nhảy trên đất an
toàn, sắp lớp, không tương tác, tạm dừng và hết tuổi. Có thêm hai ca không thể
đáp vì nước và điểm đáp bị chặn sau khi chọn.

Các ca động vật trên Vung1/Vung2 và ngày đêm cũng được chạy lại. Kết quả NUnit:
`playmode-results.xml`; tóm tắt: `validation-summary.txt`.

Ảnh render từ Unity: [bay sang phải](right-Flying.png),
[bay sang trái](left-Flying.png), [hạ cánh](right-Landing.png),
[kiếm ăn](right-Foraging.png), [cất cánh](right-TakingOff.png).
Tiền tố trái/phải chỉ hướng bay vào ban đầu; khi kiếm ăn chim có thể đổi hướng
theo bước nhảy và cất cánh theo hướng đang nhìn.

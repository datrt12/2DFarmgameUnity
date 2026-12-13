# Túi đồ 20 ô, kéo thả và Q để thả vật phẩm

## Sử dụng

- **Tab**: mở/đóng túi; **Esc**: đóng và hủy thao tác kéo đang thực hiện.
- Túi mặc định **20 ô**, bố trí **5 cột × 4 hàng**. Sáu ô đầu vẫn dùng chung với
  hotbar, chọn nhanh bằng phím **1–6**.
- Nhấp một ô trong túi để chọn. Viền sáng cho biết ô đang được chọn; rê chuột
  chỉ xem thông tin, không đổi ô sẽ thả.
- Kéo chuột trái cả stack vào ô trống để chuyển, vào vật phẩm khác để đổi chỗ,
  vào cùng loại để gộp đến `maxStack`. Phần chưa gộp hết giữ ở ô nguồn.
- Kéo được giữa túi và hotbar. Hai ô UI đại diện cho cùng chỉ số không nhân đôi đồ.
- Thả chuột ngoài các ô chỉ hủy kéo. Đóng túi hoặc thay đổi inventory trong lúc
  kéo cũng hủy an toàn; đồ chỉ đổi chỗ khi nhận một đích hợp lệ.
- **Q**: thả **1** vật phẩm từ ô đang chọn. **Ctrl trái/phải + Q**: thả **cả stack**.
  Khi túi đóng, dùng ô hotbar; khi túi mở, dùng ô đã nhấp chọn trong túi.
- Vật phẩm được ném về phía nhân vật đang nhìn, có quỹ đạo ngắn và chặn bởi vật
  cản tĩnh. Cả stack là một pickup chứa đúng loại và số lượng, không phải hàng
  chục prefab chồng lên nhau. Mọi ItemData đều thả được, kể cả chưa có prefab riêng.
- Có khoảng chờ **1,1 giây** trước khi nhặt lại. Đứng trong vùng nhặt khi hết
  thời gian vẫn nhặt được, kể cả khi Rigidbody của nhân vật đã ngủ.
- Túi đầy thì pickup vẫn nằm ngoài map. Không thể nhặt cùng một pickup hai lần.
- Chặn Q khi đang kéo, nhập văn bản, mở lịch/giao dịch/hội thoại, đang thực hiện
  động tác làm nông hoặc khi game tạm dừng.

## Tích hợp

Prefab Player có dung lượng 20 và đúng một `DropItem`. Scene Vung1 đã được nâng
cấp đủ 20 ô ở cả túi và cửa sổ giao dịch. Inventory cũ dưới 20 ô được mở rộng lúc
khởi tạo, giữ nguyên vị trí và số lượng; dữ liệu dài hơn không bị cắt bỏ.

Menu **FarmGame → UI → Upgrade Inventory to 20 Slots** nâng cấp lại giao diện
hiện có mà giữ tham chiếu. Các công cụ tạo giao diện túi/giao dịch cũng đã đổi
thành 20 ô để không quay lại bố cục 12 ô khi tạo lại.

## Kiểm thử

`InventoryInteractionTests` kiểm tra dung lượng/migration, 20 ô UI và giao dịch,
chuyển/đổi/gộp, sự kiện kéo thả thật, hủy kéo, thay đổi dữ liệu trong khi kéo,
phím Q và hai phím Ctrl, chọn ô túi/hotbar, đúng loại/số lượng, thời gian chờ,
túi đầy, nhặt lặp và nhặt sau thời gian chờ khi đứng yên.

Ca bàn phím dùng thiết bị Keyboard của Input System và chạy Update của
DropItem ngay trong frame input. Cấu hình Game View chỉ được chỉnh trong tiến
trình test batchmode và khôi phục sau test; không thay đổi Input Settings dự án.

Các ca động vật, chim và ánh sáng cũng được chạy lại; kiểm tra giao dịch gồm
23 trường hợp cũ, nay dùng dung lượng inventory thực tế.

- `playmode-results.xml`: kết quả NUnit.
- `validation-summary.txt`: tóm tắt kết quả.
- [Ảnh túi 20 ô](backpack-20.png): render từ Unity để kiểm tra bố cục.

Scene và prefab trước khi áp dụng được lưu tại `Temp/Inventory20Before`.

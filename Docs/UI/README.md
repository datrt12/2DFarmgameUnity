# Túi đồ và hotbar

Giao diện được lưu trong `Assets/Vung1.unity`, nhóm `Farm Inventory HUD`.

- Hotbar: 6 ô ở giữa cạnh dưới, viền vàng cho ô đang chọn, tên vật phẩm phía trên, số lượng ở góc dưới và nút túi đồ bên phải.
- Túi đồ: 12 ô theo lưới 6 × 2, số ô đang dùng, bảng thông tin vật phẩm và nút đóng. Rê chuột để xem; nhấp một trong sáu ô đầu để chọn vật phẩm dùng nhanh.
- Phím: `Tab` mở/đóng, `Esc` đóng, `1–6` chọn ô hotbar.
- Icon giữ nguyên tỉ lệ nguồn; phóng theo bội số nguyên khi có thể, với khung tối đa 44 đơn vị ở hotbar và 48 ở túi đồ. Hạt giống dùng khung nhỏ hơn để có tỉ lệ hợp lý. Số lượng được đặt riêng, không đè lên icon.
- Texture icon dùng Point filtering, không nén; không thay Pixels Per Unit của sprite thế giới. Icon cuốc dùng PNG tương ứng, icon hạt củ cải dùng đúng hình hạt củ cải.
- CanvasScaler dùng mốc 1280 × 720, chế độ Expand và safe area. Giao diện vẫn tồn tại khi đổi scene cùng Player hiện tại.

## Xem trước

Ảnh sử dụng vật phẩm mẫu trong Play Mode; vật phẩm mẫu không được lưu vào túi của Player trong scene.

![Túi đồ](inventory-1280x720.png)

![Hotbar](hotbar-1280x720.png)

## Chỉnh sửa

Theme nằm trong `Assets/UI/FarmTheme`: các sprite viền 9-slice, khung ô, viền chọn và biểu tượng túi; font FarmText hỗ trợ tiếng Việt từ LiberationSans sẵn có của dự án.

`Assets/Editor/FarmInventoryUIDesigner.cs` cung cấp lệnh `FarmGame > UI > Apply Farm Inventory Theme`. Lệnh dựng lại nội dung túi đồ/hotbar về thiết kế mặc định và nối lại tham chiếu controller; các chỉnh sửa thủ công bên trong hai panel sẽ bị thay thế. Bản sao scene trước lần áp dụng đầu tiên nằm trong `Temp/FarmUI/Vung1.before-ui.unity` trong phiên Unity hiện tại.

`FarmInventoryPresentation` xử lý thông tin vật phẩm, focus và safe area. `Inventory`, `InventoryUI`, `HotbarUI` tiếp tục quản lý dữ liệu và lựa chọn. Component HotbarUI trùng trên panel đã được bỏ; HotbarController được giữ nguyên để các controller dùng công cụ, cầm đồ và trồng cây tiếp tục tham chiếu đúng.

## Kiểm tra

- Không có lỗi biên dịch hoặc lỗi runtime từ giao diện trong các lượt thử.
- Nút túi đồ mở/đóng; nút × đóng đúng panel.
- Nhấp ô thứ tư chọn index 3 và cập nhật sprite cầm trên tay đúng Cà rốt.
- Thêm một vật phẩm vào stack 24 cập nhật thành 25 trên giao diện.
- Icon đều bật Preserve Aspect; chỉ có một HotbarUI đang điều khiển.
- Đã render và xem trực tiếp ở 1280 × 720, 960 × 540, 1024 × 768 và 1920 × 810; cũng kiểm tra ảnh Game View thực tế 861 × 495.

# Vung1 — nông trại mới

Scene: `Assets/Vung1.unity`. Thiết kế lấy cảm hứng từ cách tổ chức không gian của game nông trại như Stardew Valley, sử dụng bộ hình sẵn có của dự án.

![Toàn cảnh nông trại](overview.png)

## Bố cục

- Tây bắc: nhà chính, sân, thùng vật phẩm, kho và nhà chứa nông sản; Player xuất hiện tại `(-7, 2.5)`.
- Tây: bốn luống đất có thể cuốc/trồng, tổng cộng 84 ô. Luống đầu có sáu cây cà rốt khởi đầu. Cây chín chờ Player nhấp thu hoạch bằng hệ thống animation mới, không tự rơi nông sản. Khi chỉnh scene, các sprite cây là hình xem trước và được ẩn khi vào Play Mode.
- Đông bắc: vườn cây, quầy trao đổi; NPC tại `(23, -3.5)` với vùng đi lại cố định tâm `(23.5, -4)`, kích thước `4 × 2.5`. Vùng này được tách khỏi NPC để không trôi theo nhân vật.
- Đông: ao có bến, đảo nhỏ, cây cỏ và bàn nghỉ.
- Nam: dòng suối, cầu, rừng, góc cắm trại và đường nhánh tới tượng cũ. Cổng chuyển sang Vung2 ở `(17.5, -38.5)`.
- Cuốc ở sân; hạt giống gần kho; cà rốt/củ cải cạnh ruộng; lúa mì gần quầy NPC. Giữ các component nhặt vật phẩm và dữ liệu gốc.

## Camera và va chạm

| Camera | Box trigger chuyển vùng: tâm / kích thước | Box giới hạn khung hình: tâm / kích thước |
| --- | --- | --- |
| Area1 — sân nhà và ruộng | `(0, -2)` / `32 × 28` | `(4.5, -6.5)` / `41 × 37` |
| Area2 — vườn cây và ao | `(32, -2)` / `32 × 28` | `(27.5, -6.5)` / `41 × 37` |
| Area3 — suối và rừng | `(16, -28)` / `64 × 24` | `(16, -23.5)` / `64 × 33` |

Các object `Area1_Boudry`, `Area2_Boudry`, `Area3_Boudry` giữ tên cũ. Mỗi object có Box Collider 2D trigger và MapTransition. Con `Camera frame limits` chứa Box Collider 2D gán cho CinemachineConfiner2D. Hai loại box có mục đích khác nhau: trigger quyết định camera ưu tiên, box con giới hạn phần bản đồ được nhìn thấy.

Giới hạn khung hình chồng qua các lối nối để camera không bị nhảy giữa hai mép hộp. Cả ba camera theo Player, kích thước orthographic 4.6, độ trễ bám 0.55, blend EaseInOut 0.65 giây. MapTransition xử lý cả trường hợp Player đã ở trong trigger khi component được kích hoạt.

Va chạm được bố trí ở thân cây, chân công trình, hàng rào, nước, lan can cầu/bến và biên map. Tilemap Collision cũ đã được xóa tile và tắt collider để tránh các vật cản vô hình từ bố cục cũ.

`WorldDepthSorting` dùng SortingGroup theo tọa độ chân để nhân vật và cây che khuất đúng thứ tự. CropPlant cũng sử dụng cơ chế này khi được tạo trong lúc chơi.

## Chỉnh sửa tiếp

- Cảnh vật là object/tilemap được lưu trực tiếp trong scene, không cần chạy công cụ để xuất hiện khi chơi.
- Hierarchy `Farm Landscape` chia cây/rừng, công trình, đồ trang trí và va chạm. Các tilemap nằm trong `Grid`; `Ground` chỉ chứa các ô đất có thể canh tác, giữ nguyên tham chiếu của các controller.
- `Assets/Art/FarmDesign` chứa tile bổ sung dùng lại sprite gốc và bản sao atlas bờ đất được cắt riêng; không thay đổi cách cắt atlas gốc.
- Công cụ `FarmGame > Map > Rebuild Vung1 Farm` dựng lại bố cục mặc định bằng `Assets/Editor/Vung1FarmDesigner.cs`. Chỉ dùng khi muốn dựng lại: lệnh thay toàn bộ nhóm `Farm Landscape` và vẽ lại các tilemap, nên các chỉnh sửa thủ công bên trong nhóm này sẽ bị thay thế. Các vật phẩm có component Collectable và NPC_WanderArea được giữ lại.

## Kiểm tra

- Biên dịch script: không có lỗi.
- Scene: không có component Missing Script.
- Tìm đường trên lưới 0.5 đơn vị với kích thước va chạm Player `0.4 × 0.48`: tiếp cận được ruộng, khu hạt giống, NPC, bến ao, hai phía cầu, đường tới tượng và cổng Vung2.
- Play Mode: xác nhận Area1, Area2 và Area3 lần lượt nhận ưu tiên 20 và bám cùng Player khi di chuyển qua các khu.
- Sáu ô khởi đầu được đăng ký với FarmCropManager trong Play Mode.
- Có cảnh báo HotbarUI chưa được gán slot ở một component có sẵn; phần UI đó nằm ngoài đợt thiết kế map này.

Các kiểm tra tự động về va chạm không thay thế hoàn toàn việc đi thử để đánh giá cảm giác di chuyển và tốc độ camera.

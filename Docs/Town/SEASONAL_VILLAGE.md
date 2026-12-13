> Đã có bản sửa Sprite/nội thất, động vật trong nhà và camera. Xem [PIXEL_FIX.md](PIXEL_FIX.md) để biết thay đổi mới nhất.

# Vùng 2 – Làng thu gọn và cảnh quan bốn mùa

## Kết quả
- Scene: `Assets/Vung2.unity`.
- Map: **224 × 224 tiles**, giảm **80,86% diện tích** so với bản 512 × 512.
- Giữ **100 công trình**, đủ 100 HouseID/cửa và cấu hình nội thất cũ; không cần tăng số nhà để lấp bản đồ quá lớn.
- Khoảng cách trung bình tới nhà gần nhất: **14,86 units**, trước đây **32,19 units**; giảm khoảng **53,8%**. Khoảng cách nhỏ nhất 11,67 units giữa tâm công trình, không phải khoảng trống giữa hai vách.
- **1.050 cây/bụi**, 7 nhóm hình dáng: cây làng lá rộng, thông, nhóm cây vườn, cây hoa, cây nhỏ, bụi lớn và bụi thấp. Có hoa hướng dương, hoa đỏ, hoa trắng và cỏ/ferns dùng asset thật.
- **1.188 SpriteRenderer có biến thể bốn mùa** gồm mặt tiền, cây/bụi, ghế và đài phun nước.
- Vị trí ngẫu nhiên có seed theo các cụm, kiểm tra khoảng hở; đường tìm lối quanh nhà bằng A* tám hướng, ưu tiên nối với đường có sẵn. Đã bỏ mạng đường phố hình ô bàn cờ và dãy nhà theo hàng cũ.
- Có quảng trường nhỏ, đài phun nước, ba công trình công cộng, cây vườn xen nhà và vành đai rừng rậm.

## Asset đã dùng
- `Assets/Titemap/Towel/spring/spring_town..png`
- `Assets/Titemap/Towel/summer/summer_town.es-ES..png`
- `Assets/Titemap/Towel/fall/fall_town..png`
- `Assets/Titemap/Towel/winter/winter_town..png`
- `Assets/Titemap/TilesetNature.png`: thông, cây hoa, cây nhỏ, các biến thể tuyết, hoa và cỏ.
- `Assets/Titemap/TilesetFloor.png`: nền và đường; bản tuyết dùng vùng tile tuyết sẵn có.
- Asset nội thất và trụ cổng đang có vẫn được dùng. Không tải asset ngoài, không sinh ảnh AI.
- Các ảnh gốc giữ nguyên; bản cắt/biến thể nằm trong `Assets/Art/TownGenerated`. Những mảnh icon rời lọt vào góc vùng cắt mặt tiền được lọc theo thành phần pixel liên thông để tránh chi tiết lơ lửng.

## Đồng bộ mùa
`TownSeasonController` đăng ký **FarmGameTime.SeasonChanged**, không tạo đồng hồ hoặc lịch mới, không chạy dò mùa trong Update.

Dùng đúng quy ước hiện tại của GameDate:
- Xuân: tháng 1–3.
- Hạ: tháng 4–6.
- Thu: tháng 7–9.
- Đông: tháng 10–12.

Đổi mùa sẽ thay Sprite mái/tường/trang trí, cây/bụi và Tile nền; điều chỉnh sắc nền/đường, ẩn lớp cỏ mùa ấm khi mùa đông. Nhà, HouseID, Collider, cửa, điểm vào/ra và đồ trong Inventory không đổi. Cảnh quan đọc ngay mùa hiện tại khi vào Scene và khi bật lại component. Màu nền mùa xuân/hạ/thu dùng bảng sắc phối với tile gốc; mùa đông dùng tile tuyết. Đây là thay cảnh quan tĩnh, chưa có hạt thời tiết theo yêu cầu để làm sau.

Dữ liệu tái sử dụng: `Assets/Data/TownSeasonLibrary.asset`. Thư viện lưu Sprite của từng kiểu theo thứ tự enum Spring, Summer, Autumn, Winter và các Tile/màu nền tương ứng.

## Editor và điểm đến
- Dựng lại: **FarmGame > Town > Build Vung2 (saved seed)**.
- Kiểm tra: **FarmGame > Town > Validate baked town**.
- Xem trước mùa: **FarmGame > Town > Preview season > Spring / Summer / Autumn / Winter**. Chỉ dùng trong Edit Mode; Play luôn theo lịch game.
- Seed giữ tại `TownDefinition.asset`. Cùng seed cho cùng bố cục. Hỗ trợ giữ nhà khóa và đối tượng tự chỉnh không thuộc Generator.
- Bản đồ bàn giao lưu ở mùa xuân để dễ xem trong Editor; lúc Play sẽ nhận mùa thật của game.
- Điểm đến cổng thị trấn chuyển sang **(0,-100)**; cổng trở về ở **(0,-107)**. Dữ liệu này được lưu trong TownDefinition. Cổng Vùng 1 vẫn ở (32,-35), điểm về (32,-31), cùng hệ thống named spawn đã có.
- Camera bounds đã thu theo map mới. Player, UI, Inventory, Hotbar và các singleton cũ được giữ nguyên.

## File thay đổi
Mới:
- `Assets/Script/World/Town/TownSeasonLibrary.cs`
- `Assets/Script/World/Town/TownSeasonController.cs`
- `Assets/Editor/TownOrganicBuilder.cs`
- `Assets/Data/TownSeasonLibrary.asset`
- Sprite/Tile dẫn xuất và meta trong `Assets/Art/TownGenerated`.

Chỉnh:
- `TownBuilderEditor.cs`: dùng builder mới, bỏ khối dựng đô thị cũ, hỗ trợ tách mặt tiền sạch và kiểm tra spawn theo dữ liệu.
- `TownDefinition.cs`: kích thước mặc định mới, dữ liệu vị trí cổng/spawn thị trấn.
- `TownIntegrationChecks.cs`: kiểm tra bốn mùa, đổi tháng, vào Scene theo mùa và Scene lưu preview mùa đông.
- `Assets/Vung2.unity`, `Assets/Data/TownDefinition.asset`.

Không thay Scene Vùng 1, prefab Player, hệ thống lịch/thời gian, nội thất hiện có hoặc hiệu ứng hạt.

## Kiểm thử thực tế trong Unity 6000.3.24f1
Thực hiện bằng batch Editor trên `Temp/TownValidationProject`, vì không có tool Unity MCP được kết nối trong phiên. Sau khi kiểm tra, chép Scene/asset/meta đã bake về project chính và đối chiếu SHA-256.

- `validation.txt`: 100 ID duy nhất; nội thất không chồng đồ/ngoài tường; đủ 100 cửa nối với cổng; 7.757 ô đường đi được liên thông với điểm đến.
- `playmode-results.txt`: vào/ra cả 100 nhà; spawn thực tế không nằm trong Collider; ba lượt Vùng 1 → Vùng 2 → Vùng 1; cùng Player/Canvas; giữ Inventory, tiền và Hotbar; Camera Follow/Confiner đúng; không trùng AudioListener.
- Trong Play Mode, đặt ngày 31/3 23:59 rồi cho thời gian chạy qua nửa đêm: cảnh quan tự chuyển sang mùa hạ theo sự kiện lịch.
- Đổi lịch qua đủ bốn mùa, kiểm tra tất cả 1.188 SpriteRenderer trỏ đúng Sprite; Tile nền đúng; lớp cỏ mùa ấm ẩn trong mùa đông; vị trí nhà và Inventory giữ nguyên.
- Trở lại Vùng 2 vào mùa thu và mùa đông: cảnh quan nhận đúng lịch persistent.
- `direct-start-results.txt`: Scene lưu sẵn preview mùa đông vẫn nhận lại đúng mùa hiện tại khi Play trực tiếp; một Player, một Canvas, một AudioListener, đúng vị trí an toàn.
- `authoring-results.txt`: kiểm tra seed, nhà khóa và đối tượng không thuộc Generator.
- `runtime-metrics.txt`: mẫu Editor đo khoảng 1.879 GameObject đang hoạt động, 1.460 Collider; bộ nhớ Unity allocated khoảng 238 MiB; tạo nội thất trung bình khoảng 1,21 ms, tối đa 5,06 ms. FPS batch không dùng để kết luận FPS bản phát hành.

Ảnh render thực tế:
- `village-Spring.png`, `village-Summer.png`, `village-Autumn.png`, `village-Winter.png`: toàn bản đồ.
- `street-Spring.png`, `street-Summer.png`, `street-Autumn.png`, `street-Winter.png`: cùng khu vực qua bốn mùa.
- Ảnh dùng Camera render trong Play Mode; không gồm Canvas overlay.

## Giới hạn
- Chưa thêm hạt mưa, lá rơi, tuyết rơi; đây là phần người dùng để bổ sung sau.
- Chưa benchmark bản standalone trên máy tầm trung. Các số Editor chỉ là mẫu kiểm tra, không phải bảo đảm FPS cho mọi cấu hình.
- Cảnh quan mùa dùng sprite thật ở các folder đã cung cấp và các biến thể cây/tuyết có sẵn trong Nature. Không phải mọi loài cây đều có bốn hình vẽ riêng: thông giữ màu xanh ở mùa ấm, đổi sang phủ tuyết khi đông.
- Nội thất giữ nguyên và không phủ tuyết theo ngoại cảnh. Không thêm NPC hoặc dịch vụ mới cho các công trình công cộng.
- Kiểm thử nhà gọi cùng API mà phím E sử dụng; đường đi được kiểm tra bằng flood fill và Collider, chưa điều khiển bàn phím đi bộ hết từng tuyến đường.

Bản sao trước lần chỉnh này: `Docs/Town/CompactSeasonalBackup`.


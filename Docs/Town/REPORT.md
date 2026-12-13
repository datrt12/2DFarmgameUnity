> Bản hiện tại đã thay bằng làng 224 × 224 có bốn mùa. Xem [SEASONAL_VILLAGE.md](SEASONAL_VILLAGE.md). Nội dung dưới đây là báo cáo bản dựng 512 × 512 trước đó.

# Vung2 – Báo cáo triển khai thị trấn

## Phạm vi và cách áp dụng
- Unity 6000.3.24f1, Cinemachine 3.1.7, Input System đang có trong dự án.
- Scene chính: `Assets/Vung2.unity`. Không chỉnh `Assets/Scenes/Vung2.unity` trùng tên.
- Dự án có nhiều thay đổi chưa commit từ trước. Không reset hoặc ghi đè các thay đổi ngoài phạm vi.
- Bản sao lưu trước chỉnh sửa tại `Docs/Town/Backup`: hai Scene, Build Settings, hai script chuyển Scene và FarmInteractionTarget.
- MCP Unity không được cung cấp trong phiên công cụ. Computer Use không kết nối được native pipe. Vì vậy dùng Unity Editor batch trên bản sao `Temp/TownValidationProject`, rồi chép các Scene/asset/meta đã dựng và kiểm thử về dự án chính. Không chạy hai Editor trên cùng một project.

## Bản đồ và công trình
- Phạm vi đất nền: 512 × 512 tiles; tọa độ [-256,256); Grid 1 Unity unit/tile; sprite dùng 16 PPU.
- 100 công trình có HouseID V2-H001…V2-H100, đều có lối vào/ra và dữ liệu nội thất.
- Khu A: quảng trường 48 × 48, đài phun nước, công viên vòng quanh và công trình điểm nhấn.
- Khu B: các cụm dân cư phía bắc/tây, nhà có cây và ghế sân vườn.
- Khu C: cụm thương mại phía đông/bắc; nhà kết hợp cửa hàng.
- Khu D: ngoại ô phía nam, các khoảng đất xanh, đường nhánh nối tới từng cửa.
- Khu E: hai lô lớn phía đông nam để mở rộng, có đường phố đi qua.
- Tòa thị chính, phòng khám và nhà kết hợp chợ nằm trong tổng số 100 công trình.
- Có 10 sprite mặt tiền, 14 nhóm bố cục nhà ở (7 loại × 2 hướng) và 3 cấu hình công cộng.
- Các lô được chia theo khu phố, mỗi cụm có một hoặc hai nhà lệch nhau, kích thước/mặt tiền khác nhau. Seed cố định 630024 điều khiển vị trí chi tiết và đồ nội thất.
- Tilemap Grass, Connected streets, Meadow flowers and grass dùng Chunk Rendering, không tạo GameObject/tile.
- Grid cũ của Vung2 được giữ và tắt; không xóa dữ liệu cũ. Generator chỉ thay root `Generated Town` và cổng do nó quản lý.

## Asset đã kiểm tra và sử dụng
- `Assets/Titemap/Towel/summer_town.es-ES..png`: mặt tiền, cây, ghế, đài phun nước.
- `Assets/Titemap/Towel/townInterior..png`: giường, tủ, bàn, ghế, sofa, kệ, bếp, cây trang trí, sàn/tường.
- `Assets/Titemap/TilesetVillageAbandoned.png`: hai trụ đá phủ rêu tạo cổng; không dùng sprite cổng giả định.
- TilesetFloor và TilesetNature: đất/đường, cỏ và chi tiết tự nhiên.
- Sprite mới được cắt trong bản sao tại `Assets/Art/TownGenerated`, Point filtering, 16 PPU, không mipmap, không compression. Không thay import settings của ảnh gốc.
- GrassTile/RoadTile là texture cắt riêng với Clamp nhằm tránh lấy nhầm pixel cạnh sprite khi render Tilemap.

## Dữ liệu và nội thất
`Assets/Data/TownDefinition.asset` là ScriptableObject chứa seed, kích thước bản đồ, Sprite sàn/tường và danh sách TownHouse.
Mỗi TownHouse lưu HouseID, HouseType, district, ExteriorPosition, EntrancePosition, InteriorLayoutID, InteriorSpawnPoint, ExitSpawnPoint, FurnitureConfiguration, RandomSeed và locked.

Nội thất chỉ được tạo khi vào nhà, tại vùng x=1024 ngoài bản đồ; khi ra sẽ hủy và thu hồi Tile tạm. Không tạo 100 nội thất đồng thời, không có Scene nội thất riêng cho từng nhà. Player và UI hiện có được giữ nguyên.

Đồ đạc được bố trí theo vùng ngủ, sinh hoạt, bếp/ăn và khu tường; có vách cho các loại nhiều phòng. Seed thay đổi vị trí trang trí/chi tiết nhỏ trong vùng cho phép. Tòa thị chính thay vùng giường bằng bàn dịch vụ; phòng khám có giường điều trị; nhà chợ có quầy.

Kiểm tra Editor dùng rectangle overlap, biên phòng, vùng spawn có khoảng đệm và flood fill lối đi. Cấu hình được lưu sẵn nên không thay đổi mỗi lần vào lại. Đây là hệ thống template có kiểm soát; chưa triển khai thuật toán bố trí đồ vật tự do hoặc weighted selection tổng quát cho mọi loại vật dụng.

## Cửa và Camera
- Đến gần cửa và nhấn E; có gợi ý tương tác. Inventory/Trading/Calendar mở sẽ chặn phím vào nhà.
- Lookup theo HouseID; trả về đúng ExitSpawnPoint của căn đã vào.
- Nội thất có ngưỡng Collider tại lối ra, ngăn Player đi lọt ra vùng trống trước khi nhấn E.
- Cinemachine Camera giữ Follow tới Player persistent; đổi BoundingShape2D theo ngoại thất/nội thất, invalidate cache, cập nhật zoom theo kích thước phòng và tỷ lệ màn hình.
- Warp báo OnTargetObjectWarped, reset previous state/brain để không trượt camera xuyên khoảng trống giữa các vùng.

## Teleport và dữ liệu Player
- Cổng nông trại mới gần cuối bản đồ: (32,-35). Điểm trở về an toàn: (32,-31), ID farm-return.
- Cổng thị trấn: (0,-246). Điểm đến an toàn: (0,-235), ID town-entry.
- Mở rộng SceneTransition hiện có: load async, khóa toàn cục khi chuyển, cooldown, đích theo đường dẫn Build Settings và named spawn.
- SceneSpawnManager hiện có được mở rộng để chỉ đặt Player một lần mỗi Scene, chọn đúng named spawn, đồng bộ Rigidbody2D và Camera.
- Sửa Camera/AudioListener trùng thực sự phát hiện khi Camera trong Player persistent cùng tồn tại Camera của Vung2. Giữ Camera đi cùng Player, tắt Camera/Listener Scene dư.
- FarmInteractionTarget dùng sự kiện sceneLoaded để rebind; không tìm lại toàn bộ manager mỗi frame khi ở thị trấn vốn không có hệ thống canh tác.
- PlayerPersistence, Inventory, HotbarUI, PlayerCurrency và UIManager giữ nguyên kiến trúc. Không sửa Player prefab.
- Khi Play trực tiếp Vung2 mà chưa có Player: bootstrap tải Vung1 để khởi tạo Player/UI gốc rồi quay về thị trấn. Có thêm một lượt load lúc khởi động trực tiếp; không tạo bản sao Player/Canvas mới.
- Build Settings đã chứa đúng Assets/Vung1.unity và Assets/Vung2.unity từ trước, không cần sửa.

## Công cụ Editor
- Menu `FarmGame > Town > Build Vung2 (saved seed)` để dựng lại rõ ràng trong Edit Mode.
- Menu `FarmGame > Town > Validate baked town` để kiểm tra lại Scene.
- Sửa seed trong TownDefinition để đổi vị trí chi tiết/thứ tự phân bổ. Không tự sinh lại khi Play.
- Chọn record House trong TownDefinition và bật locked trước khi dựng lại để giữ cả dữ liệu và hierarchy đã chỉnh thủ công. Di chuyển cả root nhà để giữ quan hệ với cửa.
- Generator không xóa GameObject ngoài root quản lý. Nhà khóa vẫn phải đặt ở vị trí hợp lệ, nếu không validation sẽ báo lỗi.

## Script và Scene thay đổi
Script mới:
1. Assets/Script/World/Town/TownDefinition.cs
2. Assets/Script/World/Town/TownDoor.cs
3. Assets/Script/World/Town/TownRuntime.cs
4. Assets/Script/World/Town/TownDirectStart.cs
5. Assets/Editor/TownBuilderEditor.cs
6. Assets/Editor/TownIntegrationChecks.cs

Script có sẵn được chỉnh:
1. Assets/Script/World/Scenes/SceneTransition.cs
2. Assets/Script/World/Scenes/SceneSpawnManager.cs
3. Assets/Script/Farming/FarmInteractionTarget.cs

Scene thay đổi: Assets/Vung1.unity, Assets/Vung2.unity.
Prefab thay đổi: không có. Asset mới: TownDefinition, ảnh/sprite cắt và Tile assets trong Art/TownGenerated, kèm meta.

## Bằng chứng kiểm thử
- `validation.txt`: 100 ID duy nhất, Sprite hợp lệ, nội thất không chồng lấn/ngoài tường, đường trung tâm hợp lệ, 56.609 ô đường liên thông và đủ 100 cửa nối với cổng.
- `playmode-results.txt`: kiểm thử Play Mode thật, vào/ra toàn bộ 100 công trình; kiểm tra spawn bằng Collider; dữ liệu cấu hình giữ nguyên; 3 lượt farm→town→farm; không trùng Player; giữ cùng instance Player/Canvas, Inventory, Currency và selected Hotbar slot; Camera Follow/Confiner đúng; movement được bật lại.
- `direct-start-results.txt`: Play trực tiếp Vung2, một Player, một Canvas, một AudioListener, đúng spawn.
- `authoring-results.txt`: nhà khóa và chi tiết tự chỉnh được giữ; đối tượng không thuộc Generator được giữ; cùng seed tái tạo cùng vị trí nhà và cấu hình đồ đạc.
- `runtime-metrics.txt`: số GameObject/Collider, bộ nhớ Unity allocated, thời gian dựng 100 nội thất và mẫu FPS batch Editor. Không coi FPS này là benchmark game standalone trên máy tầm trung.
- `interior.png`, `town-street.png`: ảnh render Camera thật trong Play Mode, không phải ảnh minh họa. Ảnh môi trường không bao gồm Canvas overlay.
- Các log unity-build, unity-playmode, unity-direct, unity-authoring ghi chi tiết từng lần chạy cuối tương ứng. Có cảnh báo package/analytics do môi trường và package có sẵn; không dùng việc build thành công để suy ra mọi cảnh báo đã hết.

## Giới hạn còn lại
- Chưa có benchmark standalone trên cấu hình máy tầm trung, chưa xác minh draw calls/GPU bằng Profiler capture hoặc đo thời gian chuyển Scene trong bản build phát hành.
- Bố cục là các khu phố trên mạng đường trực giao có biến thể, chưa phải thiết kế thủ công duyệt thẩm mỹ từng góc của bản đồ 512 × 512.
- Nội thất dùng template và seed cho biến thể; chưa có trình thiết kế nội thất tương tác, persistence thay đổi đồ đạc của người chơi, hoặc thuật toán weighted placement tổng quát. Các template đã được kiểm tra cho seed giao kèm; seed khác cần chạy Validate.
- Công trình công cộng có không gian để vào khám phá, chưa có NPC, dịch vụ chữa bệnh, giao dịch chợ hoặc nhiệm vụ mới; các hệ thống gameplay đó không được tạo giả.
- Chưa xây Sprite Atlas riêng hoặc Composite Collider cho map vì nền/đường không cần Collider; Collider chỉ dùng ở công trình, cây và biên. Chưa có bằng chứng cần thay đổi collider pipeline đang dùng.
- Kiểm thử nhà gọi cùng API Enter/Exit mà phím E sử dụng; chưa tự động phát phím E và đi bộ qua mọi tuyến đường bằng bàn phím. Collider và đường liên thông đã được kiểm tra riêng.

## Xác nhận bàn giao
- Đã chép Scene/asset/meta từ bản kiểm thử về workspace chính.
- `applied-manifest.json`: 44 file khớp SHA-256 với bản đã kiểm thử, gồm hai Scene, dữ liệu nhà, script và asset sinh ra.
- Mẫu đo cuối: 1.003 GameObject đang hoạt động, 616 Collider đang hoạt động; 252.133.049 byte Unity allocated (~240,5 MiB), không phải RAM toàn bộ tiến trình Editor.
- Thời gian tạo nội thất: trung bình 1,17 ms, tối đa 4,45 ms trên lượt kiểm tra 100 công trình. FPS batch được ghi nguyên trong runtime-metrics.txt, không đại diện FPS bản phát hành.
- Mở lại `Assets/Vung2.unity` trong Unity để tải bản Scene đã lưu trên đĩa. Có thể Play trực tiếp, hoặc Play Vung1 rồi đi đến cổng (32,-35).


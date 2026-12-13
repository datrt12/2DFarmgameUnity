# Game Calendar

## Sử dụng

Nhấn Play từ Vung1 hoặc Vung2. Prefab `Assets/Resources/FarmTimeSystem.prefab` tự khởi tạo trước Scene và tồn tại bằng DontDestroyOnLoad. Không cần đặt thêm manager vào từng Scene.

- Mặc định: 06:00, Chủ Nhật 01/03/2026; 1 giây gameplay = 1 phút game.
- Nhấn **L** hoặc bấm đồng hồ để mở lịch. Dùng **Trước**, **Sau** và **Hôm nay** để chọn tháng. Nhấn **Esc**, **L** hoặc **Đóng** để trở về game.
- Chỉnh prefab trong Inspector, component FarmGameTime: Starting Date (year/month/day), Starting Hour, Starting Minute, Real Seconds Per Game Minute, Paused. Chỉnh trong Play Mode chỉ có hiệu lực cho phiên hiện tại.
- Đổi phím tại CalendarUI > Toggle Key (New Input System Key). Tránh chọn phím đã dùng cho Inventory/Hotbar/NPC.
- Lịch không tự dừng thời gian. Khi lịch mở, di chuyển, làm nông, chọn hotbar, mở túi và tương tác NPC bị chặn. Lịch không mở chồng Inventory, Trading hoặc Dialogue đang mở.
- Time.deltaTime tuân theo Time.timeScale; Pause()/Resume() chỉ dừng/tiếp tục clock và nguồn tăng trưởng hiện có, không đổi timeScale của các hệ thống khác.

## File và trách nhiệm

Tạo mới:
- Assets/Script/World/SeasonType.cs: enum 4 mùa.
- Assets/Script/World/GameDate.cs: Gregorian, thứ bắt đầu T2, số ngày, năm nhuận, mùa, tên Việt; DTO GameTimeState.
- Assets/Script/World/GameTimeUI.cs: HUD TextMeshPro cập nhật qua sự kiện.
- Assets/Script/World/CalendarUI.cs: tháng đang xem độc lập, 42 ô tái sử dụng, điều hướng, phím và đăng ký Scene/event.
- Assets/Editor/GameCalendarBuilder.cs: nâng cấp prefab HUD hiện có bằng menu FarmGame/Time/Upgrade Calendar.
- Assets/Tests/Editor/GameDateTests.cs + FarmCalendar.EditModeTests.asmdef: 24 Edit Mode Tests bằng Unity Test Framework.

Chỉnh sửa:
- Assets/Script/World/FarmGameTime.cs: mở rộng clock có sẵn thành nguồn lịch duy nhất; tốc độ đồng nhất cả ngày, sự kiện, pause, export/import. Giữ API Hour, Day, Period, ClockText, IsNight, GrowthMultiplier và TotalGrowthSeconds cho code hiện tại.
- Assets/Editor/FarmTimeSystemBuilder.cs: menu Build Time System gọi thêm bước nâng cấp lịch. Menu này tái tạo prefab; dùng Upgrade Calendar nếu muốn giữ các thành phần prefab hiện có.
- `Assets/Editor/FarmTimeChecks.cs` kiểm tra 48 tháng liên tiếp, hai đầu phạm vi năm, điều hướng, chuyển ngày, nạp thời gian và tăng trưởng. Công cụ khôi phục trạng thái sau khi chạy.
- Assets/Script/Inventory/UI/InventoryUI.cs, HotBarUI.cs: chặn mở túi/chọn số khi lịch mở.
- Assets/Script/Player/PlayerMovement.cs: chặn di chuyển khi lịch mở.
- Assets/Script/Farming/FarmInteractionTarget.cs: chặn làm nông và cursor khi lịch mở.
- Assets/Script/Dialogue/DialogueManager.cs, Assets/Script/NPC/NPCInteraction.cs: chặn tương tác NPC khi lịch mở.
- Assets/Resources/FarmTimeSystem.prefab: nối tham chiếu, cấu hình mặc định và toàn bộ UI.

Unity tự sinh các file .meta; không đổi GUID script cũ. Không sửa nội dung Scene hoặc trạng thái Inventory/Player để tích hợp lịch.

## Hierarchy prefab

Farm Time System (FarmGameTime, FarmTimePresentation, GameTimeUI, CalendarUI)
- World day-night tint / Atmosphere: hiệu ứng ngày/đêm có sẵn, giữ nguyên.
- Clock HUD (Canvas Screen Space Overlay, CanvasScaler 1280x720 Expand, GraphicRaycaster)
  - Safe area / Clock hotbar: góc trên phải (-18, -60), dưới ô tiền; icon đồng hồ cũ + ngày/giờ/mùa.
  - Calendar window: lớp nền chặn raycast, mặc định tắt.
    - Bảng ngày dùng khung gỗ, giấy và đinh ghim tách từ `Billboard..png`. Trong 42 ô tạo sẵn, lịch hiển thị 4–6 hàng theo tháng. Bảng bên cạnh ghi mùa, tháng và năm. Hai bảng tự xếp dọc trên màn hình dọc.

Font `Assets/Resources/FarmPixel.ttf` lấy nét chữ từ `Assets/Titemap/font.png` và bổ sung dấu tiếng Việt. Chạy `Tools/CalendarArt.py` từ thư mục gốc với Pillow và fontTools để tạo lại hình và font. Sau đó dùng menu **FarmGame → UI → Bake Farm Pixel Font** để cập nhật atlas TextMeshPro.

Tái sử dụng Canvas của clock cũ; dùng EventSystem/InputSystemUIInputModule có sẵn trong Scene, không tạo thêm EventSystem. UI sống cùng clock qua Scene và liên kết lại các cửa sổ Scene khi sceneLoaded. Không cần thao tác thiết lập thủ công.

## API tích hợp

Nguồn duy nhất: `FarmGameTime.Instance`.

Dữ liệu: `Date`, `HourOfDay`, `Minute`, `Hour` (bao gồm phần phút), `Season`, `ClockText`, `IsPaused`, `RealSecondsPerGameMinute`.

Sự kiện Action không tham số: `MinuteChanged`, `HourChanged`, `DayChanged`, `MonthChanged`, `YearChanged`, `StateChanged`. Sự kiện `SeasonChanged(SeasonType)` gửi mùa mới. Đọc Date/Hour từ manager khi nhận sự kiện. Tự hủy đăng ký trong OnDisable/OnDestroy.

Trong một bước đổi phút, dữ liệu được cập nhật trước, sau đó phát sự kiện năm, tháng, ngày, mùa, giờ, phút và StateChanged. ImportState cũng phát các sự kiện chênh lệch và luôn phát MinuteChanged/StateChanged để UI làm mới ngay, kể cả khi nạp cùng ngày. Không tạo thời tiết hay tác động theo mùa.

`Pause()`, `Resume()`, `Advance(double scaledGameplaySeconds)`; Advance tôn trọng paused, bỏ qua delta âm/NaN/infinity. Rate tối thiểu 0.01 giây/phút. Phạm vi năm 1..9999; hết 31/12/9999 clock dừng ở 23:59.

`GameDate.DaysInMonth(year, month)`, `GameDate.IsLeapYear(year)`, `MondayIndex` (0=T2, 6=CN), `NextDay()`, `Season`, `SeasonName(...)` dùng chung. System.DateTime chỉ dùng phép tính Gregorian thuần, không dùng DateTime.Now hoặc đồng hồ hệ điều hành.

## Save/Load

Chưa có hệ thống lưu file phù hợp trong project. Không tạo hệ thống Save/Load mới.

- `var state = FarmGameTime.Instance.ExportState();`
- Có thể serialize DTO bằng `JsonUtility.ToJson(state)` trong hệ thống save sau này.
- Khôi phục DTO và gọi `ImportState(state)`.
- DTO lưu date, hour, minute, minuteFraction (0..1 phút), realSecondsPerGameMinute, paused và totalGrowthSeconds để bảo toàn API cây trồng hiện tại.
- Import kiểm tra hợp lệ trước khi thay đổi dữ liệu, rồi cập nhật UI qua sự kiện.
- Khi tích hợp save hoàn chỉnh, khôi phục clock cùng trạng thái cây trồng/baseline tăng trưởng. Không nạp riêng clock về quá khứ trong lúc giữ coroutine cây trồng của tương lai.

Clock mới thay quy tắc cũ 20 phút ban ngày + 10 phút ban đêm bằng yêu cầu 24 phút/ngày đồng nhất. Cây trồng tiếp tục tăng theo giây gameplay và hệ số đêm +20% đã có, không tăng theo tốc độ phút game. Khoảng thời gian nằm trong đêm thay đổi theo clock mới; không sửa stageDuration hoặc dữ liệu cây.

## Kiểm thử bảng lịch và font pixel

Unity 6000.3.24f1 trên Windows đã chạy đạt 26 bài Edit Mode và 23 bài Play Mode. Hai bài hầm mỏ chạy trong hai phiên riêng để kiểm tra việc thoát và nạp lại bản lưu. Bài kiểm tra lịch thực hiện 82 phép kiểm tra, bao gồm các tháng từ năm 2026 đến hết 2029, mốc năm 1 và 9999, ngày nhuận, đổi mùa và khôi phục thời gian. Scene Vung1 có 121 nhãn TextMeshPro dùng FarmText.

Ảnh chụp ở 1280 × 720 ghi lại bảng lịch, ví tiền, đồng hồ và nút đóng túi đồ sau khi kiểm tra thao tác bằng phím và chuột. [Lịch](billboard-calendar.png) · [HUD](billboard-hud.png) · [Túi đồ](billboard-inventory.png) · [Kết quả kiểm tra lịch](calendar-validation.txt)

Bản Windows 64-bit đóng gói thành công với 0 lỗi. Build cuối ghi nhận một cảnh báo từ gói Unity Pipeline do project chưa có `RuntimePipelineConfig`. Unity tắt chức năng runtime của gói này trong bản Player.

## Lịch sử kiểm thử giao diện trước đây

- Unity Test Framework EditMode: 24/24 PASS (5 rollover, 5 leap-year, 2 weekday, 12 season).
- Trong Play Mode: FarmGame/Time/Run Play Mode Checks: 30/30 PASS. Chi tiết trong calendar-validation.txt, gồm 23:59, cuối tháng/năm, February 2026/2028, mốc mùa, phút lẻ và tốc độ, pause/resume, import hợp lệ/không hợp lệ, HUD/calendar sau import, bố cục tháng, reuse cell và growth ở ranh giới đêm.
- MCP Play Mode: chuyển Vung1 -> Vung2 -> Vung1 giữ cùng instance và toàn bộ DTO, một clock duy nhất.
- MCP Play Mode: xác minh Update thực sự tăng thời gian qua gameplay frames; timeScale=0 qua các frame không đổi toàn bộ DTO, kể cả phần phút lẻ và growth. Tạm bật Application.runInBackground trong phiên kiểm thử để Editor vẫn cập nhật khi không focus; không đổi ProjectSettings.
- MCP Play Mode: New Input System L mở lịch; callback nút Next/Today/Close hoạt động.
- MCP Play Mode: disable/enable CalendarUI không đăng ký nút lặp; prefab trùng bị loại sau deferred Destroy.
- Xem trực tiếp screenshot calendar-verified.png và calendar-hud-1.png ở Game View 861x495; anchor/safe area và Canvas Scaler được thiết lập. Chưa thử bằng thiết bị thật hoặc mọi tỉ lệ màn hình.
- Console không có error khi kiểm tra cuối. Có warning TMP enableWordWrapping obsolete trong FarmInventoryUIDesigner cũ và thông báo kết nối MCP trong quá trình domain reload; không thuộc tính năng lịch.

scene-validation.txt lưu các kết quả kiểm tra liên Scene và frame. validation.txt cũ nếu có là báo cáo clock trước khi nâng cấp, không phải kết quả cho thiết kế calendar mới. Kiểm tra phụ thuộc Scene/UI chạy trực tiếp trong Play Mode bằng menu/MCP, chưa đóng gói thành Unity Test Framework Play Mode assembly. Chưa kiểm thử lưu/nạp ra đĩa vì project chưa có hệ thống đó; đã kiểm tra Export/Import DTO và cập nhật UI.

## Quy ước mùa cập nhật

Tháng 1–3: Xuân; tháng 4–6: Hè; tháng 7–9: Thu; tháng 10–12: Đông. Sự kiện đổi mùa xảy ra khi bước sang tháng 1, 4, 7, 10 (bao gồm chuyển năm tháng 12 sang tháng 1). HUD và lịch dùng chung quy tắc này.

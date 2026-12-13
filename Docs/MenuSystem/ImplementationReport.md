# Complete Menu, Character Creation, Save/Load, Settings & Pause System — Implementation Report

> **Project:** `FarmGame` (`D:\Game Nong Trai\FarmGame`)
> **Engine:** Unity `6000.3.24f1` (Unity 6.3), C#, Built-in Render Pipeline, Unity Input System (`activeInputHandler: 1`), TextMeshPro, Cinemachine `3.1.7`.
> **Date:** `2026-12-01`

---

## 1. Tổng Quan Hệ Thống

Hệ thống Menu hoàn chỉnh đã được thiết kế, xây dựng, tự động cấu hình trực tiếp trong Unity Editor và tích hợp đồng bộ với toàn bộ gameplay hiện có (`Vung1.unity`, `Vung2.unity`, `Dungeon.unity`) mà không viết lại hay làm hỏng bất kỳ hệ thống cốt lõi nào (Player Controller, 20-slot Inventory, 7-slot Hotbar, Farming, NPC/Dialogue, Trading, Blacksmith, 100-Floor Dungeon, Calendar/Weather).

5 hệ thống chính đã hoàn thiện:
1. **Main Menu (`Assets/Scenes/MainMenu.unity`)**: Scene khởi đầu tại Build Index `0` với phong cảnh nông trại pixel art động (nhà nông trại cửa sổ phát sáng, mây trôi, cây/hoa/lúa đung đưa, ao nước, chim/bướm bay, chu kỳ ngày–hoàng hôn–đêm có sao), logo khung gỗ có thể chỉnh sửa qua ScriptableObject `GameFlowConfig`, bộ nút Cozy Harvest UI (`Bắt Đầu`, `Tải Trò Chơi`, `Cài Đặt`, `Thoát Game`), nút chuyển nhanh ngôn ngữ `VI/EN`, hộp thoại xác nhận thoát và hiệu ứng chuyển cảnh unscaled time.
2. **Character Creation (`CharacterCreationUI.cs` + `FarmerSpriteComposer.cs` + `CharacterAppearanceApplier.cs`)**: Tạo nhân vật trực quan theo phong cách Stardew Valley dùng bộ tài nguyên thực tế `Assets/Titemap/Farmer/`. Xem trước 4 hướng (`Trước/Phải/Sau/Trái`), bật/tắt animation `Đi Bộ`/`Đứng Yên`, 4 tab tùy chỉnh (**Cơ Thể**, **Tóc & Mắt**, **Trang Phục**, **Mũ & Phụ Kiện**), nhập tên tiếng Việt có dấu (Tên Nhân Vật, Tên Nông Trại, Sở Thích) có kiểm tra hợp lệ, Randomize, Reset và đồng bộ trực tiếp lên Player gameplay ở đúng tỷ lệ `32 PPU` (giữ nguyên `BoxCollider2D`, `ToolPivot`, `PlayerFarm.controller` và HUD Portrait).
3. **Load Game & Multi-Slot Save/Load (`LoadGamePanelUI.cs` + `SaveGameManager.cs` + `DungeonSaveStore`)**: Giao diện Load Game nền bầu trời đêm gradient tím–xanh với 68 ngôi sao lấp lánh, khung gỗ vàng Cozy Harvest, hàng Save Slot màu giấy kem hiển thị nhân vật pixel art thực tế, tên nhân vật, ngày/mùa/năm, tên nông trại, tiền, thời gian chơi, nút cuộn lên/xuống, nút xóa có hộp thoại xác nhận và Empty State. Quản lý nhiều Save Slot độc lập tại `Application.persistentDataPath/Saves/slot_<unique_id>/` với ghi nguyên tử `.tmp` + `File.Replace` + checksum SHA-256 + `.bak` tự động khôi phục, đồng thời **nhập bản sao chỉ đọc không phá hủy** từ file `farm-dungeon-v1.json` cũ của người chơi.
4. **Settings Dùng Chung (`SettingsPanelUI.cs` + `SettingsManager.cs` + `GameAudioMixer.mixer`)**: Dùng chung giữa Main Menu và Pause Menu với 4 tab:
   - **Âm Thanh:** Master, Music, SFX, Ambient, UI (0–100%, chuyển đổi dB tuyến tính, 0% = -80 dB) + Mute All qua `Unity AudioMixer` thật.
   - **Màn Hình:** Fullscreen / Windowed / Borderless Fullscreen, danh sách Resolution & Refresh Rate thực tế của hệ thống, VSync, FPS Limit (`30/60/120/144/165/Unlimited`), ghi chú xung đột VSync/FPS và **hộp thoại xác nhận hoàn tác sau 15 giây** dùng unscaled time.
   - **Ngôn Ngữ:** Chuyển đổi tức thì **Tiếng Việt ↔ English** không cần khởi động lại game, hỗ trợ đầy đủ 134 ký tự tiếng Việt có dấu qua `Assets/Resources/GameFontVI.asset` (tạo từ `FarmPixel.ttf` + `LiberationSans SDF` fallback).
   - **Lối Chơi:** Các tùy chọn kết nối trực tiếp chức năng thật (Hiển thị Chú Thích Vật Phẩm, Hiển thị Bộ Đếm FPS, Tỷ Lệ Giao Diện Menu).
   - Lưu độc lập tại `Application.persistentDataPath/settings.json`.
5. **Pause Menu (`PauseMenuController.cs` + `UIStateManager.cs`)**: Mở/đóng bằng phím `ESC` với thứ tự ưu tiên tập trung (không xung đột Inventory, Calendar, Trading, Dialogue, Guide `G`, Dungeon HUD hay `F1`). Tạm dừng toàn bộ gameplay (`Time.timeScale = 0` + `DungeonPlayer.ControlBlocked`), gồm 5 nút: **Tiếp Tục**, **Lưu Trò Chơi** (có thông báo toast `ĐÃ LƯU TRÒ CHƠI` / `GAME SAVED`), **Tải Trò Chơi** (có cảnh báo tiến trình chưa lưu), **Cài Đặt**, và **Thoát** (5 tùy chọn: Lưu & Về Menu Chính, Về Menu Chính Không Lưu, Lưu & Thoát Game, Thoát Không Lưu, Hủy) kèm dọn dẹp sạch phiên gameplay khi về Menu Chính.

---

## 2. Danh Sách Scene, Prefab, Script & Asset Đã Tạo / Chỉnh Sửa

### Scenes
- **Tạo mới:** `Assets/Scenes/MainMenu.unity` (Build Settings Index `0`).
- **Giữ nguyên & bảo toàn:** `Assets/Vung1.unity` (Index `1`), `Assets/Vung2.unity` (Index `2`), `Assets/Scenes/Dungeon.unity` (Index `3`), `Assets/Scenes/Vung2.unity` (không xóa).

### Prefabs & ScriptableObjects & Assets Tạo Mới / Cập Nhật
- **Chỉnh sửa nhẹ:** `Assets/Prefabs/Player.prefab` — gắn thêm component `CharacterAppearanceApplier` (giữ nguyên toàn bộ 22 component gốc, `BoxCollider2D`, `Rigidbody2D`, `PlayerFarm.controller` và `Visual/ToolReach/ToolPivot`).
- **Tạo mới ScriptableObjects & Audio/Font Assets:**
  - `Assets/Resources/MenuSystem/GameFlowConfig.asset`
  - `Assets/Resources/MenuSystem/CharacterAppearanceDatabase.asset`
  - `Assets/Resources/MenuSystem/GameAudioMixer.mixer` (5 nhóm `Master`, `Music`, `SFX`, `Ambient`, `UI` + 5 exposed parameters)
  - `Assets/Resources/GameFontVI.asset` (Dynamic TMP Font từ `Assets/Resources/FarmPixel.ttf` + fallback `LiberationSans SDF`)
  - `Assets/Audio/UI/ui_hover.wav`, `ui_click.wav`, `ui_open.wav`, `ui_close.wav`, `ui_confirm.wav`, `ui_cancel.wav`, `ui_save.wav`, `ui_error.wav`
- **Cấu hình Import:** `Assets/Titemap/Farmer/*.png` bật `isReadable = true`, `FilterMode.Point`, `Uncompressed`; các icon/nút bổ sung trong `Assets/Titemap/Cozy-Harvest-UI/godot/` cấu hình `Sprite` + `Point` + 9-slice border.
- **ProjectSettings:** `ProjectSettings/EditorBuildSettings.asset` cập nhật `Assets/Scenes/MainMenu.unity` lên Index `0`.

### Runtime Scripts Tạo Mới (`Assets/Script/MenuSystem/`)
- `Core/GameFlowConfig.cs` — cấu hình tiêu đề game, scene paths, Cozy Harvest UI sprites, cursors, AudioMixer và UI SFX.
- `Core/UIStateManager.cs` — `[DefaultExecutionOrder(-3000)]` quản lý trạng thái modal trước frame, chuyển scene async có fade, và dọn dẹp phiên gameplay khi về MainMenu.
- `Core/UIAudioController.cs` — phát UI SFX qua nhóm `UI` của `GameAudioMixer` có chống spam hover.
- `Core/MenuThemeFactory.cs` — factory tạo widget Cozy Harvest UI 9-slice, `CozyButtonFeedback` (hover/click scale + cursor + SFX), `CozyPanelAnimator` (unscaled fade/scale).
- `Localization/LocalizationManager.cs` & `Localization/LocalizedText.cs` — quản lý bảng chuỗi `VI`/`EN`, định dạng ngày/mùa/tiền/thời gian chơi, cập nhật text tức thì.
- `Settings/SettingsData.cs` & `Settings/SettingsManager.cs` — lưu/tải `settings.json`, áp dụng `AudioMixer`, Display/Resolution/Refresh/VSync/FPS + snapshot hoàn tác, bộ đếm FPS overlay.
- `Character/CharacterAppearanceData.cs` — model lưu Stable ID & mã màu hex.
- `Character/CharacterAppearanceDatabase.cs` — danh mục 24 màu da, 32 kiểu tóc, 16 màu tóc, 12 màu mắt, 48 áo, 12 tông áo, 16 màu quần, 13 màu giày, 20 phụ kiện, 37 mũ từ `Assets/Titemap/Farmer/`.
- `Character/FarmerSpriteComposer.cs` — ghép pixel-art runtime 7 lớp (Body+Skin/Shoe/Eye → Pants → Shirt → Arms → Hair → Accessory → Hat) thành atlas 12 frame `24×36` ở `32 PPU` có LRU cache.
- `Character/CharacterAppearanceApplier.cs` — đồng bộ sprite 4 hướng Idle/Walk/Action lên `Visual/Body` trong `LateUpdate()` mà không phá vỡ `PlayerFarm.controller`.
- `SaveSystem/SaveSlotData.cs` — `SaveSlotMetadata`, `SaveSlotSummary`, `SaveGameManager` (quản lý đa slot, nhập không phá hủy legacy save, lưu vị trí/scene/ngoại hình/playtime).
- `UI/ConfirmationDialog.cs` — hộp thoại xác nhận dùng chung + thanh đếm ngược 15 giây unscaled time.
- `UI/LoadingScreenController.cs` — màn hình chuyển cảnh có fade + icon nông trại xoay + Save Toast notification.
- `UI/SettingsPanelUI.cs`, `UI/LoadGamePanelUI.cs`, `UI/CharacterCreationUI.cs`, `UI/MainMenuBackgroundAnimator.cs`, `UI/MainMenuController.cs`, `UI/PauseMenuController.cs`.

### Editor Automation & Verification Scripts Tạo Mới (`Assets/Editor/`)
- `Assets/Editor/CompleteMenuSystemBuilder.cs` — Menu `Tools/Farm Game/Setup Complete Menu System` (idempotent).
- `Assets/Editor/MenuSystemVerifier.cs` — Menu `Tools/Farm Game/Verify Complete Menu System` & `Tools/Farm Game/Build Windows Standalone Test`.
- `Assets/Editor/MenuSystemPlayModeCapture.cs` — Menu `Tools/Farm Game/Capture Live Menu Screenshots`.

### Existing Scripts Chỉnh Sửa Tối Thiểu (Tương Thích Ngược 100%)
- `Assets/Script/Dungeon/DungeonSaveData.cs` — thêm trường mở rộng multi-slot/ngoại hình/vị trí/playtime (giữ `version = 1`).
- `Assets/Script/Dungeon/DungeonPlayer.cs` — khóa điều khiển khi Pause/Loading, áp dụng ngoại hình Farmer, khôi phục scene/vị trí khi Load, gọi `SaveGameManager` khi `SaveNow()`.
- `Assets/Script/UI/GameText.cs` & `GameTextStyle.cs` — ưu tiên `GameFontVI` giữ dấu tiếng Việt và phản hồi sự kiện đổi ngôn ngữ `VI ↔ EN`.
- `Assets/Script/World/FarmGameTime.cs`, `FarmTimePresentation.cs`, `CalendarUI.cs` — tạm dừng/ẩn đồng hồ, ánh sáng ngày/đêm và lịch khi ở `MainMenu` hoặc đang Pause.
- `Assets/Script/HUD/PlayerHUDController.cs` & `HUDSlotTooltip.cs` — tự ẩn HUD ở `MainMenu`, tự rebind khi vào game, tôn trọng tùy chọn `Show Tooltips`, sửa lỗi giữ màu hover khi disable.
- `Assets/Script/Player/PlayerPersistence.cs`, `UI/UIManager.cs`, `Inventory/UI/FarmInventoryPresentation.cs`, `World/GameplayEnvironment.cs`, `World/Scenes/SceneSpawnManager.cs`, `World/Scenes/SceneTransition.cs` — bổ sung reset static an toàn khi quay về MainMenu / reload domain.

---

## 3. Kiến Trúc Chi Tiết

### 3.1. Kiến Trúc Character Creation & Đồng Bộ Gameplay
- **Nguồn asset:** `Assets/Titemap/Farmer/` (`farmer_base..png`, `farmer_girl_base..png` `384×672`; `hairstyles..png` `128×384`; `shirts..png` `128×224`; `hats..png` `240×240`; `accessories..png` `128×96`; `skinColors..png` `3×24`; `shoeColors..png` `4×13`).
- **Thứ tự ghép lớp (`FarmerSpriteComposer`):**
  1. `Body` (đổi bảng màu da 3 sắc độ từ `skinColors..png`, đổi màu giày 4 sắc độ ở vùng chân `y >= 24` từ `shoeColors..png`, đổi màu mắt ở vùng mặt `y ∈ [10..16]`).
  2. `Pants` (cột `18..20` của base sheet, nhân màu `pantsColorHex`).
  3. `Shirt` (ô `8×8` theo 4 hướng từ `shirts..png`, nhân màu `shirtTintHex`).
  4. `Arms` (cột `6..8` của base sheet, đổi màu da, vẽ đè lên tay áo).
  5. `Hair` (ô `16×32` từ `hairstyles..png`, nhân màu `hairColorHex`).
  6. `Accessory` (ô `16×16` từ `accessories..png`, ẩn khi quay lưng `Up`, râu/ria `0..5` tự động nhuộm theo màu tóc).
  7. `Hat` (ô `20×20` từ `hats..png` theo 4 hướng).
- **Đồng bộ tỷ lệ & Animation:** Atlas đầu ra dùng `24×36` px ở `32 PPU`, pivot `(0.5, 0.22)`. `CharacterAppearanceApplier` chạy ở `DefaultExecutionOrder(250)` trong `LateUpdate()` ngay sau `Animator`, cập nhật `Visual/Body.sprite` mà vẫn giữ trọn vẹn curve squash/stretch của `PlayerFarm.controller`, `ToolPivot`, Animation Event `ApplyFarmAction()`, `BoxCollider2D (0.38 × 0.48)`, `WorldDepthSorting` và HUD Portrait.

### 3.2. Kiến Trúc Save/Load & Cấu Trúc Dữ Liệu
```text
%USERPROFILE%/AppData/LocalLow/DefaultCompany/FarmGame/
├── farm-dungeon-v1.json          (file gốc cũ của người chơi — KHÔNG BAO GIỜ BỊ GHI ĐÈ/XÓA)
├── settings.json                 (cài đặt Audio/Display/Language/Gameplay độc lập)
└── Saves/
    ├── slot_legacy_default/      (bản sao chỉ đọc tự động từ farm-dungeon-v1.json)
    │   ├── metadata.json
    │   ├── save.json
    │   └── save.json.bak
    └── slot_<yyyyMMdd_HHmmss_xxxxxx>/
        ├── metadata.json         (tóm tắt nhẹ hiển thị nhanh ở Load Game UI)
        ├── save.json             (DungeonSaveData đầy đủ + SHA-256 checksum envelope)
        └── save.json.bak         (bản sao lưu hợp lệ trước đó)
```
- **Ghi an toàn:** Ghi `.tmp` → `Flush(true)` → `File.Replace(tmp, path, path + ".bak")`.
- **Phục hồi lỗi:** Khi `save.json` lỗi checksum/JSON, `DungeonSaveStore.Read()` tự động fallback sang `save.json.bak`.

### 3.3. Kiến Trúc Settings & Localization
- `SettingsManager` khởi chạy ở `[BeforeSceneLoad]`, nạp `settings.json`, gắn nhóm mixer cho các `AudioSource` trong scene, áp dụng độ phân giải/FPS/VSync và đồng bộ `LocalizationManager`.
- `LocalizationManager` nạp bảng ngôn ngữ `vi` / `en` mặc định kèm khả năng mở rộng qua JSON overlay tại `Resources/Localization/vi.json` và `Resources/Localization/en.json`.

---

## 4. Hướng Dẫn Mở Rộng

### Thêm Trang Phục / Mũ / Kiểu Tóc Mới
1. Mở `Assets/Resources/MenuSystem/CharacterAppearanceDatabase.asset` trong Inspector.
2. Nếu mở rộng spritesheet trong `Assets/Titemap/Farmer/`, đảm bảo ảnh bật `Read/Write Enabled`, `Filter Mode = Point`, `Compression = None`.
3. Thêm phần tử mới vào danh sách `hairstyles`, `shirts`, `hats` hoặc `accessories` với `id` cố định (ví dụ `hat_36`), `labelVi`, `labelEn`, và `sheetIndex` tương ứng. Không cần sửa code C#.

### Thêm Ngôn Ngữ Mới
1. Thêm giá trị mới vào enum `GameLanguage` trong `Assets/Script/MenuSystem/Localization/LocalizationManager.cs`.
2. Tạo file `Assets/Resources/Localization/<lang_code>.json` theo cấu trúc `{ "entries": [ { "key": "menu.start", "value": "..." } ] }` và nạp trong `EnsureInitialized()`.
3. Thêm nút chọn ngôn ngữ vào tab Language trong `Assets/Script/MenuSystem/UI/SettingsPanelUI.cs`.

---

## 5. Ảnh Chụp Thực Tế Từ Unity Play Mode

Tất cả ảnh dưới đây được chụp trực tiếp bằng `ScreenCapture.CaptureScreenshot` trong Unity Play Mode:
- Main Menu: `Docs/MenuSystem/Screenshots/01_MainMenu.png`
- Character Creation: `Docs/MenuSystem/Screenshots/02_CharacterCreation.png`
- Load Game: `Docs/MenuSystem/Screenshots/03_LoadGame.png`
- Settings: `Docs/MenuSystem/Screenshots/04_Settings.png`
- Pause Menu (In-Game `Vung1`): `Docs/MenuSystem/Screenshots/05_PauseMenu_Vung1.png`

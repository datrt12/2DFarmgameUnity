# Cấu trúc Script & Tài nguyên (Sau tái tổ chức)

Dự án đã được tái tổ chức thành hai nhóm rõ ràng nhằm phục vụ phát triển và trích dẫn cho khóa luận tốt nghiệp:

## 1. Script chính (`Assets/Script/Core/`) — 187 scripts

Các script thực thi gameplay chính được phân theo 20 thư mục chức năng:

| Thư mục | Chức năng |
| --- | --- |
| `Core/Animals/` | Hệ thống vật nuôi, chuồng trại, máng ăn, thu hoạch sản phẩm chăn nuôi. |
| `Core/Crafting/` | Hệ thống chế tạo, lò nung (`SmeltingFurnace`), bếp nấu (`CookingOven`) và UI chế tạo. |
| `Core/Dialogue/` | Dữ liệu hội thoại, luồng đối thoại phân nhánh và hộp thoại NPC. |
| `Core/Dungeon/` | Hệ thống hầm ngục 100 tầng, sinh tầng ngẫu nhiên, chiến đấu, quái vật, khai khoáng. |
| `Core/Economy/` | Quản lý tiền tệ (`PlayerCurrency`) và giao dịch kinh tế. |
| `Core/Equipment/` | Bộ công cụ nâng cấp 4 bậc, node tài nguyên và thao tác sử dụng công cụ. |
| `Core/Farmhouse/` | Nội thất nhà nông trại: Giường ngủ chuyển ngày, Rương chứa đồ, Bếp. |
| `Core/Farming/` | Toàn bộ vòng lặp canh tác: làm đất, gieo hạt, tưới nước, thời tiết, nhà kính, thu hoạch. |
| `Core/Fishing/` | Minigame câu cá theo nhịp điệu 4 làn (`Osu!mania`), phao câu, database 24 loài cá. |
| `Core/HUD/` | HUD chính phong cách Stardew Valley (thanh HP/Năng lượng, đồng hồ, ngày tháng, tiền, tooltip). |
| `Core/Inventory/` | Túi đồ 20 ô, thanh công cụ nhanh (Hotbar), kéo thả vật phẩm. |
| `Core/Items/` | ScriptableObject `ItemData`, phân loại vật phẩm, vật phẩm rơi/nhặt (`Collectable`, `DropItem`). |
| `Core/MenuSystem/` | Main Menu, Tạo nhân vật, Lưu/Tải game (3 slot), Cài đặt, Đa ngôn ngữ (VI/EN), Menu tạm dừng & Game Menu. |
| `Core/NPC/` | Điều khiển di chuyển và tương tác NPC trong bản đồ. |
| `Core/NPCShop/` | Cửa hàng Tổng hợp, Thợ rèn nâng cấp công cụ nhiều ngày và giao diện mua/bán. |
| `Core/Player/` | Di chuyển nhân vật 4 hướng, hành động nông trại (Animation Event), cầm vật phẩm, giữ trạng thái qua scene. |
| `Core/Skills/` | Hệ thống 5 kỹ năng, điểm kinh nghiệm, lên cấp và thông báo mở khóa. |
| `Core/Trading/` | Hệ thống trao đổi vật phẩm (`TradingService`, `NPCMerchant`). |
| `Core/UI/` | Quản lý UI dùng chung (`UIManager`, `GameText`, `GameTextStyle`). |
| `Core/World/` | Thời gian game, 4 mùa, ánh sáng ngày/đêm, lịch, cây rừng, động vật hoang dã, chuyển scene/camera và Thị trấn (`Vung2`). |

## 2. Script đã lọc / công cụ hỗ trợ (`Assets/Script/_Unused_And_Junk/`) — 91 scripts

| Thư mục | Số lượng | Lý do phân loại |
| --- | :---: | --- |
| `_Unused_And_Junk/Legacy_Unused/` | 3 | Script cũ/không còn dùng ở runtime (`Player.cs`, `MoneyUI.cs`, `OsuFileParser.cs`). |
| `_Unused_And_Junk/DevDebug_Tools/` | 5 | Công cụ test/debug nội bộ (`GameTestMenu*` phím F1, `DungeonDirectStart`, `TownDirectStart`). |
| `_Unused_And_Junk/ThirdParty_Samples/TMP_Examples/` | 34 | Bộ script ví dụ mẫu của gói `TextMesh Pro`. |
| `_Unused_And_Junk/ThirdParty_Samples/Bevelsmith/` | 6 | Script thư viện/builder đi kèm gói `Cozy-Harvest-UI` (`.asmdef` giữ nguyên). |
| `_Unused_And_Junk/Editor_Tools/Editor/` | 43 | Công cụ Unity Editor dùng để dựng scene/UI (`Builders/`, 29) và kiểm thử (`Verifiers/`, 14). |

## 3. Tài nguyên nghệ thuật (`Assets/Art/`)

- `Art/Characters/`: `Player/`, `NPC/`, `Animals/`, `Wildlife/`, `Monsters/`
- `Art/Environment/`: `Ground_And_Farm/`, `Trees_And_Nature/`, `Buildings_And_Town/`, `Dungeon/`, `Tilemaps/`
- `Art/Items_And_Equipment/`: `Tools/`, `Weapons/`, `Crafting/`, `Fishing/`
- `Art/UI/`: `MainMenu/`, `StardewHUD/`, `StardewMenu/`, `Clock/`, `Icons_And_Panels/`, `CozyHarvest_UI/`, `Legacy/`
- `Assets/_Archive_Unused_Assets/`: `Godot_Clock_Source/`, `Handoff_Notes/`

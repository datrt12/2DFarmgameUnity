// ============================================================================
// [CHỨC NĂNG]: Hệ thống Đa ngôn ngữ Việt – Anh
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Cung cấp từ điển LocalizationManager.Get() và phát sự kiện OnLanguageChanged khi đổi ngôn ngữ.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.MenuSystem
{
    public enum GameLanguage
    {
        Vietnamese = 0,
        English = 1
    }

    [Serializable]
    internal sealed class LocalizationEntry
    {
        public string key;
        public string value;
    }

    [Serializable]
    internal sealed class LocalizationTable
    {
        public List<LocalizationEntry> entries = new();
    }

    /// <summary>
    /// Centralized runtime localization service supporting English and Vietnamese
    /// with instant UI refresh and zero restart required.
    /// </summary>
    public static class LocalizationManager
    {
        private static GameLanguage currentLanguage = GameLanguage.Vietnamese;
        private static readonly Dictionary<string, string> ViTable = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> EnTable = new(StringComparer.Ordinal);
        private static bool initialized;

        public static GameLanguage CurrentLanguage
        {
            get
            {
                EnsureInitialized();
                return currentLanguage;
            }
        }

        public static string CurrentLanguageCode => CurrentLanguage == GameLanguage.English ? "en" : "vi";

        public static event Action<GameLanguage> OnLanguageChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnLanguageChanged = null;
            initialized = false;
            ViTable.Clear();
            EnTable.Clear();
            currentLanguage = GameLanguage.Vietnamese;
        }

        public static void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            BuildDefaultTables();
            LoadJsonOverlay("Localization/vi", ViTable);
            LoadJsonOverlay("Localization/en", EnTable);
        }

        public static void SetLanguage(GameLanguage language, bool notify = true)
        {
            EnsureInitialized();
            bool changed = currentLanguage != language;
            currentLanguage = language;
            if (changed && notify)
            {
                OnLanguageChanged?.Invoke(currentLanguage);
            }
        }

        public static void SetLanguageByCode(string code, bool notify = true)
        {
            SetLanguage(string.Equals(code, "en", StringComparison.OrdinalIgnoreCase)
                ? GameLanguage.English
                : GameLanguage.Vietnamese, notify);
        }

        public static string Get(string key)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(key)) return string.Empty;
            var active = currentLanguage == GameLanguage.English ? EnTable : ViTable;
            if (active.TryGetValue(key, out var value)) return value;
            var fallback = currentLanguage == GameLanguage.English ? ViTable : EnTable;
            if (fallback.TryGetValue(key, out var fb)) return fb;
            return key;
        }

        public static string Format(string key, params object[] args)
        {
            string pattern = Get(key);
            if (args == null || args.Length == 0) return pattern;
            try
            {
                return string.Format(pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        public static string FormatSeason(SeasonType season)
        {
            return season switch
            {
                SeasonType.Spring => Get("season.spring"),
                SeasonType.Summer => Get("season.summer"),
                SeasonType.Autumn => Get("season.autumn"),
                SeasonType.Winter => Get("season.winter"),
                _ => Get("season.spring")
            };
        }

        public static string FormatSaveDate(int day, SeasonType season, int year)
        {
            return Format("save.date_format", day, FormatSeason(season), year);
        }

        public static string FormatMoney(int amount)
        {
            return Format("save.money_format", amount);
        }

        public static string FormatPlayTime(double totalSeconds)
        {
            if (totalSeconds < 0) totalSeconds = 0;
            int totalMinutes = (int)(totalSeconds / 60.0);
            int hours = totalMinutes / 60;
            int minutes = totalMinutes % 60;
            return $"{hours:00}:{minutes:00}";
        }

        private static void LoadJsonOverlay(string resourcePath, Dictionary<string, string> target)
        {
            var asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null || string.IsNullOrEmpty(asset.text)) return;
            try
            {
                var table = JsonUtility.FromJson<LocalizationTable>(asset.text);
                if (table?.entries == null) return;
                foreach (var entry in table.entries)
                {
                    if (!string.IsNullOrEmpty(entry.key) && entry.value != null)
                        target[entry.key] = entry.value;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Localization] Failed to parse {resourcePath}: {e.Message}");
            }
        }

        private static void Add(string key, string vi, string en)
        {
            ViTable[key] = vi;
            EnTable[key] = en;
        }

        private static void BuildDefaultTables()
        {
            // Game & Main Menu
            Add("game.title", "NÔNG TRẠI VUI VẺ", "HARVEST VALLEY");
            Add("game.subtitle", "Nông Trại Pixel 2D", "2D Pixel Farming RPG");
            Add("menu.start", "Bắt Đầu", "Start");
            Add("menu.load", "Tải Trò Chơi", "Load Game");
            Add("menu.settings", "Cài Đặt", "Settings");
            Add("menu.exit", "Thoát Game", "Exit");
            Add("menu.no_saves_hint", "Chưa có dữ liệu đã lưu", "No saved games yet");
            Add("menu.exit_title", "Thoát Trò Chơi", "Exit Game");
            Add("menu.exit_message", "Bạn có chắc chắn muốn thoát khỏi trò chơi không?", "Are you sure you want to exit the game?");

            // Common Buttons & Dialogs
            Add("common.confirm", "Xác Nhận", "Confirm");
            Add("common.cancel", "Hủy", "Cancel");
            Add("common.back", "Quay Lại", "Back");
            Add("common.apply", "Áp Dụng", "Apply");
            Add("common.reset_default", "Khôi Phục Mặc Định", "Reset Default");
            Add("common.reset", "Đặt Lại", "Reset");
            Add("common.close", "Đóng", "Close");
            Add("common.yes", "Có", "Yes");
            Add("common.no", "Không", "No");
            Add("common.on", "Bật", "On");
            Add("common.off", "Tắt", "Off");
            Add("common.none", "Không Có", "None");
            Add("common.loading", "Đang tải...", "Loading...");
            Add("common.loading_farm", "Đang chuẩn bị nông trại...", "Preparing your farm...");
            Add("common.loading_tutorial", "Đang vào màn hướng dẫn...", "Loading tutorial...");
            Add("common.loading_menu", "Đang quay về sảnh chính...", "Returning to main menu...");
            Add("common.saved_toast", "ĐÃ LƯU TRÒ CHƠI", "GAME SAVED");
            Add("common.save_failed", "Lưu trò chơi thất bại!", "Failed to save game!");
            Add("common.error_title", "Thông Báo Lỗi", "Error");

            // Seasons
            Add("season.spring", "Mùa Xuân", "Spring");
            Add("season.summer", "Mùa Hạ", "Summer");
            Add("season.autumn", "Mùa Thu", "Autumn");
            Add("season.winter", "Mùa Đông", "Winter");

            // Character Creation
            Add("cc.title", "Tạo Nhân Vật", "Character Creation");
            Add("cc.player_name", "Tên Nhân Vật", "Player Name");
            Add("cc.player_name_placeholder", "Nhập tên nông dân...", "Enter farmer name...");
            Add("cc.farm_name", "Tên Nông Trại", "Farm Name");
            Add("cc.farm_name_placeholder", "Nhập tên nông trại...", "Enter farm name...");
            Add("cc.favorite_thing", "Sở Thích", "Favorite Thing");
            Add("cc.favorite_placeholder", "Ví dụ: Cà rốt, Mưa xuân...", "e.g. Carrots, Rain...");
            Add("cc.tab_body", "Cơ Thể", "Body");
            Add("cc.tab_hair", "Tóc & Mắt", "Hair & Eyes");
            Add("cc.tab_outfit", "Trang Phục", "Outfit");
            Add("cc.tab_gear", "Mũ & Phụ Kiện", "Hats & Gear");
            Add("cc.body_type", "Kiểu Cơ Thể", "Body Type");
            Add("cc.body_male", "Dáng Nam", "Masculine");
            Add("cc.body_female", "Dáng Nữ", "Feminine");
            Add("cc.skin_tone", "Màu Da", "Skin Tone");
            Add("cc.hair_style", "Kiểu Tóc", "Hairstyle");
            Add("cc.hair_color", "Màu Tóc", "Hair Color");
            Add("cc.eye_color", "Màu Mắt", "Eye Color");
            Add("cc.shirt_style", "Kiểu Áo", "Shirt Style");
            Add("cc.shirt_tint", "Tông Màu Áo", "Shirt Tint");
            Add("cc.pants_color", "Màu Quần", "Pants Color");
            Add("cc.shoe_color", "Màu Giày", "Shoe Color");
            Add("cc.hat_style", "Mũ", "Hat");
            Add("cc.accessory", "Phụ Kiện", "Accessory");
            Add("cc.rotate_left", "Xoay Trái", "Rotate Left");
            Add("cc.rotate_right", "Xoay Phải", "Rotate Right");
            Add("cc.anim_idle", "Đứng Yên", "Idle");
            Add("cc.anim_walk", "Đi Bộ", "Walk");
            Add("cc.randomize", "Ngẫu Nhiên", "Randomize");
            Add("cc.create_start", "Bắt Đầu Chơi", "Start Game");
            Add("cc.err_empty_player", "Vui lòng nhập tên nhân vật.", "Please enter a character name.");
            Add("cc.err_empty_farm", "Vui lòng nhập tên nông trại.", "Please enter a farm name.");
            Add("cc.err_create_failed", "Không thể tạo ô lưu mới. Hãy thử lại.", "Could not create a new save slot. Please try again.");
            Add("cc.dir_down", "Trước", "Front");
            Add("cc.dir_right", "Phải", "Right");
            Add("cc.dir_up", "Sau", "Back");
            Add("cc.dir_left", "Trái", "Left");

            // Load Game
            Add("load.title", "Tải Trò Chơi", "Load Game");
            Add("load.empty_title", "Chưa Có Nông Trại Nào", "No Saved Farms Found");
            Add("load.empty_desc", "Hãy bắt đầu một hành trình mới và tạo nhân vật nông dân của riêng bạn!", "Start a new journey and create your own farmer!");
            Add("load.new_game", "Tạo Mới", "New Game");
            Add("load.delete_title", "Xóa Dữ Liệu Lưu", "Delete Save");
            Add("load.delete_confirm", "Bạn có chắc chắn muốn xóa dữ liệu của nông trại này không?\n\nNhân vật: {0}\nNông trại: {1}", "Are you sure you want to delete this farm save?\n\nPlayer: {0}\nFarm: {1}");
            Add("load.delete_failed", "Không thể xóa ô lưu này: {0}", "Failed to delete save slot: {0}");
            Add("load.corrupt_error", "Dữ liệu lưu bị hỏng hoặc không tương thích.\nChi tiết: {0}", "Save data is corrupted or incompatible.\nDetails: {0}");
            Add("load.unsaved_title", "Tải Trò Chơi Khác", "Load Another Save");
            Add("load.unsaved_confirm", "Tiến trình chưa được lưu sẽ bị mất. Bạn có muốn tiếp tục tải trò chơi khác không?", "Unsaved progress will be lost. Do you want to load another save?");
            Add("load.legacy_farm", "Nông Trại Cũ", "Legacy Farm");
            Add("load.legacy_player", "Nông Dân", "Farmer");
            Add("load.floor_badge", "Hầm Mỏ Tầng {0}", "Mine Floor {0}");
            Add("save.date_format", "Ngày {0} — {1} — Năm {2}", "Day {0} of {1}, Year {2}");
            Add("save.money_format", "{0:N0} G", "{0:N0}g");
            Add("save.scene_vung1", "Nông Trại", "Farm");
            Add("save.scene_vung2", "Thị Trấn", "Town");
            Add("save.scene_dungeon", "Hầm Mỏ", "Mine");

            // Settings
            Add("settings.title", "Cài Đặt", "Settings");
            Add("settings.tab_audio", "Âm Thanh", "Audio");
            Add("settings.tab_display", "Màn Hình", "Display");
            Add("settings.tab_language", "Ngôn Ngữ", "Language");
            Add("settings.tab_gameplay", "Lối Chơi", "Gameplay");
            Add("settings.tab_controls", "Phím Tắt", "Controls");
            Add("settings.tab_general", "Cài Đặt Chung", "General");
            Add("settings.controls_fishing_header", "Minigame Câu Cá 4K (osu!mania)", "4K Fishing Minigame (osu!mania)");
            Add("settings.controls_ui_header", "Phím Tắt Giao Diện", "Menu Shortcuts");
            Add("settings.controls_lane_0", "Làn 1 (Trái ngoài)", "Lane 1 (Far Left)");
            Add("settings.controls_lane_1", "Làn 2 (Trái trong)", "Lane 2 (Inner Left)");
            Add("settings.controls_lane_2", "Làn 3 (Phải trong)", "Lane 3 (Inner Right)");
            Add("settings.controls_lane_3", "Làn 4 (Phải ngoài)", "Lane 4 (Far Right)");
            Add("settings.controls_skills", "Mở Bảng Kỹ Năng", "Open Skills Menu");
            Add("settings.controls_press_key", "Nhấn phím...", "Press key...");
            Add("settings.controls_hint", "Nhấp vào nút phím rồi nhấn phím mới để đổi (ESC để hủy). Nhớ bấm Áp Dụng để lưu.", "Click any key button and press a new key to rebind (ESC to cancel). Click Apply to save.");
            Add("settings.controls_reset_keys", "Mặc Định Phím", "Reset Keys");
            Add("settings.master_vol", "Âm Lượng Tổng", "Master Volume");
            Add("settings.music_vol", "Nhạc Nền", "Music Volume");
            Add("settings.sfx_vol", "Hiệu Ứng Âm Thanh", "SFX Volume");
            Add("settings.ambient_vol", "Âm Thanh Môi Trường", "Ambient Volume");
            Add("settings.ui_vol", "Âm Thanh Giao Diện", "UI Volume");
            Add("settings.mute_all", "Tắt Toàn Bộ Âm Thanh", "Mute All Audio");
            Add("settings.display_mode", "Chế Độ Hiển Thị", "Display Mode");
            Add("settings.mode_fullscreen", "Toàn Màn Hình", "Fullscreen");
            Add("settings.mode_windowed", "Cửa Sổ", "Windowed");
            Add("settings.mode_borderless", "Không Viền", "Borderless Fullscreen");
            Add("settings.resolution", "Độ Phân Giải", "Resolution");
            Add("settings.refresh_rate", "Tần Số Quét", "Refresh Rate");
            Add("settings.fps_limit", "Giới Hạn FPS", "FPS Limit");
            Add("settings.fps_unlimited", "Không Giới Hạn", "Unlimited");
            Add("settings.vsync", "Đồng Bộ Dọc (VSync)", "VSync");
            Add("settings.vsync_note", "* Giới hạn FPS bị bỏ qua khi đang bật VSync.", "* FPS Limit is overridden while VSync is On.");
            Add("settings.revert_title", "Giữ Thay Đổi Màn Hình?", "Keep Display Changes?");
            Add("settings.revert_message", "Bạn có muốn giữ cấu hình màn hình mới không?\nTự động hoàn tác sau {0} giây.", "Do you want to keep these display settings?\nReverting automatically in {0}s.");
            Add("settings.keep_changes", "Giữ Thay Đổi", "Keep Changes");
            Add("settings.revert_now", "Hoàn Tác", "Revert");
            Add("settings.language_label", "Chọn Ngôn Ngữ Hiển Thị", "Select Display Language");
            Add("settings.lang_vi", "Tiếng Việt", "Tiếng Việt");
            Add("settings.lang_en", "English", "English");
            Add("settings.lang_note", "Thay đổi có hiệu lực ngay lập tức, không cần khởi động lại game.", "Changes take effect immediately without restarting the game.");
            Add("settings.show_tooltips", "Hiển Thị Chú Thích Vật Phẩm", "Show Item Tooltips");
            Add("settings.show_fps", "Hiển Thị Chỉ Số FPS", "Show FPS Counter");
            Add("settings.ui_scale", "Tỷ Lệ Giao Diện Menu", "Menu UI Scale");

            // Pause Menu
            Add("pause.title", "TẠM DỪNG", "PAUSED");
            Add("pause.resume", "Tiếp Tục", "Resume");
            Add("pause.save", "Lưu Trò Chơi", "Save Game");
            Add("pause.load", "Tải Trò Chơi", "Load Game");
            Add("pause.settings", "Cài Đặt", "Settings");
            Add("pause.exit", "Thoát", "Exit");
            Add("pause.exit_title", "Tùy Chọn Thoát", "Exit Options");
            Add("pause.exit_desc", "Chọn cách rời khỏi phiên chơi hiện tại:", "Choose how to leave the current session:");
            Add("pause.save_to_menu", "Lưu Và Về Menu Chính", "Save & Return to Main Menu");
            Add("pause.menu_no_save", "Về Menu Chính Không Lưu", "Return to Main Menu Without Saving");
            Add("pause.save_and_quit", "Lưu Và Thoát Game", "Save & Quit Game");
            Add("pause.quit_no_save", "Thoát Game Không Lưu", "Quit Without Saving");
            Add("pause.dungeon_checkpoint_note", "Trạng thái tầng hầm mỏ hiện tại sẽ được lưu an toàn.", "Current mine floor progress will be safely saved.");

            // Unified Stardew Game Menu Tabs
            Add("tab.inventory", "Túi Đồ", "Inventory");
            Add("tab.skills", "Kỹ Năng", "Skills");
            Add("tab.social", "Quan Hệ", "Social");
            Add("tab.map", "Bản Đồ", "Map");
            Add("tab.crafting", "Chế Tạo", "Crafting");
            Add("tab.collections", "Bộ Sưu Tập", "Collections");
            Add("tab.settings", "Cài Đặt", "Settings");
            Add("tab.exit", "Thoát Game", "Exit");

            // Inventory Profile & Controls
            Add("inv.your_funds", "Số tiền hiện có: {0}", "Your Funds: {0}");
            Add("inv.farm_earnings", "Tổng thu nhập: {0}", "Farm Earnings: {0}");
            Add("inv.controls_hint", "Kéo thả: chuyển/đổi/gộp  •  Chuột phải: tách đôi  •  Q / Ctrl+Q: thả vật phẩm  •  Kéo vào thùng rác để bỏ", "Drag: Move/Swap/Merge  •  Right-Click: Split Stack  •  Q / Ctrl+Q: Drop  •  Drag to Trash to Discard");
            Add("inv.discard_title", "Vứt Bỏ Vật Phẩm?", "Discard Item?");
            Add("inv.discard_confirm", "Bạn có chắc muốn xóa {0} x{1} khỏi túi đồ không?", "Are you sure you want to discard {0} x{1}?");
            Add("inv.cannot_discard_tool", "Không thể xóa công cụ / vũ khí thiết yếu!", "Essential tools and weapons cannot be discarded!");
            Add("inv.trash_hint", "Thùng rác: thả vật phẩm vào đây để bỏ", "Trash Can: drop an item here to discard");
            Add("inv.sell_price", "Giá bán: {0:N0} G", "Sell Price: {0:N0}g");
            Add("inv.stack_info", "Số lượng: {0} / {1}", "Stack: {0} / {1}");
            Add("inv.hotbar_slot", "Phím tắt {0}", "Hotbar Key {0}");

            // Skills
            Add("skill.farming", "Nông Nghiệp", "Farming");
            Add("skill.mining", "Khai Mỏ", "Mining");
            Add("skill.fishing", "Câu Cá", "Fishing");
            Add("skill.combat", "Chiến Đấu", "Combat");
            Add("skill.foraging", "Hái Lượm", "Foraging");
            Add("skill.farming_desc", "Nhận EXP khi làm đất, tưới cây, gieo hạt và thu hoạch nông sản trưởng thành.", "Earn EXP by tilling soil, watering crops, planting seeds, and harvesting mature produce.");
            Add("skill.mining_desc", "Nhận EXP khi phá đá, khai thác quặng và khoáng sản hiếm trong hầm mỏ.", "Earn EXP by breaking rocks and mining ores & rare minerals in the mines.");
            Add("skill.fishing_desc", "Hệ thống Câu Cá đang được chuẩn bị. Kiến trúc kỹ năng, EXP và Buff đã sẵn sàng tích hợp.", "Fishing gameplay is in preparation. Skill EXP, levels, and specializations are ready to integrate.");
            Add("skill.combat_desc", "Nhận EXP khi tiêu diệt quái vật và quái tinh anh trong các tầng hầm mỏ.", "Earn EXP by defeating monsters and elite enemies across mine floors.");

            Add("skill.details_header", "Chi Tiết Kỹ Năng", "Skill Details");
            Add("skill.level_label", "Cấp {0} / 10", "Level {0} / 10");
            Add("skill.exp_label", "EXP: {0} / {1}", "EXP: {0} / {1}");
            Add("skill.exp_max", "ĐẠT CẤP TỐI ĐA", "MAX LEVEL");
            Add("skill.passive_farming", "Cơ hội thu hoạch thêm (x2/x3): +{0}% (tối đa 50%)", "Bonus Harvest Chance (x2/x3): +{0}% (max 50%)");
            Add("skill.passive_mining", "Cơ hội nhận thêm khoáng sản: +{0}% (tối đa 50%)", "Bonus Mineral Chance: +{0}% (max 50%)");
            Add("skill.passive_combat", "Cơ hội rơi thêm vật phẩm quái: +{0}% (tối đa 50%)", "Bonus Monster Loot Chance: +{0}% (max 50%)");
            Add("skill.passive_fishing", "Cơ hội câu cá hiếm (sẵn sàng): +{0}% (tối đa 50%)", "Rare Fish Bonus Chance (ready): +{0}% (max 50%)");
            Add("skill.next_milestone", "Mốc kế tiếp: Cấp {0} — {1}", "Next Milestone: Lv {0} — {1}");
            Add("skill.unlock_lv1", "Mở khóa kỹ năng", "Unlock Skill");
            Add("skill.unlock_spec", "Mở khóa chọn Nhánh Buff (Specialization)", "Unlock Specialization Choice");
            Add("skill.unlock_bonus", "Tăng tỷ lệ thưởng lên +{0}%", "Increase bonus trigger chance to +{0}%");
            Add("skill.spec_active", "Buff Đặc Biệt Đã Chọn", "Active Specializations");
            Add("skill.spec_none", "Chưa chọn (Mở khóa ở Cấp 5 & Cấp 10)", "None yet (Unlocks at Level 5 & Level 10)");
            Add("skill.choose_now", "CHỌN BUFF NGAY!", "CHOOSE SPECIALIZATION!");
            Add("skill.total_levels", "Tổng Cấp Kỹ Năng: {0} / 40", "Total Skill Levels: {0} / 40");
            Add("skill.level_up_title", "Cấp {0} {1}", "Level {0} {1}");
            Add("skill.choose_profession", "Chọn một nhánh Buff đặc biệt (vĩnh viễn):", "Choose a Specialization (permanent):");
            Add("skill.coming_soon_badge", "Sắp ra mắt", "Coming Soon");

            // Specializations
            Add("spec.green_thumb", "Green Thumb", "Green Thumb");
            Add("spec.green_thumb_desc", "Tăng 10% tốc độ phát triển cây trồng.", "Crops grow 10% faster.");
            Add("spec.bountiful_harvest", "Bountiful Harvest", "Bountiful Harvest");
            Add("spec.bountiful_harvest_desc", "Tăng thêm 10% xác suất thu hoạch thưởng (tối đa 50%).", "+10% bonus harvest chance (up to 50% cap).");
            Add("spec.master_cultivator", "Master Cultivator", "Master Cultivator");
            Add("spec.master_cultivator_desc", "Tăng thêm 15% tốc độ phát triển cây trồng.", "Crops grow an additional 15% faster.");
            Add("spec.golden_harvest", "Golden Harvest", "Golden Harvest");
            Add("spec.golden_harvest_desc", "Tăng thêm 15% xác suất thu hoạch thưởng (tối đa 50%).", "+15% bonus harvest chance (up to 50% cap).");

            Add("spec.excavator", "Excavator", "Excavator");
            Add("spec.excavator_desc", "Tăng 10% tốc độ đào khoáng sản bằng cuốc chim.", "+10% mining speed with pickaxes.");
            Add("spec.prospector", "Prospector", "Prospector");
            Add("spec.prospector_desc", "Tăng thêm 10% xác suất nhận thêm khoáng sản (tối đa 50%).", "+10% bonus mineral drop chance (up to 50% cap).");
            Add("spec.master_miner", "Master Miner", "Master Miner");
            Add("spec.master_miner_desc", "Tăng thêm 15% tốc độ đào khoáng sản.", "+15% additional mining speed.");
            Add("spec.geologist", "Geologist", "Geologist");
            Add("spec.geologist_desc", "Tăng thêm 15% xác suất nhận thêm khoáng sản (tối đa 50%).", "+15% bonus mineral drop chance (up to 50% cap).");

            Add("spec.warrior", "Warrior", "Warrior");
            Add("spec.warrior_desc", "Tăng 10% sát thương gây ra trong chiến đấu.", "+10% combat damage dealt.");
            Add("spec.hunter", "Hunter", "Hunter");
            Add("spec.hunter_desc", "Tăng thêm 10% xác suất rơi thêm vật phẩm từ quái (tối đa 50%).", "+10% monster drop bonus chance (up to 50% cap).");
            Add("spec.berserker", "Berserker", "Berserker");
            Add("spec.berserker_desc", "Tăng thêm 15% sát thương gây ra trong chiến đấu.", "+15% additional combat damage dealt.");
            Add("spec.treasure_hunter", "Treasure Hunter", "Treasure Hunter");
            Add("spec.treasure_hunter_desc", "Tăng thêm 15% xác suất rơi thêm vật phẩm từ quái (tối đa 50%).", "+15% monster drop bonus chance (up to 50% cap).");

            Add("spec.fisher", "Fisher", "Fisher");
            Add("spec.fisher_desc", "Tăng 10% tỷ lệ câu được cá hiếm (sẵn sàng cho hệ thống Câu Cá).", "+10% rare fish chance (ready for Fishing System).");
            Add("spec.angler", "Angler", "Angler");
            Add("spec.angler_desc", "Tăng 10% tốc độ câu cá (sẵn sàng cho hệ thống Câu Cá).", "+10% fishing speed (ready for Fishing System).");
            Add("spec.master_angler", "Master Angler", "Master Angler");
            Add("spec.master_angler_desc", "Tăng thêm 15% tỷ lệ câu được cá hiếm.", "+15% rare fish catch chance.");
            Add("spec.sea_legend", "Sea Legend", "Sea Legend");
            Add("spec.sea_legend_desc", "Tăng 15% giá bán cá thu hoạch.", "+15% fish sell value.");

            // Secondary Tabs (Social, Map, Crafting, Collections)
            Add("social.unavailable_title", "Hệ Thống Quan Hệ Nhân Vật", "Villager Relationships");
            Add("social.unavailable_desc", "Tính năng tình cảm và tặng quà NPC đang trong kế hoạch phát triển. Bạn vẫn có thể trò chuyện và giao dịch với thương nhân trong Thị Trấn.", "Villager friendship & gifting is planned for a future update. You can still talk and trade with town merchants.");
            Add("crafting.title", "Chế Tạo & Nâng Cấp Công Cụ", "Crafting & Tool Upgrades");
            Add("crafting.unavailable_desc", "Chế tạo trực tiếp trong túi đồ đang được phát triển. Hãy ghé Lò Rèn (Blacksmith) ở Thị Trấn để rèn và nâng cấp công cụ bằng quặng thu thập được.", "Hand-crafting in the menu is in development. Visit the Blacksmith in Town to forge and upgrade tools with mined ores.");
            Add("collections.title", "Bộ Sưu Tập & Thống Kê Nông Trại", "Collections & Farm Statistics");
            Add("collections.crops_harvested", "Nông sản đã thu hoạch: {0:N0}", "Crops Harvested: {0:N0}");
            Add("collections.rocks_mined", "Đá đã phá: {0:N0}", "Rocks Broken: {0:N0}");
            Add("collections.ores_mined", "Quặng đã khai thác: {0:N0}", "Ores Mined: {0:N0}");
            Add("collections.monsters_defeated", "Quái vật đã tiêu diệt: {0:N0}", "Monsters Defeated: {0:N0}");
            Add("collections.fish_caught", "Cá đã câu: {0:N0} (Sắp ra mắt)", "Fish Caught: {0:N0} (Coming Soon)");
            Add("collections.deepest_floor", "Tầng hầm mỏ sâu nhất: {0}", "Deepest Mine Floor: {0}");
            Add("map.current_location", "Vị trí hiện tại: {0}", "Current Location: {0}");

            // Player Farmhouse, Bed Sleep, Chest Storage & Dungeon Death Recovery
            Add("house.enter_prompt", "[E] Vào Nhà Nông Trại", "[E] Enter Farmhouse");
            Add("house.exit_prompt", "[E] Ra Ngoài Nông Trại", "[E] Exit to Farm");
            Add("house.bed_prompt", "[E] Đi Ngủ", "[E] Press E to Sleep");
            Add("house.chest_prompt", "[E] Mở Rương Đồ", "[E] Open Storage Chest");
            Add("house.kitchen_prompt", "[E] Bếp Nấu (Nấu ăn)", "[E] Kitchen (Cook Food)");
            Add("house.kitchen_coming_soon", "Hệ thống Nấu Ăn sẽ được mở rộng trong bản cập nhật tới!", "Cooking System is prepared and coming in a future update!");
            Add("house.chest_title", "Rương Lưu Trữ", "Storage Chest");
            Add("house.chest_hint", "Nhấn chuột trái: chuyển cả chồng  •  Chuột phải: chuyển 1 món  •  ESC: đóng", "Left-Click: Transfer Stack  •  Right-Click: Transfer 1  •  ESC: Close");
            Add("house.player_bag_label", "Túi Đồ Của Bạn", "Your Inventory");
            Add("house.chest_full", "Rương đã đầy!", "Storage chest is full!");
            Add("house.bag_full", "Túi đồ đã đầy!", "Inventory is full!");

            Add("sleep.confirm_title", "Đi Ngủ?", "Sleep until the next day?");
            Add("sleep.confirm_desc", "Nghỉ ngơi đến 06:00 sáng ngày hôm sau?\n\n• Hồi phục 100% Máu (HP) và 100% Thể lực\n• Cây trồng phát triển qua đêm và tự động lưu game", "Rest until 06:00 AM tomorrow?\n\n• Restores 100% HP and 100% Stamina\n• Advances crops overnight and saves progress");
            Add("sleep.btn_sleep", "Ngủ", "Sleep");
            Add("sleep.transition_title", "Đang nghỉ ngơi...", "Sleeping...");
            Add("sleep.transition_subtitle", "Một ngày mới yên bình đang đến với nông trại...", "A peaceful new morning is dawning on the farm...");
            Add("sleep.morning_recovery", "Đã hồi phục đầy đủ  •  HP: {0}/{1}  •  Thể lực: {2}/{3}", "Fully Restored  •  HP: {0}/{1}  •  Stamina: {2}/{3}");

            Add("death.defeated_title", "Bạn Đã Bị Hạ Gục!", "You have been defeated!");
            Add("death.defeated_subtitle", "Ai đó đã đưa bạn rời khỏi hầm mỏ và về nhà nghỉ ngơi...", "Someone carried you safely back to your Farmhouse...");
            Add("death.morning_recovery", "Hồi phục 50%  •  HP: {0}/{1}  •  Thể lực: {2}/{3}", "Recovered 50%  •  HP: {0}/{1}  •  Stamina: {2}/{3}");

            // Deep Mine / Dungeon Menu & HUD
            Add("dungeon.title", "HẦM MỎ SÂU", "THE DEEP MINE");
            Add("dungeon.subtitle", "100 Tầng  •  4 Cấp Độ", "100 Floors  •  4 Tiers");
            Add("dungeon.tab_overview", "Khám Phá", "Explore");
            Add("dungeon.tab_elevator", "Thang Máy", "Elevator");
            Add("dungeon.tab_guide", "Cẩm Nang Tầng", "Floor Guide");

            Add("dungeon.stat_progress_header", "TIẾN ĐỘ HẦM MỎ", "MINE PROGRESS");
            Add("dungeon.stat_deepest", "Sâu nhất: Tầng {0} / 100", "Deepest: Floor {0} / 100");
            Add("dungeon.stat_not_entered", "Chưa khám phá", "Not explored yet");
            Add("dungeon.stat_elevators", "Thang máy: {0} / 21", "Elevator: {0} / 21");
            Add("dungeon.stat_chests", "Kho báu đỏ: {0} / 4", "Red Chests: {0} / 4");
            Add("dungeon.gear_header", "HÀNH TRANG SẴN SÀNG", "READY GEAR");
            Add("dungeon.gear_sword_none", "Chưa có kiếm", "No sword");
            Add("dungeon.gear_pick_none", "Chưa có cúp", "No pickaxe");
            Add("dungeon.gear_ration", "Cà rốt ×{0}", "Carrots ×{0}");

            Add("dungeon.overview_banner_title", "Sẵn Sàng Xuống Hầm", "Ready to Descend");
            Add("dungeon.overview_next_info", "Điểm tiếp tục: Tầng {0}  •  Độ khó: {1}", "Resume Point: Floor {0}  •  Difficulty: {1}");
            Add("dungeon.overview_fresh_info", "Chinh phục 100 tầng hầm mỏ, khai thác quặng quý và săn 4 rương kho báu đỏ!", "Conquer 100 mine floors, mine rare ores, and claim 4 Red Sanctuary chests!");
            Add("dungeon.overview_floor_preview", "Quặng chính: {0}  •  Cúp tối thiểu: {1}", "Main Ore: {0}  •  Min Pickaxe: {1}");
            Add("dungeon.btn_continue", "TIẾP TỤC TẦNG {0}", "CONTINUE FLOOR {0}");
            Add("dungeon.btn_start_floor1", "BẮT ĐẦU TỪ TẦNG 1", "START FROM FLOOR 1");
            Add("dungeon.btn_open_elevator", "MỞ THANG MÁY ({0}/21 ĐIỂM DỪNG)", "OPEN ELEVATOR ({0}/21 STOPS)");

            Add("dungeon.controls_header", "ĐIỀU KHIỂN TRONG HẦM MỎ", "MINE CONTROLS");
            Add("dungeon.ctrl_attack", "Chuột trái / Space", "Left Click / Space");
            Add("dungeon.ctrl_attack_desc", "Chém quái & đập đá", "Attack & mine rocks");
            Add("dungeon.ctrl_interact", "Phím E", "Key E");
            Add("dungeon.ctrl_interact_desc", "Cầu thang, thang máy, rương", "Stairs, elevator, chests");
            Add("dungeon.ctrl_hotbar", "Phím 1 – 7", "Keys 1 – 7");
            Add("dungeon.ctrl_hotbar_desc", "Chọn vũ khí & công cụ", "Select weapons & tools");
            Add("dungeon.ctrl_eat", "Phím R", "Key R");
            Add("dungeon.ctrl_eat_desc", "Ăn cà rốt (+25 Máu, +45 TL)", "Eat carrot (+25 HP, +45 EP)");

            Add("dungeon.elevator_title", "THANG MÁY HẦM MỎ", "MINE ELEVATOR");
            Add("dungeon.elevator_subtitle", "Chọn tầng đã mở khóa để di chuyển nhanh (tự động mở mỗi 5 tầng)", "Choose any unlocked floor to fast-travel (unlocks every 5 floors)");
            Add("dungeon.elevator_current", "Đang ở Tầng {0}", "On Floor {0}");
            Add("dungeon.elevator_floor_btn", "Tầng {0}", "Floor {0}");
            Add("dungeon.elevator_legend_hint", "Tầng 25, 50, 75, 100 có Rương Kho Báu Đỏ", "Floors 25, 50, 75, 100 hold Red Treasure Chests");

            Add("dungeon.diff_easy", "Dễ", "Easy");
            Add("dungeon.diff_hard", "Khó", "Hard");
            Add("dungeon.diff_very_hard", "Rất Khó", "Very Hard");
            Add("dungeon.diff_nightmare", "Ác Mộng", "Nightmare");
            Add("dungeon.guide_subtitle", "4 vùng độ khó với quặng hiếm hơn, quái vật mạnh hơn và 4 rương kho báu đặc biệt", "4 difficulty zones with rarer ores, tougher foes, and 4 milestone treasure chests");
            Add("dungeon.guide_band_title", "Tầng {0} – {1}", "Floors {0} – {1}");
            Add("dungeon.guide_stats", "Quái: {0}–{1} Máu  •  {2}–{3} ST  •  Cúp tối thiểu: {4}", "Foes: {0}–{1} HP  •  {2}–{3} DMG  •  Min Pickaxe: {4}");
            Add("dungeon.guide_reward", "Rương Tầng {0}: {1:N0}–{2:N0} G + {3}", "Floor {0} Chest: {1:N0}–{2:N0}g + {3}");
            Add("dungeon.guide_claimed", "Đã mở", "Claimed");

            Add("dungeon.ladder_title", "THANG LÊN", "EXIT LADDER");
            Add("dungeon.ladder_subtitle", "Tầng {0} / 100  •  Độ khó: {1}", "Floor {0} / 100  •  Difficulty: {1}");
            Add("dungeon.ladder_desc", "Tiến độ tầng sâu nhất và các điểm dừng thang máy được tự động lưu an toàn khi bạn rời hầm mỏ.", "Your deepest floor and elevator stops are automatically saved when leaving the mine.");
            Add("dungeon.ladder_exit", "VỀ NÔNG TRẠI", "RETURN TO FARM");
            Add("dungeon.ladder_ascend", "LÊN TẦNG TRƯỚC (TẦNG {0})", "ASCEND TO FLOOR {0}");
            Add("dungeon.ladder_stay", "Ở LẠI KHÁM PHÁ", "STAY IN MINE");

            Add("dungeon.reward_title", "KHO BÁU HẦM MỎ!", "TREASURE FOUND!");
            Add("dungeon.reward_subtitle", "Phần thưởng từ Rương Kho Báu Đỏ đã được thêm vào túi đồ của bạn!", "Rewards from the Red Sanctuary Chest have been added to your inventory!");
            Add("dungeon.reward_btn_ok", "NHẬN & ĐÓNG", "COLLECT & CLOSE");

            Add("dungeon.death_title", "BẠN ĐÃ BẤT TỈNH", "YOU PASSED OUT");
            Add("dungeon.death_body", "Người dân đã đưa bạn về nông trại an toàn.\nTiến độ thang máy vẫn được giữ lại.", "Villagers carried you safely back to the farm.\nYour elevator progress has been preserved.");
            Add("dungeon.death_returning", "Đang đưa bạn về nơi an toàn...", "Returning to safety...");

            Add("dungeon.hud_floor", "TẦNG {0:00} / 100", "FLOOR {0:00} / 100");
            Add("dungeon.hud_sanctuary", "KHU KHO BÁU ĐỎ", "RED TREASURE SANCTUARY");
            Add("dungeon.hud_mine_name", "HẦM MỎ SÂU", "THE DEEP MINE");
            Add("dungeon.hud_weapon_stats", "{0} ST  •  {1:P0} CM", "{0} DMG  •  {1:P0} CRIT");

            Add("dungeon.hint_entrance", "[E] Mở Cửa Hầm Mỏ (100 Tầng)", "[E] Open Deep Mine (100 Floors)");
            Add("dungeon.hint_chest", "[E] Mở Rương Kho Báu", "[E] Open Treasure Chest");
            Add("dungeon.hint_downstairs", "[E] Xuống Tầng {0}", "[E] Descend to Floor {0}");
            Add("dungeon.hint_finish", "[E] Hoàn Thành Tầng 100 — Về Nông Trại", "[E] Finish Floor 100 — Return to Farm");
            Add("dungeon.hint_ladder", "[E] Thang Lên / Rời Hầm Mỏ", "[E] Ladder / Leave Mine");
            Add("dungeon.hint_elevator", "[E] Dùng Thang Máy", "[E] Use Elevator");
            Add("dungeon.hint_supplies", "[E] Nhận Tiếp Tế (3 Cà Rốt)", "[E] Claim Supplies (3 Carrots)");

            Add("dungeon.toast_bag_full", "Túi đồ đã đầy — hãy dọn 1 ô trống!", "Inventory full — please free a slot!");
            Add("dungeon.toast_chest_claimed", "Rương kho báu này đã được mở.", "This treasure chest has already been claimed.");
            Add("dungeon.toast_eat_carrot", "+25 Máu  •  +45 Thể Lực", "+25 HP  •  +45 Energy");
            Add("dungeon.footer_esc", "ESC hoặc [×] để đóng", "ESC or [×] to close");

            Add("dungeon.tier_wood", "Gỗ", "Wood");
            Add("dungeon.tier_copper", "Đồng", "Copper");
            Add("dungeon.tier_silver", "Bạc", "Silver");
            Add("dungeon.tier_gold", "Vàng", "Gold");
            Add("dungeon.tier_diamond", "Kim Cương", "Diamond");
            Add("dungeon.tier_crimson", "Hồng Ngọc", "Crimson");
        }
    }
}

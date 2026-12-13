using System;
using System.Collections.Generic;
using System.Linq;
using FarmDungeon;
using FarmGame.Animals;
using FarmGame.Crafting;
using FarmGame.Farmhouse;
using FarmGame.MenuSystem;
using FarmGame.NPCShop;
using FarmGame.Skills;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Persistent F1 Developer / QA Test Menu covering every gameplay system:
/// 1) Character, Currency, Vitals, Clock, Seasons, Weather & Day Cycle
/// 2) Full Item Catalog (Filter + Search), Clear Inventory & 6 One-Click Test Kits
/// 3) Farming, Greenhouse, Forest Trees, Animal Husbandry & Fishing
/// 4) Smelting Furnace (Craftables._9), Cooking Oven (Craftables._17), NPC Sigma & Blacksmith Upgrades
/// 5) Skills Progression (Farming, Mining, Fishing, Combat)
/// 6) World Teleports & Dungeon Floor/Enemy/Ore Controls
/// </summary>
[DefaultExecutionOrder(-2000)]
public sealed partial class GameTestMenu : MonoBehaviour
{
    public static GameTestMenu Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.open;
    // Hold the close frame so Escape, number keys and mouse clicks cannot reach gameplay.
    public static bool BlocksInput => IsOpen || Time.frameCount == blockedFrame;
    static int blockedFrame = -1;

    public enum ItemFilterKind { All = 0, Seeds = 1, Crops = 2, Minerals = 3, Food = 4, Fish = 5, Tools = 6 }

    bool open;
    float previousTimeScale = 1f;
    CursorLockMode previousCursorLock;
    bool previousCursorVisible;
    GameObject previousSelection;
    float refreshAt;

    ItemData selectedItem;
    ItemData[] catalog = Array.Empty<ItemData>();
    ItemFilterKind itemFilter = ItemFilterKind.All;

    EnemyDefinition[] enemyChoices = Array.Empty<EnemyDefinition>();
    EquipmentMiningBand[] oreChoices = Array.Empty<EquipmentMiningBand>();
    AnimalSpeciesId[] animalSpeciesChoices = Array.Empty<AnimalSpeciesId>();
    int enemyIndex, oreIndex, animalSpeciesIndex;
    bool elite;
    DungeonManager boundDungeon;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; blockedFrame = -1; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance == null) new GameObject("Game test menu [F1]").AddComponent<GameTestMenu>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        animalSpeciesChoices = (AnimalSpeciesId[])Enum.GetValues(typeof(AnimalSpeciesId));
    }

    void OnEnable() => SceneManager.sceneLoaded += SceneLoaded;
    void OnDisable() { SceneManager.sceneLoaded -= SceneLoaded; Close(); }
    void OnDestroy() { if (Instance == this) Instance = null; }
    void SceneLoaded(Scene scene, LoadSceneMode mode) { Close(); boundDungeon = null; }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f1Key.wasPressedThisFrame)
        {
            if (open) Close(); else Open();
        }
        else if (open && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Close();
            UIStateManager.ConsumeEscapeThisFrame();
        }
        if (!open) return;
        EnsureEventSystem();
        if (Time.unscaledTime >= refreshAt)
        {
            refreshAt = Time.unscaledTime + .2f;
            RefreshState();
        }
    }

    public void Open()
    {
        if (open || SceneTransition.IsTransitioning || DungeonEntrance.IsOpening ||
            DayAdvanceController.IsAdvancing ||
            (DungeonManager.Instance != null && DungeonManager.Instance.Transitioning)) return;
        if (root == null) BuildView();
        previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        EnsureEventSystem();
        EventSystem.current.SetSelectedGameObject(null);
        InventorySlotUI.CancelDrag();
        FindFirstObjectByType<InventoryUI>()?.SetOpen(false);
        FindFirstObjectByType<CalendarUI>()?.Close();
        PlayerHUDController.Instance?.Close();
        NPCShopUIController.Instance?.Close(quiet: true);
        CraftingStationUIController.Instance?.Close(quiet: true);
        DungeonPlayer.Instance?.Combat?.CancelAttack();
        DungeonPlayer.Instance?.Tools?.Cancel();
        DungeonPlayer.Instance?.GetComponent<PlayerFarmActions>()?.CancelAction();
        var body = DungeonPlayer.Instance?.GetComponent<Rigidbody2D>();
        if (body != null) body.linearVelocity = Vector2.zero;
        previousTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1f;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        open = true;
        root.SetActive(true);
        LoadCatalog();
        BindDungeon();
        RefreshState();
        SetStatus("Game đang tạm dừng. Chọn tab để thử nghiệm mọi hệ thống trong game.");
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        blockedFrame = Time.frameCount;
        Time.timeScale = previousTimeScale > 0.001f ? previousTimeScale : 1f;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        if (root != null) root.SetActive(false);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
    }

    void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var events = new GameObject("Test menu EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        DontDestroyOnLoad(events);
    }

    bool GetPlayer(out DungeonPlayer player)
    {
        player = DungeonPlayer.Instance;
        if (player != null && player.Ready && !player.Recovering) return true;
        SetStatus("Nhân vật chưa sẵn sàng. Hãy vào game (Vung1 / Dungeon) trước.", true);
        return false;
    }

    // =========================================================================
    // TAB 1: CURRENCY, VITALS, TIME, SEASONS, WEATHER & DAY CYCLE
    // =========================================================================

    public bool ChangeMoney(int amount, bool subtract)
    {
        if (!GetPlayer(out var player)) return false;
        if (amount <= 0) { SetStatus("Số tiền phải là số nguyên dương.", true); return false; }
        if (subtract && player.Currency.Money < amount)
        { SetStatus("Không đủ tiền để trừ số tiền này.", true); return false; }
        if (!subtract && (long)player.Currency.Money + amount > int.MaxValue)
        { SetStatus("Số tiền vượt giới hạn cho phép.", true); return false; }
        if (subtract) player.Currency.SpendMoney(amount); else player.Currency.AddMoney(amount);
        SetStatus($"Đã {(subtract ? "trừ" : "thêm")} {amount:N0} G. Số dư: {player.Currency.Money:N0} G.");
        RefreshState();
        return true;
    }

    public void SetVitalsPercent(float hpFraction, float energyFraction, string desc)
    {
        if (!GetPlayer(out var player) || player.Stats == null) return;
        int hp = Mathf.Clamp(Mathf.RoundToInt(player.Stats.maxHealth * hpFraction), 1, player.Stats.maxHealth);
        int en = Mathf.Clamp(Mathf.RoundToInt(player.Stats.maxEnergy * energyFraction), 0, player.Stats.maxEnergy);
        player.Stats.Restore(hp, en, player.Stats.maxHealth, player.Stats.maxEnergy);
        player.MarkDirty();
        SetStatus($"{desc}: HP {hp}/{player.Stats.maxHealth}  •  Thể lực {en}/{player.Stats.maxEnergy}.");
        RefreshState();
    }

    public bool AdvanceTime(int hours = 0, int days = 0, int months = 0)
    {
        if (!GetPlayer(out var player)) return false;
        var clock = FarmGameTime.Instance;
        if (clock == null) { SetStatus("Không tìm thấy đồng hồ game.", true); return false; }
        if (hours < 0 || days < 0 || months < 0 || hours + (long)days + months == 0) return false;
        DateTime current = new DateTime(clock.Date.year, clock.Date.month, clock.Date.day, clock.HourOfDay, clock.Minute, 0);
        DateTime target;
        try { target = current.AddMonths(months).AddDays(days).AddHours(hours); }
        catch (ArgumentOutOfRangeException) { SetStatus("Đã đến giới hạn ngày của game.", true); return false; }
        bool paused = clock.IsPaused;
        try
        {
            clock.Resume();
            clock.Advance((target - current).TotalMinutes * clock.RealSecondsPerGameMinute);
        }
        finally { if (paused) clock.Pause(); }
        player.MarkDirty();
        SetStatus($"Đã tua đến {clock.ClockText}, {clock.Date.day:00}/{clock.Date.month:00}/{clock.Date.year} ({SeasonVi(clock.Season)}).");
        RefreshState();
        return true;
    }

    public void JumpToSeason(SeasonType targetSeason)
    {
        if (!GetPlayer(out var player)) return;
        var clock = FarmGameTime.Instance;
        if (clock == null) { SetStatus("Không tìm thấy đồng hồ game.", true); return; }

        int targetMonth = targetSeason switch
        {
            SeasonType.Spring => 3,
            SeasonType.Summer => 6,
            SeasonType.Autumn => 9,
            SeasonType.Winter => 12,
            _ => 3
        };
        int curMonth = clock.Date.month;
        int monthsAhead = (targetMonth - curMonth + 12) % 12;
        if (monthsAhead == 0 && clock.Season == targetSeason)
        {
            SetStatus($"Hiện tại đã đang là mùa {SeasonVi(targetSeason)}.");
            return;
        }
        if (monthsAhead == 0) monthsAhead = 12;
        AdvanceTime(months: monthsAhead);
    }

    public void SetWeatherRain(bool rain)
    {
        if (!GetPlayer(out _)) return;
        var clock = FarmGameTime.Instance;
        var weather = clock != null ? clock.GetComponent<FarmWeather>() : null;
        if (weather == null) { SetStatus("Không tìm thấy hệ thống thời tiết (FarmWeather).", true); return; }
        if (rain && clock.Season == SeasonType.Winter)
        {
            SetStatus("Mùa Đông không có mưa (hãy chuyển mùa Xuân/Hè/Thu để test Mưa).", true);
            return;
        }
        weather.SetRain(rain);
        SetStatus(rain ? "Đã bật thời tiết MƯA (đất ngoài trời tự ướt)." : "Đã bật thời tiết NẮNG.");
        RefreshState();
    }

    public void TriggerSaveNow()
    {
        if (!GetPlayer(out var player)) return;
        bool ok = player.SaveNow(showToast: true);
        SetStatus(ok ? "Đã lưu toàn bộ dữ liệu game thành công!" : "Lưu game thất bại!", !ok);
    }

    public void TriggerDayAdvanceTest(DayAdvanceReason reason)
    {
        if (!GetPlayer(out _)) return;
        Close();
        DayAdvanceController.EnsureInstance().TriggerDayAdvance(reason);
    }

    // =========================================================================
    // TAB 2: ITEM CATALOG, FILTERS, CLEAR INVENTORY & ONE-CLICK TEST KITS
    // =========================================================================

    public bool GrantItem(ItemData item, int amount)
    {
        if (!GetPlayer(out var player)) return false;
        if (item == null || amount <= 0)
        { SetStatus("Chọn vật phẩm và nhập số lượng nguyên dương.", true); return false; }
        if (!player.Inventory.AddItem(item, amount))
        { SetStatus("Túi đồ không đủ chỗ cho toàn bộ số lượng này.", true); return false; }
        SetStatus($"Đã thêm {ItemName(item)} ×{amount:N0} vào túi đồ.");
        return true;
    }

    public void ClearNonToolItems()
    {
        if (!GetPlayer(out var player)) return;
        var items = player.Inventory.GetItems();
        int removedSlots = 0;
        for (int i = 0; i < items.Count; i++)
        {
            var s = items[i];
            if (s == null || s.item == null || s.quantity <= 0) continue;
            if (s.item.IsProtectedFromSale) continue;
            if (player.Inventory.RemoveItemFromSlot(i, s.quantity))
                removedSlots++;
        }
        player.MarkDirty();
        SetStatus($"Đã dọn {removedSlots} ô vật phẩm tiêu hao/tài nguyên (giữ lại công cụ & vũ khí).");
    }

    public void GrantKit(string kitName, params (string itemId, int qty)[] entries)
    {
        if (!GetPlayer(out var player)) return;
        int added = 0;
        int skipped = 0;
        foreach (var (id, qty) in entries)
        {
            var item = FindCatalogItem(id);
            if (item == null) { skipped++; continue; }
            if (player.Inventory.AddItem(item, qty)) added++;
            else skipped++;
        }
        player.MarkDirty();
        SetStatus(skipped == 0
            ? $"Đã nhận trọn bộ [{kitName}] ({added} loại vật phẩm)!"
            : $"Đã nhận {added} loại của [{kitName}] ({skipped} món không thêm được do đầy túi hoặc thiếu mã).",
            added == 0);
    }

    public void GrantSmeltingKit() => GrantKit("Bộ Test Lò Nung",
        ("overhaul_coal", 25),
        ("snowhex_copper_ore", 20),
        ("snowhex_silver_ore", 20),
        ("snowhex_gold_ore", 20),
        ("snowhex_diamond_ore", 15),
        ("snowhex_crimson_ore", 9),
        ("overhaul_quartz", 10),
        ("snowhex_wood", 30));

    public void GrantCookingKit() => GrantKit("Bộ Test Nấu Ăn",
        ("wheat", 10),
        ("carrot", 10),
        ("potato", 10),
        ("tomato", 10),
        ("pumpkin", 5),
        ("kale", 5),
        ("animal_egg_white", 10),
        ("animal_milk", 10),
        ("animal_truffle", 5),
        ("fish_salmon", 5),
        ("seafood_squid", 5),
        ("fish_carp", 5),
        ("fish_seaweed", 5));

    public void GrantCookedFoodKit() => GrantKit("Bộ Đồ Ăn Hầm Ngục & Bán Sigma",
        ("food_bread", 5),
        ("food_pancakes", 5),
        ("food_pumpkin_soup", 5),
        ("food_survival_burger", 5),
        ("food_super_meal", 5));

    public void GrantUpgradeKit()
    {
        if (!GetPlayer(out var player)) return;
        ChangeMoney(50000, false);
        GrantKit("Bộ Nâng Cấp Công Cụ (+50k G)",
            ("bar_copper", 10),
            ("bar_iron", 10),
            ("bar_gold", 10),
            ("bar_iridium", 10));
    }

    public void GrantFarmAndAnimalKit()
    {
        var season = FarmGameTime.Instance != null ? FarmGameTime.Instance.Season : SeasonType.Spring;
        string seasonalSeed = season switch
        {
            SeasonType.Spring => "parsnipseed",
            SeasonType.Summer => "blueberryseed",
            SeasonType.Autumn => "pumpkinseed",
            _ => "wheatseed"
        };
        GrantKit("Bộ Nông Trại & Chăn Nuôi",
            (seasonalSeed, 15),
            ("carrotseed", 10),
            ("animal_hay", 24),
            ("fertilizer_basic", 10));
    }

    public void GrantDungeonGearKit() => GrantKit("Bộ Chinh Phục Hầm Ngục",
        ("snowhex_crimson_sword", 1),
        ("snowhex_crimson_pickaxe", 1),
        ("food_survival_burger", 10),
        ("food_super_meal", 5));

    ItemData FindCatalogItem(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return null;
        for (int i = 0; i < catalog.Length; i++)
            if (catalog[i] != null && string.Equals(catalog[i].itemID, itemId, StringComparison.OrdinalIgnoreCase))
                return catalog[i];
        return DungeonPlayer.Instance?.content?.FindItem(itemId);
    }

    void LoadCatalog()
    {
        var map = new Dictionary<string, ItemData>(StringComparer.OrdinalIgnoreCase);
        var data = Resources.Load<GameTestCatalog>("GameTestCatalog");
        if (data != null && data.items != null)
        {
            foreach (var it in data.items)
                if (it != null && !string.IsNullOrEmpty(it.itemID)) map[it.itemID] = it;
        }
        var contentItems = DungeonPlayer.Instance?.content?.itemCatalog;
        if (contentItems != null)
        {
            foreach (var it in contentItems)
                if (it != null && !string.IsNullOrEmpty(it.itemID) && !map.ContainsKey(it.itemID)) map[it.itemID] = it;
        }
        catalog = map.Values.OrderBy(i => GameText.Format(ItemName(i)), StringComparer.OrdinalIgnoreCase).ToArray();
        if (selectedItem == null && catalog.Length > 0) selectedItem = catalog[0];
        FilterItems(searchInput != null ? searchInput.text : "");
    }

    bool MatchesItemFilter(ItemData item)
    {
        if (item == null) return false;
        if (itemFilter == ItemFilterKind.All) return true;
        var g = item.ResolveShopGroup();
        return itemFilter switch
        {
            ItemFilterKind.Seeds => g == ShopItemGroup.Seed || g == ShopItemGroup.Sapling,
            ItemFilterKind.Crops => g == ShopItemGroup.Crop || g == ShopItemGroup.Flower,
            ItemFilterKind.Minerals => g == ShopItemGroup.Ore || g == ShopItemGroup.Mineral || g == ShopItemGroup.MetalBar,
            ItemFilterKind.Food => g == ShopItemGroup.Food || item.IsEdible,
            ItemFilterKind.Fish => item.IsFishOrSeafood(),
            ItemFilterKind.Tools => g == ShopItemGroup.Tool || item.itemCategory == ItemCategory.Tool || item is WeaponData,
            _ => true
        };
    }

    // =========================================================================
    // TAB 3: FARMING, FOREST, ANIMAL HUSBANDRY & FISHING
    // =========================================================================

    public void WaterAllTilledSoil()
    {
        if (!GetPlayer(out var player)) return;
        var soil = FindFirstObjectByType<FarmSoilManager>();
        if (soil == null) { SetStatus("Không tìm thấy FarmSoilManager ở scene hiện tại.", true); return; }
        var tilled = soil.CaptureTilledCells();
        int count = 0;
        for (int i = 0; i < tilled.Count; i++)
        {
            if (!soil.IsWet(tilled[i]) && soil.TryWater(tilled[i])) count++;
        }
        player.MarkDirty();
        SetStatus($"Đã tưới ướt {count} ô đất đã cuốc (tổng {tilled.Count} ô).");
    }

    public void MatureAllCrops()
    {
        if (!GetPlayer(out var player)) return;
        var crops = FindFirstObjectByType<FarmCropManager>();
        if (crops == null) { SetStatus("Không tìm thấy FarmCropManager ở scene hiện tại.", true); return; }
        int count = 0;
        foreach (var kv in crops.PlantedCrops)
        {
            var plant = kv.Value;
            if (plant != null && !plant.IsMature)
            {
                plant.RestoreGrowth(plant.TotalRequired);
                count++;
            }
        }
        player.MarkDirty();
        SetStatus(count > 0 ? $"Đã làm chín ngay {count} cây trồng — sẵn sàng thu hoạch!" : "Không có cây đang lớn nào (hãy gieo hạt trước).");
    }

    public void RefillWateringCan()
    {
        if (!GetPlayer(out var player)) return;
        var can = player.GetComponent<WateringCanController>();
        if (can == null) { SetStatus("Không tìm thấy WateringCanController.", true); return; }
        can.Restore(can.Capacity, can.Capacity);
        player.MarkDirty();
        SetStatus($"Đã đổ đầy Bình tưới ({can.CurrentWater}/{can.Capacity}).");
    }

    public void RegrowAllForestTrees()
    {
        if (!GetPlayer(out var player)) return;
        var trees = FindObjectsByType<ForestTree>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (trees.Length == 0) { SetStatus("Không có cây rừng nào trong scene hiện tại.", true); return; }
        int regrown = 0;
        for (int i = 0; i < trees.Length; i++)
        {
            if (trees[i] != null && trees[i].Stage != ForestTreeStage.Mature)
            {
                trees[i].SetStageImmediate(ForestTreeStage.Mature);
                regrown++;
            }
        }
        player.MarkDirty();
        SetStatus($"Đã hồi phục {regrown}/{trees.Length} cây rừng về giai đoạn Trưởng thành.");
    }

    public void SpawnSelectedAnimal()
    {
        if (!GetPlayer(out _)) return;
        if (animalSpeciesChoices.Length == 0) return;
        var mgr = FarmAnimalManager.EnsureInstance();
        var sp = animalSpeciesChoices[animalSpeciesIndex];
        bool ok = mgr.SpawnAnimalForTesting(sp, out string msg);
        SetStatus(msg, !ok);
        RefreshState();
    }

    public void BoostAnimals(bool fillTrough, bool growAdults, bool readyProducts, bool maxFriendship, string desc)
    {
        if (!GetPlayer(out _)) return;
        var mgr = FarmAnimalManager.EnsureInstance();
        mgr.ApplyTestPastureBoost(fillTrough, growAdults, readyProducts, maxFriendship);
        SetStatus(desc);
        RefreshState();
    }

    public void AdvanceAnimalsOneDay()
    {
        if (!GetPlayer(out _)) return;
        var mgr = FarmAnimalManager.EnsureInstance();
        mgr.AdvanceDays(1, FarmAnimalManager.GetCurrentDaySerial() + 1);
        SetStatus("Đã mô phỏng 1 ngày chăn nuôi (tự ăn máng cỏ, tăng tuổi & tạo sản phẩm).");
        RefreshState();
    }

    public void GrantFishingTestPack() => GrantKit("Bộ Test Câu Cá & Hải Sản",
        ("fishing_rod_basic", 1),
        ("fish_sunfish", 3),
        ("fish_carp", 3),
        ("fish_salmon", 3),
        ("fish_seaweed", 5),
        ("seafood_squid", 3),
        ("seafood_lobster", 2),
        ("fish_legend", 1));

    // =========================================================================
    // TAB 4: SMELTING FURNACE, COOKING OVEN, NPC SIGMA & BLACKSMITH
    // =========================================================================

    public void OpenCraftingStationNow(CraftingStationKind kind)
    {
        if (!GetPlayer(out _)) return;
        Close();
        string id = kind == CraftingStationKind.SmeltingFurnace ? "smelting_furnace_outdoor" : "cooking_oven_outdoor";
        CraftingStationUIController.EnsureInstance().Open(id, kind, null);
    }

    public void CompleteAllSmeltingNow()
    {
        if (!GetPlayer(out _)) return;
        var mgr = CraftingStationManager.EnsureInstance();
        int completed = mgr.CompleteAllActiveJobsNow();
        SetStatus(completed > 0
            ? $"Đã hoàn tất ngay {completed} lò nung! Hãy đến lò hoặc mở Lò Nung để thu hoạch phôi."
            : "Hiện không có lò nung nào đang chạy.", completed == 0);
        RefreshState();
    }

    public void OpenNpcShopNow(bool blacksmith)
    {
        if (!GetPlayer(out _)) return;
        Close();
        var ui = NPCShopUIController.EnsureInstance();
        if (blacksmith)
            ui.OpenBlacksmith(ToolUpgradeConfig.Load(), ShopCatalogData.LoadBlacksmithMinerals(), null);
        else
            ui.OpenGeneralMerchant(ShopCatalogData.LoadGeneralMerchant(), null);
    }

    public void CompleteBlacksmithUpgradeNow()
    {
        if (!GetPlayer(out _)) return;
        var mgr = ToolUpgradeManager.EnsureInstance();
        if (mgr.ForceCompleteActiveJobForTesting())
            SetStatus($"Đã hoàn tất ngay đơn rèn {mgr.ActiveJob?.toolDisplayName}! Mở NPC Thợ Rèn để nhận.");
        else
            SetStatus("Hiện không có công cụ nào đang chờ nâng cấp ở Thợ rèn.", true);
        RefreshState();
    }

    public void UpgradeTrashCanNow()
    {
        if (!GetPlayer(out _)) return;
        var mgr = ToolUpgradeManager.EnsureInstance();
        var tier = mgr.UpgradeTrashCanOneTierForTesting();
        SetStatus($"Thùng rác hiện tại: {ToolUpgradeConfig.GetTierVietnameseName(tier)} (hoàn {mgr.TrashCanRefundFraction:P0} giá bán).");
        RefreshState();
    }

    // =========================================================================
    // TAB 5: SKILLS PROGRESSION
    // =========================================================================

    public void AddSkillExp(SkillType skill, int amount)
    {
        if (!GetPlayer(out _)) return;
        var mgr = SkillManager.EnsureInstance();
        mgr.AddExp(skill, amount);
        var snap = mgr.GetSnapshot(skill);
        SetStatus($"{SkillVi(skill)}: +{amount} EXP → Lv.{snap.level} ({snap.currentExp}/{snap.requiredExp}).");
        RefreshState();
    }

    public void LevelUpSkillOnce(SkillType skill)
    {
        if (!GetPlayer(out _)) return;
        var mgr = SkillManager.EnsureInstance();
        var snap = mgr.GetSnapshot(skill);
        if (snap.level >= SkillSystemConfig.MaxLevel)
        {
            SetStatus($"{SkillVi(skill)} đã đạt cấp tối đa (Lv.{SkillSystemConfig.MaxLevel}).");
            return;
        }
        int needed = Mathf.Max(1, snap.requiredExp - snap.currentExp);
        mgr.AddExp(skill, needed);
        snap = mgr.GetSnapshot(skill);
        SetStatus($"{SkillVi(skill)} đã tăng lên Lv.{snap.level}!");
        RefreshState();
    }

    public void MaxSkill(SkillType skill)
    {
        if (!GetPlayer(out _)) return;
        var mgr = SkillManager.EnsureInstance();
        int safety = 0;
        while (mgr.GetLevel(skill) < SkillSystemConfig.MaxLevel && safety++ < 20)
        {
            var snap = mgr.GetSnapshot(skill);
            mgr.AddExp(skill, Mathf.Max(100, snap.requiredExp - snap.currentExp));
        }
        SetStatus($"{SkillVi(skill)} đã đạt tối đa Lv.{mgr.GetLevel(skill)}! Đóng F1 để chọn Chuyên môn (Lv5/Lv10).");
        RefreshState();
    }

    public void MaxAllSkills()
    {
        if (!GetPlayer(out _)) return;
        foreach (SkillType s in Enum.GetValues(typeof(SkillType)))
            MaxSkill(s);
        SetStatus("Đã nâng tất cả 4 Kỹ năng lên Lv.10! Đóng F1 để mở bảng chọn Chuyên môn.");
        RefreshState();
    }

    public void ResetAllSkills()
    {
        if (!GetPlayer(out var player)) return;
        SkillManager.EnsureInstance().ResetAllToZero(notify: true);
        player.MarkDirty();
        SetStatus("Đã đặt lại toàn bộ 4 Kỹ năng về Lv.0.");
        RefreshState();
    }

    public void OpenSkillsMenuTab()
    {
        if (!GetPlayer(out _)) return;
        Close();
        GameMenuController.EnsureInstance().Open(GameMenuTab.Skills);
    }

    // =========================================================================
    // TAB 6: TELEPORTS & DUNGEON CONTROLS
    // =========================================================================

    public void TeleportInVung1(Vector3 targetPos, string label, bool insideFarmhouse = false, bool insideGreenhouse = false)
    {
        if (!GetPlayer(out var player)) return;
        if (!string.Equals(SceneManager.GetActiveScene().path, "Assets/Vung1.unity", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("Bạn cần ở scene Nông Trại (Vung1) để dịch chuyển vị trí này — bấm 'Về Nông Trại' trước.", true);
            return;
        }

        Close();

        var house = FarmhouseController.Instance;
        var gh = GreenhouseController.Instance;

        if (insideFarmhouse && house != null)
        {
            if (gh != null && gh.IsPlayerInside) gh.TeleportOutsideImmediate(player.transform);
            house.PlacePlayerAtBedroomWakeSpawn(player.transform);
            player.HUD?.Toast($"Đã dịch chuyển: {label}");
            return;
        }
        if (insideGreenhouse && gh != null)
        {
            if (house != null && house.IsPlayerInside) house.ExitHouse();
            gh.TeleportInsideImmediate(player.transform);
            player.HUD?.Toast($"Đã dịch chuyển: {label}");
            return;
        }

        // Outdoor warp inside Vung1
        if (gh != null && gh.IsPlayerInside) gh.TeleportOutsideImmediate(player.transform);
        if (house != null && house.IsPlayerInside)
        {
            house.ExitHouse();
            player.HUD?.Toast("Đang bước ra khỏi nhà — sau đó có thể dịch chuyển tiếp.");
            return;
        }

        Vector3 delta = targetPos - player.transform.position;
        player.transform.position = targetPos;
        var rb = player.GetComponent<Rigidbody2D>();
        if (rb != null) { rb.position = targetPos; rb.linearVelocity = Vector2.zero; }
        Physics2D.SyncTransforms();
        foreach (var cam in FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
        {
            if (cam == null) continue;
            cam.Follow = player.transform;
            cam.OnTargetObjectWarped(player.transform, delta);
            cam.PreviousStateIsValid = false;
        }
        player.HUD?.Toast($"Đã dịch chuyển đến: {label}");
    }

    public void TravelToScene(string scenePath, string spawnId, string label)
    {
        if (!GetPlayer(out var player)) return;
        if (!Application.CanStreamedLevelBeLoaded(scenePath))
        {
            SetStatus($"Scene '{scenePath}' chưa có trong Build Settings.", true);
            return;
        }
        Close();
        if (scenePath == DungeonEntrance.ScenePath)
        {
            player.Data.currentFloor = Mathf.Max(1, player.Data.currentFloor);
            player.SaveNow();
        }
        SceneTransition.Request(scenePath, spawnId, player.GetComponent<PlayerMovement>());
        player.HUD?.Toast($"Đang chuyển đến {label}...");
    }

    void BindDungeon()
    {
        boundDungeon = DungeonManager.Instance;
        var content = DungeonPlayer.Instance?.content;
        enemyChoices = content?.enemies?.Where(e => e != null && e.frames != null && e.frames.Length > 0).ToArray() ?? Array.Empty<EnemyDefinition>();
        oreChoices = content?.equipment?.miningBands?.Where(b => b != null && b.ore != null)
            .GroupBy(b => b.ore).Select(g => g.First()).ToArray() ?? Array.Empty<EquipmentMiningBand>();
        enemyIndex = Mathf.Clamp(enemyIndex, 0, Mathf.Max(0, enemyChoices.Length - 1));
        oreIndex = Mathf.Clamp(oreIndex, 0, Mathf.Max(0, oreChoices.Length - 1));
        RefreshChoices();
    }

    void SpawnEnemies()
    {
        if (!ReadPositive(enemyCount, out int count, 50) || enemyChoices.Length == 0) return;
        var dungeon = DungeonManager.Instance;
        int spawned = dungeon != null ? dungeon.SpawnTestEnemies(enemyChoices[enemyIndex], count, elite) : 0;
        SetStatus(spawned > 0 ? $"Đã tạo {spawned}/{count} quái gần nhân vật. Đóng menu để bắt đầu đánh." : "Không thể tạo quái: kiểm tra dungeon hoặc chỗ trống.", spawned == 0);
    }

    void SpawnOres()
    {
        if (!ReadPositive(oreCount, out int count, 50) || oreChoices.Length == 0) return;
        var dungeon = DungeonManager.Instance;
        int spawned = dungeon != null ? dungeon.SpawnTestOres(oreChoices[oreIndex], count) : 0;
        SetStatus(spawned > 0 ? $"Đã tạo {spawned}/{count} mỏ {ItemName(oreChoices[oreIndex].ore)} gần nhân vật." : "Không có ô trống phù hợp để tạo quặng.", spawned == 0);
    }

    void Travel(int relative)
    {
        var dungeon = DungeonManager.Instance;
        if (dungeon == null || dungeon.Data == null) return;
        int floor;
        if (relative == 0) { if (!ReadPositive(floorInput, out floor, 100)) return; }
        else floor = dungeon.Data.floor + relative;
        if (!dungeon.TravelForTesting(floor)) { SetStatus("Chỉ có thể đến tầng 1–100 khi nhân vật còn sống và không chuyển tầng.", true); return; }
        floorInput.text = floor.ToString();
        SetStatus($"Đang chuyển đến tầng {floor}...");
        Close();
    }

    void UnlockAllDungeonElevators()
    {
        if (!GetPlayer(out var player) || player.Data == null) return;
        for (int f = 5; f <= 100; f += 5)
            player.Data.Reach(f);
        player.Data.currentFloor = DungeonManager.Instance != null && DungeonManager.Instance.Data != null
            ? DungeonManager.Instance.Data.floor
            : 1;
        player.MarkDirty();
        SetStatus("Đã mở khóa toàn bộ Thang máy Hầm Ngục (tầng 5 → 100)!");
    }

    void KillAllFloorEnemies()
    {
        var dungeon = DungeonManager.Instance;
        if (dungeon == null || dungeon.Data == null)
        {
            SetStatus("Chỉ dùng được khi đang ở trong Hầm Ngục.", true);
            return;
        }
        int killed = 0;
        var list = dungeon.Enemies;
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i];
            if (e != null && e.gameObject.activeSelf && e.State != EnemyState.Death)
            {
                e.ReceiveHit(new DamageHit(999999, true, Vector2.zero, e.transform.position, unchecked(777000 + i + Time.frameCount)));
                killed++;
            }
        }
        SetStatus(killed > 0 ? $"Đã tiêu diệt {killed} quái trên tầng hiện tại!" : "Không còn quái sống nào trên tầng này.");
    }

    // =========================================================================
    // LIVE REFRESH & HELPERS
    // =========================================================================

    void RefreshState()
    {
        var player = DungeonPlayer.Instance;
        var clock = FarmGameTime.Instance;
        var weather = clock != null ? clock.GetComponent<FarmWeather>() : null;
        string weatherStr = weather != null ? (weather.IsRaining ? "Mưa" : "Nắng") : "—";

        summary.text =
            $"{SceneManager.GetActiveScene().name}   |   " +
            $"{(player != null && player.Ready ? $"{player.Currency.Money:N0} G   |   HP {player.Stats.Health}/{player.Stats.maxHealth}   |   EN {player.Stats.Energy}/{player.Stats.maxEnergy}" : "Đang tải...")}   |   " +
            $"{(clock != null ? $"{clock.ClockText} {clock.Date.day:00}/{clock.Date.month:00}/{clock.Date.year} ({SeasonVi(clock.Season)} · {weatherStr})" : "Chưa có đồng hồ")}";

        if (balanceLabel != null)
            balanceLabel.text = player != null && player.Ready
                ? $"SỐ DƯ: {player.Currency.Money:N0} G    •    HP: {player.Stats.Health}/{player.Stats.maxHealth}    •    THỂ LỰC: {player.Stats.Energy}/{player.Stats.maxEnergy}"
                : "Đang tải nhân vật...";

        if (dateLabel != null)
            dateLabel.text = clock != null
                ? $"{clock.ClockText}  •  {clock.Date.day:00}/{clock.Date.month:00}/{clock.Date.year}  •  Mùa {SeasonVi(clock.Season)}  •  {weatherStr}"
                : "Chưa có đồng hồ";

        if (farmStatusLabel != null)
        {
            var crops = FindFirstObjectByType<FarmCropManager>();
            var soil = FindFirstObjectByType<FarmSoilManager>();
            int cropCount = 0;
            if (crops != null) foreach (var _ in crops.PlantedCrops) cropCount++;
            int tilledCount = soil != null ? soil.CaptureTilledCells().Count : 0;
            var can = player != null ? player.GetComponent<WateringCanController>() : null;
            string canStr = can != null ? $"{can.CurrentWater}/{can.Capacity}" : "—";
            farmStatusLabel.text = $"Đất cuốc: {tilledCount}  •  Cây trồng: {cropCount}  •  Bình tưới: {canStr}";
        }

        if (animalStatusLabel != null)
        {
            var am = FarmAnimalManager.Instance;
            int count = am != null ? am.AnimalCount : 0;
            int cap = am != null ? am.MaxCapacity : 12;
            int hay = am != null && am.State != null ? am.State.troughHayCount : 0;
            int hungry = am != null ? am.HungryCount : 0;
            animalStatusLabel.text = $"Vật nuôi: {count}/{cap}  •  Đang đói: {hungry}  •  Máng cỏ: {hay}/{FarmFeedTrough.MaxTroughHay}";
        }

        if (craftStatusLabel != null)
        {
            var cm = CraftingStationManager.Instance;
            int activeSmelt = cm != null ? cm.ActiveJobCount : 0;
            var um = ToolUpgradeManager.Instance;
            string upgStr = um != null && um.HasActiveJob
                ? (um.HasCompletedJobReady ? $"ĐÃ XONG: {um.ActiveJob.toolDisplayName}" : $"Đang rèn: {um.ActiveJob.toolDisplayName}")
                : "Không có đơn rèn";
            string trashStr = um != null ? ToolUpgradeConfig.GetTierVietnameseName(um.TrashCanTier) : "Cơ bản";
            craftStatusLabel.text = $"Lò nung đang chạy: {activeSmelt}  •  Thợ rèn: {upgStr}  •  Thùng rác: {trashStr}";
        }

        RefreshSkillsStatus();

        var dungeon = DungeonManager.Instance;
        if (boundDungeon != dungeon) BindDungeon();
        bool available = dungeon != null && dungeon.Data != null && !dungeon.Transitioning &&
                         player != null && player.Ready && !player.Stats.Dead && !player.Recovering;
        if (dungeonControls != null)
        {
            dungeonControls.interactable = available;
            dungeonControls.alpha = available ? 1f : .42f;
        }
        if (dungeonLabel != null)
            dungeonLabel.text = available
                ? $"HẦM MỎ  •  TẦNG {dungeon.Data.floor} / 100  (Sâu nhất: {player.Data.deepest})"
                : "Đang ở ngoài Dungeon — bấm 'Vào Hầm Ngục' bên trên để dùng điều khiển tầng/quái/quặng.";
    }

    void RefreshSkillsStatus()
    {
        if (skillLabels == null || skillLabels.Length == 0) return;
        var mgr = SkillManager.Instance;
        SkillType[] types = { SkillType.Farming, SkillType.Mining, SkillType.Fishing, SkillType.Combat };
        for (int i = 0; i < types.Length && i < skillLabels.Length; i++)
        {
            if (skillLabels[i] == null) continue;
            if (mgr == null) { skillLabels[i].text = $"{SkillVi(types[i])}: Lv.0"; continue; }
            var snap = mgr.GetSnapshot(types[i]);
            string spec = snap.pendingLevel5Choice || snap.pendingLevel10Choice ? " [★ Chờ chọn Chuyên môn]" : "";
            skillLabels[i].text = $"{SkillVi(types[i])}:  Lv.{snap.level}  ({snap.currentExp}/{snap.requiredExp} EXP){spec}";
        }
    }

    void RefreshChoices()
    {
        if (enemyLabel != null) enemyLabel.text = enemyChoices.Length > 0 ? enemyChoices[enemyIndex].name : "Chưa có quái";
        if (oreLabel != null) oreLabel.text = oreChoices.Length > 0 ? ItemName(oreChoices[oreIndex].ore) : "Chưa có khoáng sản";
        if (eliteLabel != null) eliteLabel.text = elite ? "Tinh anh: BẬT" : "Tinh anh: TẮT";
        if (animalSpeciesLabel != null && animalSpeciesChoices.Length > 0)
        {
            var sp = animalSpeciesChoices[animalSpeciesIndex];
            var db = FarmAnimalManager.Instance?.Database ?? AnimalDatabase.LoadDefault();
            var cfg = db != null ? db.GetSpecies(sp) : null;
            animalSpeciesLabel.text = cfg != null ? cfg.displayName : sp.ToString();
        }
    }

    bool ReadPositive(TMP_InputField input, out int value, int maximum = int.MaxValue)
    {
        if (input != null && int.TryParse(input.text, out value) && value > 0 && value <= maximum) return true;
        value = 0;
        SetStatus($"Nhập số nguyên từ 1 đến {maximum:N0}.", true);
        return false;
    }

    void SetStatus(string text, bool error = false)
    {
        if (status == null) return;
        status.text = text;
        status.color = error ? new Color(1f, .55f, .4f) : cyanColor;
    }

    static string ItemName(ItemData item) => string.IsNullOrWhiteSpace(item.itemName) ? item.name : item.itemName;

    static string SeasonVi(SeasonType s) => s switch
    {
        SeasonType.Spring => "Xuân",
        SeasonType.Summer => "Hè",
        SeasonType.Autumn => "Thu",
        SeasonType.Winter => "Đông",
        _ => s.ToString()
    };

    static string SkillVi(SkillType s) => s switch
    {
        SkillType.Farming => "Trồng trọt",
        SkillType.Mining => "Đào mỏ",
        SkillType.Fishing => "Câu cá",
        SkillType.Combat => "Chiến đấu",
        _ => s.ToString()
    };
}

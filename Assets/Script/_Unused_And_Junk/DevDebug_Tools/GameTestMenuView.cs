using System.Collections.Generic;
using FarmDungeon;
using FarmGame.Crafting;
using FarmGame.Farmhouse;
using FarmGame.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class GameTestMenu
{
    GameObject root;
    TMP_Text summary, status, balanceLabel, dateLabel, dungeonLabel, enemyLabel, oreLabel, eliteLabel, selectedLabel, resultLabel;
    TMP_Text farmStatusLabel, animalStatusLabel, animalSpeciesLabel, craftStatusLabel;
    TMP_Text[] skillLabels = new TMP_Text[4];

    TMP_InputField moneyInput, searchInput, itemCount, enemyCount, oreCount, floorInput;
    CanvasGroup dungeonControls;
    RectTransform itemContent;
    ScrollRect itemScroll;
    readonly List<GameObject> itemRows = new();
    readonly List<GameObject> pages = new();
    readonly List<Image> tabs = new();
    readonly List<(ItemFilterKind kind, Image bg)> itemFilterBtns = new();

    readonly Color panelColor = new(.035f, .11f, .21f);
    readonly Color subPanelColor = new(.025f, .085f, .165f);
    readonly Color fieldColor = new(.022f, .068f, .135f);
    readonly Color buttonColor = new(.055f, .29f, .48f);
    readonly Color accentColor = new(.025f, .48f, .66f);
    readonly Color greenBtnColor = new(.12f, .44f, .30f);
    readonly Color warnBtnColor = new(.56f, .22f, .18f);
    readonly Color cyanColor = new(.25f, .85f, 1f);
    readonly Color textColor = new(.90f, .97f, 1f);

    const float WinW = 1080f;
    const float WinH = 684f;
    const float Pad = 24f;
    const float PageW = WinW - Pad * 2f; // 1032

    void BuildView()
    {
        var canvasObject = new GameObject("F1 test canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        root = canvasObject;

        var backdrop = canvasObject.AddComponent<Image>();
        backdrop.color = new Color(.01f, .035f, .075f, .86f);

        var window = Box(canvasObject.transform, "Test window", 0, 0, WinW, WinH, panelColor);
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(.5f, .5f);
        window.anchoredPosition = Vector2.zero;

        Box(window, "Accent", 0, 0, WinW, 4, cyanColor);
        Label(window, "MENU TEST GAME TOÀN DIỆN [F1]", Pad, 14, 620, 32, 24, FontStyles.Bold);
        Label(window, "F1 mở/đóng  •  Esc đóng  •  Tự tạm dừng game khi mở", Pad, 46, 720, 22, 14);
        Button(window, "Đóng [F1]", WinW - Pad - 122, 18, 122, 36, Close, warnBtnColor);

        summary = Label(window, "", Pad, 72, PageW, 24, 15);
        summary.color = cyanColor;

        string[] names =
        {
            "NHÂN VẬT & LỊCH",
            "VẬT PHẨM & BỘ TEST",
            "NÔNG TRẠI & NUÔI",
            "LÒ RÈN & CỬA HÀNG",
            "KỸ NĂNG",
            "DUNGEON & ĐI LẠI"
        };

        float tabGap = 6f;
        float tabW = (PageW - tabGap * (names.Length - 1)) / names.Length;
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var btn = Button(window, names[i], Pad + i * (tabW + tabGap), 104, tabW, 38, () => SelectPage(index), fontSize: 14);
            tabs.Add(btn.GetComponent<Image>());
            var page = Rect(window, "Page_" + i, Pad, 152, PageW, 466);
            pages.Add(page.gameObject);
        }

        BuildPageGeneral(pages[0].transform);
        BuildPageItems(pages[1].transform);
        BuildPageFarmAndAnimals(pages[2].transform);
        BuildPageCraftingAndShops(pages[3].transform);
        BuildPageSkills(pages[4].transform);
        BuildPageDungeonAndTravel(pages[5].transform);

        Box(window, "FooterLine", Pad, 624, PageW, 1, buttonColor);
        status = Label(window, "", Pad, 632, PageW, 44, 16);
        status.textWrappingMode = TextWrappingModes.Normal;

        SelectPage(0);
        root.SetActive(false);
    }

    void SelectPage(int index)
    {
        for (int i = 0; i < pages.Count; i++)
        {
            pages[i].SetActive(i == index);
            tabs[i].color = i == index ? accentColor : buttonColor;
        }
        RefreshState();
        RefreshChoices();
    }

    // =========================================================================
    // TAB 0: CHARACTER, MONEY, VITALS, CLOCK, SEASONS, WEATHER & DAY CYCLE
    // =========================================================================

    void BuildPageGeneral(Transform page)
    {
        balanceLabel = Label(page, "", 0, 0, PageW, 28, 18, FontStyles.Bold);
        balanceLabel.color = cyanColor;

        // Money row
        Label(page, "TIỀN TỆ (VÀNG)", 0, 34, 240, 22, 15, FontStyles.Bold);
        moneyInput = Input(page, "Money amount", "5000", 0, 60, 210, true);
        Button(page, "+ Tăng tiền", 222, 60, 148, 40, () => { if (ReadPositive(moneyInput, out int a)) ChangeMoney(a, false); }, greenBtnColor);
        Button(page, "- Giảm tiền", 380, 60, 148, 40, () => { if (ReadPositive(moneyInput, out int a)) ChangeMoney(a, true); }, warnBtnColor);
        Button(page, "+10,000 G", 542, 60, 154, 40, () => ChangeMoney(10000, false));
        Button(page, "+100,000 G", 706, 60, 154, 40, () => ChangeMoney(100000, false));
        Button(page, "Lưu game ngay", 872, 60, 160, 40, TriggerSaveNow, accentColor);

        // Vitals row
        Label(page, "MÁU & THỂ LỰC (TEST ĂN MÓN ĂN [R] TRONG HẦM NGỤC / NÔNG TRẠI)", 0, 114, PageW, 22, 15, FontStyles.Bold);
        Button(page, "Hồi đầy 100% HP & EN", 0, 140, 248, 40, () => SetVitalsPercent(1f, 1f, "Đã hồi phục 100%"), greenBtnColor);
        Button(page, "Hạ còn 50% HP & EN", 260, 140, 248, 40, () => SetVitalsPercent(0.5f, 0.5f, "Đã hạ 50% để test ăn đồ ăn"));
        Button(page, "Hạ còn 15% HP & 20% EN", 520, 140, 248, 40, () => SetVitalsPercent(0.15f, 0.2f, "Đã hạ thấp HP/EN để test hồi máu"));
        Button(page, "Ngủ qua ngày (100%)", 780, 140, 252, 40, () => TriggerDayAdvanceTest(DayAdvanceReason.Sleep), accentColor);

        Box(page, "Div1", 0, 194, PageW, 1, buttonColor);

        // Time & Season section
        Label(page, "THỜI GIAN & LỊCH", 0, 206, 260, 24, 16, FontStyles.Bold);
        dateLabel = Label(page, "", 270, 206, 760, 24, 16);
        dateLabel.color = cyanColor;

        Button(page, "+ 1 giờ", 0, 238, 198, 42, () => AdvanceTime(hours: 1));
        Button(page, "+ 6 giờ", 208, 238, 198, 42, () => AdvanceTime(hours: 6));
        Button(page, "+ 1 ngày", 416, 238, 198, 42, () => AdvanceTime(days: 1));
        Button(page, "+ 7 ngày", 624, 238, 198, 42, () => AdvanceTime(days: 7));
        Button(page, "+ 1 tháng", 832, 238, 200, 42, () => AdvanceTime(months: 1));

        Label(page, "CHUYỂN NHANH MÙA & THỜI TIẾT", 0, 296, 520, 22, 15, FontStyles.Bold);
        Button(page, "Mùa Xuân", 0, 324, 158, 40, () => JumpToSeason(SeasonType.Spring));
        Button(page, "Mùa Hè", 168, 324, 158, 40, () => JumpToSeason(SeasonType.Summer));
        Button(page, "Mùa Thu", 336, 324, 158, 40, () => JumpToSeason(SeasonType.Autumn));
        Button(page, "Mùa Đông", 504, 324, 158, 40, () => JumpToSeason(SeasonType.Winter));
        Button(page, "Bật Mưa", 684, 324, 168, 40, () => SetWeatherRain(true), accentColor);
        Button(page, "Bật Nắng", 862, 324, 170, 40, () => SetWeatherRain(false));

        Box(page, "Div2", 0, 380, PageW, 1, buttonColor);
        Label(page, "TEST HỒI PHỤC & CHU KỲ NGÀY", 0, 392, 500, 22, 15, FontStyles.Bold);
        Button(page, "Test Thua Dungeon (Hồi 50% & về giường ngủ)", 0, 420, 460, 40, () => TriggerDayAdvanceTest(DayAdvanceReason.DungeonDefeat), warnBtnColor);
        Label(page, "Mọi thao tác tua thời gian sẽ tự động cập nhật cây trồng, vật nuôi, lò nung & thợ rèn.", 478, 422, 554, 36, 14);
    }

    // =========================================================================
    // TAB 1: ITEM CATALOG, CATEGORY FILTER & ONE-CLICK KITS
    // =========================================================================

    void BuildPageItems(Transform page)
    {
        searchInput = Input(page, "Item search", "", 0, 0, 360, false, "Tìm tên hoặc mã vật phẩm...");
        resultLabel = Label(page, "", 372, 8, 130, 26, 15);
        Button(page, "Dọn túi đồ (giữ công cụ)", 812, 0, 220, 40, ClearNonToolItems, warnBtnColor, 15);

        // Quick category filter pills
        var filters = new (ItemFilterKind k, string lbl)[]
        {
            (ItemFilterKind.All, "Tất cả"),
            (ItemFilterKind.Seeds, "Hạt giống"),
            (ItemFilterKind.Crops, "Nông sản"),
            (ItemFilterKind.Minerals, "Quặng/Phôi"),
            (ItemFilterKind.Food, "Đồ ăn"),
            (ItemFilterKind.Fish, "Cá/Hải sản"),
            (ItemFilterKind.Tools, "Công cụ")
        };
        itemFilterBtns.Clear();
        float fx = 0f;
        float fw = 140f;
        for (int i = 0; i < filters.Length; i++)
        {
            var fk = filters[i].k;
            var b = Button(page, filters[i].lbl, fx, 48, fw, 32, () =>
            {
                itemFilter = fk;
                UpdateFilterButtonVisuals();
                FilterItems(searchInput.text);
            }, fontSize: 14);
            itemFilterBtns.Add((fk, b.GetComponent<Image>()));
            fx += fw + 8f;
        }
        UpdateFilterButtonVisuals();

        var viewport = Box(page, "Item viewport", 0, 88, PageW, 206, fieldColor);
        viewport.gameObject.AddComponent<RectMask2D>();
        itemContent = Rect(viewport, "Item list", 0, 0, PageW, 0);
        itemScroll = viewport.gameObject.AddComponent<ScrollRect>();
        itemScroll.viewport = viewport;
        itemScroll.content = itemContent;
        itemScroll.horizontal = false;
        itemScroll.movementType = ScrollRect.MovementType.Clamped;
        itemScroll.scrollSensitivity = 38f;
        searchInput.onValueChanged.AddListener(FilterItems);

        selectedLabel = Label(page, "Chọn vật phẩm", 0, 302, 430, 26, 15);
        selectedLabel.color = cyanColor;
        itemCount = Input(page, "Item quantity", "10", 442, 298, 92, true);
        Button(page, "×1", 542, 298, 52, 40, () => { itemCount.text = "1"; GrantItem(selectedItem, 1); });
        Button(page, "×10", 602, 298, 60, 40, () => { itemCount.text = "10"; GrantItem(selectedItem, 10); });
        Button(page, "×50", 670, 298, 60, 40, () => { itemCount.text = "50"; GrantItem(selectedItem, 50); });
        Button(page, "Spawn vào túi đồ", 740, 298, 292, 40, () => { if (ReadPositive(itemCount, out int c)) GrantItem(selectedItem, c); }, greenBtnColor);

        Box(page, "KitDiv", 0, 348, PageW, 1, buttonColor);
        Label(page, "BỘ VẬT PHẨM TEST NHANH (1 CLICK)", 0, 356, PageW, 22, 15, FontStyles.Bold);

        float kw = 336f;
        Button(page, "Bộ Lò Nung (Quặng + Than + Gỗ)", 0, 384, kw, 36, GrantSmeltingKit, accentColor, 14);
        Button(page, "Bộ Nấu Ăn (Rau + Trứng/Sữa + Cá)", 348, 384, kw, 36, GrantCookingKit, accentColor, 14);
        Button(page, "Bộ Đồ Ăn Chín (Ăn [R] / Bán Sigma)", 696, 384, kw, 36, GrantCookedFoodKit, greenBtnColor, 14);

        Button(page, "Bộ Nâng Cấp (Phôi Thỏi + 50k G)", 0, 426, kw, 36, GrantUpgradeKit, buttonColor, 14);
        Button(page, "Bộ Nông Trại (Hạt mùa + Cỏ khô)", 348, 426, kw, 36, GrantFarmAndAnimalKit, buttonColor, 14);
        Button(page, "Bộ Hầm Ngục (Kiếm/Cúp Huyết Thạch)", 696, 426, kw, 36, GrantDungeonGearKit, buttonColor, 14);
    }

    void UpdateFilterButtonVisuals()
    {
        for (int i = 0; i < itemFilterBtns.Count; i++)
            itemFilterBtns[i].bg.color = itemFilterBtns[i].kind == itemFilter ? accentColor : buttonColor;
    }

    void FilterItems(string query)
    {
        foreach (var row in itemRows) { row.SetActive(false); Destroy(row); }
        itemRows.Clear();
        query = GameText.Format(query ?? "").Trim();
        int index = 0;
        float colW = (PageW - 16f) * 0.5f;
        foreach (var item in catalog)
        {
            if (!MatchesItemFilter(item)) continue;
            string name = GameText.Format(ItemName(item));
            if (query.Length > 0 && name.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) < 0 &&
                (item.itemID ?? "").IndexOf(query, System.StringComparison.OrdinalIgnoreCase) < 0) continue;

            var captured = item;
            var button = Button(itemContent, "", (index % 2) * (colW + 8f), (index / 2) * 52f, colW, 46f, () => SelectItem(captured));
            button.name = "Item " + item.itemID;
            var background = button.GetComponent<Image>();
            background.color = item == selectedItem ? accentColor : buttonColor;

            var icon = Rect(button.transform, "Icon", 8, 5, 36, 36).gameObject.AddComponent<Image>();
            icon.sprite = item.icon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = item.icon != null;

            string sub = item.IsEdible
                ? $"{item.itemID}  •  +{item.RestoreHealth}HP/+{item.RestoreEnergy}EN  •  {item.SellPrice}G"
                : $"{item.itemID}  •  Bán {item.SellPrice}G";
            Label(button.transform, ItemName(item), 52, 2, colW - 60f, 24, 16);
            var idLabel = Label(button.transform, sub, 52, 24, colW - 60f, 18, 12);
            idLabel.textPreprocessor = null;
            idLabel.color = new Color(.74f, .88f, .96f);

            itemRows.Add(button.gameObject);
            index++;
        }
        itemContent.sizeDelta = new Vector2(PageW, Mathf.CeilToInt(index / 2f) * 52f);
        if (itemScroll != null) itemScroll.verticalNormalizedPosition = 1f;
        if (resultLabel != null) resultLabel.text = $"{index} vật phẩm";
        if (selectedLabel != null && selectedItem != null) selectedLabel.text = "Đã chọn: " + ItemName(selectedItem);
    }

    void SelectItem(ItemData item)
    {
        selectedItem = item;
        if (selectedLabel != null) selectedLabel.text = "Đã chọn: " + ItemName(item);
        foreach (var row in itemRows)
            row.GetComponent<Image>().color = row.name == "Item " + item.itemID ? accentColor : buttonColor;
    }

    // =========================================================================
    // TAB 2: FARMING, FOREST TREES, ANIMAL HUSBANDRY & FISHING
    // =========================================================================

    void BuildPageFarmAndAnimals(Transform page)
    {
        Label(page, "TRỒNG TRỌT, NHÀ KÍNH & CÂY RỪNG", 0, 0, 480, 24, 16, FontStyles.Bold);
        farmStatusLabel = Label(page, "", 490, 0, 540, 24, 15);
        farmStatusLabel.color = cyanColor;

        Button(page, "Tưới toàn bộ đất đã cuốc", 0, 32, 250, 42, WaterAllTilledSoil, accentColor, 15);
        Button(page, "Làm chín toàn bộ cây ngay!", 260, 32, 250, 42, MatureAllCrops, greenBtnColor, 15);
        Button(page, "Đổ đầy Bình tưới", 520, 32, 250, 42, RefillWateringCan, buttonColor, 15);
        Button(page, "Mọc lại toàn bộ Cây rừng", 780, 32, 252, 42, RegrowAllForestTrees, buttonColor, 15);

        Box(page, "FarmDiv", 0, 90, PageW, 1, buttonColor);

        Label(page, "CHĂN NUÔI (ANIMAL HUSBANDRY — 9 LOÀI)", 0, 104, 480, 24, 16, FontStyles.Bold);
        animalStatusLabel = Label(page, "", 490, 104, 540, 24, 15);
        animalStatusLabel.color = cyanColor;

        Label(page, "Chọn loài vật nuôi để spawn miễn phí vào bãi chăn thả (Zone 4):", 0, 136, 620, 22, 15);
        Button(page, "<", 0, 164, 46, 42, () => CycleAnimalSpecies(-1));
        animalSpeciesLabel = Label(page, "", 58, 170, 270, 30, 18, FontStyles.Bold);
        Button(page, ">", 336, 164, 46, 42, () => CycleAnimalSpecies(1));
        Button(page, "Spawn Vật nuôi (Trưởng thành)", 398, 164, 290, 42, SpawnSelectedAnimal, greenBtnColor, 15);
        Button(page, "Mô phỏng +1 ngày vật nuôi", 700, 164, 332, 42, AdvanceAnimalsOneDay, accentColor, 15);

        Button(page, "Đổ đầy Máng cỏ (24/24)", 0, 220, 250, 42,
            () => BoostAnimals(fillTrough: true, growAdults: false, readyProducts: false, maxFriendship: false, "Đã đổ đầy 24 Cỏ khô vào Máng cỏ!"), buttonColor, 15);
        Button(page, "Cho tất cả Trưởng thành", 260, 220, 250, 42,
            () => BoostAnimals(fillTrough: false, growAdults: true, readyProducts: false, maxFriendship: false, "Toàn bộ vật nuôi đã trưởng thành!"), buttonColor, 15);
        Button(page, "Sẵn sàng Thu hoạch (Sữa/Len)", 520, 220, 250, 42,
            () => BoostAnimals(fillTrough: false, growAdults: true, readyProducts: true, maxFriendship: false, "Tất cả vật nuôi đã sẵn sàng thu hoạch sản phẩm!"), greenBtnColor, 15);
        Button(page, "Max Thân mật (5 Tim)", 780, 220, 252, 42,
            () => BoostAnimals(fillTrough: false, growAdults: false, readyProducts: false, maxFriendship: true, "Đã đặt 5 Tim thân mật cho toàn bộ vật nuôi!"), accentColor, 15);

        Box(page, "FishDiv", 0, 282, PageW, 1, buttonColor);

        Label(page, "CÂU CÁ & HẢI SẢN (FISHING)", 0, 298, PageW, 24, 16, FontStyles.Bold);
        Button(page, "Tặng Cần câu + Bộ Cá & Hải sản mẫu (test bán Sigma & nấu ăn)", 0, 330, 560, 44, GrantFishingTestPack, accentColor, 15);
        Button(page, "Mở Shop Sigma (Mua/Bán Vật nuôi)", 576, 330, 456, 44, () => OpenNpcShopNow(blacksmith: false), greenBtnColor, 15);

        Label(page, "Mẹo: Bạn có thể dịch chuyển thẳng tới Bãi Chăn Nuôi hoặc Nhà Kính ở tab 'DUNGEON & ĐI LẠI'.", 0, 394, PageW, 28, 14);
    }

    // =========================================================================
    // TAB 3: SMELTING FURNACE, COOKING OVEN, NPC SIGMA & BLACKSMITH
    // =========================================================================

    void BuildPageCraftingAndShops(Transform page)
    {
        Label(page, "LÒ NUNG QUẶNG (Craftables._9), LÒ NẤU ĂN (Craftables._17) & CỬA HÀNG NPC", 0, 0, PageW, 26, 16, FontStyles.Bold);
        craftStatusLabel = Label(page, "", 0, 30, PageW, 26, 15);
        craftStatusLabel.color = cyanColor;

        Label(page, "MỞ TRỰC TIẾP GIAO DIỆN TỪ BẤT CỨ ĐÂU", 0, 72, PageW, 22, 15, FontStyles.Bold);
        Button(page, "Mở Lò Nung Quặng (Craftables._9)", 0, 102, 508, 48, () => OpenCraftingStationNow(CraftingStationKind.SmeltingFurnace), accentColor, 16);
        Button(page, "Mở Lò Nấu Ăn (Craftables._17)", 524, 102, 508, 48, () => OpenCraftingStationNow(CraftingStationKind.CookingOven), greenBtnColor, 16);

        Button(page, "Mở Shop NPC Sigma (Mua/Bán Nông sản, Đồ ăn & Vật nuôi)", 0, 162, 508, 48, () => OpenNpcShopNow(blacksmith: false), buttonColor, 15);
        Button(page, "Mở NPC Thợ Rèn (Nâng cấp Công cụ & Khoáng sản)", 524, 162, 508, 48, () => OpenNpcShopNow(blacksmith: true), buttonColor, 15);

        Box(page, "CraftDiv", 0, 228, PageW, 1, buttonColor);

        Label(page, "TĂNG TỐC TIẾN TRÌNH NUNG & RÈN", 0, 242, PageW, 24, 16, FontStyles.Bold);
        Button(page, "Hoàn tất NGAY tất cả Lò Nung đang chạy", 0, 274, 336, 46, CompleteAllSmeltingNow, greenBtnColor, 15);
        Button(page, "Hoàn tất NGAY đơn nâng cấp ở Thợ rèn", 348, 274, 336, 46, CompleteBlacksmithUpgradeNow, accentColor, 15);
        Button(page, "Nâng cấp Thùng rác (+1 bậc)", 696, 274, 336, 46, UpgradeTrashCanNow, buttonColor, 15);

        Box(page, "CraftDiv2", 0, 338, PageW, 1, buttonColor);
        Label(page, "NHẬN NHANH NGUYÊN LIỆU TEST LÒ NUNG & NẤU ĂN", 0, 352, PageW, 22, 15, FontStyles.Bold);
        Button(page, "Nhận Bộ Lò Nung (Quặng + Than)", 0, 382, 336, 44, GrantSmeltingKit, buttonColor, 15);
        Button(page, "Nhận Bộ Nấu Ăn (13 nguyên liệu)", 348, 382, 336, 44, GrantCookingKit, buttonColor, 15);
        Button(page, "Nhận Bộ Nâng Cấp (Phôi + 50k G)", 696, 382, 336, 44, GrantUpgradeKit, buttonColor, 15);
    }

    // =========================================================================
    // TAB 4: SKILLS PROGRESSION
    // =========================================================================

    void BuildPageSkills(Transform page)
    {
        Label(page, "HỆ THỐNG KỸ NĂNG & CHUYÊN MÔN (LV.5 / LV.10)", 0, 0, PageW, 26, 17, FontStyles.Bold);

        SkillType[] types = { SkillType.Farming, SkillType.Mining, SkillType.Fishing, SkillType.Combat };
        skillLabels = new TMP_Text[types.Length];

        for (int i = 0; i < types.Length; i++)
        {
            var skill = types[i];
            float y = 40f + i * 74f;
            var rowBg = Box(page, "SkillRow_" + skill, 0, y, PageW, 64, subPanelColor);

            skillLabels[i] = Label(rowBg, "", 16, 16, 490, 32, 17, FontStyles.Bold);
            Button(rowBg, "+200 EXP", 522, 11, 154, 42, () => AddSkillExp(skill, 200), buttonColor, 15);
            Button(rowBg, "+1 Cấp", 688, 11, 154, 42, () => LevelUpSkillOnce(skill), accentColor, 15);
            Button(rowBg, "Max Lv.10", 854, 11, 162, 42, () => MaxSkill(skill), greenBtnColor, 15);
        }

        Box(page, "SkillDiv", 0, 350, PageW, 1, buttonColor);
        Button(page, "Max tất cả 4 Kỹ năng (Lv.10)", 0, 368, 336, 46, MaxAllSkills, greenBtnColor, 16);
        Button(page, "Mở bảng Kỹ năng [Tab]", 348, 368, 336, 46, OpenSkillsMenuTab, accentColor, 16);
        Button(page, "Đặt lại tất cả về Lv.0", 696, 368, 336, 46, ResetAllSkills, warnBtnColor, 16);
        Label(page, "Khi tăng qua Lv.5 hoặc Lv.10, đóng F1 sẽ tự bật cửa sổ chọn Chuyên môn (Specialization).", 0, 428, PageW, 26, 14);
    }

    // =========================================================================
    // TAB 5: WORLD TELEPORTS & DUNGEON CONTROLS
    // =========================================================================

    void BuildPageDungeonAndTravel(Transform page)
    {
        Label(page, "DỊCH CHUYỂN NHANH (KHU VỰC & SCENE)", 0, 0, PageW, 24, 16, FontStyles.Bold);

        float bw = 200f;
        Button(page, "Về Nông Trại (Vung1)", 0, 28, bw, 38, () => TravelToScene("Assets/Vung1.unity", "dungeon-return", "Nông Trại (Vung1)"), accentColor, 14);
        Button(page, "Vào Hầm Ngục", 208, 28, bw, 38, () => TravelToScene(DungeonEntrance.ScenePath, "dungeon-entry", "Hầm Ngục"), warnBtnColor, 14);
        Button(page, "Sang Thị Trấn (Vung2)", 416, 28, bw, 38, () => TravelToScene("Assets/Scenes/Vung2.unity", "town-entry", "Thị Trấn (Vung2)"), buttonColor, 14);
        Button(page, "Vào trong Nhà chính", 624, 28, bw, 38, () => TeleportInVung1(Vector3.zero, "Bên trong Farmhouse", insideFarmhouse: true), buttonColor, 14);
        Button(page, "Vào Nhà Kính", 832, 28, bw, 38, () => TeleportInVung1(Vector3.zero, "Bên trong Nhà Kính", insideGreenhouse: true), greenBtnColor, 14);

        Button(page, "Quảng trường NPC & 2 Lò", 0, 74, 250, 38, () => TeleportInVung1(new Vector3(25.2f, -3.6f, 0f), "Quảng trường NPC & 2 Lò"), greenBtnColor, 14);
        Button(page, "Sân trước Farmhouse", 260, 74, 250, 38, () => TeleportInVung1(new Vector3(-6.2f, 2.0f, 0f), "Sân Farmhouse"), buttonColor, 14);
        Button(page, "Bãi Chăn Nuôi (Zone 4)", 520, 74, 250, 38, () => TeleportInVung1(new Vector3(31.0f, 1.0f, 0f), "Bãi Chăn Nuôi"), buttonColor, 14);
        Button(page, "Cửa Hầm Mỏ", 780, 74, 252, 38, () => TeleportInVung1(new Vector3(17.5f, 5.6f, 0f), "Cửa Hầm Mỏ"), buttonColor, 14);

        Box(page, "DungDiv", 0, 124, PageW, 1, buttonColor);

        dungeonLabel = Label(page, "", 0, 134, 660, 26, 17, FontStyles.Bold);
        dungeonLabel.color = cyanColor;
        Button(page, "Mở khóa Thang máy 5..100", 672, 130, 360, 34, UnlockAllDungeonElevators, accentColor, 14);

        var group = Rect(page, "Dungeon controls", 0, 172, PageW, 290);
        dungeonControls = group.gameObject.AddComponent<CanvasGroup>();

        Label(group, "SPAWN QUÁI VẬT", 0, 0, 220, 22, 15, FontStyles.Bold);
        Button(group, "<", 0, 28, 42, 40, () => CycleEnemy(-1));
        enemyLabel = Label(group, "", 52, 33, 270, 30, 17);
        Button(group, ">", 330, 28, 42, 40, () => CycleEnemy(1));
        var eliteButton = Button(group, "", 386, 28, 172, 40, () => { elite = !elite; RefreshChoices(); });
        eliteLabel = eliteButton.GetComponentInChildren<TMP_Text>();
        enemyCount = Input(group, "Enemy quantity", "3", 572, 28, 86, true);
        Button(group, "Spawn quái", 670, 28, 170, 40, SpawnEnemies, accentColor);
        Button(group, "Diệt hết quái tầng", 852, 28, 180, 40, KillAllFloorEnemies, warnBtnColor, 14);

        Label(group, "SPAWN KHOÁNG SẢN / MẠCH QUẶNG", 0, 84, 420, 22, 15, FontStyles.Bold);
        Button(group, "<", 0, 112, 42, 40, () => CycleOre(-1));
        oreLabel = Label(group, "", 52, 117, 490, 30, 17);
        Button(group, ">", 552, 112, 42, 40, () => CycleOre(1));
        oreCount = Input(group, "Ore quantity", "5", 608, 112, 86, true);
        Button(group, "Spawn quặng", 708, 112, 324, 40, SpawnOres, greenBtnColor);

        Label(group, "ĐẾN TẦNG BẤT KỲ (1–100)", 0, 168, 600, 22, 15, FontStyles.Bold);
        Button(group, "Lên 1 tầng", 0, 196, 170, 40, () => Travel(-1));
        Button(group, "Xuống 1 tầng", 182, 196, 170, 40, () => Travel(1));
        floorInput = Input(group, "Destination floor", "25", 366, 196, 120, true);
        Button(group, "Đến tầng đã nhập", 498, 196, 200, 40, () => Travel(0), accentColor);
        Button(group, "Tầng 50", 710, 196, 100, 40, () => { floorInput.text = "50"; Travel(0); });
        Button(group, "Tầng 75", 820, 196, 100, 40, () => { floorInput.text = "75"; Travel(0); });
        Button(group, "Tầng 100", 930, 196, 102, 40, () => { floorInput.text = "100"; Travel(0); });

        Label(group, "Nhập số lượng quái / quặng 1–50. Chuyển tầng hoặc dịch chuyển sẽ tự động đóng menu F1.", 0, 252, PageW, 24, 14);
    }

    void CycleEnemy(int direction)
    {
        if (enemyChoices.Length > 0) enemyIndex = (enemyIndex + direction + enemyChoices.Length) % enemyChoices.Length;
        RefreshChoices();
    }

    void CycleOre(int direction)
    {
        if (oreChoices.Length > 0) oreIndex = (oreIndex + direction + oreChoices.Length) % oreChoices.Length;
        RefreshChoices();
    }

    void CycleAnimalSpecies(int direction)
    {
        if (animalSpeciesChoices.Length > 0)
            animalSpeciesIndex = (animalSpeciesIndex + direction + animalSpeciesChoices.Length) % animalSpeciesChoices.Length;
        RefreshChoices();
    }

    // =========================================================================
    // UI PRIMITIVES
    // =========================================================================

    RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    RectTransform Box(Transform parent, string name, float x, float y, float width, float height, Color color)
    {
        var rect = Rect(parent, name, x, y, width, height);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    TMP_Text Label(Transform parent, string text, float x, float y, float width, float height, int size, FontStyles style = FontStyles.Normal)
    {
        var label = Rect(parent, text.Length > 0 ? text : "Label", x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = GameText.Font != null ? GameText.Font : TMP_Settings.defaultFontAsset;
        label.text = text;
        label.fontSize = size;
        label.fontStyle = style;
        label.color = textColor;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Truncate;
        label.textPreprocessor = GameText.Processor;
        return label;
    }

    Button Button(Transform parent, string text, float x, float y, float width, float height, UnityEngine.Events.UnityAction action, Color? colorOverride = null, int fontSize = 16)
    {
        var rect = Box(parent, text, x, y, width, height, colorOverride ?? buttonColor);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        var colors = button.colors;
        colors.highlightedColor = new Color(1.22f, 1.22f, 1.22f);
        colors.pressedColor = new Color(.68f, .88f, 1f);
        button.colors = colors;
        var navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
        button.onClick.AddListener(action);
        var label = Label(rect, text, 6, 0, width - 12, height, fontSize);
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = 11f;
        label.fontSizeMax = fontSize;
        return button;
    }

    TMP_InputField Input(Transform parent, string name, string value, float x, float y, float width, bool numeric, string hint = "")
    {
        var rect = Box(parent, name, x, y, width, 40, fieldColor);
        var input = rect.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic = rect.GetComponent<Image>();
        var viewport = Rect(rect, "Text area", 10, 2, width - 20, 36);
        viewport.gameObject.AddComponent<RectMask2D>();
        input.textViewport = viewport;
        input.textComponent = Label(viewport, "", 0, 0, width - 20, 36, 18) as TextMeshProUGUI;
        input.textComponent.textPreprocessor = null;
        var placeholder = Label(viewport, hint, 0, 0, width - 20, 36, 15);
        placeholder.color = new Color(.5f, .71f, .82f);
        input.placeholder = placeholder;
        input.contentType = numeric ? TMP_InputField.ContentType.IntegerNumber : TMP_InputField.ContentType.Standard;
        input.characterLimit = numeric ? 10 : 80;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.text = value;
        return input;
    }
}

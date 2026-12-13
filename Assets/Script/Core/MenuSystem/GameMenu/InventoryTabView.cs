// ============================================================================
// [CHỨC NĂNG]: InventoryTabView — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmDungeon;
using FarmGame.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Tab 0: Stardew Valley inspired Inventory & Character Profile view.
    /// Top half: Full live Inventory grid (all existing slots, 1-7 Hotbar markers, drag/swap/merge/split, max stack 99).
    /// Divider: Authentic Stardew wooden horizontal divider rail.
    /// Bottom half: Character Portrait (sky/hills bg + composed farmer sprite), Equipment preview slots,
    /// Player Name, Farm Name, Your Funds, Farm Earnings, and In-Game Date (Day / Season / Year).
    /// </summary>
    public sealed class InventoryTabView : MonoBehaviour
    {
        private StardewMenuSprites sprites;
        private Action<ItemStack, Vector2> showTooltip;
        private Action hideTooltip;

        private readonly List<StardewInventorySlotUI> slots = new();
        private RectTransform gridContainer;
        private Image portraitImage;
        private Image activeWeaponIcon;
        private Image activeToolIcon;
        private TextMeshProUGUI playerNameText;
        private TextMeshProUGUI farmNameText;
        private TextMeshProUGUI fundsText;
        private TextMeshProUGUI earningsText;
        private TextMeshProUGUI dateText;
        private TextMeshProUGUI hintText;

        private Inventory boundInventory;
        private InventoryUI boundInventoryUI;
        private HotbarUI boundHotbar;
        private int selectedSlotIndex;

        public int SelectedSlotIndex => selectedSlotIndex;

        public static InventoryTabView Create(Transform parent, StardewMenuSprites sprites,
            Action<ItemStack, Vector2> onShowTooltip, Action onHideTooltip)
        {
            var go = new GameObject("InventoryTabView", typeof(RectTransform), typeof(InventoryTabView));
            go.transform.SetParent(parent, false);
            MenuThemeFactory.StretchFull(go.GetComponent<RectTransform>());
            var view = go.GetComponent<InventoryTabView>();
            view.sprites = sprites;
            view.showTooltip = onShowTooltip;
            view.hideTooltip = onHideTooltip;
            view.BuildLayout();
            return view;
        }

        private void BuildLayout()
        {
            var root = (RectTransform)transform;

            // --- TOP HALF: INVENTORY SLOTS GRID (10x2 bold 94x94 Stardew slots) ---
            var topArea = MenuThemeFactory.CreateUIObject("TopInventoryArea", root);
            topArea.anchorMin = new Vector2(0f, 0.49f);
            topArea.anchorMax = new Vector2(1f, 1f);
            topArea.offsetMin = new Vector2(12f, 14f);
            topArea.offsetMax = new Vector2(-12f, -10f);

            gridContainer = MenuThemeFactory.CreateUIObject("SlotGrid", topArea);
            gridContainer.anchorMin = new Vector2(0.5f, 0.5f);
            gridContainer.anchorMax = new Vector2(0.5f, 0.5f);
            gridContainer.pivot = new Vector2(0.5f, 0.5f);
            gridContainer.anchoredPosition = new Vector2(0f, 18f);
            gridContainer.sizeDelta = new Vector2(1010f, 206f);

            var grid = gridContainer.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(94f, 94f);
            grid.spacing = new Vector2(6f, 8f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 10;
            grid.childAlignment = TextAnchor.UpperCenter;

            // Subtle controls bar at bottom of top half
            hintText = MenuThemeFactory.CreateText("ControlsHint", topArea, "", 17f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkMuted, "inv.controls_hint");
            var hrt = hintText.rectTransform;
            hrt.anchorMin = new Vector2(0f, 0f);
            hrt.anchorMax = new Vector2(1f, 0f);
            hrt.pivot = new Vector2(0.5f, 0f);
            hrt.anchoredPosition = new Vector2(0f, 6f);
            hrt.sizeDelta = new Vector2(0f, 26f);

            // --- WOODEN HORIZONTAL DIVIDER (meets left & right wooden walls flush) ---
            var divRt = MenuThemeFactory.CreateUIObject("WoodenDivider", root);
            divRt.anchorMin = new Vector2(0f, 0.49f);
            divRt.anchorMax = new Vector2(1f, 0.49f);
            divRt.pivot = new Vector2(0.5f, 0.5f);
            divRt.anchoredPosition = Vector2.zero;
            divRt.sizeDelta = new Vector2(68f, 28f);
            var divImg = divRt.gameObject.AddComponent<Image>();
            divImg.sprite = sprites != null ? sprites.menuDividerH : null;
            divImg.type = divImg.sprite != null && divImg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            divImg.pixelsPerUnitMultiplier = 0.85f;
            divImg.color = divImg.sprite != null ? Color.white : new Color(0.56f, 0.28f, 0.10f, 1f);
            divImg.raycastTarget = false;

            // --- BOTTOM HALF: CHARACTER PROFILE (Stardew Layout) ---
            var bottomArea = MenuThemeFactory.CreateUIObject("BottomProfileArea", root);
            bottomArea.anchorMin = new Vector2(0f, 0f);
            bottomArea.anchorMax = new Vector2(1f, 0.49f);
            bottomArea.offsetMin = new Vector2(20f, 12f);
            bottomArea.offsetMax = new Vector2(-20f, -18f);

            // Left equipment slots column (Ring 1, Ring 2, Boots)
            var leftEquipCol = MenuThemeFactory.CreateUIObject("LeftEquipCol", bottomArea);
            leftEquipCol.anchorMin = new Vector2(0f, 0.5f);
            leftEquipCol.anchorMax = new Vector2(0f, 0.5f);
            leftEquipCol.pivot = new Vector2(0f, 0.5f);
            leftEquipCol.anchoredPosition = new Vector2(18f, 16f);
            leftEquipCol.sizeDelta = new Vector2(76f, 240f);
            var lv = leftEquipCol.gameObject.AddComponent<VerticalLayoutGroup>();
            lv.spacing = 8f;
            lv.childControlWidth = false;
            lv.childControlHeight = false;
            CreateEquipPreviewSlot(leftEquipCol, "EquipRing1", sprites?.equipRingIcon, out _);
            CreateEquipPreviewSlot(leftEquipCol, "EquipRing2", sprites?.equipRingIcon, out _);
            CreateEquipPreviewSlot(leftEquipCol, "EquipBoots", sprites?.equipBootsIcon, out _);

            // Portrait Box (Sky & green hills + live composed farmer sprite)
            var portFrameRt = MenuThemeFactory.CreateUIObject("PortraitFrame", bottomArea);
            portFrameRt.anchorMin = new Vector2(0f, 0.5f);
            portFrameRt.anchorMax = new Vector2(0f, 0.5f);
            portFrameRt.pivot = new Vector2(0f, 0.5f);
            portFrameRt.anchoredPosition = new Vector2(110f, 22f);
            portFrameRt.sizeDelta = new Vector2(154f, 220f);
            var portFrameImg = portFrameRt.gameObject.AddComponent<Image>();
            portFrameImg.sprite = sprites != null ? sprites.portraitFrame9Slice : null;
            portFrameImg.type = portFrameImg.sprite != null && portFrameImg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            portFrameImg.pixelsPerUnitMultiplier = 2.0f;
            portFrameImg.color = portFrameImg.sprite != null ? Color.white : new Color(0.50f, 0.25f, 0.10f, 1f);
            portFrameImg.raycastTarget = false;

            var skyBgRt = MenuThemeFactory.CreateUIObject("PortraitSkyBg", portFrameRt);
            MenuThemeFactory.StretchFull(skyBgRt, 10f, 10f);
            var skyBgImg = skyBgRt.gameObject.AddComponent<Image>();
            skyBgImg.sprite = sprites != null ? sprites.portraitBackground : null;
            skyBgImg.color = skyBgImg.sprite != null ? Color.white : new Color(0.45f, 0.72f, 0.94f, 1f);
            skyBgImg.raycastTarget = false;

            var farmerRt = MenuThemeFactory.CreateUIObject("FarmerSprite", skyBgRt);
            farmerRt.anchorMin = new Vector2(0.5f, 0.5f);
            farmerRt.anchorMax = new Vector2(0.5f, 0.5f);
            farmerRt.pivot = new Vector2(0.5f, 0.5f);
            farmerRt.anchoredPosition = new Vector2(0f, -8f);
            farmerRt.sizeDelta = new Vector2(116f, 174f);
            portraitImage = farmerRt.gameObject.AddComponent<Image>();
            portraitImage.preserveAspect = true;
            portraitImage.raycastTarget = false;

            // Player Name directly beneath portrait
            playerNameText = MenuThemeFactory.CreateText("PlayerName", bottomArea, "Farmer", 28f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            playerNameText.fontStyle = FontStyles.Bold;
            var pnRt = playerNameText.rectTransform;
            pnRt.anchorMin = new Vector2(0f, 0.5f);
            pnRt.anchorMax = new Vector2(0f, 0.5f);
            pnRt.pivot = new Vector2(0.5f, 1f);
            pnRt.anchoredPosition = new Vector2(187f, -94f);
            pnRt.sizeDelta = new Vector2(220f, 38f);

            // Right-of-Portrait Equipment preview slots (Hat, Equipped Weapon, Active Tool)
            var rightEquipCol = MenuThemeFactory.CreateUIObject("RightEquipCol", bottomArea);
            rightEquipCol.anchorMin = new Vector2(0f, 0.5f);
            rightEquipCol.anchorMax = new Vector2(0f, 0.5f);
            rightEquipCol.pivot = new Vector2(0f, 0.5f);
            rightEquipCol.anchoredPosition = new Vector2(280f, 16f);
            rightEquipCol.sizeDelta = new Vector2(76f, 240f);
            var rv = rightEquipCol.gameObject.AddComponent<VerticalLayoutGroup>();
            rv.spacing = 8f;
            rv.childControlWidth = false;
            rv.childControlHeight = false;
            CreateEquipPreviewSlot(rightEquipCol, "EquipHat", sprites?.equipHatIcon, out _);
            CreateEquipPreviewSlot(rightEquipCol, "ActiveWeapon", sprites?.skillCombat, out activeWeaponIcon);
            CreateEquipPreviewSlot(rightEquipCol, "ActiveTool", sprites?.skillFarming, out activeToolIcon);

            // Right Side: Farm Info Block (Farm Name, Your Funds, Farm Earnings, Date)
            var infoBlock = MenuThemeFactory.CreateUIObject("FarmInfoBlock", bottomArea);
            infoBlock.anchorMin = new Vector2(0f, 0f);
            infoBlock.anchorMax = new Vector2(1f, 1f);
            infoBlock.offsetMin = new Vector2(380f, 12f);
            infoBlock.offsetMax = new Vector2(-12f, -8f);

            var iv = infoBlock.gameObject.AddComponent<VerticalLayoutGroup>();
            iv.spacing = 14f;
            iv.padding = new RectOffset(8, 8, 12, 10);
            iv.childAlignment = TextAnchor.MiddleCenter;
            iv.childControlWidth = true;
            iv.childControlHeight = true;
            iv.childForceExpandWidth = true;
            iv.childForceExpandHeight = false;

            farmNameText = MenuThemeFactory.CreateText("FarmName", infoBlock, "Green Valley Farm", 38f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            farmNameText.fontStyle = FontStyles.Bold;
            farmNameText.gameObject.AddComponent<LayoutElement>().preferredHeight = 50f;

            fundsText = MenuThemeFactory.CreateText("YourFunds", infoBlock, "Your Funds: 500g", 30f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            fundsText.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

            earningsText = MenuThemeFactory.CreateText("FarmEarnings", infoBlock, "Farm Earnings: 0g", 30f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            earningsText.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

            dateText = MenuThemeFactory.CreateText("GameDate", infoBlock, "Day 1 of Spring, Year 2026", 28f,
                TextAlignmentOptions.Center, new Color(0.42f, 0.22f, 0.08f, 1f));
            dateText.fontStyle = FontStyles.Bold;
            dateText.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
        }

        private void CreateEquipPreviewSlot(Transform parent, string name, Sprite placeholderIcon, out Image itemOverlay)
        {
            var slotRt = MenuThemeFactory.CreateUIObject(name, parent);
            slotRt.sizeDelta = new Vector2(74f, 74f);
            var bg = slotRt.gameObject.AddComponent<Image>();
            bg.sprite = sprites != null ? sprites.itemSlotNormal : null;
            bg.color = bg.sprite != null ? Color.white : new Color(0.95f, 0.80f, 0.56f, 1f);
            bg.raycastTarget = false;

            if (placeholderIcon != null)
            {
                var phRt = MenuThemeFactory.CreateUIObject("Placeholder", slotRt);
                phRt.anchorMin = phRt.anchorMax = phRt.pivot = new Vector2(0.5f, 0.5f);
                phRt.sizeDelta = new Vector2(46f, 46f);
                var phImg = phRt.gameObject.AddComponent<Image>();
                phImg.sprite = placeholderIcon;
                phImg.preserveAspect = true;
                phImg.color = new Color(1f, 1f, 1f, 0.42f);
                phImg.raycastTarget = false;
            }

            var ovRt = MenuThemeFactory.CreateUIObject("OverlayIcon", slotRt);
            ovRt.anchorMin = ovRt.anchorMax = ovRt.pivot = new Vector2(0.5f, 0.5f);
            ovRt.sizeDelta = new Vector2(54f, 54f);
            itemOverlay = ovRt.gameObject.AddComponent<Image>();
            itemOverlay.preserveAspect = true;
            itemOverlay.raycastTarget = false;
            itemOverlay.enabled = false;
        }

        public void BindRuntimeData()
        {
            var dp = DungeonPlayer.Instance;
            Inventory newInv = dp != null ? dp.Inventory : FindFirstObjectByType<Inventory>();
            if (newInv != boundInventory)
            {
                if (boundInventory != null) boundInventory.OnInventoryChanged -= RefreshSlots;
                boundInventory = newInv;
                if (boundInventory != null) boundInventory.OnInventoryChanged += RefreshSlots;
            }

            boundInventoryUI = FindFirstObjectByType<InventoryUI>();
            boundHotbar = dp != null && dp.Hotbar != null ? dp.Hotbar : FindFirstObjectByType<HotbarUI>();

            int count = boundInventory != null ? Mathf.Max(20, boundInventory.GetSlotCount()) : 20;
            EnsureSlotCount(count);

            if (boundHotbar != null)
                selectedSlotIndex = Mathf.Clamp(boundHotbar.GetSelectedIndex(), 0, slots.Count - 1);

            RefreshAll();
        }

        private void EnsureSlotCount(int count)
        {
            while (slots.Count < count)
            {
                int idx = slots.Count;
                var slot = StardewInventorySlotUI.Create(gridContainer, idx, 94f, sprites);
                slot.OnSelected += HandleSlotSelected;
                slot.OnHovered += HandleSlotHovered;
                slot.OnUnhovered += HandleSlotUnhovered;
                slots.Add(slot);
            }

            for (int i = 0; i < slots.Count; i++)
            {
                slots[i].gameObject.SetActive(i < count);
                slots[i].Bind(boundInventory);
            }

            // Adjust grid height cleanly for 2 rows (20 slots) or 3 rows (30 slots)
            int rows = Mathf.CeilToInt(count / 10f);
            gridContainer.sizeDelta = new Vector2(1010f, rows * 102f);
        }

        public void RefreshAll()
        {
            RefreshSlots();
            RefreshProfile();
        }

        public void RefreshSlots()
        {
            if (boundInventory == null) return;
            var items = boundInventory.GetItems();
            ItemData bestWeapon = null;
            ItemData bestTool = null;

            for (int i = 0; i < slots.Count; i++)
            {
                var stack = i < items.Count ? items[i] : null;
                slots[i].SetItem(stack);
                slots[i].SetSelected(i == selectedSlotIndex);

                if (stack != null && stack.item != null)
                {
                    if (bestWeapon == null && stack.item is WeaponData) bestWeapon = stack.item;
                    if (bestTool == null && stack.item.itemCategory == ItemCategory.Tool) bestTool = stack.item;
                }
            }

            if (activeWeaponIcon != null)
            {
                activeWeaponIcon.enabled = bestWeapon != null && bestWeapon.icon != null;
                activeWeaponIcon.sprite = bestWeapon?.icon;
            }
            if (activeToolIcon != null)
            {
                activeToolIcon.enabled = bestTool != null && bestTool.icon != null;
                activeToolIcon.sprite = bestTool?.icon;
            }
        }

        public void RefreshProfile()
        {
            var dp = DungeonPlayer.Instance;
            var sgm = SaveGameManager.Instance;
            var meta = sgm != null ? sgm.ActiveMetadata : null;

            string pName = dp?.Data != null && !string.IsNullOrWhiteSpace(dp.Data.playerName)
                ? dp.Data.playerName
                : (meta != null && !string.IsNullOrWhiteSpace(meta.playerName) ? meta.playerName : LocalizationManager.Get("load.legacy_player"));

            string fName = dp?.Data != null && !string.IsNullOrWhiteSpace(dp.Data.farmName)
                ? dp.Data.farmName
                : (meta != null && !string.IsNullOrWhiteSpace(meta.farmName) ? meta.farmName : LocalizationManager.Get("load.legacy_farm"));

            if (playerNameText != null) playerNameText.text = pName;
            if (farmNameText != null) farmNameText.text = fName;

            int money = dp != null && dp.Currency != null ? dp.Currency.Money : (meta != null ? meta.money : 0);
            if (fundsText != null)
                fundsText.text = LocalizationManager.Format("inv.your_funds", LocalizationManager.FormatMoney(money));

            long earnings = SkillManager.Instance != null ? SkillManager.Instance.Statistics.totalFarmEarnings : 0;
            if (earningsText != null)
                earningsText.text = LocalizationManager.Format("inv.farm_earnings", LocalizationManager.FormatMoney((int)Mathf.Clamp(earnings, 0, int.MaxValue)));

            var clock = FarmGameTime.Instance;
            if (dateText != null)
            {
                if (clock != null)
                    dateText.text = LocalizationManager.FormatSaveDate(clock.Day, clock.Season, clock.Date.year);
                else if (meta != null)
                    dateText.text = LocalizationManager.FormatSaveDate(meta.day, (SeasonType)meta.season, meta.year);
            }

            RefreshPortraitSprite(dp, meta);
        }

        private void RefreshPortraitSprite(DungeonPlayer dp, SaveSlotMetadata meta)
        {
            if (portraitImage == null) return;
            Sprite resolved = ResolveFarmerPortrait(dp, meta);
            portraitImage.sprite = resolved;
            portraitImage.enabled = resolved != null;
        }

        public static Sprite ResolveFarmerPortrait(DungeonPlayer dp, SaveSlotMetadata meta)
        {
            CharacterAppearanceData app = null;
            if (dp?.Data != null && dp.Data.hasAppearance && dp.Data.appearance != null && dp.Data.appearance.useCustomAppearance)
                app = dp.Data.appearance;
            else if (meta?.appearance != null && meta.appearance.useCustomAppearance)
                app = meta.appearance;

            if (app != null)
            {
                var set = FarmerSpriteComposer.Compose(app);
                if (set != null && set.Portrait != null) return set.Portrait;
            }

            if (dp != null)
            {
                var body = dp.transform.Find("Visual/Body")?.GetComponent<SpriteRenderer>();
                if (body != null && body.sprite != null) return body.sprite;
            }

            // Fallback default composed farmer portrait
            var fallback = FarmerSpriteComposer.Compose(CharacterAppearanceData.CreateDefault());
            return fallback?.Portrait;
        }

        private void HandleSlotSelected(StardewInventorySlotUI slot)
        {
            selectedSlotIndex = slot.SlotIndex;
            boundInventoryUI?.SelectSlot(selectedSlotIndex);
            if (selectedSlotIndex < 7 && boundHotbar != null)
                boundHotbar.SelectSlot(selectedSlotIndex);
            RefreshSlots();
        }

        private void HandleSlotHovered(StardewInventorySlotUI slot)
        {
            if (slot.Stack != null && slot.Stack.item != null)
                showTooltip?.Invoke(slot.Stack, slot.transform.position);
            else
                hideTooltip?.Invoke();
        }

        private void HandleSlotUnhovered(StardewInventorySlotUI slot)
        {
            hideTooltip?.Invoke();
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            StardewInventorySlotUI.CancelDrag();
            hideTooltip?.Invoke();
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (boundInventory != null) boundInventory.OnInventoryChanged -= RefreshSlots;
        }
    }
}

// ============================================================================
// [CHỨC NĂNG]: SkillsTabView — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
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
    /// Tab 1: Stardew Valley inspired Skills Progression tab.
    /// Left: Character Portrait, Name, Total Skill Levels.
    /// Right: Farming, Mining, Fishing, Combat rows with pixel icons, 10 Stardew level pips
    /// (4 small + big Lv5 + 4 small + big Lv10), level readout, EXP bar, and specialization badge.
    /// Bottom Inset ("Skill Details"): Detailed breakdown of the clicked skill (Level, EXP,
    /// Passive Bonus <= 50%, Active Specializations, Next Milestone, and pending choice trigger).
    /// </summary>
    public sealed class SkillsTabView : MonoBehaviour
    {
        private sealed class SkillRowWidgets
        {
            public SkillType Skill;
            public Button RowButton;
            public Image RowHighlight;
            public Image IconImage;
            public TextMeshProUGUI NameText;
            public Image[] Pips = new Image[10];
            public TextMeshProUGUI LevelText;
            public Image ExpFill;
            public TextMeshProUGUI ExpText;
            public GameObject PendingBadge;
            public TextMeshProUGUI BonusBadgeText;
        }

        private StardewMenuSprites sprites;
        private Action<SkillType, int> onOpenSpecializationPicker;

        private Image portraitImage;
        private TextMeshProUGUI playerNameText;
        private TextMeshProUGUI totalLevelsText;

        private readonly List<SkillRowWidgets> rows = new();
        private SkillType selectedSkill = SkillType.Farming;

        // Bottom Skill Details panel
        private Image detailIcon;
        private TextMeshProUGUI detailTitle;
        private TextMeshProUGUI detailLevelExp;
        private TextMeshProUGUI detailPassive;
        private TextMeshProUGUI detailNextMilestone;
        private TextMeshProUGUI detailSpecSummary;
        private TextMeshProUGUI detailDesc;
        private Button chooseSpecButton;
        private int pendingDetailMilestone;

        public static SkillsTabView Create(Transform parent, StardewMenuSprites sprites, Action<SkillType, int> onChooseSpecRequested)
        {
            var go = new GameObject("SkillsTabView", typeof(RectTransform), typeof(SkillsTabView));
            go.transform.SetParent(parent, false);
            MenuThemeFactory.StretchFull(go.GetComponent<RectTransform>());
            var view = go.GetComponent<SkillsTabView>();
            view.sprites = sprites;
            view.onOpenSpecializationPicker = onChooseSpecRequested;
            view.BuildLayout();
            return view;
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            SkillManager.OnSkillsChanged += Refresh;
            Refresh();
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            SkillManager.OnSkillsChanged -= Refresh;
        }

        private void BuildLayout()
        {
            var root = (RectTransform)transform;

            // --- TOP SECTION (Left Portrait + Right Skill Rows) ---
            var topArea = MenuThemeFactory.CreateUIObject("SkillsTopArea", root);
            topArea.anchorMin = new Vector2(0f, 0.36f);
            topArea.anchorMax = new Vector2(1f, 1f);
            topArea.offsetMin = new Vector2(6f, 8f);
            topArea.offsetMax = new Vector2(-6f, -12f);

            // Left portrait column
            var leftCol = MenuThemeFactory.CreateUIObject("PortraitCol", topArea);
            leftCol.anchorMin = new Vector2(0f, 0f);
            leftCol.anchorMax = new Vector2(0f, 1f);
            leftCol.pivot = new Vector2(0f, 0.5f);
            leftCol.anchoredPosition = new Vector2(12f, 0f);
            leftCol.sizeDelta = new Vector2(204f, 0f);

            var portFrameRt = MenuThemeFactory.CreateUIObject("PortraitFrame", leftCol);
            portFrameRt.anchorMin = new Vector2(0.5f, 1f);
            portFrameRt.anchorMax = new Vector2(0.5f, 1f);
            portFrameRt.pivot = new Vector2(0.5f, 1f);
            portFrameRt.anchoredPosition = new Vector2(0f, -14f);
            portFrameRt.sizeDelta = new Vector2(154f, 220f);
            var portFrameImg = portFrameRt.gameObject.AddComponent<Image>();
            portFrameImg.sprite = sprites != null ? sprites.portraitFrame9Slice : null;
            portFrameImg.type = portFrameImg.sprite != null && portFrameImg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            portFrameImg.pixelsPerUnitMultiplier = 2.0f;
            portFrameImg.color = portFrameImg.sprite != null ? Color.white : new Color(0.50f, 0.25f, 0.10f, 1f);
            portFrameImg.raycastTarget = false;

            var skyRt = MenuThemeFactory.CreateUIObject("SkyBg", portFrameRt);
            MenuThemeFactory.StretchFull(skyRt, 10f, 10f);
            var skyImg = skyRt.gameObject.AddComponent<Image>();
            skyImg.sprite = sprites != null ? sprites.portraitBackground : null;
            skyImg.color = skyImg.sprite != null ? Color.white : new Color(0.45f, 0.72f, 0.94f, 1f);
            skyImg.raycastTarget = false;

            var farmerRt = MenuThemeFactory.CreateUIObject("Farmer", skyRt);
            farmerRt.anchorMin = farmerRt.anchorMax = farmerRt.pivot = new Vector2(0.5f, 0.5f);
            farmerRt.anchoredPosition = new Vector2(0f, -8f);
            farmerRt.sizeDelta = new Vector2(114f, 170f);
            portraitImage = farmerRt.gameObject.AddComponent<Image>();
            portraitImage.preserveAspect = true;
            portraitImage.raycastTarget = false;

            playerNameText = MenuThemeFactory.CreateText("Name", leftCol, "Farmer", 26f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            playerNameText.fontStyle = FontStyles.Bold;
            var pnRt = playerNameText.rectTransform;
            pnRt.anchorMin = new Vector2(0f, 1f);
            pnRt.anchorMax = new Vector2(1f, 1f);
            pnRt.pivot = new Vector2(0.5f, 1f);
            pnRt.anchoredPosition = new Vector2(0f, -242f);
            pnRt.sizeDelta = new Vector2(0f, 34f);

            totalLevelsText = MenuThemeFactory.CreateText("TotalLevels", leftCol, "0 / 40", 19f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkMuted);
            var tlRt = totalLevelsText.rectTransform;
            tlRt.anchorMin = new Vector2(0f, 1f);
            tlRt.anchorMax = new Vector2(1f, 1f);
            tlRt.pivot = new Vector2(0.5f, 1f);
            tlRt.anchoredPosition = new Vector2(0f, -280f);
            tlRt.sizeDelta = new Vector2(0f, 44f);

            // Right skill rows container
            var rowsArea = MenuThemeFactory.CreateUIObject("SkillRows", topArea);
            rowsArea.anchorMin = new Vector2(0f, 0f);
            rowsArea.anchorMax = new Vector2(1f, 1f);
            rowsArea.offsetMin = new Vector2(224f, 10f);
            rowsArea.offsetMax = new Vector2(-8f, -10f);
            var vlg = rowsArea.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            SkillType[] order = { SkillType.Farming, SkillType.Mining, SkillType.Fishing, SkillType.Combat };
            foreach (var skill in order)
            {
                rows.Add(BuildSkillRow(rowsArea, skill));
            }

            // --- BOTTOM SECTION: SKILL DETAILS BOX (matching Reference Image 2's Wallet/Details Box) ---
            var detailsFrame = MenuThemeFactory.CreateUIObject("SkillDetailsBox", root);
            detailsFrame.anchorMin = new Vector2(0f, 0f);
            detailsFrame.anchorMax = new Vector2(1f, 0.36f);
            detailsFrame.offsetMin = new Vector2(8f, 8f);
            detailsFrame.offsetMax = new Vector2(-8f, -12f);
            var dfImg = detailsFrame.gameObject.AddComponent<Image>();
            dfImg.sprite = sprites != null ? sprites.menuInset9Slice : null;
            dfImg.type = dfImg.sprite != null && dfImg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            dfImg.pixelsPerUnitMultiplier = 2.0f;
            dfImg.color = dfImg.sprite != null ? Color.white : new Color(0.95f, 0.84f, 0.62f, 1f);
            dfImg.raycastTarget = false;

            // Floating tab-like title plaque on top-left of details box (like "Wallet" in Ref Image 2!)
            var plaqueRt = MenuThemeFactory.CreateUIObject("DetailsHeaderPlaque", detailsFrame);
            plaqueRt.anchorMin = new Vector2(0f, 1f);
            plaqueRt.anchorMax = new Vector2(0f, 1f);
            plaqueRt.pivot = new Vector2(0f, 0.5f);
            plaqueRt.anchoredPosition = new Vector2(22f, 2f);
            plaqueRt.sizeDelta = new Vector2(210f, 34f);
            var plaqueImg = plaqueRt.gameObject.AddComponent<Image>();
            plaqueImg.sprite = sprites != null ? sprites.woodFrame9Slice : null;
            plaqueImg.type = plaqueImg.sprite != null && plaqueImg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            plaqueImg.pixelsPerUnitMultiplier = 2.8f;
            plaqueImg.color = plaqueImg.sprite != null ? Color.white : new Color(0.86f, 0.62f, 0.34f, 1f);
            plaqueImg.raycastTarget = false;
            var plaqueLabel = MenuThemeFactory.CreateText("PlaqueTitle", plaqueRt, "Skill Details", 18f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark, "skill.details_header");
            plaqueLabel.fontStyle = FontStyles.Bold;
            MenuThemeFactory.StretchFull(plaqueLabel.rectTransform, 6f, 2f);

            // Details interior
            var detIconRt = MenuThemeFactory.CreateUIObject("DetailIcon", detailsFrame);
            detIconRt.anchorMin = new Vector2(0f, 0.5f);
            detIconRt.anchorMax = new Vector2(0f, 0.5f);
            detIconRt.pivot = new Vector2(0f, 0.5f);
            detIconRt.anchoredPosition = new Vector2(22f, -4f);
            detIconRt.sizeDelta = new Vector2(64f, 64f);
            detailIcon = detIconRt.gameObject.AddComponent<Image>();
            detailIcon.preserveAspect = true;
            detailIcon.raycastTarget = false;

            var textCol = MenuThemeFactory.CreateUIObject("DetailTextCol", detailsFrame);
            textCol.anchorMin = new Vector2(0f, 0f);
            textCol.anchorMax = new Vector2(1f, 1f);
            textCol.offsetMin = new Vector2(102f, 10f);
            textCol.offsetMax = new Vector2(-18f, -22f);
            var dv = textCol.gameObject.AddComponent<VerticalLayoutGroup>();
            dv.spacing = 3f;
            dv.childControlWidth = true;
            dv.childControlHeight = true;
            dv.childForceExpandWidth = true;
            dv.childForceExpandHeight = false;

            var headerLine = MenuThemeFactory.CreateUIObject("HeaderLine", textCol);
            headerLine.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;
            var hl = headerLine.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 16f;
            hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = false;
            hl.childControlHeight = true;

            detailTitle = MenuThemeFactory.CreateText("DetailTitle", headerLine, "Farming", 24f,
                TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark);
            detailTitle.fontStyle = FontStyles.Bold;
            detailTitle.gameObject.AddComponent<LayoutElement>().preferredWidth = 220f;

            detailLevelExp = MenuThemeFactory.CreateText("DetailLevelExp", headerLine, "Level 0 / 10  •  EXP: 0 / 40", 19f,
                TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkMuted);
            detailLevelExp.fontStyle = FontStyles.Bold;
            detailLevelExp.gameObject.AddComponent<LayoutElement>().preferredWidth = 360f;

            detailPassive = MenuThemeFactory.CreateText("DetailPassive", textCol, "", 19f,
                TextAlignmentOptions.MidlineLeft, new Color(0.16f, 0.42f, 0.14f, 1f));
            detailPassive.fontStyle = FontStyles.Bold;
            detailPassive.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

            detailSpecSummary = MenuThemeFactory.CreateText("DetailSpecs", textCol, "", 18f,
                TextAlignmentOptions.MidlineLeft, new Color(0.54f, 0.25f, 0.06f, 1f));
            detailSpecSummary.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

            detailNextMilestone = MenuThemeFactory.CreateText("DetailNext", textCol, "", 17f,
                TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark);
            detailNextMilestone.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            detailDesc = MenuThemeFactory.CreateText("DetailDesc", textCol, "", 16f,
                TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkMuted);
            detailDesc.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            // Prominent button to open Specialization picker if Lv5 or Lv10 choice is pending
            chooseSpecButton = MenuThemeFactory.CreateButton("ChooseSpecBtn", detailsFrame, "skill.choose_now", "CHOOSE SPECIALIZATION!",
                () =>
                {
                    if (pendingDetailMilestone == 5 || pendingDetailMilestone == 10)
                        onOpenSpecializationPicker?.Invoke(selectedSkill, pendingDetailMilestone);
                },
                CozyButtonStyle.Accent, 18f, new Vector2(230f, 44f));
            var csRt = chooseSpecButton.GetComponent<RectTransform>();
            csRt.anchorMin = new Vector2(1f, 1f);
            csRt.anchorMax = new Vector2(1f, 1f);
            csRt.pivot = new Vector2(1f, 1f);
            csRt.anchoredPosition = new Vector2(-18f, -14f);
            chooseSpecButton.gameObject.SetActive(false);
        }

        private SkillRowWidgets BuildSkillRow(Transform parent, SkillType skill)
        {
            var rowRt = MenuThemeFactory.CreateUIObject($"SkillRow_{skill}", parent);
            rowRt.gameObject.AddComponent<LayoutElement>().preferredHeight = 82f;

            var rowBg = rowRt.gameObject.AddComponent<Image>();
            rowBg.color = new Color(0.95f, 0.80f, 0.52f, 0.01f);
            rowBg.raycastTarget = true;

            var btn = rowRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = rowBg;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                UIAudioController.PlayClick();
                selectedSkill = skill;
                Refresh();
            });

            // Skill Name (left-aligned, single-line)
            var nameTxt = MenuThemeFactory.CreateText("SkillName", rowRt, skill.ToString(), 24f,
                TextAlignmentOptions.MidlineRight, MenuThemeFactory.InkDark);
            nameTxt.fontStyle = FontStyles.Bold;
            nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var nrt = nameTxt.rectTransform;
            nrt.anchorMin = new Vector2(0f, 0.5f);
            nrt.anchorMax = new Vector2(0f, 0.5f);
            nrt.pivot = new Vector2(0f, 0.5f);
            nrt.anchoredPosition = new Vector2(4f, 12f);
            nrt.sizeDelta = new Vector2(168f, 34f);

            // Pixel Skill Icon (42x42)
            var iconRt = MenuThemeFactory.CreateUIObject("Icon", rowRt);
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(182f, 12f);
            iconRt.sizeDelta = new Vector2(42f, 42f);
            var iconImg = iconRt.gameObject.AddComponent<Image>();
            iconImg.sprite = sprites != null ? sprites.GetSkillIcon(skill) : null;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            // 10 Authentic Stardew Level Pips (Lv 1..4 small, Lv 5 big, Lv 6..9 small, Lv 10 big)
            var pipsRt = MenuThemeFactory.CreateUIObject("Pips", rowRt);
            pipsRt.anchorMin = new Vector2(0f, 0.5f);
            pipsRt.anchorMax = new Vector2(0f, 0.5f);
            pipsRt.pivot = new Vector2(0f, 0.5f);
            pipsRt.anchoredPosition = new Vector2(238f, 12f);
            pipsRt.sizeDelta = new Vector2(450f, 38f);
            var ph = pipsRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            ph.spacing = 7f;
            ph.childAlignment = TextAnchor.MiddleLeft;
            ph.childControlWidth = false;
            ph.childControlHeight = false;

            var widgets = new SkillRowWidgets
            {
                Skill = skill,
                RowButton = btn,
                RowHighlight = rowBg,
                IconImage = iconImg,
                NameText = nameTxt
            };

            for (int i = 0; i < 10; i++)
            {
                bool isBig = (i == 4 || i == 9);
                var pRt = MenuThemeFactory.CreateUIObject($"Pip_{i + 1}", pipsRt);
                pRt.sizeDelta = isBig ? new Vector2(54f, 36f) : new Vector2(30f, 36f);
                var pImg = pRt.gameObject.AddComponent<Image>();
                pImg.sprite = isBig ? sprites?.pipBigEmpty : sprites?.pipSmallEmpty;
                pImg.preserveAspect = false;
                pImg.raycastTarget = false;
                widgets.Pips[i] = pImg;
            }

            // Current Level Number (bold retro Stardew digits to the right of pips)
            var lvTxt = MenuThemeFactory.CreateText("LevelNum", rowRt, "0", 34f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            lvTxt.fontStyle = FontStyles.Bold;
            var lrt = lvTxt.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0.5f);
            lrt.anchorMax = new Vector2(0f, 0.5f);
            lrt.pivot = new Vector2(0f, 0.5f);
            lrt.anchoredPosition = new Vector2(704f, 12f);
            lrt.sizeDelta = new Vector2(64f, 40f);
            widgets.LevelText = lvTxt;

            // EXP Progress Bar underneath pips
            var trackRt = MenuThemeFactory.CreateUIObject("ExpTrack", rowRt);
            trackRt.anchorMin = new Vector2(0f, 0.5f);
            trackRt.anchorMax = new Vector2(0f, 0.5f);
            trackRt.pivot = new Vector2(0f, 0.5f);
            trackRt.anchoredPosition = new Vector2(238f, -21f);
            trackRt.sizeDelta = new Vector2(448f, 16f);
            var trackImg = trackRt.gameObject.AddComponent<Image>();
            trackImg.color = new Color(0.36f, 0.21f, 0.11f, 0.85f);
            trackImg.raycastTarget = false;

            var fillRt = MenuThemeFactory.CreateUIObject("ExpFill", trackRt);
            MenuThemeFactory.StretchFull(fillRt, 2f, 2f);
            var fillImg = fillRt.gameObject.AddComponent<Image>();
            fillImg.color = new Color(0.42f, 0.78f, 0.24f, 1f);
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0f;
            fillImg.raycastTarget = false;
            widgets.ExpFill = fillImg;

            var expTxt = MenuThemeFactory.CreateText("ExpReadout", rowRt, "0 / 40", 17f,
                TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkMuted);
            expTxt.fontStyle = FontStyles.Bold;
            expTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var ert = expTxt.rectTransform;
            ert.anchorMin = new Vector2(0f, 0.5f);
            ert.anchorMax = new Vector2(0f, 0.5f);
            ert.pivot = new Vector2(0f, 0.5f);
            ert.anchoredPosition = new Vector2(700f, -21f);
            ert.sizeDelta = new Vector2(140f, 24f);
            widgets.ExpText = expTxt;

            // Passive Bonus summary / Coming Soon pill under skill name
            var bonusTxt = MenuThemeFactory.CreateText("BonusPill", rowRt, "", 16f,
                TextAlignmentOptions.MidlineRight, new Color(0.18f, 0.44f, 0.16f, 1f));
            bonusTxt.fontStyle = FontStyles.Bold;
            bonusTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var brt = bonusTxt.rectTransform;
            brt.anchorMin = new Vector2(0f, 0.5f);
            brt.anchorMax = new Vector2(0f, 0.5f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.anchoredPosition = new Vector2(4f, -19f);
            brt.sizeDelta = new Vector2(218f, 24f);
            widgets.BonusBadgeText = bonusTxt;

            // Pending Specialization [!] badge
            var badgeGo = new GameObject("PendingSpecBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(rowRt, false);
            var bgrt = badgeGo.GetComponent<RectTransform>();
            bgrt.anchorMin = new Vector2(1f, 0.5f);
            bgrt.anchorMax = new Vector2(1f, 0.5f);
            bgrt.pivot = new Vector2(1f, 0.5f);
            bgrt.anchoredPosition = new Vector2(-6f, 8f);
            bgrt.sizeDelta = new Vector2(28f, 28f);
            var bgImg = badgeGo.GetComponent<Image>();
            bgImg.sprite = sprites?.smallGoldStar;
            bgImg.color = bgImg.sprite != null ? Color.white : new Color(1f, 0.80f, 0.18f, 1f);
            bgImg.raycastTarget = false;
            badgeGo.SetActive(false);
            widgets.PendingBadge = badgeGo;

            return widgets;
        }

        public void Refresh()
        {
            var mgr = SkillManager.EnsureInstance();
            var cfg = mgr.Config;
            var dp = DungeonPlayer.Instance;
            var meta = SaveGameManager.Instance?.ActiveMetadata;

            if (portraitImage != null)
            {
                var sprite = InventoryTabView.ResolveFarmerPortrait(dp, meta);
                portraitImage.sprite = sprite;
                portraitImage.enabled = sprite != null;
            }

            if (playerNameText != null)
            {
                string pName = dp?.Data != null && !string.IsNullOrWhiteSpace(dp.Data.playerName)
                    ? dp.Data.playerName
                    : (meta != null && !string.IsNullOrWhiteSpace(meta.playerName) ? meta.playerName : LocalizationManager.Get("load.legacy_player"));
                playerNameText.text = pName;
            }

            if (totalLevelsText != null)
                totalLevelsText.text = LocalizationManager.Format("skill.total_levels", mgr.GetTotalSkillLevels());

            foreach (var row in rows)
            {
                var snap = mgr.GetSnapshot(row.Skill);
                var def = cfg.GetSkillDefinition(row.Skill);

                row.NameText.text = LocalizationManager.Get(def?.nameKey ?? $"skill.{row.Skill.ToString().ToLowerInvariant()}");
                row.LevelText.text = snap.level.ToString();
                row.RowHighlight.color = row.Skill == selectedSkill
                    ? new Color(0.95f, 0.72f, 0.34f, 0.42f)
                    : new Color(0.95f, 0.80f, 0.52f, 0.01f);

                for (int i = 0; i < 10; i++)
                {
                    bool filled = i < snap.level;
                    bool isBig = (i == 4 || i == 9);
                    row.Pips[i].sprite = isBig
                        ? (filled ? sprites?.pipBigFilled : sprites?.pipBigEmpty)
                        : (filled ? sprites?.pipSmallFilled : sprites?.pipSmallEmpty);
                    row.Pips[i].color = row.Pips[i].sprite != null
                        ? Color.white
                        : (filled ? (isBig ? new Color(0.96f, 0.72f, 0.14f) : new Color(0.84f, 0.18f, 0.22f)) : new Color(0.76f, 0.56f, 0.30f));
                }

                row.ExpFill.fillAmount = snap.ProgressNormalized;
                row.ExpText.text = snap.IsMaxLevel
                    ? LocalizationManager.Get("skill.exp_max")
                    : $"{snap.currentExp} / {snap.requiredExp}";

                bool hasPending = snap.pendingLevel5Choice || snap.pendingLevel10Choice;
                if (row.PendingBadge != null) row.PendingBadge.SetActive(hasPending);

                if (def != null && !def.isImplemented)
                {
                    row.BonusBadgeText.text = LocalizationManager.Get("skill.coming_soon_badge");
                    row.BonusBadgeText.color = MenuThemeFactory.InkMuted;
                }
                else
                {
                    int bonusPct = Mathf.RoundToInt(mgr.GetBonusDropChance(row.Skill) * 100f);
                    row.BonusBadgeText.text = bonusPct > 0 ? $"+{bonusPct}% Bonus" : (snap.level >= 1 ? "Unlocked" : "");
                    row.BonusBadgeText.color = new Color(0.18f, 0.44f, 0.16f, 1f);
                }
            }

            RefreshSelectedDetails(mgr, cfg);
        }

        private void RefreshSelectedDetails(SkillManager mgr, SkillSystemConfig cfg)
        {
            var snap = mgr.GetSnapshot(selectedSkill);
            var def = cfg.GetSkillDefinition(selectedSkill);

            if (detailIcon != null)
            {
                var badge = sprites?.GetSkillBadge(selectedSkill) ?? sprites?.GetSkillIcon(selectedSkill);
                detailIcon.sprite = badge;
                detailIcon.enabled = badge != null;
            }

            string skillName = LocalizationManager.Get(def?.nameKey ?? $"skill.{selectedSkill.ToString().ToLowerInvariant()}");
            if (detailTitle != null)
                detailTitle.text = skillName + (def != null && !def.isImplemented ? $" ({LocalizationManager.Get("skill.coming_soon_badge")})" : "");

            if (detailLevelExp != null)
            {
                string lvStr = LocalizationManager.Format("skill.level_label", snap.level);
                string expStr = snap.IsMaxLevel
                    ? LocalizationManager.Get("skill.exp_max")
                    : LocalizationManager.Format("skill.exp_label", snap.currentExp, snap.requiredExp);
                detailLevelExp.text = $"{lvStr}   •   {expStr}";
            }

            if (detailPassive != null)
            {
                int bonusPct = Mathf.RoundToInt(mgr.GetBonusDropChance(selectedSkill) * 100f);
                string passiveKey = selectedSkill switch
                {
                    SkillType.Farming => "skill.passive_farming",
                    SkillType.Mining => "skill.passive_mining",
                    SkillType.Combat => "skill.passive_combat",
                    _ => "skill.passive_fishing"
                };
                detailPassive.text = LocalizationManager.Format(passiveKey, bonusPct);
            }

            if (detailSpecSummary != null)
            {
                var parts = new List<string>();
                if (snap.level5Spec != SpecializationId.None)
                {
                    var s5 = cfg.GetSpecialization(snap.level5Spec);
                    if (s5 != null) parts.Add($"Lv5: {LocalizationManager.Get(s5.nameKey)} ({LocalizationManager.Get(s5.descKey)})");
                }
                if (snap.level10Spec != SpecializationId.None)
                {
                    var s10 = cfg.GetSpecialization(snap.level10Spec);
                    if (s10 != null) parts.Add($"Lv10: {LocalizationManager.Get(s10.nameKey)} ({LocalizationManager.Get(s10.descKey)})");
                }
                detailSpecSummary.text = parts.Count > 0
                    ? $"{LocalizationManager.Get("skill.spec_active")}: {string.Join("  |  ", parts)}"
                    : $"{LocalizationManager.Get("skill.spec_active")}: {LocalizationManager.Get("skill.spec_none")}";
            }

            if (detailNextMilestone != null)
            {
                if (snap.IsMaxLevel)
                {
                    detailNextMilestone.text = LocalizationManager.Get("skill.exp_max");
                }
                else
                {
                    int nextLv = snap.level + 1;
                    string unlockText;
                    if (nextLv == 1) unlockText = LocalizationManager.Get("skill.unlock_lv1");
                    else if (nextLv == 5 || nextLv == 10) unlockText = LocalizationManager.Get("skill.unlock_spec");
                    else
                    {
                        int nextPct = Mathf.RoundToInt(cfg.GetBasePassiveDropChance(selectedSkill, nextLv) * 100f);
                        unlockText = LocalizationManager.Format("skill.unlock_bonus", nextPct);
                    }
                    detailNextMilestone.text = LocalizationManager.Format("skill.next_milestone", nextLv, unlockText);
                }
            }

            if (detailDesc != null)
                detailDesc.text = LocalizationManager.Get(def?.descKey ?? "");

            pendingDetailMilestone = snap.pendingLevel5Choice ? 5 : (snap.pendingLevel10Choice ? 10 : 0);
            if (chooseSpecButton != null)
                chooseSpecButton.gameObject.SetActive(pendingDetailMilestone > 0);
        }
    }
}

// ============================================================================
// [CHỨC NĂNG]: SkillNotificationOverlay — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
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
    /// Always-on unscaled Stardew-styled notification & progression overlay:
    /// 1. Subtle floating EXP gain toast (+EXP + live bar)
    /// 2. Stardew "Level Up" popup (matching Reference Image 4)
    /// 3. Mandatory Stardew Level 5 / Level 10 Specialization Selection Modal (matching Reference Image 3)
    /// </summary>
    public sealed class SkillNotificationOverlay : MonoBehaviour
    {
        public static SkillNotificationOverlay Instance { get; private set; }
        public static bool IsSpecializationModalOpen => Instance != null && Instance.specModalRoot != null && Instance.specModalRoot.activeSelf;
        public static bool IsLevelUpPopupOpen => Instance != null && Instance.levelUpRoot != null && Instance.levelUpRoot.activeSelf;

        private StardewMenuSprites sprites;
        private Canvas overlayCanvas;

        // 1. EXP Gain Toast
        private RectTransform expToastRoot;
        private CanvasGroup expToastGroup;
        private Image expToastIcon;
        private TextMeshProUGUI expToastText;
        private Image expToastFill;
        private float expToastTimer;

        // 2. Level Up Popup (Stardew Reference Image 4)
        private GameObject levelUpRoot;
        private Image lvIconLeft, lvIconRight;
        private TextMeshProUGUI lvTitleText;
        private TextMeshProUGUI lvDetailsText;
        private readonly Queue<(SkillType skill, int level)> levelUpQueue = new();

        // 3. Specialization Selection Modal (Stardew Reference Image 3)
        private GameObject specModalRoot;
        private Image specIconLeft, specIconRight;
        private TextMeshProUGUI specHeaderText;
        private TextMeshProUGUI specSubHeaderText;
        private Button specBtnA, specBtnB;
        private Image specIconA, specIconB;
        private TextMeshProUGUI specTitleA, specDescA;
        private TextMeshProUGUI specTitleB, specDescB;
        private SkillType activeSpecSkill;
        private int activeSpecMilestone;
        private SpecializationId optionAId, optionBId;
        private bool pausedTimeForSpec;
        private float savedTimeScale = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public static SkillNotificationOverlay Create(Transform parent, StardewMenuSprites sprites)
        {
            var go = new GameObject("SkillNotificationOverlay", typeof(SkillNotificationOverlay));
            if (parent != null) go.transform.SetParent(parent, false);
            var ctrl = go.GetComponent<SkillNotificationOverlay>();
            ctrl.sprites = sprites;
            ctrl.BuildUI();
            return ctrl;
        }

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            SkillManager.OnExpGained += HandleExpGained;
            SkillManager.OnLevelUp += HandleLevelUp;
            SkillManager.OnSpecializationUnlocked += HandleSpecializationUnlocked;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            SkillManager.OnExpGained -= HandleExpGained;
            SkillManager.OnLevelUp -= HandleLevelUp;
            SkillManager.OnSpecializationUnlocked -= HandleSpecializationUnlocked;
            RestoreTimeScaleIfNeeded();
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            RestoreTimeScaleIfNeeded();
        }

        private void BuildUI()
        {
            overlayCanvas = MenuThemeFactory.CreateOverlayCanvas("SkillOverlayCanvas", 28000, transform);
            overlayCanvas.pixelPerfect = true;
            var root = overlayCanvas.transform;

            BuildExpToast(root);
            BuildLevelUpPopup(root);
            BuildSpecializationModal(root);
        }

        private void BuildExpToast(Transform parent)
        {
            expToastRoot = MenuThemeFactory.CreateUIObject("ExpToast", parent);
            expToastRoot.anchorMin = new Vector2(0.5f, 1f);
            expToastRoot.anchorMax = new Vector2(0.5f, 1f);
            expToastRoot.pivot = new Vector2(0.5f, 1f);
            expToastRoot.anchoredPosition = new Vector2(0f, -18f);
            expToastRoot.sizeDelta = new Vector2(360f, 58f);

            var bg = expToastRoot.gameObject.AddComponent<Image>();
            bg.sprite = sprites?.woodFrame9Slice;
            bg.type = bg.sprite != null && bg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            bg.pixelsPerUnitMultiplier = 2.6f;
            bg.color = bg.sprite != null ? Color.white : new Color(0.95f, 0.82f, 0.56f, 0.96f);
            bg.raycastTarget = false;

            expToastGroup = expToastRoot.gameObject.AddComponent<CanvasGroup>();
            expToastGroup.blocksRaycasts = false;
            expToastGroup.alpha = 0f;

            var iconRt = MenuThemeFactory.CreateUIObject("Icon", expToastRoot);
            iconRt.anchorMin = iconRt.anchorMax = iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(16f, 0f);
            iconRt.sizeDelta = new Vector2(32f, 32f);
            expToastIcon = iconRt.gameObject.AddComponent<Image>();
            expToastIcon.preserveAspect = true;
            expToastIcon.raycastTarget = false;

            expToastText = MenuThemeFactory.CreateText("Text", expToastRoot, "+18 Farming EXP", 19f,
                TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark);
            expToastText.fontStyle = FontStyles.Bold;
            var trt = expToastText.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(58f, -34f);
            trt.offsetMax = new Vector2(-16f, -8f);

            var barTrack = MenuThemeFactory.CreateUIObject("BarTrack", expToastRoot);
            barTrack.anchorMin = new Vector2(0f, 0f);
            barTrack.anchorMax = new Vector2(1f, 0f);
            barTrack.pivot = new Vector2(0.5f, 0f);
            barTrack.offsetMin = new Vector2(58f, 10f);
            barTrack.offsetMax = new Vector2(-16f, 20f);
            barTrack.gameObject.AddComponent<Image>().color = new Color(0.36f, 0.21f, 0.11f, 0.85f);

            var fillRt = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("Fill", barTrack), 2f, 2f);
            expToastFill = fillRt.gameObject.AddComponent<Image>();
            expToastFill.color = new Color(0.42f, 0.80f, 0.25f, 1f);
            expToastFill.type = Image.Type.Filled;
            expToastFill.fillMethod = Image.FillMethod.Horizontal;
            expToastFill.raycastTarget = false;

            expToastRoot.gameObject.SetActive(false);
        }

        private void BuildLevelUpPopup(Transform parent)
        {
            levelUpRoot = MenuThemeFactory.CreateDimBackdrop("LevelUpBackdrop", parent, new Color(0.05f, 0.04f, 0.06f, 0.50f)).gameObject;

            var card = CreateStardewWindow("LevelUpWindow", levelUpRoot.transform, 720f, 340f);
            card.gameObject.AddComponent<CanvasGroup>();
            card.gameObject.AddComponent<CozyPanelAnimator>();

            // Floating "Level Up" pixel art banner above window (exact Stardew Reference Image 4!)
            CreateLevelUpBanner(card, 38f);

            // Flanking Skill Icons
            lvIconLeft = CreateFlankingIcon(card, -260f, 88f);
            lvIconRight = CreateFlankingIcon(card, 260f, 88f);

            lvTitleText = MenuThemeFactory.CreateText("LevelTitle", card, "Level 1 Farming", 34f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            lvTitleText.fontStyle = FontStyles.Bold;
            var ltRt = lvTitleText.rectTransform;
            ltRt.anchorMin = ltRt.anchorMax = ltRt.pivot = new Vector2(0.5f, 1f);
            ltRt.anchoredPosition = new Vector2(0f, -48f);
            ltRt.sizeDelta = new Vector2(440f, 48f);

            lvDetailsText = MenuThemeFactory.CreateText("LevelDetails", card, "", 23f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            var ldRt = lvDetailsText.rectTransform;
            ldRt.anchorMin = new Vector2(0f, 0f);
            ldRt.anchorMax = new Vector2(1f, 1f);
            ldRt.offsetMin = new Vector2(44f, 40f);
            ldRt.offsetMax = new Vector2(-44f, -110f);

            // Authentic Stardew OK button at bottom-right outside corner
            var okRt = MenuThemeFactory.CreateUIObject("OkBtn", card);
            okRt.anchorMin = okRt.anchorMax = okRt.pivot = new Vector2(1f, 0f);
            okRt.anchoredPosition = new Vector2(72f, 4f);
            okRt.sizeDelta = new Vector2(64f, 64f);
            var okImg = okRt.gameObject.AddComponent<Image>();
            okImg.sprite = sprites?.okButton;
            okImg.color = okImg.sprite != null ? Color.white : new Color(0.32f, 0.65f, 0.28f, 1f);
            var okBtn = okRt.gameObject.AddComponent<Button>();
            okBtn.targetGraphic = okImg;
            okRt.gameObject.AddComponent<CozyButtonFeedback>();
            okBtn.onClick.AddListener(DismissLevelUpPopup);
            if (sprites?.okButton == null)
            {
                var okLbl = MenuThemeFactory.CreateText("OkTxt", okRt, "OK", 22f, TextAlignmentOptions.Center, Color.white);
                okLbl.fontStyle = FontStyles.Bold;
                MenuThemeFactory.StretchFull(okLbl.rectTransform);
            }

            levelUpRoot.SetActive(false);
        }

        private void BuildSpecializationModal(Transform parent)
        {
            specModalRoot = MenuThemeFactory.CreateDimBackdrop("SpecializationBackdrop", parent, new Color(0.03f, 0.02f, 0.05f, 0.78f)).gameObject;

            var card = CreateStardewWindow("SpecializationWindow", specModalRoot.transform, 940f, 520f);
            card.gameObject.AddComponent<CanvasGroup>();
            card.gameObject.AddComponent<CozyPanelAnimator>();

            CreateLevelUpBanner(card, 32f);

            specIconLeft = CreateFlankingIcon(card, -356f, 152f);
            specIconRight = CreateFlankingIcon(card, 356f, 152f);

            specHeaderText = MenuThemeFactory.CreateText("SpecHeader", card, "Level 5 Farming", 34f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            specHeaderText.fontStyle = FontStyles.Bold;
            var shRt = specHeaderText.rectTransform;
            shRt.anchorMin = shRt.anchorMax = shRt.pivot = new Vector2(0.5f, 1f);
            shRt.anchoredPosition = new Vector2(0f, -62f);
            shRt.sizeDelta = new Vector2(560f, 42f);

            specSubHeaderText = MenuThemeFactory.CreateText("SpecSubHeader", card, "Choose a Specialization:", 21f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkMuted, "skill.choose_profession");
            var ssRt = specSubHeaderText.rectTransform;
            ssRt.anchorMin = ssRt.anchorMax = ssRt.pivot = new Vector2(0.5f, 1f);
            ssRt.anchoredPosition = new Vector2(0f, -108f);
            ssRt.sizeDelta = new Vector2(600f, 32f);

            // Wooden Horizontal Divider (exact Stardew Reference Image 3!)
            var divRt = MenuThemeFactory.CreateUIObject("Divider", card);
            divRt.anchorMin = new Vector2(0f, 1f);
            divRt.anchorMax = new Vector2(1f, 1f);
            divRt.pivot = new Vector2(0.5f, 0.5f);
            divRt.anchoredPosition = new Vector2(0f, -152f);
            divRt.sizeDelta = new Vector2(0f, 28f);
            var divImg = divRt.gameObject.AddComponent<Image>();
            divImg.sprite = sprites?.menuDividerH;
            divImg.type = divImg.sprite != null && divImg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            divImg.pixelsPerUnitMultiplier = 0.85f;
            divImg.color = divImg.sprite != null ? Color.white : new Color(0.56f, 0.28f, 0.10f, 1f);
            divImg.raycastTarget = false;

            // Two Side-by-Side Specialization Choice Cards cleanly inside wooden frame
            var cardsRow = MenuThemeFactory.CreateUIObject("ChoicesRow", card);
            cardsRow.anchorMin = new Vector2(0f, 0f);
            cardsRow.anchorMax = new Vector2(1f, 1f);
            cardsRow.offsetMin = new Vector2(54f, 54f);
            cardsRow.offsetMax = new Vector2(-54f, -176f);
            var h = cardsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 22f;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;

            (specBtnA, specIconA, specTitleA, specDescA) = BuildSpecChoiceCard(cardsRow, "OptionA", () => SelectSpecialization(optionAId));
            (specBtnB, specIconB, specTitleB, specDescB) = BuildSpecChoiceCard(cardsRow, "OptionB", () => SelectSpecialization(optionBId));

            specModalRoot.SetActive(false);
        }

        private (Button, Image, TextMeshProUGUI, TextMeshProUGUI) BuildSpecChoiceCard(Transform parent, string name, Action onClick)
        {
            var rt = MenuThemeFactory.CreateUIObject(name, parent);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 100f;
            le.flexibleWidth = 1f;
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = sprites?.menuInset9Slice;
            bg.type = bg.sprite != null && bg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            bg.pixelsPerUnitMultiplier = 2.0f;
            bg.color = Color.white;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            var colors = btn.colors;
            colors.normalColor = new Color(1f, 0.98f, 0.94f, 1f);
            colors.highlightedColor = new Color(1f, 0.90f, 0.62f, 1f);
            colors.pressedColor = new Color(0.92f, 0.76f, 0.45f, 1f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            btn.onClick.AddListener(() => onClick?.Invoke());
            rt.gameObject.AddComponent<CozyButtonFeedback>();

            var iconRt = MenuThemeFactory.CreateUIObject("Icon", rt);
            iconRt.anchorMin = iconRt.anchorMax = iconRt.pivot = new Vector2(1f, 1f);
            iconRt.anchoredPosition = new Vector2(-22f, -22f);
            iconRt.sizeDelta = new Vector2(64f, 64f);
            var iconImg = iconRt.gameObject.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            var titleTxt = MenuThemeFactory.CreateText("Title", rt, "Profession", 27f,
                TextAlignmentOptions.TopLeft, MenuThemeFactory.InkDark);
            titleTxt.fontStyle = FontStyles.Bold;
            var trt = titleTxt.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(22f, -86f);
            trt.offsetMax = new Vector2(-96f, -22f);

            var descTxt = MenuThemeFactory.CreateText("Desc", rt, "Effect description...", 21f,
                TextAlignmentOptions.TopLeft, MenuThemeFactory.InkMuted);
            var drt = descTxt.rectTransform;
            drt.anchorMin = new Vector2(0f, 0f);
            drt.anchorMax = new Vector2(1f, 1f);
            drt.offsetMin = new Vector2(22f, 20f);
            drt.offsetMax = new Vector2(-22f, -96f);

            return (btn, iconImg, titleTxt, descTxt);
        }

        private RectTransform CreateStardewWindow(string name, Transform parent, float w, float h)
        {
            var rt = MenuThemeFactory.CreateUIObject(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprites?.menuWindow9Slice;
            img.type = img.sprite != null && img.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 0.85f;
            img.color = img.sprite != null ? Color.white : MenuThemeFactory.ParchmentBg;
            return rt;
        }

        private void CreateLevelUpBanner(RectTransform parentWindow, float yOffsetAbove)
        {
            var bannerRt = MenuThemeFactory.CreateUIObject("LevelUpBanner", parentWindow);
            bannerRt.anchorMin = bannerRt.anchorMax = new Vector2(0.5f, 1f);
            bannerRt.pivot = new Vector2(0.5f, 0f);
            bannerRt.anchoredPosition = new Vector2(0f, yOffsetAbove * 0.25f);
            bannerRt.sizeDelta = new Vector2(290f, 110f);
            if (sprites?.levelUpBanner != null)
            {
                var img = bannerRt.gameObject.AddComponent<Image>();
                img.sprite = sprites.levelUpBanner;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            else
            {
                var txt = MenuThemeFactory.CreateText("BannerText", bannerRt, "Level Up", 48f,
                    TextAlignmentOptions.Center, MenuThemeFactory.InkGold);
                txt.fontStyle = FontStyles.Bold;
                MenuThemeFactory.StretchFull(txt.rectTransform);
            }
        }

        private Image CreateFlankingIcon(RectTransform parentWindow, float offsetX, float offsetFromCenterY)
        {
            var rt = MenuThemeFactory.CreateUIObject(offsetX < 0 ? "LeftIcon" : "RightIcon", parentWindow);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(offsetX, offsetFromCenterY);
            rt.sizeDelta = new Vector2(56f, 56f);
            var img = rt.gameObject.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        // =========================================================================
        // EVENT HANDLERS & PRESENTATION
        // =========================================================================

        private void HandleExpGained(SkillType skill, int amount, SkillProgressSnapshot snap)
        {
            if (UIStateManager.IsMainMenuScene) return;
            var def = SkillManager.EnsureInstance().Config.GetSkillDefinition(skill);
            string sName = LocalizationManager.Get(def?.nameKey ?? $"skill.{skill.ToString().ToLowerInvariant()}");

            if (expToastIcon != null)
            {
                expToastIcon.sprite = sprites?.GetSkillIcon(skill);
                expToastIcon.enabled = expToastIcon.sprite != null;
            }
            if (expToastText != null)
                expToastText.text = snap.IsMaxLevel
                    ? $"+{amount} {sName} EXP (MAX)"
                    : $"+{amount} {sName} EXP  ({snap.currentExp}/{snap.requiredExp})";
            if (expToastFill != null)
                expToastFill.fillAmount = snap.ProgressNormalized;

            expToastTimer = 2.6f;
            if (expToastRoot != null) expToastRoot.gameObject.SetActive(true);
            if (expToastGroup != null) expToastGroup.alpha = 1f;
        }

        private void HandleLevelUp(SkillType skill, int newLevel)
        {
            if (UIStateManager.IsMainMenuScene) return;
            UIAudioController.PlayConfirm();

            // Level 5 and Level 10 open the Specialization Selection modal directly!
            if (newLevel == 5 || newLevel == 10)
            {
                return;
            }

            levelUpQueue.Enqueue((skill, newLevel));
            TryShowNextPopup();
        }

        private void HandleSpecializationUnlocked(SkillType skill, int milestoneLevel)
        {
            if (UIStateManager.IsMainMenuScene) return;
            OpenSpecializationModal(skill, milestoneLevel);
        }

        public void OpenSpecializationModal(SkillType skill, int milestoneLevel)
        {
            var mgr = SkillManager.EnsureInstance();
            var cfg = mgr.Config;
            if (!mgr.IsSpecializationPending(skill, milestoneLevel)) return;

            var (optA, optB) = cfg.GetSpecializationPair(skill, milestoneLevel);
            if (optA == null || optB == null) return;

            activeSpecSkill = skill;
            activeSpecMilestone = milestoneLevel;
            optionAId = optA.id;
            optionBId = optB.id;

            var def = cfg.GetSkillDefinition(skill);
            string sName = LocalizationManager.Get(def?.nameKey ?? skill.ToString());
            specHeaderText.text = LocalizationManager.Format("skill.level_up_title", milestoneLevel, sName);

            Sprite badge = sprites?.GetSkillBadge(skill) ?? sprites?.GetSkillIcon(skill);
            if (specIconLeft != null) { specIconLeft.sprite = badge; specIconLeft.enabled = badge != null; }
            if (specIconRight != null) { specIconRight.sprite = badge; specIconRight.enabled = badge != null; }

            specTitleA.text = LocalizationManager.Get(optA.nameKey);
            specDescA.text = LocalizationManager.Get(optA.descKey);
            specIconA.sprite = optA.icon != null ? optA.icon : sprites?.GetSpecializationIcon(optA.id);
            specIconA.enabled = specIconA.sprite != null;

            specTitleB.text = LocalizationManager.Get(optB.nameKey);
            specDescB.text = LocalizationManager.Get(optB.descKey);
            specIconB.sprite = optB.icon != null ? optB.icon : sprites?.GetSpecializationIcon(optB.id);
            specIconB.enabled = specIconB.sprite != null;

            if (!pausedTimeForSpec && Time.timeScale > 0f)
            {
                savedTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                pausedTimeForSpec = true;
            }

            DungeonPlayer.Instance?.Tools?.Cancel();
            DungeonPlayer.Instance?.Combat?.CancelAttack();

            levelUpRoot.SetActive(false);
            specModalRoot.SetActive(true);
            specModalRoot.transform.SetAsLastSibling();
            UIAudioController.PlayOpen();
        }

        private void SelectSpecialization(SpecializationId chosen)
        {
            if (chosen == SpecializationId.None) return;
            var mgr = SkillManager.EnsureInstance();
            if (!mgr.ChooseSpecialization(activeSpecSkill, activeSpecMilestone, chosen)) return;

            UIAudioController.PlaySave();
            specModalRoot.SetActive(false);

            // Check if another specialization is pending right after (e.g. jumped from Lv4 to Lv10)
            if (mgr.TryPeekPendingSpecialization(out var next))
            {
                OpenSpecializationModal(next.Skill, next.MilestoneLevel);
                return;
            }

            RestoreTimeScaleIfNeeded();
            TryShowNextPopup();
        }

        private void TryShowNextPopup()
        {
            if (IsSpecializationModalOpen || IsLevelUpPopupOpen) return;
            if (levelUpQueue.Count == 0) return;

            var (skill, level) = levelUpQueue.Dequeue();
            var mgr = SkillManager.EnsureInstance();
            var cfg = mgr.Config;
            var def = cfg.GetSkillDefinition(skill);
            string sName = LocalizationManager.Get(def?.nameKey ?? skill.ToString());

            lvTitleText.text = LocalizationManager.Format("skill.level_up_title", level, sName);

            Sprite badge = sprites?.GetSkillBadge(skill) ?? sprites?.GetSkillIcon(skill);
            if (lvIconLeft != null) { lvIconLeft.sprite = badge; lvIconLeft.enabled = badge != null; }
            if (lvIconRight != null) { lvIconRight.sprite = badge; lvIconRight.enabled = badge != null; }

            int bonusPct = Mathf.RoundToInt(mgr.GetBonusDropChance(skill) * 100f);
            string passiveKey = skill switch
            {
                SkillType.Farming => "skill.passive_farming",
                SkillType.Mining => "skill.passive_mining",
                SkillType.Combat => "skill.passive_combat",
                _ => "skill.passive_fishing"
            };
            lvDetailsText.text = level == 1
                ? $"{LocalizationManager.Get("skill.unlock_lv1")}!\n\n{LocalizationManager.Get(def?.descKey ?? "")}"
                : $"{LocalizationManager.Format(passiveKey, bonusPct)}";

            levelUpRoot.SetActive(true);
            levelUpRoot.transform.SetAsLastSibling();
        }

        public void DismissLevelUpPopup()
        {
            if (!IsLevelUpPopupOpen) return;
            levelUpRoot.SetActive(false);
            UIAudioController.PlayClose();
            TryShowNextPopup();
        }

        public void ForceCloseQuietly()
        {
            levelUpQueue.Clear();
            expToastTimer = 0f;
            if (expToastRoot != null) expToastRoot.gameObject.SetActive(false);
            if (levelUpRoot != null) levelUpRoot.SetActive(false);
            if (specModalRoot != null) specModalRoot.SetActive(false);
            RestoreTimeScaleIfNeeded();
        }

        private void RestoreTimeScaleIfNeeded()
        {
            if (!pausedTimeForSpec) return;
            pausedTimeForSpec = false;
            // Only unfreeze if GameMenu / PauseMenu is NOT open!
            if (!PauseMenuController.IsPaused)
            {
                Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
            }
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (expToastTimer > 0f && expToastRoot != null && expToastRoot.gameObject.activeSelf)
            {
                expToastTimer -= Time.unscaledDeltaTime;
                if (expToastTimer <= 0.45f)
                    expToastGroup.alpha = Mathf.Clamp01(expToastTimer / 0.45f);
                if (expToastTimer <= 0f)
                    expToastRoot.gameObject.SetActive(false);
            }
        }
    }
}

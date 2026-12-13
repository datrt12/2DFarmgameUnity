// ============================================================================
// [CHỨC NĂNG]: DungeonHUD — Hệ thống Hầm ngục 100 Tầng & Chiến đấu
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hầm ngục 100 Tầng & Chiến đấu trong dự án FarmGame.
// ============================================================================
using System.Collections;
using FarmGame.HUD.Stardew;
using FarmGame.MenuSystem;
using FarmGame.NPCShop;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FarmDungeon
{
    /// <summary>
    /// Event-driven Dungeon HUD & modal coordinator.
    /// Hosts cohesive Stardew/Cozy Rustic Farm floor plaque, weapon badge, interaction prompt pill,
    /// toast notification banner, legacy fallback vitals, screen travel fade, and delegates all
    /// modal menus (Entrance, Elevator, Ladder, Treasure Reward, Death) to DungeonMenuView.
    /// </summary>
    public sealed class DungeonHUD : MonoBehaviour
    {
        public bool ModalOpen => (menuView != null && (menuView.IsOpen || menuView.IsDeathVisible)) || modalLock;
        public DungeonMenuView MenuView => menuView;
        public string HealthText => hpLabel != null ? hpLabel.text : "";
        public string EnergyText => energyLabel != null ? energyLabel.text : "";
        public float HealthFill => healthFill != null ? healthFill.fillAmount : 0f;
        public float EnergyFill => energyFill != null ? energyFill.fillAmount : 0f;
        public bool HealthVisible => healthRow != null && healthRow.gameObject.activeSelf;
        public bool EnergyVisible => energyRow != null && energyRow.gameObject.activeSelf;

        private bool InDungeon => SceneManager.GetActiveScene().path == DungeonEntrance.ScenePath;

        private DungeonPlayer player;
        private DungeonMenuView menuView;
        private Canvas hudCanvas;
        private Canvas fadeCanvas;
        private Font legacyFont;
        private Sprite fillSprite;

        // Legacy fallback vitals (shown only when StardewHUDController is inactive)
        private RectTransform vitals, healthRow, energyRow;
        private Image healthFill, energyFill;
        private Text hpLabel, energyLabel;

        // Upgraded Stardew/Cozy HUD elements
        private GameObject floorPanel;
        private Image floorIcon;
        private TextMeshProUGUI floorMainText;
        private TextMeshProUGUI floorSubText;

        private GameObject weaponPanel;
        private Image weaponIcon;
        private TextMeshProUGUI weaponNameText;
        private TextMeshProUGUI weaponStatsText;
        private ItemData lastWeaponItem;

        private GameObject hintPanel;
        private TextMeshProUGUI hintText;
        private UnityEngine.Object hintOwner;
        private string lastFormattedHint;

        private GameObject toastPanel;
        private TextMeshProUGUI toastText;
        private float toastUntil;

        private Image fade;
        private bool modalLock;
        private Coroutine hpTween, energyTween;
        private bool lowHP;

        private static readonly Color InkDark = new(0.239f, 0.129f, 0.059f, 1f);
        private static readonly Color InkMuted = new(0.435f, 0.318f, 0.231f, 1f);
        private static readonly Color InkGold = new(0.675f, 0.427f, 0.067f, 1f);
        private static readonly Color SanctuaryCrimson = new(0.65f, 0.14f, 0.14f, 1f);
        private static readonly Color PanelCream = new(0.980f, 0.941f, 0.847f, 1f);

        public void Bind(DungeonPlayer owner)
        {
            player = owner;
            legacyFont = GameText.NativeFont;
            fillSprite = Sprite.Create(
                Texture2D.whiteTexture,
                new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                Vector2.one * 0.5f, 1f);

            var hudSprites = Resources.Load<StardewHUDSprites>("HUD/StardewHUDSprites");
            var menuSprites = StardewMenuSprites.Load();
            var shopSprites = StardewShopSprites.Load();

            // 1. In-Game HUD Overlay Canvas (keeps original sortingOrder = 95)
            hudCanvas = gameObject.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 95;
            hudCanvas.pixelPerfect = true;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            BuildLegacyVitals();
            BuildFloorPlaque(hudSprites, menuSprites);
            BuildWeaponPlaque(hudSprites, shopSprites);
            BuildHintPill(hudSprites, menuSprites);
            BuildToastBanner(hudSprites, shopSprites);

            // 2. Modular Cozy Rustic Dungeon Modal Menu System (sortingOrder = 26500)
            var menuGo = new GameObject("DungeonMenuView");
            menuGo.transform.SetParent(transform, false);
            menuView = menuGo.AddComponent<DungeonMenuView>();
            menuView.Initialize(player, () => CloseModalWithAudio());

            // 3. Dedicated Travel Fade Overlay (above modals during scene/floor fade)
            fadeCanvas = MenuThemeFactory.CreateOverlayCanvas("DungeonFadeCanvas", 26600, transform);
            var fadeObj = new GameObject("Travel fade", typeof(RectTransform), typeof(Image));
            fadeObj.transform.SetParent(fadeCanvas.transform, false);
            var fr = fadeObj.GetComponent<RectTransform>();
            fr.anchorMin = Vector2.zero;
            fr.anchorMax = Vector2.one;
            fr.offsetMin = fr.offsetMax = Vector2.zero;
            fade = fadeObj.GetComponent<Image>();
            fade.color = new Color(0.025f, 0.015f, 0.035f, 0f);
            fade.raycastTarget = false;

            if (player != null && player.Stats != null)
            {
                player.Stats.OnHealthChanged += HealthChanged;
                player.Stats.OnEnergyChanged += EnergyChanged;
                HealthChanged(player.Stats.Health, player.Stats.maxHealth);
                EnergyChanged(player.Stats.Energy, player.Stats.maxEnergy);
            }

            SceneManager.sceneLoaded += SceneLoaded;
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            RefreshFloor();
            RefreshWeapon(player != null && player.Hotbar != null ? player.Hotbar.GetSelectedItem() : null);
        }

        // =====================================================================
        // HUD ELEMENT BUILDERS
        // =====================================================================

        private void BuildLegacyVitals()
        {
            vitals = LegacyPanel("Health and Energy", transform, new Vector2(1f, 1f), new Vector2(-18f, -360f), new Vector2(280f, 164f), Color.white);
            vitals.pivot = new Vector2(1f, 1f);
            var theme = PlayerHUDController.Instance != null
                ? PlayerHUDController.Instance
                : Resources.Load<GameObject>("PlayerHUD")?.GetComponent<PlayerHUDController>();
            if (theme != null && theme.wood != null)
            {
                var image = vitals.GetComponent<Image>();
                image.sprite = theme.wood;
                image.type = Image.Type.Sliced;
            }
            else
            {
                vitals.GetComponent<Image>().color = new Color(0.36f, 0.23f, 0.14f, 0.98f);
            }

            healthFill = LegacyBar(vitals, new Color(0.85f, 0.23f, 0.22f), out hpLabel, "MÁU", out healthRow);
            energyFill = LegacyBar(vitals, new Color(0.49f, 0.72f, 0.29f), out energyLabel, "THỂ LỰC", out energyRow);
            LayoutVitals();
        }

        private void BuildFloorPlaque(StardewHUDSprites hudSprites, StardewMenuSprites menuSprites)
        {
            var rt = MenuThemeFactory.CreateUIObject("DungeonFloorPlaque", transform);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(242f, -14f);
            rt.sizeDelta = new Vector2(336f, 72f);

            var bg = rt.gameObject.AddComponent<Image>();
            if (hudSprites != null && hudSprites.woodFrame9Slice != null)
            {
                bg.sprite = hudSprites.woodFrame9Slice;
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 3.125f;
                bg.color = Color.white;
            }
            else
            {
                bg.color = new Color(0.95f, 0.85f, 0.65f, 0.97f);
            }
            bg.raycastTarget = false;

            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.06f, 0.03f, 0.01f, 0.60f);
            sh.effectDistance = new Vector2(3f, -3f);

            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(18, 16, 10, 10);
            h.spacing = 10f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            var iconRt = MenuThemeFactory.CreateUIObject("FloorIcon", rt);
            var ile = iconRt.gameObject.AddComponent<LayoutElement>();
            ile.preferredWidth = 36f;
            ile.preferredHeight = 36f;
            floorIcon = iconRt.gameObject.AddComponent<Image>();
            floorIcon.sprite = menuSprites?.skillMining ?? player?.content?.stairs;
            floorIcon.preserveAspect = true;
            floorIcon.raycastTarget = false;

            var textCol = MenuThemeFactory.CreateUIObject("FloorTextCol", rt);
            var tcle = textCol.gameObject.AddComponent<LayoutElement>();
            tcle.flexibleWidth = 1f;
            tcle.preferredHeight = 52f;
            var v = textCol.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 2f;
            v.childAlignment = TextAnchor.MiddleLeft;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            floorMainText = MenuThemeFactory.CreateText("FloorMain", textCol, "", 19f, TextAlignmentOptions.MidlineLeft, InkDark);
            floorMainText.fontStyle = FontStyles.Bold;
            floorMainText.textWrappingMode = TextWrappingModes.NoWrap;
            floorMainText.enableAutoSizing = true;
            floorMainText.fontSizeMin = 14f;
            floorMainText.fontSizeMax = 19f;
            floorMainText.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

            floorSubText = MenuThemeFactory.CreateText("FloorSub", textCol, "", 14.5f, TextAlignmentOptions.MidlineLeft, InkMuted);
            floorSubText.fontStyle = FontStyles.Bold;
            floorSubText.textWrappingMode = TextWrappingModes.NoWrap;
            floorSubText.enableAutoSizing = true;
            floorSubText.fontSizeMin = 12f;
            floorSubText.fontSizeMax = 14.5f;
            floorSubText.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            floorPanel = rt.gameObject;
            floorPanel.SetActive(false);
        }

        private void BuildWeaponPlaque(StardewHUDSprites hudSprites, StardewShopSprites shopSprites)
        {
            // Positioned cleanly below Floor Plaque at Top-Left — zero collision with Minimap, Clock, or Hotbar!
            var rt = MenuThemeFactory.CreateUIObject("DungeonWeaponPlaque", transform);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(242f, -92f);
            rt.sizeDelta = new Vector2(276f, 54f);

            var bg = rt.gameObject.AddComponent<Image>();
            Sprite frame = shopSprites?.cozySubPanel9Slice ?? hudSprites?.parchmentFrame9Slice ?? hudSprites?.woodFrame9Slice;
            if (frame != null)
            {
                bg.sprite = frame;
                bg.type = frame.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
                bg.pixelsPerUnitMultiplier = frame == shopSprites?.cozySubPanel9Slice ? 1f : 2.8f;
                bg.color = Color.white;
            }
            else
            {
                bg.color = PanelCream;
            }
            bg.raycastTarget = false;

            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.06f, 0.03f, 0.01f, 0.50f);
            sh.effectDistance = new Vector2(2f, -2f);

            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(10, 12, 6, 6);
            h.spacing = 8f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            var iconRt = MenuThemeFactory.CreateUIObject("WeaponIcon", rt);
            var ile = iconRt.gameObject.AddComponent<LayoutElement>();
            ile.preferredWidth = 34f;
            ile.preferredHeight = 34f;
            weaponIcon = iconRt.gameObject.AddComponent<Image>();
            weaponIcon.preserveAspect = true;
            weaponIcon.raycastTarget = false;

            var col = MenuThemeFactory.CreateUIObject("WeaponInfo", rt);
            var cle = col.gameObject.AddComponent<LayoutElement>();
            cle.flexibleWidth = 1f;
            cle.preferredHeight = 42f;
            var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 1f;
            v.childAlignment = TextAnchor.MiddleLeft;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            weaponNameText = MenuThemeFactory.CreateText("WeaponName", col, "", 15.5f, TextAlignmentOptions.MidlineLeft, InkDark);
            weaponNameText.fontStyle = FontStyles.Bold;
            weaponNameText.textWrappingMode = TextWrappingModes.NoWrap;
            weaponNameText.enableAutoSizing = true;
            weaponNameText.fontSizeMin = 12f;
            weaponNameText.fontSizeMax = 15.5f;
            weaponNameText.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;

            weaponStatsText = MenuThemeFactory.CreateText("WeaponStats", col, "", 13.5f, TextAlignmentOptions.MidlineLeft, InkGold);
            weaponStatsText.fontStyle = FontStyles.Bold;
            weaponStatsText.textWrappingMode = TextWrappingModes.NoWrap;
            weaponStatsText.gameObject.AddComponent<LayoutElement>().preferredHeight = 18f;

            weaponPanel = rt.gameObject;
            weaponPanel.SetActive(false);
        }

        private void BuildHintPill(StardewHUDSprites hudSprites, StardewMenuSprites menuSprites)
        {
            // Matches FarmhouseInteractionUI.BuildPrompt 1:1 for seamless visual consistency across the farm & mine
            var rt = MenuThemeFactory.CreateUIObject("DungeonInteractionPrompt", transform);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 138f);
            rt.sizeDelta = new Vector2(400f, 54f);

            var img = rt.gameObject.AddComponent<Image>();
            Sprite frame = menuSprites?.woodFrame9Slice ?? hudSprites?.woodFrame9Slice;
            img.sprite = frame;
            img.type = frame != null && frame.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 2.6f;
            img.color = frame != null ? Color.white : new Color(0.95f, 0.84f, 0.62f, 0.96f);
            img.raycastTarget = false;

            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.05f, 0.02f, 0.01f, 0.65f);
            sh.effectDistance = new Vector2(4f, -4f);

            var csf = rt.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            var hlg = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(28, 28, 8, 8);
            hlg.childAlignment = TextAnchor.MiddleCenter;

            hintText = MenuThemeFactory.CreateText("HintText", rt, "", 23f, TextAlignmentOptions.Center, InkDark);
            hintText.fontStyle = FontStyles.Bold;
            hintText.textWrappingMode = TextWrappingModes.NoWrap;

            hintPanel = rt.gameObject;
            hintPanel.SetActive(false);
        }

        private void BuildToastBanner(StardewHUDSprites hudSprites, StardewShopSprites shopSprites)
        {
            var rt = MenuThemeFactory.CreateUIObject("DungeonToastBanner", transform);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 206f);
            rt.sizeDelta = new Vector2(460f, 52f);

            var img = rt.gameObject.AddComponent<Image>();
            Sprite frame = shopSprites?.cozySubPanel9Slice ?? hudSprites?.parchmentFrame9Slice;
            img.sprite = frame;
            img.type = frame != null && frame.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = frame == shopSprites?.cozySubPanel9Slice ? 1f : 2.6f;
            img.color = frame != null ? Color.white : PanelCream;
            img.raycastTarget = false;

            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.06f, 0.03f, 0.01f, 0.55f);
            sh.effectDistance = new Vector2(3f, -3f);

            var csf = rt.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            var hlg = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(26, 26, 8, 8);
            hlg.childAlignment = TextAnchor.MiddleCenter;

            toastText = MenuThemeFactory.CreateText("ToastText", rt, "", 21f, TextAlignmentOptions.Center, InkGold);
            toastText.fontStyle = FontStyles.Bold;
            toastText.textWrappingMode = TextWrappingModes.NoWrap;

            toastPanel = rt.gameObject;
            toastPanel.SetActive(false);
        }

        // =====================================================================
        // PUBLIC API (100% COMPATIBLE WITH ALL EXISTING CALLERS)
        // =====================================================================

        public void ShowEntrance()
        {
            if (hintPanel != null) hintPanel.SetActive(false);
            menuView?.ShowEntrance(DungeonEntranceTab.Overview, playAudio: true);
        }

        public void ShowElevator(bool entrance)
        {
            if (hintPanel != null) hintPanel.SetActive(false);
            menuView?.ShowElevator(entrance, playAudio: true);
        }

        public void ShowLadder()
        {
            if (hintPanel != null) hintPanel.SetActive(false);
            menuView?.ShowLadder(playAudio: true);
        }

        public void ShowReward(string message, Sprite icon)
        {
            if (hintPanel != null) hintPanel.SetActive(false);
            menuView?.ShowReward(message, icon, playAudio: true);
        }

        public void CloseModal()
        {
            menuView?.Close(playAudio: false);
        }

        private void CloseModalWithAudio()
        {
            if (modalLock) return;
            menuView?.Close(playAudio: true);
        }

        public void SetModalLock(bool locked) => modalLock = locked;

        public void ShowDeath(bool show)
        {
            menuView?.ShowDeath(show);
        }

        public void Hint(string value, UnityEngine.Object owner)
        {
            hintOwner = owner;
            if (hintPanel == null || hintText == null) return;
            bool show = !string.IsNullOrEmpty(value) && !ModalOpen;
            if (!show)
            {
                if (hintPanel.activeSelf) hintPanel.SetActive(false);
                if (!string.IsNullOrEmpty(lastFormattedHint))
                {
                    lastFormattedHint = "";
                    hintText.text = "";
                }
                return;
            }

            string formatted = GameText.Format(value);
            if (hintPanel.activeSelf && string.Equals(lastFormattedHint, formatted, System.StringComparison.Ordinal))
                return;

            lastFormattedHint = formatted;
            hintText.text = formatted;
            hintPanel.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)hintPanel.transform);
        }

        public void ClearHint(UnityEngine.Object owner)
        {
            if (hintOwner != owner) return;
            hintOwner = null;
            lastFormattedHint = "";
            if (hintText != null) hintText.text = "";
            if (hintPanel != null) hintPanel.SetActive(false);
        }

        public void Toast(string message, float seconds = 3f)
        {
            if (toastPanel == null || toastText == null) return;
            if (string.IsNullOrEmpty(message))
            {
                toastText.text = "";
                toastPanel.SetActive(false);
                toastUntil = 0f;
                return;
            }

            toastText.text = GameText.Format(message);
            toastUntil = Time.unscaledTime + seconds;
            toastPanel.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)toastPanel.transform);
        }

        public void RefreshFloor()
        {
            if (floorPanel == null) return;
            var m = DungeonManager.Instance;
            bool active = m != null && m.Data != null;
            floorPanel.SetActive(active);
            if (!active) return;

            var diff = m.Balance.difficulty;
            string floorNum = LocalizationManager.Format("dungeon.hud_floor", m.Data.floor);
            string diffName = DungeonMenuView.GetDifficultyLabel(diff).ToUpperInvariant();
            string hexCol = ColorUtility.ToHtmlStringRGB(DungeonMenuView.GetDifficultyColor(diff));

            floorMainText.text = $"{floorNum}  <color=#{hexCol}>• {diffName}</color>";
            bool hasTreasure = m.Data.HasTreasure;
            floorSubText.text = hasTreasure
                ? LocalizationManager.Get("dungeon.hud_sanctuary")
                : LocalizationManager.Get("dungeon.hud_mine_name");
            floorSubText.color = hasTreasure ? SanctuaryCrimson : InkMuted;

            if (floorIcon != null)
            {
                var menuSprites = StardewMenuSprites.Load();
                floorIcon.sprite = hasTreasure
                    ? (menuSprites?.goldStar ?? menuSprites?.skillMining ?? player?.content?.stairs)
                    : (menuSprites?.skillMining ?? player?.content?.stairs);
            }
        }

        public void RefreshWeapon(ItemData item)
        {
            lastWeaponItem = item;
            if (weaponPanel == null) return;
            var sword = item as WeaponData;
            bool isEdible = sword == null && item != null && (item.IsEdible || (player != null && player.content != null && item == player.content.ration));
            bool show = (sword != null || isEdible) && InDungeon;
            weaponPanel.SetActive(show);
            if (!show) return;

            if (weaponIcon != null)
            {
                weaponIcon.sprite = item.icon;
                weaponIcon.enabled = item.icon != null;
            }
            if (weaponNameText != null)
                weaponNameText.text = GameText.Format(item.itemName);
            if (weaponStatsText != null)
            {
                if (sword != null)
                {
                    weaponStatsText.text = LocalizationManager.Format("dungeon.hud_weapon_stats", sword.EffectiveDamage, sword.criticalChance);
                }
                else
                {
                    int hp = item.IsEdible ? item.RestoreHealth : 25;
                    int en = item.IsEdible ? item.RestoreEnergy : 45;
                    weaponStatsText.text = $"+{hp} HP • +{en} EN • [R] Ăn";
                }
            }
        }

        public IEnumerator FadeTo(float alpha, float duration)
        {
            if (fade == null) yield break;
            float start = fade.color.a;
            float safeDur = Mathf.Max(0.01f, duration);
            for (float t = 0f; t < safeDur; t += Time.unscaledDeltaTime)
            {
                var c = fade.color;
                c.a = Mathf.Lerp(start, alpha, t / safeDur);
                fade.color = c;
                yield return null;
            }
            var final = fade.color;
            final.a = alpha;
            fade.color = final;
        }

        // =====================================================================
        // VITALS, SCENE LIFECYCLE & UPDATE LOOP
        // =====================================================================

        private void LayoutVitals()
        {
            if (vitals == null || healthRow == null || energyRow == null) return;
            bool dungeon = InDungeon;
            healthRow.gameObject.SetActive(dungeon);
            healthRow.anchoredPosition = new Vector2(0f, -46f);
            energyRow.anchoredPosition = new Vector2(0f, dungeon ? -118f : -46f);
            vitals.sizeDelta = new Vector2(280f, dungeon ? 164f : 92f);
        }

        private void HealthChanged(int current, int maximum)
        {
            if (hpLabel != null) hpLabel.text = current + " / " + maximum;
            lowHP = current > 0 && current <= maximum * 0.25f;
            if (!lowHP && healthFill != null) healthFill.color = new Color(0.86f, 0.16f, 0.16f);
            if (hpTween != null) StopCoroutine(hpTween);
            if (healthFill != null && gameObject.activeInHierarchy)
                hpTween = StartCoroutine(Tween(healthFill, maximum > 0 ? current / (float)maximum : 0f));
            else if (healthFill != null)
                healthFill.fillAmount = maximum > 0 ? current / (float)maximum : 0f;
        }

        private void EnergyChanged(int current, int maximum)
        {
            if (energyLabel != null) energyLabel.text = current + " / " + maximum;
            if (energyTween != null) StopCoroutine(energyTween);
            if (energyFill != null && gameObject.activeInHierarchy)
                energyTween = StartCoroutine(Tween(energyFill, maximum > 0 ? current / (float)maximum : 0f));
            else if (energyFill != null)
                energyFill.fillAmount = maximum > 0 ? current / (float)maximum : 0f;
        }

        private IEnumerator Tween(Image bar, float target)
        {
            float start = bar.fillAmount;
            for (float t = 0f; t < 0.22f; t += Time.unscaledDeltaTime)
            {
                bar.fillAmount = Mathf.Lerp(start, target, t / 0.22f);
                yield return null;
            }
            bar.fillAmount = target;
        }

        private void OnLanguageChanged(GameLanguage _)
        {
            RefreshFloor();
            RefreshWeapon(lastWeaponItem);
        }

        private void SceneLoaded(Scene s, LoadSceneMode m)
        {
            CloseModal();
            hintOwner = null;
            lastFormattedHint = "";
            if (hintText != null) hintText.text = "";
            if (hintPanel != null) hintPanel.SetActive(false);
            if (fade != null)
            {
                var c = fade.color;
                c.a = 0f;
                fade.color = c;
            }
            RefreshFloor();
            RefreshWeapon(player != null && player.Hotbar != null ? player.Hotbar.GetSelectedItem() : lastWeaponItem);
            LayoutVitals();
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (player == null) return;

            if (toastPanel != null && toastPanel.activeSelf && Time.unscaledTime > toastUntil)
            {
                if (toastText != null) toastText.text = "";
                toastPanel.SetActive(false);
            }

            if (!GameTestMenu.BlocksInput && !modalLock && menuView != null && menuView.IsOpen
                && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                menuView.Close(playAudio: true);
                UIStateManager.ConsumeEscapeThisFrame();
            }

            if (lowHP && healthFill != null)
                healthFill.color = new Color(1f, 0.12f + 0.12f * Mathf.Sin(Time.unscaledTime * 6f), 0.12f);

            if (healthRow != null && healthRow.gameObject.activeSelf != InDungeon)
                LayoutVitals();

            bool hudVisible = !player.ModalBlocked && !UIStateManager.IsMainMenuScene;
            bool useStardewVitals = StardewHUDController.IsActive;
            bool showLegacyVitals = hudVisible && !useStardewVitals;
            if (vitals != null && vitals.gameObject.activeSelf != showLegacyVitals)
                vitals.gameObject.SetActive(showLegacyVitals);

            bool showFloor = hudVisible && DungeonManager.Instance != null && DungeonManager.Instance.Data != null;
            if (floorPanel != null && floorPanel.activeSelf != showFloor)
                floorPanel.SetActive(showFloor);

            bool isHoldingEdible = lastWeaponItem != null && (lastWeaponItem.IsEdible || (player.content != null && lastWeaponItem == player.content.ration));
            bool showWeapon = hudVisible && InDungeon && (lastWeaponItem is WeaponData || isHoldingEdible);
            if (weaponPanel != null && weaponPanel.activeSelf != showWeapon)
                weaponPanel.SetActive(showWeapon);

            if (hintPanel != null && hintPanel.activeSelf && (!hudVisible || ModalOpen))
                hintPanel.SetActive(false);
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            if (fillSprite != null)
            {
                if (Application.isPlaying) Destroy(fillSprite);
                else DestroyImmediate(fillSprite);
            }
            if (player != null && player.Stats != null)
            {
                player.Stats.OnHealthChanged -= HealthChanged;
                player.Stats.OnEnergyChanged -= EnergyChanged;
            }
        }

        // =====================================================================
        // LEGACY VITALS FALLBACK HELPERS
        // =====================================================================

        private Image LegacyBar(Transform parent, Color color, out Text label, string titleName, out RectTransform row)
        {
            row = LegacyPanel(titleName + " row", parent, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(260f, 64f), Color.clear);
            var title = LegacyText(titleName, row, new Vector2(-66f, 17f), new Vector2(132f, 26f), 19, new Color(1f, 0.9f, 0.7f));
            title.alignment = TextAnchor.MiddleLeft;
            label = LegacyText("", row, new Vector2(70f, 17f), new Vector2(116f, 26f), 17, new Color(1f, 0.9f, 0.7f));
            label.alignment = TextAnchor.MiddleRight;
            var frame = LegacyPanel(titleName + " frame", row, Vector2.one * 0.5f, new Vector2(0f, -14f), new Vector2(244f, 22f), new Color(0.89f, 0.67f, 0.35f));
            LegacyPanel("Dark inset", frame, Vector2.one * 0.5f, Vector2.zero, new Vector2(238f, 16f), new Color(0.17f, 0.12f, 0.08f));
            var bar = LegacyPanel(titleName + " fill", frame, Vector2.one * 0.5f, Vector2.zero, new Vector2(232f, 10f), color).GetComponent<Image>();
            bar.sprite = fillSprite;
            bar.type = Image.Type.Filled;
            bar.fillMethod = Image.FillMethod.Horizontal;
            bar.fillOrigin = 0;
            return bar;
        }

        private static RectTransform LegacyPanel(string objName, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(objName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = anchor;
            r.sizeDelta = size;
            r.anchoredPosition = position;
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return r;
        }

        private Text LegacyText(string value, Transform parent, Vector2 position, Vector2 size, int fontSize, Color color)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.sizeDelta = size;
            r.anchoredPosition = position;
            var t = go.GetComponent<Text>();
            t.text = GameText.Format(value);
            t.font = legacyFont;
            t.fontSize = Mathf.RoundToInt(fontSize * 1.5f);
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            GameText.Apply(t);
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return t;
        }
    }
}

// ============================================================================
// [CHỨC NĂNG]: Điều khiển Menu Chính (MainMenu.unity)
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Khởi tạo giao diện logo, điều hướng Start / Load Game / Settings / Exit và nút đổi ngôn ngữ nhanh.
// ============================================================================
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Gentle unscaled floating and leaf-sway animation for the main menu Logo banner.
    /// </summary>
    internal sealed class CozyLogoFloatAnimator : MonoBehaviour
    {
        public RectTransform target;
        public RectTransform[] leafAccents;

        private float baseY;
        private float[] leafBaseRotZ;

        // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
        private void Start()
        {
            if (target == null) target = GetComponent<RectTransform>();
            if (target != null) baseY = target.anchoredPosition.y;
            if (leafAccents != null && leafAccents.Length > 0)
            {
                leafBaseRotZ = new float[leafAccents.Length];
                for (int i = 0; i < leafAccents.Length; i++)
                {
                    if (leafAccents[i] != null)
                        leafBaseRotZ[i] = leafAccents[i].localEulerAngles.z;
                }
            }
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            float t = Time.unscaledTime;
            if (target != null)
            {
                var p = target.anchoredPosition;
                p.y = baseY + Mathf.Sin(t * 1.4f) * 4.5f;
                target.anchoredPosition = p;
            }
            if (leafAccents != null && leafBaseRotZ != null)
            {
                for (int i = 0; i < leafAccents.Length; i++)
                {
                    var leaf = leafAccents[i];
                    if (leaf == null) continue;
                    float sway = Mathf.Sin(t * 2.1f + i * 1.4f) * 4f;
                    leaf.localEulerAngles = new Vector3(0f, 0f, leafBaseRotZ[i] + sway);
                }
            }
        }
    }

    /// <summary>
    /// Entry-point controller for Assets/Scenes/MainMenu.unity.
    /// Hosts the carved wooden Farm Logo, Start / Load Game / Settings / Exit navigation,
    /// quick EN/VI toggle, and shared Character Creation, Load Game, Settings, and Exit panels.
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        private Canvas menuCanvas;
        private GameObject mainPanelRoot;
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI titleShadowText;
        private TextMeshProUGUI loadHintText;
        private Button loadButton;
        private TextMeshProUGUI quickLangLabel;

        private ConfirmationDialog dialog;
        private SettingsPanelUI settingsPanel;
        private LoadGamePanelUI loadGamePanel;
        private CharacterCreationUI characterCreationPanel;

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            Time.timeScale = 1f;  // Đảm bảo tốc độ thời gian bình thường khi về Menu
            if (FindFirstObjectByType<AudioListener>() == null && Camera.main != null)
            {
                Camera.main.gameObject.AddComponent<AudioListener>();
            }
            SettingsManager.EnsureInstance();  // Khởi tạo trình quản lý Cài đặt
            SaveGameManager.EnsureInstance();  // Khởi tạo trình quản lý Lưu/Tải 3 Slot
            UIStateManager.EnsureInstance();  // Khởi tạo trình điều phối chuyển cảnh
            UIAudioController.EnsureInstance();
            CozyButtonFeedback.ResetCursor();
        }

        // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
        private void Start()
        {
            // Ensure persistent game clock and HUD stay hidden/paused on MainMenu
            if (FarmGameTime.Instance != null) FarmGameTime.Instance.Pause();  // Tạm dừng đồng hồ game ngoài Menu
            if (PlayerHUDController.Instance != null) PlayerHUDController.Instance.HideForMainMenu();  // Ẩn HUD gameplay khi đang ở Menu Chính

            BuildMenuUI();
            RefreshDynamicTexts();
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnLanguageChanged(GameLanguage _)
        {
            RefreshDynamicTexts();
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            if (UIStateManager.IsLoadingScene) return;

            if (dialog != null && dialog.IsOpen)
            {
                dialog.CancelByEscape();
                return;
            }
            if (settingsPanel != null && settingsPanel.IsOpen)
            {
                settingsPanel.Close();
                return;
            }
            if (loadGamePanel != null && loadGamePanel.IsOpen)
            {
                loadGamePanel.Close();
                return;
            }
            if (characterCreationPanel != null && characterCreationPanel.IsOpen)
            {
                characterCreationPanel.Close();
                return;
            }
            HandleExitClicked();
        }

        private void BuildMenuUI()
        {
            menuCanvas = MenuThemeFactory.CreateOverlayCanvas("MainMenuCanvas", 100, transform);
            var root = menuCanvas.transform;

            // Main landing layer (Logo + 4 Primary Buttons + Corner Badges)
            mainPanelRoot = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("MainLanding", root)).gameObject;

            BuildLogoBanner(mainPanelRoot.transform);
            BuildPrimaryButtons(mainPanelRoot.transform);
            BuildCornerControls(mainPanelRoot.transform);

            // Shared sub-panels (layered in z-order: CharacterCreation, LoadGame, Settings, ConfirmationDialog on top)
            dialog = ConfirmationDialog.Create(root);
            characterCreationPanel = CharacterCreationUI.Create(root, dialog);
            loadGamePanel = LoadGamePanelUI.Create(root, dialog);
            settingsPanel = SettingsPanelUI.Create(root, dialog);
            dialog.transform.SetAsLastSibling();
        }

        private void BuildLogoBanner(Transform parent)
        {
            var cfg = GameFlowConfig.Load();

            var container = MenuThemeFactory.CreateUIObject("LogoBannerRoot", parent);
            container.anchorMin = new Vector2(0.5f, 1f);
            container.anchorMax = new Vector2(0.5f, 1f);
            container.pivot = new Vector2(0.5f, 1f);
            container.anchoredPosition = new Vector2(0f, -34f);
            container.sizeDelta = new Vector2(880f, 224f);

            // Soft drop shadow behind wooden signboard (matches notched silhouette)
            var shadowRt = MenuThemeFactory.CreateUIObject("LogoDropShadow", container);
            shadowRt.anchorMin = new Vector2(0.5f, 1f);
            shadowRt.anchorMax = new Vector2(0.5f, 1f);
            shadowRt.pivot = new Vector2(0.5f, 1f);
            shadowRt.anchoredPosition = new Vector2(3f, -7f);
            shadowRt.sizeDelta = new Vector2(844f, 170f);
            var shadowImg = shadowRt.gameObject.AddComponent<Image>();
            if (cfg != null && cfg.logoWoodPlaque != null)
            {
                shadowImg.sprite = cfg.logoWoodPlaque;
                shadowImg.type = Image.Type.Simple;
                shadowImg.preserveAspect = false;
            }
            shadowImg.color = new Color(0.08f, 0.03f, 0.01f, 0.42f);
            shadowImg.raycastTarget = false;

            // Carved Wooden Signboard
            var plaqueRt = MenuThemeFactory.CreateUIObject("LogoPlaque", container);
            plaqueRt.anchorMin = new Vector2(0.5f, 1f);
            plaqueRt.anchorMax = new Vector2(0.5f, 1f);
            plaqueRt.pivot = new Vector2(0.5f, 1f);
            plaqueRt.anchoredPosition = Vector2.zero;
            plaqueRt.sizeDelta = new Vector2(840f, 168f);
            var plaqueImg = plaqueRt.gameObject.AddComponent<Image>();
            plaqueImg.raycastTarget = false;
            if (cfg != null && cfg.logoWoodPlaque != null)
            {
                plaqueImg.sprite = cfg.logoWoodPlaque;
                plaqueImg.type = Image.Type.Simple;
                plaqueImg.preserveAspect = false;
                plaqueImg.color = Color.white;
            }
            else if (cfg != null && (cfg.menuWoodFrame != null || cfg.panel != null))
            {
                plaqueImg.sprite = cfg.menuWoodFrame != null ? cfg.menuWoodFrame : cfg.panel;
                plaqueImg.type = plaqueImg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
                plaqueImg.pixelsPerUnitMultiplier = 0.25f;
                plaqueImg.color = new Color(1f, 0.94f, 0.78f, 1f);
            }

            // Balanced Left & Right Harvest Accents
            var wheat = cfg != null ? cfg.wheatIcon : null;
            var sunflower = cfg != null ? cfg.logoSunflowerIcon : null;
            var pumpkin = cfg != null ? cfg.logoPumpkinIcon : null;
            var hoe = cfg != null ? cfg.hoeIcon : null;
            var oakLeaf = cfg != null ? cfg.logoOakLeafIcon : null;
            var mapleLeaf = cfg != null ? cfg.logoMapleLeafIcon : null;
            var bigStar = cfg != null ? cfg.logoStarIcon : null;
            var smallStar = cfg != null ? cfg.logoSmallStarIcon : null;

            AddLogoAccent(plaqueRt, "LeftWheat", wheat ?? sunflower, new Vector2(0f, 0.5f), new Vector2(46f, -6f), new Vector2(56f, 56f), 12f);
            AddLogoAccent(plaqueRt, "LeftSunflower", sunflower ?? wheat, new Vector2(0f, 0.5f), new Vector2(84f, 8f), new Vector2(64f, 64f), 8f);
            var leafTopL = AddLogoAccent(plaqueRt, "LeftSproutLeaf", oakLeaf ?? cfg?.leafIcon, new Vector2(0f, 1f), new Vector2(28f, -10f), new Vector2(40f, 40f), 26f);

            AddLogoAccent(plaqueRt, "RightHoe", hoe ?? wheat, new Vector2(1f, 0.5f), new Vector2(-46f, -6f), new Vector2(56f, 56f), -12f);
            AddLogoAccent(plaqueRt, "RightPumpkin", pumpkin ?? wheat, new Vector2(1f, 0.5f), new Vector2(-84f, 4f), new Vector2(60f, 60f), -6f);
            var leafTopR = AddLogoAccent(plaqueRt, "RightSproutLeaf", oakLeaf ?? cfg?.leafIcon, new Vector2(1f, 1f), new Vector2(-28f, -10f), new Vector2(40f, 40f), -26f, flipX: true);

            // Top-Center Farm Crest sitting on upper wooden rail
            var crestLeftLeaf = AddLogoAccent(plaqueRt, "CrestLeafLeft", oakLeaf ?? cfg?.leafIcon, new Vector2(0.5f, 1f), new Vector2(-58f, 6f), new Vector2(36f, 36f), 28f);
            var crestRightLeaf = AddLogoAccent(plaqueRt, "CrestLeafRight", mapleLeaf ?? oakLeaf ?? cfg?.leafIcon, new Vector2(0.5f, 1f), new Vector2(58f, 6f), new Vector2(36f, 36f), -28f, flipX: true);
            AddLogoAccent(plaqueRt, "CrestStarLeft", smallStar, new Vector2(0.5f, 1f), new Vector2(-32f, 4f), new Vector2(26f, 26f), 10f);
            AddLogoAccent(plaqueRt, "CrestStarRight", smallStar, new Vector2(0.5f, 1f), new Vector2(32f, 4f), new Vector2(26f, 26f), -10f);
            AddLogoAccent(plaqueRt, "CrestStarCenter", bigStar, new Vector2(0.5f, 1f), new Vector2(0f, 10f), new Vector2(52f, 52f), 0f);

            // Bold 16-bit Embossed Title Text + Dark Walnut Shadow
            string initialTitle = cfg != null ? cfg.GetLocalizedTitle() : LocalizationManager.Get("game.title");
            titleShadowText = MenuThemeFactory.CreateText("GameTitleShadow", plaqueRt, initialTitle, 52f, TextAlignmentOptions.Center, new Color(0.22f, 0.10f, 0.04f, 0.95f));
            ConfigureTitleText(titleShadowText, new Vector2(4f, -5f));

            titleText = MenuThemeFactory.CreateText("GameTitle", plaqueRt, initialTitle, 52f, TextAlignmentOptions.Center, Color.white);
            ConfigureTitleText(titleText, Vector2.zero);
            titleText.enableVertexGradient = true;
            titleText.colorGradient = new VertexGradient(
                new Color(1.00f, 0.99f, 0.89f, 1f), // #FFFCE2
                new Color(1.00f, 0.99f, 0.89f, 1f),
                new Color(0.97f, 0.78f, 0.30f, 1f), // #F7C74C
                new Color(0.97f, 0.78f, 0.30f, 1f)
            );

            // Hanging Scroll Subtitle Ribbon centered along bottom edge
            var ribbon = MenuThemeFactory.CreatePanel("SubtitleScrollRibbon", container,
                cfg != null && cfg.logoScrollRibbon != null ? cfg.logoScrollRibbon : (cfg != null ? cfg.inset : null),
                Color.white, 0.35f);
            var rrt = ribbon.rectTransform;
            rrt.anchorMin = new Vector2(0.5f, 1f);
            rrt.anchorMax = new Vector2(0.5f, 1f);
            rrt.pivot = new Vector2(0.5f, 0.5f);
            rrt.anchoredPosition = new Vector2(0f, -172f);
            rrt.sizeDelta = new Vector2(460f, 58f);
            ribbon.raycastTarget = false;

            AddLogoAccent(rrt, "RibbonStarLeft", smallStar, new Vector2(0f, 0.5f), new Vector2(44f, 1f), new Vector2(20f, 20f), 0f);
            AddLogoAccent(rrt, "RibbonStarRight", smallStar, new Vector2(1f, 0.5f), new Vector2(-44f, 1f), new Vector2(20f, 20f), 0f);

            var sub = MenuThemeFactory.CreateText("Subtitle", rrt, "", 22f, TextAlignmentOptions.Center, new Color(0.29f, 0.15f, 0.07f, 1f), "game.subtitle");
            sub.fontStyle = FontStyles.Bold;
            sub.textWrappingMode = TextWrappingModes.NoWrap;
            var srt = sub.rectTransform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(62f, 6f);
            srt.offsetMax = new Vector2(-62f, -4f);

            var floatAnim = container.gameObject.AddComponent<CozyLogoFloatAnimator>();
            floatAnim.target = container;
            floatAnim.leafAccents = new[] { leafTopL, leafTopR, crestLeftLeaf, crestRightLeaf };
        }

        private static void ConfigureTitleText(TextMeshProUGUI tmp, Vector2 offset)
        {
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 40f;
            tmp.fontSizeMax = 58f;
            tmp.overflowMode = TextOverflowModes.Overflow;
            var rt = tmp.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(118f + offset.x, 22f + offset.y);
            rt.offsetMax = new Vector2(-118f + offset.x, -18f + offset.y);
        }

        private static RectTransform AddLogoAccent(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pos, Vector2 size, float rotZ, bool flipX = false)
        {
            if (sprite == null) return null;
            var rt = MenuThemeFactory.CreateUIObject(name, parent);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localEulerAngles = new Vector3(0f, 0f, rotZ);
            if (flipX) rt.localScale = new Vector3(-1f, 1f, 1f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return rt;
        }

        private void BuildPrimaryButtons(Transform parent)
        {
            var cfg = GameFlowConfig.Load();

            Sprite woodFrame = cfg != null && cfg.menuWoodFrame != null ? cfg.menuWoodFrame : (cfg != null ? cfg.panel : null);
            const float woodSliceMult = 0.75f;

            // Subtle dark drop shadow behind menu frame (matching 9-slice rounded corners)
            var frameShadow = MenuThemeFactory.CreatePanel("MenuFrameShadow", parent, woodFrame, new Color(0.08f, 0.04f, 0.01f, 0.40f), woodSliceMult);
            var fsrt = frameShadow.rectTransform;
            fsrt.anchorMin = new Vector2(0.5f, 0f);
            fsrt.anchorMax = new Vector2(0.5f, 0f);
            fsrt.pivot = new Vector2(0.5f, 0f);
            fsrt.anchoredPosition = new Vector2(4f, 38f);
            fsrt.sizeDelta = new Vector2(516f, 426f);
            frameShadow.raycastTarget = false;

            var card = MenuThemeFactory.CreatePanel("MenuButtonFrame", parent, woodFrame, Color.white, woodSliceMult);
            var crt = card.rectTransform;
            crt.anchorMin = new Vector2(0.5f, 0f);
            crt.anchorMax = new Vector2(0.5f, 0f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.anchoredPosition = new Vector2(0f, 44f);
            crt.sizeDelta = new Vector2(516f, 426f);
            card.gameObject.AddComponent<CanvasGroup>();
            card.gameObject.AddComponent<CozyPanelAnimator>();

            var v = card.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(58, 64, 72, 56);
            v.spacing = 14f;
            v.childAlignment = TextAnchor.MiddleCenter;
            v.childControlWidth = true;
            v.childControlHeight = false;

            Sprite startIcon = cfg != null ? (cfg.logoStartIcon != null ? cfg.logoStartIcon : cfg.logoSunflowerIcon) : null;
            Sprite loadIcon = cfg != null ? cfg.logoLoadIcon : null;
            Sprite settingsIcon = cfg != null ? cfg.hoeIcon : null;
            Sprite exitIcon = cfg != null ? cfg.logoExitIcon : null;

            var startBtn = MenuThemeFactory.CreateButton("StartBtn", crt, "menu.start", "Start", HandleStartClicked, CozyButtonStyle.Accent, 28f, new Vector2(394f, 62f));
            startBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 62f;
            AddButtonLeadingIcon(startBtn, startIcon);

            loadButton = MenuThemeFactory.CreateButton("LoadBtn", crt, "menu.load", "Load Game", HandleLoadClicked, CozyButtonStyle.Wood, 28f, new Vector2(394f, 62f));
            loadButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 62f;
            AddButtonLeadingIcon(loadButton, loadIcon);

            var settingsBtn = MenuThemeFactory.CreateButton("SettingsBtn", crt, "menu.settings", "Settings", HandleSettingsClicked, CozyButtonStyle.Wood, 28f, new Vector2(394f, 62f));
            settingsBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 62f;
            AddButtonLeadingIcon(settingsBtn, settingsIcon);

            var exitBtn = MenuThemeFactory.CreateButton("ExitBtn", crt, "menu.exit", "Exit", HandleExitClicked, CozyButtonStyle.Danger, 28f, new Vector2(394f, 62f));
            exitBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 62f;
            AddButtonLeadingIcon(exitBtn, exitIcon);

            loadHintText = MenuThemeFactory.CreateText("LoadHint", crt, "", 18f, TextAlignmentOptions.Center, MenuThemeFactory.InkMuted);
            loadHintText.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;
        }

        private static void AddButtonLeadingIcon(Button btn, Sprite icon)
        {
            if (btn == null || icon == null) return;
            var iconRt = MenuThemeFactory.CreateUIObject("LeadingIcon", btn.transform);
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = new Vector2(28f, 0f);
            iconRt.sizeDelta = new Vector2(30f, 30f);
            var img = iconRt.gameObject.AddComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            img.raycastTarget = false;

            var lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null)
            {
                lbl.rectTransform.offsetMin = new Vector2(46f, 4f);
                lbl.rectTransform.offsetMax = new Vector2(-24f, -4f);
            }
        }

        private void BuildCornerControls(Transform parent)
        {
            var cfg = GameFlowConfig.Load();

            // Quick language toggle pill at top-right
            var langBtn = MenuThemeFactory.CreateButton("QuickLangBtn", parent, null, "VI", () =>
            {
                var next = LocalizationManager.CurrentLanguage == GameLanguage.Vietnamese ? GameLanguage.English : GameLanguage.Vietnamese;
                var sm = SettingsManager.EnsureInstance();
                sm.Current.languageCode = next == GameLanguage.English ? "en" : "vi";
                sm.ApplyLanguage();
                sm.SaveToDisk();
            }, CozyButtonStyle.Wood, 24f, new Vector2(116f, 48f));
            var lrt = langBtn.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(1f, 1f);
            lrt.anchorMax = new Vector2(1f, 1f);
            lrt.pivot = new Vector2(1f, 1f);
            lrt.anchoredPosition = new Vector2(-28f, -24f);
            quickLangLabel = langBtn.GetComponentInChildren<TextMeshProUGUI>();

            // Version badge pill at bottom-left for readability over corner tree canopy
            var pillRt = MenuThemeFactory.CreateUIObject("VersionPill", parent);
            pillRt.anchorMin = new Vector2(0f, 0f);
            pillRt.anchorMax = new Vector2(0f, 0f);
            pillRt.pivot = new Vector2(0f, 0f);
            pillRt.anchoredPosition = new Vector2(20f, 14f);
            pillRt.sizeDelta = new Vector2(200f, 34f);
            var pillImg = pillRt.gameObject.AddComponent<Image>();
            pillImg.color = new Color(0.08f, 0.06f, 0.04f, 0.55f);
            pillImg.raycastTarget = false;

            var ver = MenuThemeFactory.CreateText("VersionLabel", pillRt,
                (cfg != null ? cfg.versionLabel : "v1.0") + " • Unity 6.3",
                19f, TextAlignmentOptions.Center, MenuThemeFactory.InkLight);
            MenuThemeFactory.StretchFull(ver.rectTransform, 8f, 2f);
        }

        private void RefreshDynamicTexts()
        {
            var cfg = GameFlowConfig.Load();
            string resolvedTitle = cfg != null ? cfg.GetLocalizedTitle() : LocalizationManager.Get("game.title");
            if (titleText != null) titleText.text = resolvedTitle;
            if (titleShadowText != null) titleShadowText.text = resolvedTitle;

            if (quickLangLabel != null)
                quickLangLabel.text = LocalizationManager.CurrentLanguage == GameLanguage.English ? "EN" : "VI";

            bool hasSaves = SaveGameManager.EnsureInstance().HasAnyValidSaves();
            if (loadHintText != null)
            {
                loadHintText.text = hasSaves ? "" : LocalizationManager.Get("menu.no_saves_hint");
                loadHintText.gameObject.SetActive(!hasSaves);
            }
        }

        private void HandleStartClicked()
        {
            if (UIStateManager.IsLoadingScene) return;
            mainPanelRoot.SetActive(false);
            characterCreationPanel.Open(() =>
            {
                mainPanelRoot.SetActive(true);
                RefreshDynamicTexts();
            });
        }

        private void HandleLoadClicked()
        {
            if (UIStateManager.IsLoadingScene) return;
            mainPanelRoot.SetActive(false);
            loadGamePanel.Open(
                closeCallback: () =>
                {
                    mainPanelRoot.SetActive(true);
                    RefreshDynamicTexts();
                },
                askIfUnsaved: false,
                newGameCallback: () =>
                {
                    characterCreationPanel.Open(() =>
                    {
                        mainPanelRoot.SetActive(true);
                        RefreshDynamicTexts();
                    });
                });
        }

        private void HandleSettingsClicked()
        {
            if (UIStateManager.IsLoadingScene) return;
            mainPanelRoot.SetActive(false);
            settingsPanel.Open(() =>
            {
                mainPanelRoot.SetActive(true);
                RefreshDynamicTexts();
            });
        }

        private void HandleExitClicked()
        {
            dialog.Show(
                LocalizationManager.Get("menu.exit_title"),
                LocalizationManager.Get("menu.exit_message"),
                LocalizationManager.Get("common.confirm"),
                LocalizationManager.Get("common.cancel"),
                () =>
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                },
                dangerConfirm: true);
        }
    }
}

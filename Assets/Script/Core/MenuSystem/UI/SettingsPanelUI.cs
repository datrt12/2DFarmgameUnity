// ============================================================================
// [CHỨC NĂNG]: SettingsPanelUI — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Shared 4-tab Cozy Harvest Settings panel (Audio, Display, Language, Gameplay)
    /// used identically by Main Menu and Pause Menu. Includes real-time AudioMixer sliders,
    /// Display mode/resolution/refresh/VSync/FPS with 15-second unscaled Revert dialog,
    /// instant English/Vietnamese switching, and connected Gameplay options.
    /// </summary>
    public sealed class SettingsPanelUI : MonoBehaviour
    {
        public bool IsOpen => root != null && root.activeSelf;

        private GameObject root;
        private ConfirmationDialog dialog;
        private Action onClose;

        private SettingsData draft;
        private int activeTab;

        // Tab buttons & pages (Audio, Display, Language, Gameplay, Controls)
        private readonly Button[] tabButtons = new Button[5];
        private readonly GameObject[] tabPages = new GameObject[5];

        // Controls / Keybindings (0..3 = Mania lanes D/F/J/K, 4 = Skills menu key)
        private readonly Button[] keybindButtons = new Button[5];
        private readonly TextMeshProUGUI[] keybindButtonLabels = new TextMeshProUGUI[5];
        private readonly Image[] keybindButtonImages = new Image[5];
        private int capturingKeySlot = -1;

        // Audio controls
        private Slider masterSlider, musicSlider, sfxSlider, ambientSlider, uiSlider;
        private TextMeshProUGUI masterPct, musicPct, sfxPct, ambientPct, uiPct;
        private Toggle muteToggle;

        // Display controls
        private readonly FullScreenMode[] displayModes = { FullScreenMode.ExclusiveFullScreen, FullScreenMode.Windowed, FullScreenMode.FullScreenWindow };
        private List<Vector2Int> supportedResolutions = new();
        private List<RefreshRate> supportedRefreshRates = new();
        private readonly int[] fpsOptions = { 30, 60, 120, 144, 165, -1 };

        private int selectedModeIdx;
        private int selectedResIdx;
        private int selectedRefreshIdx;
        private int selectedFpsIdx;
        private TextMeshProUGUI modeValueText, resValueText, refreshValueText, fpsValueText, vsyncNoteText;
        private Toggle vsyncToggle;

        // Language controls
        private Button langViBtn, langEnBtn;
        private Image langViOutline, langEnOutline;

        // Gameplay controls
        private Toggle tooltipsToggle, fpsOverlayToggle;
        private Slider uiScaleSlider;
        private TextMeshProUGUI uiScalePct;

        private bool suppressCallbacks;

        public static SettingsPanelUI Create(Transform parent, ConfirmationDialog sharedDialog)
        {
            var go = new GameObject("SettingsPanelUI", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            MenuThemeFactory.StretchFull(go.GetComponent<RectTransform>());
            var panel = go.AddComponent<SettingsPanelUI>();
            panel.dialog = sharedDialog;
            panel.BuildUI();
            panel.HideQuiet();
            return panel;
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            CancelKeyCapture();
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (capturingKeySlot < 0 || !IsOpen) return;

            if (KeybindingUtils.TryCapturePressedKey(out var key, out bool cancelled))
            {
                if (draft != null)
                {
                    if (capturingKeySlot < 4)
                        draft.RebindManiaLane(capturingKeySlot, key);
                    else
                        draft.skillsMenuKey = KeybindingUtils.SerializeKey(key, KeybindingUtils.DefaultSkillsMenuKey);
                }
                CancelKeyCapture();
                UIAudioController.PlayConfirm();
                RefreshKeybindLabels();
            }
            else if (cancelled)
            {
                CancelKeyCapture();
                UIStateManager.ConsumeEscapeThisFrame();
                UIAudioController.PlayCancel();
                RefreshKeybindLabels();
            }
        }

        private void OnLanguageChanged(GameLanguage _)
        {
            RefreshDisplayLabels();
            RefreshLanguageHighlights();
            RefreshKeybindLabels();
        }

        public void Open(Action closeCallback)
        {
            onClose = closeCallback;
            var mgr = SettingsManager.EnsureInstance();
            draft = mgr.Current.Clone();
            supportedResolutions = SettingsManager.GetSupportedResolutions();
            SyncControlsFromDraft();
            SelectTab(activeTab);
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            UIAudioController.PlayOpen();
        }

        public void Close()
        {
            if (!IsOpen) return;
            CancelKeyCapture();
            // Revert unsaved live audio/language preview if user backed out without Apply
            var mgr = SettingsManager.EnsureInstance();
            mgr.ApplyAudio();
            mgr.ApplyLanguage();
            mgr.ApplyGameplay();

            HideQuiet();
            UIAudioController.PlayClose();
            var cb = onClose;
            onClose = null;
            cb?.Invoke();
        }

        public void HideQuiet()
        {
            CancelKeyCapture();
            if (root != null) root.SetActive(false);
        }

        private void BuildUI()
        {
            root = MenuThemeFactory.CreateDimBackdrop("SettingsRoot", transform).gameObject;

            var window = MenuThemeFactory.CreatePanel("SettingsWindow", root.transform);
            var wrt = window.rectTransform;
            wrt.anchorMin = new Vector2(0.5f, 0.5f);
            wrt.anchorMax = new Vector2(0.5f, 0.5f);
            wrt.pivot = new Vector2(0.5f, 0.5f);
            wrt.sizeDelta = new Vector2(1060f, 760f);
            window.gameObject.AddComponent<CanvasGroup>();
            window.gameObject.AddComponent<CozyPanelAnimator>();

            // Header bar
            var header = MenuThemeFactory.CreateUIObject("Header", wrt);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -22f);
            header.sizeDelta = new Vector2(-64f, 56f);

            var title = MenuThemeFactory.CreateText("Title", header, "Settings", 38f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, "settings.title");
            title.fontStyle = FontStyles.Bold;
            MenuThemeFactory.StretchFull(title.rectTransform, 8f, 0f);

            var closeBtn = MenuThemeFactory.CreateButton("CloseBtn", header, null, "", Close, CozyButtonStyle.Close, 22f, new Vector2(46f, 46f));
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(1f, 0.5f);
            crt.anchorMax = new Vector2(1f, 0.5f);
            crt.pivot = new Vector2(1f, 0.5f);
            crt.anchoredPosition = Vector2.zero;

            // Tabs row
            var tabRow = MenuThemeFactory.CreateUIObject("TabRow", wrt);
            tabRow.anchorMin = new Vector2(0f, 1f);
            tabRow.anchorMax = new Vector2(1f, 1f);
            tabRow.pivot = new Vector2(0.5f, 1f);
            tabRow.anchoredPosition = new Vector2(0f, -88f);
            tabRow.sizeDelta = new Vector2(-72f, 56f);
            var th = tabRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            th.spacing = 10f;
            th.childControlWidth = true;
            th.childControlHeight = true;
            th.childForceExpandWidth = true;

            string[] tabKeys = { "settings.tab_audio", "settings.tab_display", "settings.tab_language", "settings.tab_gameplay", "settings.tab_controls" };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                tabButtons[i] = MenuThemeFactory.CreateButton($"Tab_{i}", tabRow, tabKeys[i], "", () => SelectTab(idx), CozyButtonStyle.Tab, 22f);
            }

            // Content inset area
            var contentBox = MenuThemeFactory.CreateInset("ContentInset", wrt, new Color(0.96f, 0.90f, 0.77f, 1f));
            var cbrt = contentBox.rectTransform;
            cbrt.anchorMin = new Vector2(0f, 0f);
            cbrt.anchorMax = new Vector2(1f, 1f);
            cbrt.offsetMin = new Vector2(36f, 108f);
            cbrt.offsetMax = new Vector2(-36f, -150f);

            tabPages[0] = BuildAudioTab(cbrt);
            tabPages[1] = BuildDisplayTab(cbrt);
            tabPages[2] = BuildLanguageTab(cbrt);
            tabPages[3] = BuildGameplayTab(cbrt);
            tabPages[4] = BuildControlsTab(cbrt);

            // Footer action buttons: Reset Default, Apply, Back
            var footer = MenuThemeFactory.CreateUIObject("Footer", wrt);
            footer.anchorMin = new Vector2(0f, 0f);
            footer.anchorMax = new Vector2(1f, 0f);
            footer.pivot = new Vector2(0.5f, 0f);
            footer.anchoredPosition = new Vector2(0f, 28f);
            footer.sizeDelta = new Vector2(-72f, 62f);

            var fh = footer.gameObject.AddComponent<HorizontalLayoutGroup>();
            fh.spacing = 18f;
            fh.childAlignment = TextAnchor.MiddleRight;
            fh.childControlWidth = false;
            fh.childControlHeight = true;

            MenuThemeFactory.CreateButton("ResetBtn", footer, "common.reset_default", "Reset", HandleResetDefault, CozyButtonStyle.Danger, 23f, new Vector2(260f, 58f));
            var spacer = MenuThemeFactory.CreateUIObject("Spacer", footer);
            spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            MenuThemeFactory.CreateButton("ApplyBtn", footer, "common.apply", "Apply", HandleApply, CozyButtonStyle.Accent, 26f, new Vector2(210f, 58f));
            MenuThemeFactory.CreateButton("BackBtn", footer, "common.back", "Back", Close, CozyButtonStyle.Wood, 26f, new Vector2(200f, 58f));
        }

        private GameObject BuildAudioTab(Transform parent)
        {
            var page = CreateTabPage("AudioPage", parent);
            (masterSlider, masterPct) = AddSliderRow(page, "settings.master_vol", v => { if (suppressCallbacks) return; draft.masterVolume = v; PreviewAudio(); });
            (musicSlider, musicPct) = AddSliderRow(page, "settings.music_vol", v => { if (suppressCallbacks) return; draft.musicVolume = v; PreviewAudio(); });
            (sfxSlider, sfxPct) = AddSliderRow(page, "settings.sfx_vol", v => { if (suppressCallbacks) return; draft.sfxVolume = v; PreviewAudio(); });
            (ambientSlider, ambientPct) = AddSliderRow(page, "settings.ambient_vol", v => { if (suppressCallbacks) return; draft.ambientVolume = v; PreviewAudio(); });
            (uiSlider, uiPct) = AddSliderRow(page, "settings.ui_vol", v => { if (suppressCallbacks) return; draft.uiVolume = v; PreviewAudio(); });
            MenuThemeFactory.CreateSeparator(page, 3f);
            muteToggle = AddToggleRow(page, "settings.mute_all", v => { if (suppressCallbacks) return; draft.muteAll = v; PreviewAudio(); }, useCheckbox: true);
            return page.gameObject;
        }

        private GameObject BuildDisplayTab(Transform parent)
        {
            var page = CreateTabPage("DisplayPage", parent);
            modeValueText = AddSelectorRow(page, "settings.display_mode", () => CycleDisplayMode(-1), () => CycleDisplayMode(1));
            resValueText = AddSelectorRow(page, "settings.resolution", () => CycleResolution(-1), () => CycleResolution(1));
            refreshValueText = AddSelectorRow(page, "settings.refresh_rate", () => CycleRefreshRate(-1), () => CycleRefreshRate(1));
            MenuThemeFactory.CreateSeparator(page, 3f);
            vsyncToggle = AddToggleRow(page, "settings.vsync", v =>
            {
                if (suppressCallbacks) return;
                draft.vSync = v;
                RefreshDisplayLabels();
            });
            fpsValueText = AddSelectorRow(page, "settings.fps_limit", () => CycleFps(-1), () => CycleFps(1));

            vsyncNoteText = MenuThemeFactory.CreateText("VsyncNote", page, "", 21f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkMuted, "settings.vsync_note");
            vsyncNoteText.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;
            return page.gameObject;
        }

        private GameObject BuildLanguageTab(Transform parent)
        {
            var page = CreateTabPage("LanguagePage", parent);

            var lbl = MenuThemeFactory.CreateText("LangLabel", page, "", 28f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, "settings.language_label");
            lbl.fontStyle = FontStyles.Bold;
            lbl.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;

            var row = MenuThemeFactory.CreateUIObject("LangRow", page);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 96f;
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 28f;
            h.childControlWidth = false;
            h.childControlHeight = true;

            langViBtn = MenuThemeFactory.CreateButton("LangViBtn", row, "settings.lang_vi", "Tiếng Việt", () => SelectLanguage("vi"), CozyButtonStyle.Wood, 30f, new Vector2(310f, 84f));
            langViOutline = AddSelectionFrame(langViBtn.transform);

            langEnBtn = MenuThemeFactory.CreateButton("LangEnBtn", row, "settings.lang_en", "English", () => SelectLanguage("en"), CozyButtonStyle.Wood, 30f, new Vector2(310f, 84f));
            langEnOutline = AddSelectionFrame(langEnBtn.transform);

            var note = MenuThemeFactory.CreateText("LangNote", page, "", 22f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkMuted, "settings.lang_note");
            note.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

            var sample = MenuThemeFactory.CreateText("ViFontCheck", page,
                "Tiếng Việt có dấu: ă â đ ê ô ơ ư • Ă Â Đ Ê Ô Ơ Ư • Nông trại yên bình",
                23f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark);
            sample.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

            return page.gameObject;
        }

        private GameObject BuildGameplayTab(Transform parent)
        {
            var page = CreateTabPage("GameplayPage", parent);
            tooltipsToggle = AddToggleRow(page, "settings.show_tooltips", v => { if (suppressCallbacks) return; draft.showTooltips = v; });
            fpsOverlayToggle = AddToggleRow(page, "settings.show_fps", v => { if (suppressCallbacks) return; draft.showFps = v; });
            MenuThemeFactory.CreateSeparator(page, 3f);
            (uiScaleSlider, uiScalePct) = AddSliderRow(page, "settings.ui_scale", v =>
            {
                if (suppressCallbacks) return;
                draft.uiScale = v;
                if (uiScalePct != null) uiScalePct.text = $"{Mathf.RoundToInt(v * 100f)}%";
            }, 0.85f, 1.15f);
            return page.gameObject;
        }

        private GameObject BuildControlsTab(Transform parent)
        {
            var page = CreateTabPage("ControlsPage", parent);
            page.GetComponent<VerticalLayoutGroup>().spacing = 10f;

            var fishHeader = MenuThemeFactory.CreateText("FishingKeysHeader", page, "4K Fishing Minigame", 25f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, "settings.controls_fishing_header");
            fishHeader.fontStyle = FontStyles.Bold;
            fishHeader.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

            string[] laneLocKeys = { "settings.controls_lane_0", "settings.controls_lane_1", "settings.controls_lane_2", "settings.controls_lane_3" };
            for (int i = 0; i < 4; i++)
                AddKeybindRow(page, i, laneLocKeys[i]);

            MenuThemeFactory.CreateSeparator(page, 2f);

            var uiHeader = MenuThemeFactory.CreateText("UiKeysHeader", page, "Menu Shortcuts", 25f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, "settings.controls_ui_header");
            uiHeader.fontStyle = FontStyles.Bold;
            uiHeader.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

            AddKeybindRow(page, 4, "settings.controls_skills");

            var bottomRow = MenuThemeFactory.CreateUIObject("KeybindBottomRow", page);
            bottomRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;
            var bh = bottomRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            bh.spacing = 14f;
            bh.childAlignment = TextAnchor.MiddleLeft;
            bh.childControlWidth = false;
            bh.childControlHeight = true;

            var hint = MenuThemeFactory.CreateText("Hint", bottomRow, "", 19f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkMuted, "settings.controls_hint");
            var hle = hint.gameObject.AddComponent<LayoutElement>();
            hle.preferredWidth = 650f;

            MenuThemeFactory.CreateButton("ResetKeysBtn", bottomRow, "settings.controls_reset_keys", "Reset Keys", () =>
            {
                CancelKeyCapture();
                draft?.ResetKeybindingsToDefault();
                RefreshKeybindLabels();
                UIAudioController.PlayClick();
            }, CozyButtonStyle.Wood, 20f, new Vector2(210f, 44f));

            return page.gameObject;
        }

        private void AddKeybindRow(Transform parent, int slotIndex, string locKey)
        {
            var row = MenuThemeFactory.CreateUIObject($"KeyRow_{slotIndex}", parent);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 18f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = false;
            h.childControlHeight = true;

            var lbl = MenuThemeFactory.CreateText("Label", row, "", 23f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, locKey);
            lbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 420f;

            int capturedSlot = slotIndex;
            var btn = MenuThemeFactory.CreateButton($"BindBtn_{slotIndex}", row, null, "D", () => BeginKeyCapture(capturedSlot), CozyButtonStyle.Wood, 23f, new Vector2(240f, 44f));
            keybindButtons[slotIndex] = btn;
            keybindButtonLabels[slotIndex] = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            keybindButtonImages[slotIndex] = btn.GetComponent<Image>();
        }

        private void BeginKeyCapture(int slotIndex)
        {
            if (capturingKeySlot == slotIndex)
            {
                CancelKeyCapture();
                RefreshKeybindLabels();
                return;
            }
            capturingKeySlot = slotIndex;
            KeybindingUtils.IsCapturing = true;
            UIAudioController.PlayClick();
            RefreshKeybindLabels();
        }

        private void CancelKeyCapture()
        {
            if (capturingKeySlot >= 0)
            {
                capturingKeySlot = -1;
                KeybindingUtils.IsCapturing = false;
            }
        }

        private void RefreshKeybindLabels()
        {
            if (draft == null) return;
            for (int i = 0; i < keybindButtonLabels.Length; i++)
            {
                var lbl = keybindButtonLabels[i];
                if (lbl == null) continue;
                bool isCapturingThis = capturingKeySlot == i;
                if (isCapturingThis)
                {
                    lbl.text = LocalizationManager.Get("settings.controls_press_key");
                }
                else
                {
                    var key = i < 4
                        ? KeybindingUtils.ParseKey(draft.GetManiaKeyName(i), KeybindingUtils.DefaultManiaKeys[i])
                        : KeybindingUtils.ParseKey(draft.skillsMenuKey, KeybindingUtils.DefaultSkillsMenuKey);
                    lbl.text = $"[ {KeybindingUtils.FormatKeyLabel(key)} ]";
                }

                if (keybindButtonImages[i] != null)
                    keybindButtonImages[i].color = isCapturingThis ? new Color(1f, 0.85f, 0.35f, 1f) : Color.white;
            }
        }

        private static RectTransform CreateTabPage(string name, Transform parent)
        {
            var rt = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject(name, parent), 34f, 22f);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 14f;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return rt;
        }

        private (Slider, TextMeshProUGUI) AddSliderRow(Transform parent, string locKey, Action<float> onChanged, float min = 0f, float max = 1f)
        {
            var row = MenuThemeFactory.CreateUIObject("Row_" + locKey, parent);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 18f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = false;
            h.childControlHeight = true;

            var lbl = MenuThemeFactory.CreateText("Label", row, "", 25f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, locKey);
            lbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 340f;

            var pct = MenuThemeFactory.CreateText("Percent", row, "100%", 25f, TextAlignmentOptions.MidlineRight, MenuThemeFactory.InkDark);
            pct.fontStyle = FontStyles.Bold;
            pct.gameObject.AddComponent<LayoutElement>().preferredWidth = 86f;

            var slider = MenuThemeFactory.CreateCozySlider("Slider", row, min, max, min, v =>
            {
                pct.text = $"{Mathf.RoundToInt(v * 100f)}%";
                onChanged?.Invoke(v);
            });
            var sle = slider.gameObject.AddComponent<LayoutElement>();
            sle.preferredWidth = 420f;
            sle.preferredHeight = 36f;

            // Place Percent to the right of Slider
            pct.transform.SetAsLastSibling();
            return (slider, pct);
        }

        private Toggle AddToggleRow(Transform parent, string locKey, Action<bool> onChanged, bool useCheckbox = false)
        {
            var row = MenuThemeFactory.CreateUIObject("Row_" + locKey, parent);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 18f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = false;
            h.childControlHeight = false;

            var lbl = MenuThemeFactory.CreateText("Label", row, "", 25f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, locKey);
            var lle = lbl.gameObject.AddComponent<LayoutElement>();
            lle.preferredWidth = 420f;
            lle.preferredHeight = 44f;

            var toggle = MenuThemeFactory.CreateCozyToggle("Toggle", row, false, onChanged, useCheckbox);
            return toggle;
        }

        private TextMeshProUGUI AddSelectorRow(Transform parent, string locKey, Action onPrev, Action onNext)
        {
            var row = MenuThemeFactory.CreateUIObject("Row_" + locKey, parent);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 56f;
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 14f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = false;
            h.childControlHeight = true;

            var lbl = MenuThemeFactory.CreateText("Label", row, "", 25f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, locKey);
            lbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 340f;

            MenuThemeFactory.CreateButton("PrevBtn", row, null, "<", onPrev, CozyButtonStyle.Wood, 26f, new Vector2(54f, 48f));

            var valBg = MenuThemeFactory.CreateInset("ValueBox", row, new Color(0.99f, 0.95f, 0.86f, 1f));
            valBg.gameObject.AddComponent<LayoutElement>().preferredWidth = 360f;
            var valTxt = MenuThemeFactory.CreateText("Value", valBg.rectTransform, "", 24f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            valTxt.fontStyle = FontStyles.Bold;
            MenuThemeFactory.StretchFull(valTxt.rectTransform, 8f, 2f);

            MenuThemeFactory.CreateButton("NextBtn", row, null, ">", onNext, CozyButtonStyle.Wood, 26f, new Vector2(54f, 48f));
            return valTxt;
        }

        private static Image AddSelectionFrame(Transform parent)
        {
            var cfg = GameFlowConfig.Load();
            var frame = MenuThemeFactory.CreatePanel("FocusFrame", parent, cfg != null ? cfg.focusFrame : null, new Color(0.95f, 0.72f, 0.16f, 1f), 0.25f);
            MenuThemeFactory.StretchFull(frame.rectTransform, -4f, -4f);
            frame.raycastTarget = false;
            return frame;
        }

        private void SelectTab(int index)
        {
            CancelKeyCapture();
            activeTab = Mathf.Clamp(index, 0, 4);
            var cfg = GameFlowConfig.Load();
            for (int i = 0; i < 5; i++)
            {
                if (tabPages[i] != null) tabPages[i].SetActive(i == activeTab);
                if (tabButtons[i] != null && cfg != null)
                {
                    var img = tabButtons[i].GetComponent<Image>();
                    if (img != null) img.sprite = i == activeTab ? cfg.tabSelected : cfg.tabUnselected;
                }
            }
            if (activeTab == 4) RefreshKeybindLabels();
        }

        private void SyncControlsFromDraft()
        {
            suppressCallbacks = true;

            masterSlider.value = draft.masterVolume; masterPct.text = $"{Mathf.RoundToInt(draft.masterVolume * 100f)}%";
            musicSlider.value = draft.musicVolume; musicPct.text = $"{Mathf.RoundToInt(draft.musicVolume * 100f)}%";
            sfxSlider.value = draft.sfxVolume; sfxPct.text = $"{Mathf.RoundToInt(draft.sfxVolume * 100f)}%";
            ambientSlider.value = draft.ambientVolume; ambientPct.text = $"{Mathf.RoundToInt(draft.ambientVolume * 100f)}%";
            uiSlider.value = draft.uiVolume; uiPct.text = $"{Mathf.RoundToInt(draft.uiVolume * 100f)}%";
            muteToggle.isOn = draft.muteAll;

            selectedModeIdx = Array.IndexOf(displayModes, (FullScreenMode)draft.fullScreenMode);
            if (selectedModeIdx < 0) selectedModeIdx = 2;

            selectedResIdx = supportedResolutions.FindIndex(r => r.x == draft.resolutionWidth && r.y == draft.resolutionHeight);
            if (selectedResIdx < 0) selectedResIdx = supportedResolutions.Count - 1;

            RebuildRefreshRatesForSelectedResolution();

            selectedFpsIdx = Array.IndexOf(fpsOptions, draft.fpsLimit);
            if (selectedFpsIdx < 0) selectedFpsIdx = 1;
            vsyncToggle.isOn = draft.vSync;

            tooltipsToggle.isOn = draft.showTooltips;
            fpsOverlayToggle.isOn = draft.showFps;
            uiScaleSlider.value = draft.uiScale;
            uiScalePct.text = $"{Mathf.RoundToInt(draft.uiScale * 100f)}%";

            suppressCallbacks = false;
            RefreshDisplayLabels();
            RefreshLanguageHighlights();
            RefreshKeybindLabels();
        }

        private void RebuildRefreshRatesForSelectedResolution()
        {
            var res = supportedResolutions[Mathf.Clamp(selectedResIdx, 0, supportedResolutions.Count - 1)];
            supportedRefreshRates = SettingsManager.GetSupportedRefreshRates(res.x, res.y);
            int targetHz = Mathf.RoundToInt((float)draft.refreshRateNumerator / Mathf.Max(1u, draft.refreshRateDenominator));
            selectedRefreshIdx = supportedRefreshRates.FindIndex(r => Mathf.RoundToInt((float)r.value) == targetHz);
            if (selectedRefreshIdx < 0) selectedRefreshIdx = supportedRefreshRates.Count - 1;
        }

        private void CycleDisplayMode(int delta)
        {
            selectedModeIdx = (selectedModeIdx + delta + displayModes.Length) % displayModes.Length;
            draft.fullScreenMode = (int)displayModes[selectedModeIdx];
            RefreshDisplayLabels();
        }

        private void CycleResolution(int delta)
        {
            if (supportedResolutions.Count == 0) return;
            selectedResIdx = (selectedResIdx + delta + supportedResolutions.Count) % supportedResolutions.Count;
            var res = supportedResolutions[selectedResIdx];
            draft.resolutionWidth = res.x;
            draft.resolutionHeight = res.y;
            RebuildRefreshRatesForSelectedResolution();
            var rr = supportedRefreshRates[selectedRefreshIdx];
            draft.refreshRateNumerator = rr.numerator;
            draft.refreshRateDenominator = rr.denominator;
            RefreshDisplayLabels();
        }

        private void CycleRefreshRate(int delta)
        {
            if (supportedRefreshRates.Count == 0) return;
            selectedRefreshIdx = (selectedRefreshIdx + delta + supportedRefreshRates.Count) % supportedRefreshRates.Count;
            var rr = supportedRefreshRates[selectedRefreshIdx];
            draft.refreshRateNumerator = rr.numerator;
            draft.refreshRateDenominator = rr.denominator;
            RefreshDisplayLabels();
        }

        private void CycleFps(int delta)
        {
            selectedFpsIdx = (selectedFpsIdx + delta + fpsOptions.Length) % fpsOptions.Length;
            draft.fpsLimit = fpsOptions[selectedFpsIdx];
            RefreshDisplayLabels();
        }

        private void RefreshDisplayLabels()
        {
            if (modeValueText == null || draft == null) return;
            modeValueText.text = (FullScreenMode)draft.fullScreenMode switch
            {
                FullScreenMode.ExclusiveFullScreen => LocalizationManager.Get("settings.mode_fullscreen"),
                FullScreenMode.Windowed => LocalizationManager.Get("settings.mode_windowed"),
                _ => LocalizationManager.Get("settings.mode_borderless")
            };

            if (supportedResolutions.Count > 0)
            {
                var r = supportedResolutions[Mathf.Clamp(selectedResIdx, 0, supportedResolutions.Count - 1)];
                resValueText.text = $"{r.x} × {r.y}";
            }
            if (supportedRefreshRates.Count > 0)
            {
                var rr = supportedRefreshRates[Mathf.Clamp(selectedRefreshIdx, 0, supportedRefreshRates.Count - 1)];
                refreshValueText.text = $"{Mathf.RoundToInt((float)rr.value)} Hz";
            }

            int fps = fpsOptions[Mathf.Clamp(selectedFpsIdx, 0, fpsOptions.Length - 1)];
            fpsValueText.text = fps <= 0 ? LocalizationManager.Get("settings.fps_unlimited") : $"{fps} FPS";
            if (vsyncNoteText != null) vsyncNoteText.gameObject.SetActive(draft.vSync);
        }

        private void SelectLanguage(string code)
        {
            draft.languageCode = code;
            LocalizationManager.SetLanguageByCode(code, notify: true);
            RefreshLanguageHighlights();
        }

        private void RefreshLanguageHighlights()
        {
            if (draft == null) return;
            bool isVi = draft.languageCode != "en";
            if (langViOutline != null) langViOutline.enabled = isVi;
            if (langEnOutline != null) langEnOutline.enabled = !isVi;
        }

        private void PreviewAudio()
        {
            var mgr = SettingsManager.EnsureInstance();
            var saved = mgr.Current;
            // Temporarily apply audio parameters live while dragging sliders
            float prevMaster = saved.masterVolume, prevMusic = saved.musicVolume, prevSfx = saved.sfxVolume, prevAmb = saved.ambientVolume, prevUi = saved.uiVolume;
            bool prevMute = saved.muteAll;
            saved.masterVolume = draft.masterVolume;
            saved.musicVolume = draft.musicVolume;
            saved.sfxVolume = draft.sfxVolume;
            saved.ambientVolume = draft.ambientVolume;
            saved.uiVolume = draft.uiVolume;
            saved.muteAll = draft.muteAll;
            mgr.ApplyAudio();
            // Restore committed fields until Apply is clicked (mixer keeps preview until Apply or Close)
            saved.masterVolume = prevMaster; saved.musicVolume = prevMusic; saved.sfxVolume = prevSfx; saved.ambientVolume = prevAmb; saved.uiVolume = prevUi; saved.muteAll = prevMute;
        }

        private void HandleApply()
        {
            var mgr = SettingsManager.EnsureInstance();
            var prev = mgr.Current.Clone();

            bool displayChanged =
                prev.resolutionWidth != draft.resolutionWidth ||
                prev.resolutionHeight != draft.resolutionHeight ||
                prev.fullScreenMode != draft.fullScreenMode ||
                prev.refreshRateNumerator != draft.refreshRateNumerator ||
                prev.refreshRateDenominator != draft.refreshRateDenominator;

            DisplaySnapshot rollback = mgr.CaptureCurrentDisplaySnapshot();

            // Commit non-display settings immediately
            CopyInto(draft, mgr.Current);
            mgr.ApplyAll(applyDisplay: true);

            if (displayChanged && dialog != null)
            {
                dialog.ShowCountdown(
                    LocalizationManager.Get("settings.revert_title"),
                    secs => LocalizationManager.Format("settings.revert_message", secs),
                    15f,
                    LocalizationManager.Get("settings.keep_changes"),
                    LocalizationManager.Get("settings.revert_now"),
                    onKeep: () =>
                    {
                        mgr.SaveToDisk();
                    },
                    onRevert: () =>
                    {
                        mgr.ApplyDisplaySnapshot(rollback);
                        draft = mgr.Current.Clone();
                        SyncControlsFromDraft();
                        mgr.SaveToDisk();
                    });
            }
            else
            {
                mgr.SaveToDisk();
                UIAudioController.PlayConfirm();
            }
        }

        private void HandleResetDefault()
        {
            var mgr = SettingsManager.EnsureInstance();
            mgr.ResetToDefaults();
            draft = mgr.Current.Clone();
            SyncControlsFromDraft();
            UIAudioController.PlayConfirm();
        }

        private static void CopyInto(SettingsData src, SettingsData dst)
        {
            dst.masterVolume = src.masterVolume;
            dst.musicVolume = src.musicVolume;
            dst.sfxVolume = src.sfxVolume;
            dst.ambientVolume = src.ambientVolume;
            dst.uiVolume = src.uiVolume;
            dst.muteAll = src.muteAll;
            dst.fullScreenMode = src.fullScreenMode;
            dst.resolutionWidth = src.resolutionWidth;
            dst.resolutionHeight = src.resolutionHeight;
            dst.refreshRateNumerator = src.refreshRateNumerator;
            dst.refreshRateDenominator = src.refreshRateDenominator;
            dst.vSync = src.vSync;
            dst.fpsLimit = src.fpsLimit;
            dst.languageCode = src.languageCode;
            dst.showTooltips = src.showTooltips;
            dst.showFps = src.showFps;
            dst.uiScale = src.uiScale;
            dst.maniaKey0 = src.maniaKey0;
            dst.maniaKey1 = src.maniaKey1;
            dst.maniaKey2 = src.maniaKey2;
            dst.maniaKey3 = src.maniaKey3;
            dst.skillsMenuKey = src.skillsMenuKey;
        }
    }
}

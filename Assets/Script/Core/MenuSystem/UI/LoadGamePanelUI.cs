// ============================================================================
// [CHỨC NĂNG]: LoadGamePanelUI — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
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
    /// Shared Load Game menu faithful to the starry night-sky & golden-wood parchment Save Slot layout,
    /// built with Cozy Harvest UI assets, live pixel Farmer previews, real SaveGameManager data,
    /// twinkling pixel stars, scroll arrows, Delete confirmation, and empty state.
    /// </summary>
    public sealed class LoadGamePanelUI : MonoBehaviour
    {
        public bool IsOpen => root != null && root.activeSelf;

        private GameObject root;
        private ConfirmationDialog dialog;
        private Action onClose;
        private Action onRequestNewGame;
        private bool requireUnsavedConfirmation;

        private ScrollRect scrollRect;
        private RectTransform slotContainer;
        private GameObject emptyStateRoot;
        private readonly List<StarWidget> stars = new();
        private Texture2D nightSkyTex;
        private bool loadingSlot;

        private sealed class StarWidget
        {
            public Image Image;
            public float Phase;
            public float Speed;
            public float BaseAlpha;
        }

        public static LoadGamePanelUI Create(Transform parent, ConfirmationDialog sharedDialog)
        {
            var go = new GameObject("LoadGamePanelUI", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            MenuThemeFactory.StretchFull(go.GetComponent<RectTransform>());
            var ui = go.AddComponent<LoadGamePanelUI>();
            ui.dialog = sharedDialog;
            ui.BuildUI();
            ui.HideQuiet();
            return ui;
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (nightSkyTex != null) Destroy(nightSkyTex);
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnLanguageChanged(GameLanguage _)
        {
            if (IsOpen) RefreshList();
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (!IsOpen) return;
            float t = Time.unscaledTime;
            for (int i = 0; i < stars.Count; i++)
            {
                var s = stars[i];
                if (s.Image == null) continue;
                float twinkle = 0.55f + 0.45f * Mathf.Sin(t * s.Speed + s.Phase);
                var c = s.Image.color;
                c.a = s.BaseAlpha * twinkle;
                s.Image.color = c;
            }
        }

        public void Open(Action closeCallback, bool askIfUnsaved, Action newGameCallback = null)
        {
            onClose = closeCallback;
            requireUnsavedConfirmation = askIfUnsaved;
            onRequestNewGame = newGameCallback;
            loadingSlot = false;
            RefreshList();
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            UIAudioController.PlayOpen();
        }

        public void Close()
        {
            if (!IsOpen) return;
            HideQuiet();
            UIAudioController.PlayClose();
            var cb = onClose;
            onClose = null;
            cb?.Invoke();
        }

        public void HideQuiet()
        {
            if (root != null) root.SetActive(false);
        }

        private void BuildUI()
        {
            root = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("LoadGameRoot", transform)).gameObject;

            // Night sky gradient backdrop (deep midnight blue -> luminous indigo purple)
            var skyBg = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("NightSkyGradient", root.transform));
            var skyImg = skyBg.gameObject.AddComponent<RawImage>();
            nightSkyTex = BuildNightSkyGradientTexture();
            skyImg.texture = nightSkyTex;
            skyImg.raycastTarget = true;

            // Animated twinkling pixel stars
            BuildStarfield(root.transform);

            // Centered golden-wood Cozy Harvest save list frame (matches reference proportions)
            var frame = MenuThemeFactory.CreatePanel("SaveListFrame", root.transform,
                GameFlowConfig.Load()?.panel, new Color(1f, 0.92f, 0.72f, 1f), 0.22f);
            var frt = frame.rectTransform;
            frt.anchorMin = new Vector2(0.5f, 0.5f);
            frt.anchorMax = new Vector2(0.5f, 0.5f);
            frt.pivot = new Vector2(0.5f, 0.5f);
            frt.anchoredPosition = new Vector2(0f, 12f);
            frt.sizeDelta = new Vector2(1140f, 680f);
            frame.gameObject.AddComponent<CanvasGroup>();
            frame.gameObject.AddComponent<CozyPanelAnimator>();

            // Title ribbon sitting atop the wooden frame
            var titleBanner = MenuThemeFactory.CreatePanel("TitleBanner", frt, null, new Color(0.98f, 0.88f, 0.66f, 1f), 0.28f);
            var tbrt = titleBanner.rectTransform;
            tbrt.anchorMin = new Vector2(0.5f, 1f);
            tbrt.anchorMax = new Vector2(0.5f, 1f);
            tbrt.pivot = new Vector2(0.5f, 0.5f);
            tbrt.anchoredPosition = new Vector2(0f, 6f);
            tbrt.sizeDelta = new Vector2(360f, 58f);
            var titleTxt = MenuThemeFactory.CreateText("TitleLabel", tbrt, "Load Game", 32f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark, "load.title");
            titleTxt.fontStyle = FontStyles.Bold;
            MenuThemeFactory.StretchFull(titleTxt.rectTransform, 12f, 4f);

            // Inner parchment viewport
            var innerBg = MenuThemeFactory.CreateInset("ParchmentViewport", frt, MenuThemeFactory.ParchmentBg);
            var irt = innerBg.rectTransform;
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(26f, 26f);
            irt.offsetMax = new Vector2(-26f, -38f);
            innerBg.gameObject.AddComponent<RectMask2D>();

            scrollRect = innerBg.gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.scrollSensitivity = 36f;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.viewport = irt;

            slotContainer = MenuThemeFactory.CreateUIObject("SlotContent", irt);
            slotContainer.anchorMin = new Vector2(0f, 1f);
            slotContainer.anchorMax = new Vector2(1f, 1f);
            slotContainer.pivot = new Vector2(0.5f, 1f);
            slotContainer.anchoredPosition = Vector2.zero;
            slotContainer.sizeDelta = new Vector2(0f, 0f);
            var vlg = slotContainer.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 14, 14);
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fitter = slotContainer.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scrollRect.content = slotContainer;

            // External Up/Down scroll arrow buttons on the right outside edge of the frame (like reference!)
            var cfg = GameFlowConfig.Load();
            var upBtn = MenuThemeFactory.CreateButton("ScrollUpBtn", frt, null, cfg != null && cfg.arrowUp != null ? "" : "▲",
                () => ScrollBy(0.28f), CozyButtonStyle.Wood, 22f, new Vector2(54f, 54f));
            var urt = upBtn.GetComponent<RectTransform>();
            urt.anchorMin = new Vector2(1f, 1f);
            urt.anchorMax = new Vector2(1f, 1f);
            urt.pivot = new Vector2(0f, 1f);
            urt.anchoredPosition = new Vector2(14f, -34f);
            AttachArrowIcon(upBtn.transform, cfg?.arrowUp);

            var downBtn = MenuThemeFactory.CreateButton("ScrollDownBtn", frt, null, cfg != null && cfg.arrowDown != null ? "" : "▼",
                () => ScrollBy(-0.28f), CozyButtonStyle.Wood, 22f, new Vector2(54f, 54f));
            var drt = downBtn.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(1f, 0f);
            drt.anchorMax = new Vector2(1f, 0f);
            drt.pivot = new Vector2(0f, 0f);
            drt.anchoredPosition = new Vector2(14f, 34f);
            AttachArrowIcon(downBtn.transform, cfg?.arrowDown);

            // Empty State container
            emptyStateRoot = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("EmptyState", irt), 48f, 48f).gameObject;
            var ev = emptyStateRoot.AddComponent<VerticalLayoutGroup>();
            ev.spacing = 20f;
            ev.childAlignment = TextAnchor.MiddleCenter;
            ev.childControlWidth = true;
            ev.childControlHeight = false;

            var emptyTitle = MenuThemeFactory.CreateText("EmptyTitle", emptyStateRoot.transform, "", 34f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark, "load.empty_title");
            emptyTitle.fontStyle = FontStyles.Bold;
            emptyTitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;

            var emptyDesc = MenuThemeFactory.CreateText("EmptyDesc", emptyStateRoot.transform, "", 24f, TextAlignmentOptions.Center, MenuThemeFactory.InkMuted, "load.empty_desc");
            emptyDesc.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;

            var newGameBtn = MenuThemeFactory.CreateButton("EmptyNewGameBtn", emptyStateRoot.transform, "load.new_game", "New Game", () =>
            {
                if (onRequestNewGame != null)
                {
                    HideQuiet();
                    onRequestNewGame.Invoke();
                }
                else
                {
                    Close();
                }
            }, CozyButtonStyle.Accent, 26f, new Vector2(240f, 60f));
            newGameBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
            emptyStateRoot.SetActive(false);

            // Bottom-right BACK button (matches reference!)
            var backBtn = MenuThemeFactory.CreateButton("BackBtn", root.transform, "common.back", "BACK", Close, CozyButtonStyle.Wood, 28f, new Vector2(220f, 68f));
            var brt = backBtn.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(1f, 0f);
            brt.anchorMax = new Vector2(1f, 0f);
            brt.pivot = new Vector2(1f, 0f);
            brt.anchoredPosition = new Vector2(-42f, 34f);
        }

        private void ScrollBy(float delta)
        {
            if (scrollRect == null) return;
            scrollRect.verticalNormalizedPosition = Mathf.Clamp01(scrollRect.verticalNormalizedPosition + delta);
        }

        private static void AttachArrowIcon(Transform parent, Sprite sprite)
        {
            if (sprite == null) return;
            var iconRt = MenuThemeFactory.CreateUIObject("ArrowIcon", parent);
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.sizeDelta = new Vector2(28f, 28f);
            var img = iconRt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private void BuildStarfield(Transform parent)
        {
            var container = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("Starfield", parent));
            var rng = new System.Random(20261201);
            for (int i = 0; i < 68; i++)
            {
                var rt = MenuThemeFactory.CreateUIObject("Star_" + i, container);
                float ax = (float)rng.NextDouble();
                float ay = (float)rng.NextDouble();
                rt.anchorMin = new Vector2(ax, ay);
                rt.anchorMax = new Vector2(ax, ay);
                rt.pivot = new Vector2(0.5f, 0.5f);
                bool big = i % 7 == 0;
                float size = big ? 8f : (i % 3 == 0 ? 5f : 3f);
                rt.sizeDelta = new Vector2(size, size);

                var img = rt.gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                float baseAlpha = big ? 0.92f : (float)(0.40 + rng.NextDouble() * 0.45);
                img.color = new Color(0.95f, 0.96f, 1f, baseAlpha);
                stars.Add(new StarWidget
                {
                    Image = img,
                    Phase = (float)(rng.NextDouble() * Mathf.PI * 2.0),
                    Speed = (float)(1.1 + rng.NextDouble() * 2.2),
                    BaseAlpha = baseAlpha
                });
            }
        }

        private static Texture2D BuildNightSkyGradientTexture()
        {
            var tex = new Texture2D(2, 64, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color top = new Color(0.03f, 0.04f, 0.14f, 1f);
            Color mid = new Color(0.11f, 0.11f, 0.34f, 1f);
            Color bot = new Color(0.32f, 0.23f, 0.62f, 1f);
            for (int y = 0; y < 64; y++)
            {
                float t = y / 63f; // 0=bottom, 1=top
                Color c = t < 0.45f
                    ? Color.Lerp(bot, mid, t / 0.45f)
                    : Color.Lerp(mid, top, (t - 0.45f) / 0.55f);
                tex.SetPixel(0, y, c);
                tex.SetPixel(1, y, c);
            }
            tex.Apply();
            return tex;
        }

        public void RefreshList()
        {
            for (int i = slotContainer.childCount - 1; i >= 0; i--)
                Destroy(slotContainer.GetChild(i).gameObject);

            var slots = SaveGameManager.EnsureInstance().ListAllSlots();
            bool hasAny = slots.Count > 0;
            emptyStateRoot.SetActive(!hasAny);
            scrollRect.vertical = hasAny;

            for (int i = 0; i < slots.Count; i++)
            {
                CreateSlotRow(i + 1, slots[i]);
            }
            scrollRect.verticalNormalizedPosition = 1f;
        }

        private void CreateSlotRow(int displayIndex, SaveSlotSummary summary)
        {
            var cfg = GameFlowConfig.Load();
            var meta = summary.Metadata;

            var rowPanel = MenuThemeFactory.CreatePanel($"SlotRow_{displayIndex}", slotContainer,
                cfg != null ? cfg.inset : null,
                summary.IsCorrupt ? new Color(0.94f, 0.74f, 0.72f, 1f) : new Color(0.99f, 0.86f, 0.60f, 1f), 0.25f);
            var rrt = rowPanel.rectTransform;
            var le = rrt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 148f;
            le.preferredHeight = 148f;
            le.flexibleWidth = 1f;

            // Clicking the card loads the save
            var rowBtn = rrt.gameObject.AddComponent<Button>();
            rowBtn.targetGraphic = rowPanel;
            rowBtn.transition = Selectable.Transition.ColorTint;
            rowBtn.colors = new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = new Color(1.06f, 1.04f, 0.98f, 1f),
                pressedColor = new Color(0.92f, 0.88f, 0.80f, 1f),
                selectedColor = Color.white,
                disabledColor = new Color(0.75f, 0.75f, 0.75f, 1f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f
            };
            rrt.gameObject.AddComponent<CozyButtonFeedback>();
            rowBtn.onClick.AddListener(() => HandleSlotClicked(summary));

            // 1. Slot Number ("1.")
            var numTxt = MenuThemeFactory.CreateText("Index", rrt, $"{displayIndex}.", 34f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark);
            numTxt.fontStyle = FontStyles.Bold;
            var nrt = numTxt.rectTransform;
            nrt.anchorMin = new Vector2(0f, 0.45f);
            nrt.anchorMax = new Vector2(0f, 0.92f);
            nrt.anchoredPosition = new Vector2(42f, 0f);
            nrt.sizeDelta = new Vector2(60f, 0f);

            // 2. Character Pixel Art Preview
            var previewFrame = MenuThemeFactory.CreateInset("AvatarInset", rrt, new Color(0.92f, 0.80f, 0.56f, 0.85f));
            var prt = previewFrame.rectTransform;
            prt.anchorMin = new Vector2(0f, 0.5f);
            prt.anchorMax = new Vector2(0f, 0.5f);
            prt.pivot = new Vector2(0f, 0.5f);
            prt.anchoredPosition = new Vector2(78f, 0f);
            prt.sizeDelta = new Vector2(92f, 118f);

            var avatarRt = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("FarmerSprite", prt), 6f, 4f);
            var avatarImg = avatarRt.gameObject.AddComponent<Image>();
            avatarImg.preserveAspect = true;
            avatarImg.raycastTarget = false;
            var composed = FarmerSpriteComposer.Compose(meta?.appearance);
            if (composed != null && composed.Portrait != null)
            {
                avatarImg.sprite = composed.Portrait;
            }
            else
            {
                avatarImg.color = MenuThemeFactory.InkMuted;
            }

            // 3. Left text column: Player Name + Date
            string playerName = meta != null && !string.IsNullOrWhiteSpace(meta.playerName) ? meta.playerName : summary.SlotId;
            var nameTxt = MenuThemeFactory.CreateText("PlayerName", rrt, playerName, 34f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark);
            nameTxt.fontStyle = FontStyles.Bold;
            var nmrt = nameTxt.rectTransform;
            nmrt.anchorMin = new Vector2(0f, 0.52f);
            nmrt.anchorMax = new Vector2(0.56f, 0.90f);
            nmrt.offsetMin = new Vector2(188f, 0f);
            nmrt.offsetMax = Vector2.zero;

            string dateLine = summary.IsCorrupt
                ? LocalizationManager.Format("load.corrupt_error", summary.ErrorMessage ?? "?")
                : LocalizationManager.FormatSaveDate(meta.day, (SeasonType)meta.season, meta.year);
            var dateTxt = MenuThemeFactory.CreateText("DateText", rrt, dateLine, 24f, TextAlignmentOptions.MidlineLeft,
                summary.IsCorrupt ? new Color(0.68f, 0.14f, 0.14f, 1f) : MenuThemeFactory.InkMuted);
            var drt = dateTxt.rectTransform;
            drt.anchorMin = new Vector2(0f, 0.12f);
            drt.anchorMax = new Vector2(0.60f, 0.50f);
            drt.offsetMin = new Vector2(188f, 0f);
            drt.offsetMax = Vector2.zero;

            // 4. Right text column: Farm Name + Money + Play Time
            string farmName = meta != null ? meta.farmName : "";
            string sceneTag = FormatSceneTag(meta?.currentScenePath);
            var farmTxt = MenuThemeFactory.CreateText("FarmName", rrt,
                string.IsNullOrEmpty(sceneTag) ? farmName : $"{farmName}  ({sceneTag})",
                28f, TextAlignmentOptions.MidlineRight, MenuThemeFactory.InkDark);
            farmTxt.fontStyle = FontStyles.Bold;
            var fmrt = farmTxt.rectTransform;
            fmrt.anchorMin = new Vector2(0.54f, 0.52f);
            fmrt.anchorMax = new Vector2(1f, 0.88f);
            fmrt.offsetMin = Vector2.zero;
            fmrt.offsetMax = new Vector2(-78f, 0f);

            // Bottom-right stats bar: Coin Icon + Money + Clock Icon + Play Time
            var statsRow = MenuThemeFactory.CreateUIObject("StatsRow", rrt);
            statsRow.anchorMin = new Vector2(0.54f, 0.12f);
            statsRow.anchorMax = new Vector2(1f, 0.50f);
            statsRow.offsetMin = Vector2.zero;
            statsRow.offsetMax = new Vector2(-78f, 0f);
            var sh = statsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            sh.spacing = 10f;
            sh.childAlignment = TextAnchor.MiddleRight;
            sh.childControlWidth = false;
            sh.childControlHeight = false;

            if (cfg != null && cfg.coinIcon != null)
            {
                var coinRt = MenuThemeFactory.CreateUIObject("CoinIcon", statsRow);
                coinRt.sizeDelta = new Vector2(28f, 28f);
                var ci = coinRt.gameObject.AddComponent<Image>();
                ci.sprite = cfg.coinIcon;
                ci.preserveAspect = true;
                ci.raycastTarget = false;
            }
            var moneyTxt = MenuThemeFactory.CreateText("MoneyText", statsRow,
                LocalizationManager.FormatMoney(meta != null ? meta.money : 0),
                25f, TextAlignmentOptions.MidlineRight, MenuThemeFactory.InkDark);
            moneyTxt.gameObject.AddComponent<LayoutElement>().preferredWidth = 148f;
            moneyTxt.rectTransform.sizeDelta = new Vector2(148f, 36f);

            if (cfg != null && cfg.clockIcon != null)
            {
                var clkRt = MenuThemeFactory.CreateUIObject("ClockIcon", statsRow);
                clkRt.sizeDelta = new Vector2(26f, 26f);
                var ck = clkRt.gameObject.AddComponent<Image>();
                ck.sprite = cfg.clockIcon;
                ck.preserveAspect = true;
                ck.raycastTarget = false;
            }
            var playTxt = MenuThemeFactory.CreateText("PlayTimeText", statsRow,
                LocalizationManager.FormatPlayTime(meta != null ? meta.totalPlayTimeSeconds : 0),
                25f, TextAlignmentOptions.MidlineRight, MenuThemeFactory.InkDark);
            playTxt.gameObject.AddComponent<LayoutElement>().preferredWidth = 88f;
            playTxt.rectTransform.sizeDelta = new Vector2(88f, 36f);

            // 5. Top-right Delete button (isolated from row click)
            var delBtn = MenuThemeFactory.CreateButton("DeleteSlotBtn", rrt, null, "", () => HandleDeleteClicked(summary),
                CozyButtonStyle.Close, 20f, new Vector2(40f, 40f));
            var delRt = delBtn.GetComponent<RectTransform>();
            delRt.anchorMin = new Vector2(1f, 1f);
            delRt.anchorMax = new Vector2(1f, 1f);
            delRt.pivot = new Vector2(1f, 1f);
            delRt.anchoredPosition = new Vector2(-18f, -16f);
        }

        private static string FormatSceneTag(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath)) return "";
            if (scenePath.IndexOf("Dungeon", StringComparison.OrdinalIgnoreCase) >= 0) return LocalizationManager.Get("save.scene_dungeon");
            if (scenePath.IndexOf("Vung2", StringComparison.OrdinalIgnoreCase) >= 0) return LocalizationManager.Get("save.scene_vung2");
            return LocalizationManager.Get("save.scene_vung1");
        }

        private void HandleSlotClicked(SaveSlotSummary summary)
        {
            if (loadingSlot || UIStateManager.IsLoadingScene) return;

            if (summary.IsCorrupt)
            {
                UIAudioController.PlayError();
                dialog?.Show(
                    LocalizationManager.Get("common.error_title"),
                    LocalizationManager.Format("load.corrupt_error", summary.ErrorMessage ?? "Invalid checksum"),
                    LocalizationManager.Get("common.close"),
                    null,
                    null);
                return;
            }

            if (requireUnsavedConfirmation && SaveGameManager.EnsureInstance().HasUnsavedChanges && dialog != null)
            {
                dialog.Show(
                    LocalizationManager.Get("load.unsaved_title"),
                    LocalizationManager.Get("load.unsaved_confirm"),
                    LocalizationManager.Get("common.confirm"),
                    LocalizationManager.Get("common.cancel"),
                    () => ExecuteLoad(summary));
            }
            else
            {
                ExecuteLoad(summary);
            }
        }

        private void ExecuteLoad(SaveSlotSummary summary)
        {
            if (loadingSlot) return;
            loadingSlot = true;
            if (!SaveGameManager.EnsureInstance().LoadSlotAndLaunch(summary.SlotId, out string err))
            {
                loadingSlot = false;
                UIAudioController.PlayError();
                dialog?.Show(
                    LocalizationManager.Get("common.error_title"),
                    LocalizationManager.Format("load.corrupt_error", err ?? "Unknown error"),
                    LocalizationManager.Get("common.close"),
                    null,
                    null);
            }
            else
            {
                HideQuiet();
            }
        }

        private void HandleDeleteClicked(SaveSlotSummary summary)
        {
            if (dialog == null) return;
            string pName = summary.Metadata != null ? summary.Metadata.playerName : summary.SlotId;
            string fName = summary.Metadata != null ? summary.Metadata.farmName : "";

            dialog.Show(
                LocalizationManager.Get("load.delete_title"),
                LocalizationManager.Format("load.delete_confirm", pName, fName),
                LocalizationManager.Get("common.confirm"),
                LocalizationManager.Get("common.cancel"),
                () =>
                {
                    if (SaveGameManager.EnsureInstance().DeleteSlot(summary.SlotId, out string err))
                    {
                        RefreshList();
                    }
                    else
                    {
                        UIAudioController.PlayError();
                        dialog.Show(
                            LocalizationManager.Get("common.error_title"),
                            LocalizationManager.Format("load.delete_failed", err ?? "Error"),
                            LocalizationManager.Get("common.close"),
                            null,
                            null);
                    }
                },
                dangerConfirm: true);
        }
    }
}

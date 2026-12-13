// ============================================================================
// [CHỨC NĂNG]: Giao diện Tạo Nhân vật (New Game)
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Cho phép nhập tên, nông trại, sở thích và tùy biến ngoại hình nhân vật 8 lớp sprite trước khi vào game.
// ============================================================================
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Full Stardew-inspired Character Creation panel using Assets/Titemap/Farmer layered sheets
    /// and Cozy Harvest UI widgets. Features real-time 4-direction Idle/Walk preview,
    /// 4 tabbed customization categories with visual color swatches, Vietnamese-capable input fields,
    /// Randomize, Reset, and non-overwriting New Game Save Slot creation.
    /// </summary>
    public sealed class CharacterCreationUI : MonoBehaviour
    {
        public bool IsOpen => root != null && root.activeSelf;

        private GameObject root;
        private ConfirmationDialog dialog;
        private Action onClose;

        private CharacterAppearanceDatabase db;
        private CharacterAppearanceData draft;
        private ComposedFarmerSpriteSet previewSet;

        private Image previewImage;
        private TextMeshProUGUI dirLabel;
        private TextMeshProUGUI animToggleLabel;
        private TextMeshProUGUI errorText;

        private TMP_InputField playerNameInput;
        private TMP_InputField farmNameInput;
        private TMP_InputField favoriteInput;

        private FarmerDirection previewDir = FarmerDirection.Down;
        private bool walkPreview = true;
        private float walkTimer;

        private int activeTab;
        private readonly Button[] tabButtons = new Button[4];
        private readonly GameObject[] tabPages = new GameObject[4];

        // Selector labels
        private TextMeshProUGUI bodyValueText;
        private TextMeshProUGUI hairValueText;
        private TextMeshProUGUI shirtValueText;
        private TextMeshProUGUI hatValueText;
        private TextMeshProUGUI accValueText;

        // Swatch selection borders for instant highlight feedback
        private readonly Dictionary<string, List<(string key, Image border)>> swatchGroups = new();
        private bool launching;

        public static CharacterCreationUI Create(Transform parent, ConfirmationDialog sharedDialog)
        {
            var go = new GameObject("CharacterCreationUI", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            MenuThemeFactory.StretchFull(go.GetComponent<RectTransform>());
            var ui = go.AddComponent<CharacterCreationUI>();
            ui.dialog = sharedDialog;
            ui.db = CharacterAppearanceDatabase.Load();
            ui.draft = CharacterAppearanceData.CreateDefault();
            ui.BuildUI();
            ui.HideQuiet();
            return ui;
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
            if (IsOpen) RefreshAllLabels();
        }

        public void Open(Action closeCallback)
        {
            onClose = closeCallback;
            launching = false;
            if (db == null) db = CharacterAppearanceDatabase.Load();
            draft = CharacterAppearanceData.CreateDefault();
            draft.playerName = LocalizationManager.CurrentLanguage == GameLanguage.English ? "Alex" : "Minh";
            draft.farmName = LocalizationManager.CurrentLanguage == GameLanguage.English ? "Green Valley" : "Thung Lũng Xanh";
            draft.favoriteThing = LocalizationManager.CurrentLanguage == GameLanguage.English ? "Carrots" : "Cà rốt";
            previewDir = FarmerDirection.Down;
            walkPreview = true;

            SyncInputsFromDraft();
            SelectTab(0);
            RebuildPreview();
            RefreshAllLabels();
            if (errorText != null) errorText.text = "";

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

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (!IsOpen || previewSet == null || previewImage == null) return;
            int frame = 0;
            if (walkPreview)
            {
                walkTimer += Time.unscaledDeltaTime * 5.2f;
                int step = Mathf.FloorToInt(walkTimer) % 4;
                frame = step == 1 ? 1 : step == 3 ? 2 : 0;
            }
            var spr = previewSet.Frames[(int)previewDir, frame];
            if (spr != null) previewImage.sprite = spr;
        }

        private void BuildUI()
        {
            root = MenuThemeFactory.CreateDimBackdrop("CharacterCreationRoot", transform, new Color(0.05f, 0.05f, 0.09f, 0.72f)).gameObject;

            var window = MenuThemeFactory.CreatePanel("CreationWindow", root.transform);
            var wrt = window.rectTransform;
            wrt.anchorMin = new Vector2(0.5f, 0.5f);
            wrt.anchorMax = new Vector2(0.5f, 0.5f);
            wrt.pivot = new Vector2(0.5f, 0.5f);
            wrt.sizeDelta = new Vector2(1480f, 880f);
            window.gameObject.AddComponent<CanvasGroup>();
            window.gameObject.AddComponent<CozyPanelAnimator>();

            // Header
            var header = MenuThemeFactory.CreateUIObject("Header", wrt);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -20f);
            header.sizeDelta = new Vector2(-64f, 56f);

            var title = MenuThemeFactory.CreateText("Title", header, "Character Creation", 38f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, "cc.title");
            title.fontStyle = FontStyles.Bold;
            MenuThemeFactory.StretchFull(title.rectTransform, 8f, 0f);

            var closeBtn = MenuThemeFactory.CreateButton("CloseBtn", header, null, "", Close, CozyButtonStyle.Close, 22f, new Vector2(46f, 46f));
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(1f, 0.5f);
            crt.anchorMax = new Vector2(1f, 0.5f);
            crt.pivot = new Vector2(1f, 0.5f);
            crt.anchoredPosition = Vector2.zero;

            // Main horizontal split: Left Preview (430px) + Right Customization (flexible)
            var body = MenuThemeFactory.CreateUIObject("Body", wrt);
            body.anchorMin = Vector2.zero;
            body.anchorMax = Vector2.one;
            body.offsetMin = new Vector2(36f, 102f);
            body.offsetMax = new Vector2(-36f, -86f);
            var bh = body.gameObject.AddComponent<HorizontalLayoutGroup>();
            bh.spacing = 24f;
            bh.childControlWidth = true;
            bh.childControlHeight = true;
            bh.childForceExpandWidth = false;

            BuildLeftPreviewColumn(body);
            BuildRightCustomizationColumn(body);

            // Footer bar
            var footer = MenuThemeFactory.CreateUIObject("Footer", wrt);
            footer.anchorMin = new Vector2(0f, 0f);
            footer.anchorMax = new Vector2(1f, 0f);
            footer.pivot = new Vector2(0.5f, 0f);
            footer.anchoredPosition = new Vector2(0f, 24f);
            footer.sizeDelta = new Vector2(-72f, 64f);
            var fh = footer.gameObject.AddComponent<HorizontalLayoutGroup>();
            fh.spacing = 16f;
            fh.childAlignment = TextAnchor.MiddleLeft;
            fh.childControlWidth = false;
            fh.childControlHeight = true;

            MenuThemeFactory.CreateButton("BackBtn", footer, "common.back", "Back", Close, CozyButtonStyle.Wood, 26f, new Vector2(180f, 58f));
            MenuThemeFactory.CreateButton("RandomBtn", footer, "cc.randomize", "Randomize", HandleRandomize, CozyButtonStyle.Wood, 25f, new Vector2(210f, 58f));
            MenuThemeFactory.CreateButton("ResetBtn", footer, "common.reset", "Reset", HandleReset, CozyButtonStyle.Danger, 25f, new Vector2(160f, 58f));

            errorText = MenuThemeFactory.CreateText("ErrorText", footer, "", 23f, TextAlignmentOptions.MidlineRight, new Color(0.72f, 0.14f, 0.12f, 1f));
            errorText.fontStyle = FontStyles.Bold;
            var ele = errorText.gameObject.AddComponent<LayoutElement>();
            ele.flexibleWidth = 1f;

            MenuThemeFactory.CreateButton("StartGameBtn", footer, "cc.create_start", "Start Game", HandleConfirmCreate, CozyButtonStyle.Accent, 28f, new Vector2(260f, 60f));
        }

        private void BuildLeftPreviewColumn(Transform parent)
        {
            var col = MenuThemeFactory.CreateInset("PreviewColumn", parent, new Color(0.95f, 0.89f, 0.76f, 1f));
            col.gameObject.AddComponent<LayoutElement>().preferredWidth = 430f;
            var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(22, 22, 20, 20);
            v.spacing = 14f;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            // Scenic meadow stage backdrop
            var stage = MenuThemeFactory.CreateInset("MeadowStage", col.rectTransform, new Color(0.55f, 0.78f, 0.92f, 1f));
            var stageLe = stage.gameObject.AddComponent<LayoutElement>();
            stageLe.minHeight = 410f;
            stageLe.preferredHeight = 410f;

            // Grass horizon strip inside stage
            var grass = MenuThemeFactory.CreateUIObject("GrassGround", stage.rectTransform);
            grass.anchorMin = new Vector2(0f, 0f);
            grass.anchorMax = new Vector2(1f, 0.42f);
            grass.offsetMin = new Vector2(6f, 6f);
            grass.offsetMax = new Vector2(-6f, 0f);
            var gImg = grass.gameObject.AddComponent<Image>();
            gImg.color = new Color(0.45f, 0.68f, 0.31f, 1f);
            gImg.raycastTarget = false;

            // Subtle dirt pedestal circle under feet
            var pad = MenuThemeFactory.CreateUIObject("Pedestal", stage.rectTransform);
            pad.anchorMin = new Vector2(0.5f, 0.14f);
            pad.anchorMax = new Vector2(0.5f, 0.14f);
            pad.sizeDelta = new Vector2(180f, 34f);
            var padImg = pad.gameObject.AddComponent<Image>();
            padImg.color = new Color(0.32f, 0.46f, 0.21f, 0.7f);
            padImg.raycastTarget = false;

            // Large pixel-art Farmer preview (UI-only display size; never affects gameplay scale!)
            var charRt = MenuThemeFactory.CreateUIObject("FarmerPreview", stage.rectTransform);
            charRt.anchorMin = new Vector2(0.5f, 0.52f);
            charRt.anchorMax = new Vector2(0.5f, 0.52f);
            charRt.sizeDelta = new Vector2(216f, 324f);
            previewImage = charRt.gameObject.AddComponent<Image>();
            previewImage.preserveAspect = true;
            previewImage.raycastTarget = false;

            // Direction rotate controls
            var rotRow = MenuThemeFactory.CreateUIObject("RotateRow", col.rectTransform);
            rotRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 54f;
            var rh = rotRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            rh.spacing = 12f;
            rh.childAlignment = TextAnchor.MiddleCenter;
            rh.childControlWidth = false;
            rh.childControlHeight = true;

            MenuThemeFactory.CreateButton("RotLeft", rotRow, null, "<", () => RotatePreview(-1), CozyButtonStyle.Wood, 28f, new Vector2(66f, 50f));
            dirLabel = MenuThemeFactory.CreateText("DirLabel", rotRow, "Front", 25f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            dirLabel.fontStyle = FontStyles.Bold;
            dirLabel.gameObject.AddComponent<LayoutElement>().preferredWidth = 170f;
            MenuThemeFactory.CreateButton("RotRight", rotRow, null, ">", () => RotatePreview(1), CozyButtonStyle.Wood, 28f, new Vector2(66f, 50f));

            // Walk / Idle toggle button
            var animBtn = MenuThemeFactory.CreateButton("AnimToggle", col.rectTransform, null, "Walk", () =>
            {
                walkPreview = !walkPreview;
                RefreshAllLabels();
            }, CozyButtonStyle.Wood, 24f, new Vector2(260f, 50f));
            animBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 50f;
            animToggleLabel = animBtn.GetComponentInChildren<TextMeshProUGUI>();

            MenuThemeFactory.CreateSeparator(col.rectTransform, 3f);

            // Live summary card of Player Name & Farm Name
            var note = MenuThemeFactory.CreateText("ScaleNote", col.rectTransform,
                "Pixel Art 4-Direction • Stardew Layer Rig", 20f, TextAlignmentOptions.Center, MenuThemeFactory.InkMuted);
            note.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;
        }

        private void BuildRightCustomizationColumn(Transform parent)
        {
            var right = MenuThemeFactory.CreateUIObject("RightColumn", parent);
            var rle = right.gameObject.AddComponent<LayoutElement>();
            rle.flexibleWidth = 1f;
            var rv = right.gameObject.AddComponent<VerticalLayoutGroup>();
            rv.spacing = 12f;
            rv.childControlWidth = true;
            rv.childControlHeight = true;
            rv.childForceExpandWidth = true;
            rv.childForceExpandHeight = false;

            // Top: Player Info card (Player Name, Farm Name, Favorite Thing)
            var infoCard = MenuThemeFactory.CreateInset("PlayerInfoCard", right, new Color(0.95f, 0.89f, 0.76f, 1f));
            var icLe = infoCard.gameObject.AddComponent<LayoutElement>();
            icLe.minHeight = 132f;
            icLe.preferredHeight = 132f;
            var ig = infoCard.gameObject.AddComponent<GridLayoutGroup>();
            ig.padding = new RectOffset(18, 18, 12, 12);
            ig.spacing = new Vector2(18f, 8f);
            ig.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            ig.constraintCount = 3;
            ig.cellSize = new Vector2(292f, 102f);

            playerNameInput = CreateLabeledInput(infoCard.rectTransform, "cc.player_name", "cc.player_name_placeholder", 18, val =>
            {
                draft.playerName = val;
                if (errorText != null) errorText.text = "";
            });
            farmNameInput = CreateLabeledInput(infoCard.rectTransform, "cc.farm_name", "cc.farm_name_placeholder", 24, val =>
            {
                draft.farmName = val;
                if (errorText != null) errorText.text = "";
            });
            favoriteInput = CreateLabeledInput(infoCard.rectTransform, "cc.favorite_thing", "cc.favorite_placeholder", 24, val =>
            {
                draft.favoriteThing = val;
            });

            // Middle: 4 Customization Tabs
            var tabRow = MenuThemeFactory.CreateUIObject("CustomTabs", right);
            tabRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;
            var th = tabRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            th.spacing = 10f;
            th.childControlWidth = true;
            th.childControlHeight = true;
            th.childForceExpandWidth = true;

            string[] keys = { "cc.tab_body", "cc.tab_hair", "cc.tab_outfit", "cc.tab_gear" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                tabButtons[i] = MenuThemeFactory.CreateButton($"CCTab_{i}", tabRow, keys[i], "", () => SelectTab(idx), CozyButtonStyle.Tab, 23f);
            }

            // Bottom: Tab Page Inset Container
            var pageInset = MenuThemeFactory.CreateInset("CustomPageInset", right, new Color(0.96f, 0.90f, 0.77f, 1f));
            var ple = pageInset.gameObject.AddComponent<LayoutElement>();
            ple.flexibleHeight = 1f;
            ple.preferredHeight = 460f;

            tabPages[0] = BuildBodyTab(pageInset.rectTransform);
            tabPages[1] = BuildHairEyesTab(pageInset.rectTransform);
            tabPages[2] = BuildOutfitTab(pageInset.rectTransform);
            tabPages[3] = BuildGearTab(pageInset.rectTransform);
        }

        private TMP_InputField CreateLabeledInput(Transform parent, string labelKey, string placeholderKey, int limit, Action<string> onChanged)
        {
            var box = MenuThemeFactory.CreateUIObject("Field_" + labelKey, parent);
            var v = box.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 6f;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            var lbl = MenuThemeFactory.CreateText("Label", box, "", 23f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, labelKey);
            lbl.fontStyle = FontStyles.Bold;
            lbl.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;

            var inp = MenuThemeFactory.CreateCozyInputField("Input", box, placeholderKey, limit, 24f);
            inp.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;
            inp.onValueChanged.AddListener(vStr => onChanged?.Invoke(vStr));
            return inp;
        }

        private GameObject BuildBodyTab(Transform parent)
        {
            var page = CreateCustomPage("BodyPage", parent);
            bodyValueText = AddOptionSelector(page, "cc.body_type", () => CycleOption(db?.bodies, () => draft.bodyId, v => draft.bodyId = v, -1),
                () => CycleOption(db?.bodies, () => draft.bodyId, v => draft.bodyId = v, 1));
            MenuThemeFactory.CreateSeparator(page, 3f);
            AddSwatchGrid(page, "cc.skin_tone", "skin", db?.skinTones, useIdAsKey: true, key =>
            {
                draft.skinColorId = key;
                RebuildPreview();
                RefreshSwatchHighlights();
            }, columns: 12);
            return page.gameObject;
        }

        private GameObject BuildHairEyesTab(Transform parent)
        {
            var page = CreateCustomPage("HairPage", parent);
            hairValueText = AddOptionSelector(page, "cc.hair_style", () => CycleOption(db?.hairstyles, () => draft.hairStyleId, v => draft.hairStyleId = v, -1),
                () => CycleOption(db?.hairstyles, () => draft.hairStyleId, v => draft.hairStyleId = v, 1));
            AddSwatchGrid(page, "cc.hair_color", "hair", db?.hairColors, useIdAsKey: false, hex =>
            {
                draft.hairColorHex = hex;
                RebuildPreview();
                RefreshSwatchHighlights();
            }, columns: 8);
            MenuThemeFactory.CreateSeparator(page, 3f);
            AddSwatchGrid(page, "cc.eye_color", "eye", db?.eyeColors, useIdAsKey: false, hex =>
            {
                draft.eyeColorHex = hex;
                RebuildPreview();
                RefreshSwatchHighlights();
            }, columns: 12);
            return page.gameObject;
        }

        private GameObject BuildOutfitTab(Transform parent)
        {
            var page = CreateCustomPage("OutfitPage", parent);
            shirtValueText = AddOptionSelector(page, "cc.shirt_style", () => CycleOption(db?.shirts, () => draft.shirtId, v => draft.shirtId = v, -1),
                () => CycleOption(db?.shirts, () => draft.shirtId, v => draft.shirtId = v, 1));
            AddSwatchGrid(page, "cc.shirt_tint", "shirtTint", db?.shirtTints, useIdAsKey: false, hex =>
            {
                draft.shirtTintHex = hex;
                RebuildPreview();
                RefreshSwatchHighlights();
            }, columns: 12);
            AddSwatchGrid(page, "cc.pants_color", "pants", db?.pantsColors, useIdAsKey: false, hex =>
            {
                draft.pantsColorHex = hex;
                RebuildPreview();
                RefreshSwatchHighlights();
            }, columns: 8);
            AddSwatchGrid(page, "cc.shoe_color", "shoes", db?.shoeColors, useIdAsKey: true, id =>
            {
                draft.shoeColorId = id;
                RebuildPreview();
                RefreshSwatchHighlights();
            }, columns: 13);
            return page.gameObject;
        }

        private GameObject BuildGearTab(Transform parent)
        {
            var page = CreateCustomPage("GearPage", parent);
            hatValueText = AddOptionSelector(page, "cc.hat_style", () => CycleOption(db?.hats, () => draft.hatId, v => draft.hatId = v, -1),
                () => CycleOption(db?.hats, () => draft.hatId, v => draft.hatId = v, 1));
            MenuThemeFactory.CreateSeparator(page, 3f);
            accValueText = AddOptionSelector(page, "cc.accessory", () => CycleOption(db?.accessories, () => draft.accessoryId, v => draft.accessoryId = v, -1),
                () => CycleOption(db?.accessories, () => draft.accessoryId, v => draft.accessoryId = v, 1));
            return page.gameObject;
        }

        private static RectTransform CreateCustomPage(string name, Transform parent)
        {
            var rt = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject(name, parent), 26f, 18f);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 12f;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return rt;
        }

        private TextMeshProUGUI AddOptionSelector(Transform parent, string locKey, Action onPrev, Action onNext)
        {
            var row = MenuThemeFactory.CreateUIObject("Sel_" + locKey, parent);
            var rle = row.gameObject.AddComponent<LayoutElement>();
            rle.minHeight = 54f;
            rle.preferredHeight = 54f;
            rle.flexibleHeight = 0f;
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 12f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = false;
            h.childControlHeight = false;
            h.childForceExpandHeight = false;

            var lbl = MenuThemeFactory.CreateText("Label", row, "", 24f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, locKey);
            lbl.fontStyle = FontStyles.Bold;
            lbl.rectTransform.sizeDelta = new Vector2(240f, 46f);
            lbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 240f;

            MenuThemeFactory.CreateButton("Prev", row, null, "<", onPrev, CozyButtonStyle.Wood, 26f, new Vector2(54f, 46f));
            var valBox = MenuThemeFactory.CreateInset("ValBox", row, new Color(0.99f, 0.95f, 0.87f, 1f));
            valBox.rectTransform.sizeDelta = new Vector2(340f, 46f);
            valBox.gameObject.AddComponent<LayoutElement>().preferredWidth = 340f;
            var valTxt = MenuThemeFactory.CreateText("ValText", valBox.rectTransform, "", 24f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            valTxt.fontStyle = FontStyles.Bold;
            MenuThemeFactory.StretchFull(valTxt.rectTransform, 8f, 2f);
            MenuThemeFactory.CreateButton("Next", row, null, ">", onNext, CozyButtonStyle.Wood, 26f, new Vector2(54f, 46f));
            return valTxt;
        }

        private void AddSwatchGrid(Transform parent, string locKey, string groupId, List<ColorSwatchOption> swatches,
            bool useIdAsKey, Action<string> onPick, int columns)
        {
            var lbl = MenuThemeFactory.CreateText("SwatchLbl_" + groupId, parent, "", 22f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark, locKey);
            lbl.fontStyle = FontStyles.Bold;
            lbl.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;

            var gridObj = MenuThemeFactory.CreateUIObject("SwatchGrid_" + groupId, parent);
            var g = gridObj.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(44f, 36f);
            g.spacing = new Vector2(8f, 8f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = Mathf.Max(1, columns);

            int count = swatches != null ? swatches.Count : 0;
            int rows = Mathf.Max(1, Mathf.CeilToInt(count / (float)Mathf.Max(1, columns)));
            gridObj.gameObject.AddComponent<LayoutElement>().preferredHeight = rows * 44f;

            var groupList = new List<(string key, Image border)>();
            swatchGroups[groupId] = groupList;

            if (swatches == null) return;
            foreach (var sw in swatches)
            {
                string key = useIdAsKey ? sw.id : sw.hex;
                var cell = MenuThemeFactory.CreateUIObject("Sw_" + sw.id, gridObj);
                var border = cell.gameObject.AddComponent<Image>();
                border.color = new Color(0.24f, 0.16f, 0.12f, 0.9f);

                var fillRt = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("Fill", cell), 4f, 4f);
                var fillImg = fillRt.gameObject.AddComponent<Image>();
                fillImg.color = CharacterAppearanceData.ParseColor(sw.hex, Color.white);
                fillImg.raycastTarget = false;

                var btn = cell.gameObject.AddComponent<Button>();
                btn.targetGraphic = border;
                btn.onClick.AddListener(() =>
                {
                    UIAudioController.PlayClick();
                    onPick?.Invoke(key);
                });
                groupList.Add((key, border));
            }
        }

        private void SelectTab(int index)
        {
            activeTab = Mathf.Clamp(index, 0, 3);
            var cfg = GameFlowConfig.Load();
            for (int i = 0; i < 4; i++)
            {
                if (tabPages[i] != null) tabPages[i].SetActive(i == activeTab);
                if (tabButtons[i] != null && cfg != null)
                {
                    var img = tabButtons[i].GetComponent<Image>();
                    if (img != null) img.sprite = i == activeTab ? cfg.tabSelected : cfg.tabUnselected;
                }
            }
            RefreshSwatchHighlights();
        }

        private void CycleOption(List<AppearanceOption> list, Func<string> getter, Action<string> setter, int delta)
        {
            if (list == null || list.Count == 0) return;
            int idx = db.FindOptionIndex(list, getter());
            idx = (idx + delta + list.Count) % list.Count;
            setter(list[idx].id);
            RebuildPreview();
            RefreshAllLabels();
        }

        private void RotatePreview(int delta)
        {
            int next = ((int)previewDir + delta + 4) % 4;
            previewDir = (FarmerDirection)next;
            RefreshAllLabels();
        }

        private void RebuildPreview()
        {
            previewSet = FarmerSpriteComposer.Compose(draft, db);
            if (previewSet != null && previewImage != null)
                previewImage.sprite = previewSet.Frames[(int)previewDir, 0];
        }

        private void SyncInputsFromDraft()
        {
            if (playerNameInput != null) playerNameInput.SetTextWithoutNotify(draft.playerName);
            if (farmNameInput != null) farmNameInput.SetTextWithoutNotify(draft.farmName);
            if (favoriteInput != null) favoriteInput.SetTextWithoutNotify(draft.favoriteThing);
        }

        private void RefreshAllLabels()
        {
            if (db == null || draft == null) return;
            if (dirLabel != null)
            {
                dirLabel.text = previewDir switch
                {
                    FarmerDirection.Right => LocalizationManager.Get("cc.dir_right"),
                    FarmerDirection.Up => LocalizationManager.Get("cc.dir_up"),
                    FarmerDirection.Left => LocalizationManager.Get("cc.dir_left"),
                    _ => LocalizationManager.Get("cc.dir_down")
                };
            }
            if (animToggleLabel != null)
                animToggleLabel.text = LocalizationManager.Get(walkPreview ? "cc.anim_walk" : "cc.anim_idle");

            SetOptionLabel(bodyValueText, db.bodies, draft.bodyId);
            SetOptionLabel(hairValueText, db.hairstyles, draft.hairStyleId);
            SetOptionLabel(shirtValueText, db.shirts, draft.shirtId);
            SetOptionLabel(hatValueText, db.hats, draft.hatId);
            SetOptionLabel(accValueText, db.accessories, draft.accessoryId);
            RefreshSwatchHighlights();
        }

        private void SetOptionLabel(TextMeshProUGUI label, List<AppearanceOption> list, string id)
        {
            if (label == null || list == null || list.Count == 0) return;
            int idx = db.FindOptionIndex(list, id);
            label.text = list[idx].DisplayLabel;
        }

        private void RefreshSwatchHighlights()
        {
            if (draft == null) return;
            HighlightGroup("skin", draft.skinColorId);
            HighlightGroup("hair", draft.hairColorHex);
            HighlightGroup("eye", draft.eyeColorHex);
            HighlightGroup("shirtTint", draft.shirtTintHex);
            HighlightGroup("pants", draft.pantsColorHex);
            HighlightGroup("shoes", draft.shoeColorId);
        }

        private void HighlightGroup(string groupId, string activeKey)
        {
            if (!swatchGroups.TryGetValue(groupId, out var list)) return;
            Color selected = new(1f, 0.85f, 0.22f, 1f);
            Color normal = new(0.24f, 0.16f, 0.12f, 0.85f);
            foreach (var (key, border) in list)
            {
                if (border == null) continue;
                border.color = string.Equals(key, activeKey, StringComparison.OrdinalIgnoreCase) ? selected : normal;
            }
        }

        private void HandleRandomize()
        {
            if (db == null) return;
            draft = db.CreateRandomAppearance(draft);
            RebuildPreview();
            RefreshAllLabels();
        }

        private void HandleReset()
        {
            string p = draft.playerName, f = draft.farmName, fav = draft.favoriteThing;
            draft = CharacterAppearanceData.CreateDefault();
            draft.playerName = p;
            draft.farmName = f;
            draft.favoriteThing = fav;
            RebuildPreview();
            RefreshAllLabels();
        }

        private void HandleConfirmCreate()
        {
            if (launching || UIStateManager.IsLoadingScene) return;
            draft.playerName = playerNameInput != null ? playerNameInput.text : draft.playerName;
            draft.farmName = farmNameInput != null ? farmNameInput.text : draft.farmName;
            draft.favoriteThing = favoriteInput != null ? favoriteInput.text : draft.favoriteThing;
            draft.Sanitize();

            if (string.IsNullOrWhiteSpace(draft.playerName))
            {
                if (errorText != null) errorText.text = LocalizationManager.Get("cc.err_empty_player");
                UIAudioController.PlayError();
                return;
            }
            if (string.IsNullOrWhiteSpace(draft.farmName))
            {
                if (errorText != null) errorText.text = LocalizationManager.Get("cc.err_empty_farm");
                UIAudioController.PlayError();
                return;
            }

            launching = true;
            if (!SaveGameManager.EnsureInstance().CreateNewGameAndLaunch(draft, out string err))
            {
                launching = false;
                if (errorText != null) errorText.text = err ?? LocalizationManager.Get("cc.err_create_failed");
                UIAudioController.PlayError();
            }
            else
            {
                UIAudioController.PlayConfirm();
                HideQuiet();
            }
        }
    }
}

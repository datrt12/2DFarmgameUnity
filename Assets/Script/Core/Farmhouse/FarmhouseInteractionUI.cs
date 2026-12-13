// ============================================================================
// [CHỨC NĂNG]: FarmhouseInteractionUI — Hệ thống Nhà Nông trại & Nghỉ ngơi
// [MODULE]:    Assets/Script/Core/Farmhouse/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Nhà Nông trại & Nghỉ ngơi trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using FarmDungeon;
using FarmGame.MenuSystem;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmGame.Farmhouse
{
    /// <summary>
    /// Persistent Stardew-styled UI for Farmhouse interactions:
    /// 1. Bottom-center Interaction Prompt pill ([E] Enter Farmhouse / Sleep / Open Chest)
    /// 2. Sleep Confirmation Dialog (Sleep / Cancel)
    /// 3. Smooth Day Transition & Dungeon Defeat Fade Overlay
    /// 4. Bidirectional Storage Chest UI (20 Chest Slots + 20 Player Inventory Slots)
    /// </summary>
    [DefaultExecutionOrder(420)]
    public sealed class FarmhouseInteractionUI : MonoBehaviour
    {
        public static FarmhouseInteractionUI Instance { get; private set; }
        public static bool IsModalOpen => Instance != null &&
            ((Instance.sleepDialogRoot != null && Instance.sleepDialogRoot.activeSelf) ||
             (Instance.chestWindowRoot != null && Instance.chestWindowRoot.activeSelf));

        private StardewMenuSprites sprites;
        private Canvas uiCanvas;

        // 1. Interaction Prompt
        private GameObject promptRoot;
        private TextMeshProUGUI promptText;

        // 2. Sleep Confirmation Dialog
        private GameObject sleepDialogRoot;
        private Action onSleepConfirmCallback;

        // 3. Fullscreen Fade & Day Transition Overlay
        private GameObject fadeRoot;
        private CanvasGroup fadeGroup;
        private Image fadeBackdrop;
        private TextMeshProUGUI transitionTitle;
        private TextMeshProUGUI transitionSubtitle;

        // 4. Storage Chest UI
        private GameObject chestWindowRoot;
        private ChestInteractable activeChest;
        private Inventory activePlayerInv;
        private readonly List<ChestSlotButton> chestSlots = new();
        private readonly List<ChestSlotButton> playerSlots = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;

        public static FarmhouseInteractionUI EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("FarmhouseInteractionUI");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<FarmhouseInteractionUI>();
            return Instance;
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
            DontDestroyOnLoad(gameObject);
            sprites = StardewMenuSprites.Load();
            BuildAllUI();
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            UnbindChestEvents();
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (Keyboard.current == null) return;
            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (sleepDialogRoot != null && sleepDialogRoot.activeSelf)
                {
                    CloseSleepDialog();
                    UIStateManager.ConsumeEscapeThisFrame();
                }
                else if (chestWindowRoot != null && chestWindowRoot.activeSelf)
                {
                    CloseChestUI();
                    UIStateManager.ConsumeEscapeThisFrame();
                }
            }
        }

        // =========================================================================
        // 1. INTERACTION PROMPT
        // =========================================================================

        public void SetPrompt(string text)
        {
            if (promptRoot == null) return;
            bool show = !string.IsNullOrEmpty(text) && !IsModalOpen && !DayAdvanceController.IsAdvancing;
            promptRoot.SetActive(show);
            if (show && promptText != null) promptText.text = text;
        }

        // =========================================================================
        // 2. SLEEP CONFIRMATION DIALOG
        // =========================================================================

        public void ShowSleepConfirmation(Action onSleepConfirmed)
        {
            if (DayAdvanceController.IsAdvancing) return;
            onSleepConfirmCallback = onSleepConfirmed;
            SetPrompt(null);
            sleepDialogRoot.SetActive(true);
            sleepDialogRoot.transform.SetAsLastSibling();
            UIAudioController.PlayOpen();
        }

        public void CloseSleepDialog()
        {
            onSleepConfirmCallback = null;
            if (sleepDialogRoot != null) sleepDialogRoot.SetActive(false);
            UIAudioController.PlayCancel();
        }

        private void HandleSleepConfirmClicked()
        {
            var cb = onSleepConfirmCallback;
            onSleepConfirmCallback = null;
            if (sleepDialogRoot != null) sleepDialogRoot.SetActive(false);
            cb?.Invoke();
        }

        // =========================================================================
        // 3. FADE & DAY TRANSITION OVERLAY
        // =========================================================================

        public IEnumerator QuickFadeTo(float targetAlpha, float duration)
        {
            if (fadeRoot == null) yield break;
            fadeRoot.SetActive(true);
            fadeRoot.transform.SetAsLastSibling();
            if (transitionTitle != null) transitionTitle.gameObject.SetActive(false);
            if (transitionSubtitle != null) transitionSubtitle.gameObject.SetActive(false);

            float start = fadeGroup.alpha;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                fadeGroup.alpha = Mathf.Lerp(start, targetAlpha, Mathf.Clamp01(t / Mathf.Max(0.01f, duration)));
                yield return null;
            }
            fadeGroup.alpha = targetAlpha;
            if (targetAlpha <= 0.001f) fadeRoot.SetActive(false);
        }

        public IEnumerator ShowTransitionFadeIn(string title, string subtitle, bool isDefeat)
        {
            if (fadeRoot == null) yield break;
            fadeRoot.SetActive(true);
            fadeRoot.transform.SetAsLastSibling();
            fadeBackdrop.color = isDefeat ? new Color(0.08f, 0.02f, 0.03f, 1f) : new Color(0.03f, 0.04f, 0.08f, 1f);

            transitionTitle.color = isDefeat ? new Color(1f, 0.36f, 0.30f, 1f) : MenuThemeFactory.InkGold;
            transitionTitle.text = title ?? "";
            transitionTitle.gameObject.SetActive(true);

            transitionSubtitle.text = subtitle ?? "";
            transitionSubtitle.gameObject.SetActive(!string.IsNullOrEmpty(subtitle));

            float start = fadeGroup.alpha;
            float t = 0f;
            const float dur = 0.42f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                fadeGroup.alpha = Mathf.Lerp(start, 1f, Mathf.Clamp01(t / dur));
                yield return null;
            }
            fadeGroup.alpha = 1f;
        }

        public void UpdateTransitionText(string title, string subtitle)
        {
            if (transitionTitle != null)
            {
                transitionTitle.color = MenuThemeFactory.InkGold;
                transitionTitle.text = title ?? "";
                transitionTitle.gameObject.SetActive(true);
            }
            if (transitionSubtitle != null)
            {
                transitionSubtitle.text = subtitle ?? "";
                transitionSubtitle.gameObject.SetActive(!string.IsNullOrEmpty(subtitle));
            }
        }

        public IEnumerator HideTransitionFadeOut()
        {
            if (fadeRoot == null) yield break;
            float start = fadeGroup.alpha;
            float t = 0f;
            const float dur = 0.40f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                fadeGroup.alpha = Mathf.Lerp(start, 0f, Mathf.Clamp01(t / dur));
                yield return null;
            }
            fadeGroup.alpha = 0f;
            fadeRoot.SetActive(false);
        }

        public void CloseChestAndDialogsQuietly()
        {
            onSleepConfirmCallback = null;
            if (sleepDialogRoot != null) sleepDialogRoot.SetActive(false);
            UnbindChestEvents();
            if (chestWindowRoot != null) chestWindowRoot.SetActive(false);
            if (promptRoot != null) promptRoot.SetActive(false);
        }

        public void HideAllQuietly()
        {
            CloseChestAndDialogsQuietly();
            if (fadeGroup != null) fadeGroup.alpha = 0f;
            if (fadeRoot != null) fadeRoot.SetActive(false);
        }

        // =========================================================================
        // 4. STORAGE CHEST UI
        // =========================================================================

        public void OpenChestUI(ChestInteractable chest, Inventory playerInv)
        {
            if (chest == null || playerInv == null) return;
            UnbindChestEvents();
            activeChest = chest;
            activePlayerInv = playerInv;
            activeChest.OnChestChanged += RefreshChestUI;
            activePlayerInv.OnInventoryChanged += RefreshChestUI;

            SetPrompt(null);
            chestWindowRoot.SetActive(true);
            chestWindowRoot.transform.SetAsLastSibling();
            RefreshChestUI();
            UIAudioController.PlayOpen();
        }

        public void CloseChestUI()
        {
            UnbindChestEvents();
            if (chestWindowRoot != null) chestWindowRoot.SetActive(false);
            UIAudioController.PlayClose();
        }

        private void UnbindChestEvents()
        {
            if (activeChest != null) activeChest.OnChestChanged -= RefreshChestUI;
            if (activePlayerInv != null) activePlayerInv.OnInventoryChanged -= RefreshChestUI;
            activeChest = null;
            activePlayerInv = null;
        }

        private void RefreshChestUI()
        {
            if (activeChest == null || activePlayerInv == null) return;
            var cItems = activeChest.Items;
            for (int i = 0; i < chestSlots.Count; i++)
                chestSlots[i].SetStack(i < cItems.Count ? cItems[i] : null);

            var pItems = activePlayerInv.GetItems();
            for (int i = 0; i < playerSlots.Count; i++)
                playerSlots[i].SetStack(i < pItems.Count ? pItems[i] : null);
        }

        // =========================================================================
        // UI CONSTRUCTION (Stardew Valley Theme)
        // =========================================================================

        private void BuildAllUI()
        {
            uiCanvas = MenuThemeFactory.CreateOverlayCanvas("FarmhouseInteractionCanvas", 27000, transform);
            uiCanvas.pixelPerfect = true;
            var root = uiCanvas.transform;

            BuildPrompt(root);
            BuildSleepDialog(root);
            BuildChestWindow(root);
            BuildFadeOverlay(root);
        }

        private void BuildPrompt(Transform parent)
        {
            var rt = MenuThemeFactory.CreateUIObject("InteractionPrompt", parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 138f);
            rt.sizeDelta = new Vector2(390f, 54f);

            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprites?.woodFrame9Slice;
            img.type = img.sprite != null && img.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 2.6f;
            img.color = img.sprite != null ? Color.white : new Color(0.95f, 0.84f, 0.62f, 0.96f);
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

            promptText = MenuThemeFactory.CreateText("PromptText", rt, "[E] Interact", 24f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            promptText.fontStyle = FontStyles.Bold;
            promptText.textWrappingMode = TextWrappingModes.NoWrap;

            promptRoot = rt.gameObject;
            promptRoot.SetActive(false);
        }

        private void BuildSleepDialog(Transform parent)
        {
            sleepDialogRoot = MenuThemeFactory.CreateDimBackdrop("SleepDialogBackdrop", parent, new Color(0.03f, 0.02f, 0.06f, 0.72f)).gameObject;

            var card = MenuThemeFactory.CreateUIObject("SleepCard", sleepDialogRoot.transform);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(740f, 400f);

            var bg = card.gameObject.AddComponent<Image>();
            bg.sprite = sprites?.menuWindow9Slice;
            bg.type = bg.sprite != null && bg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            bg.pixelsPerUnitMultiplier = 0.85f;
            bg.color = Color.white;

            card.gameObject.AddComponent<CanvasGroup>();
            card.gameObject.AddComponent<CozyPanelAnimator>();

            var content = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("Content", card), 44f, 40f);
            var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 16f;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            var title = MenuThemeFactory.CreateText("Title", content, "Sleep until the next day?", 34f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark, "sleep.confirm_title");
            title.fontStyle = FontStyles.Bold;
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;

            var desc = MenuThemeFactory.CreateText("Desc", content, "", 22f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkMuted, "sleep.confirm_desc");
            var dle = desc.gameObject.AddComponent<LayoutElement>();
            dle.preferredHeight = 148f;
            dle.flexibleHeight = 1f;

            var row = MenuThemeFactory.CreateUIObject("Buttons", content);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 28f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = false;
            h.childControlHeight = true;

            MenuThemeFactory.CreateButton("SleepConfirmBtn", row, "sleep.btn_sleep", "Sleep", HandleSleepConfirmClicked, CozyButtonStyle.Accent, 26f, new Vector2(240f, 58f));
            MenuThemeFactory.CreateButton("SleepCancelBtn", row, "common.cancel", "Cancel", CloseSleepDialog, CozyButtonStyle.Wood, 26f, new Vector2(240f, 58f));

            sleepDialogRoot.SetActive(false);
        }

        private void BuildChestWindow(Transform parent)
        {
            chestWindowRoot = MenuThemeFactory.CreateDimBackdrop("ChestBackdrop", parent, new Color(0.04f, 0.03f, 0.06f, 0.65f)).gameObject;

            var win = MenuThemeFactory.CreateUIObject("ChestWindow", chestWindowRoot.transform);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(1140f, 750f);

            var bg = win.gameObject.AddComponent<Image>();
            bg.sprite = sprites?.menuWindow9Slice;
            bg.type = bg.sprite != null && bg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            bg.pixelsPerUnitMultiplier = 0.85f;
            bg.color = Color.white;

            win.gameObject.AddComponent<CanvasGroup>();
            win.gameObject.AddComponent<CozyPanelAnimator>();

            // Close [X]
            var closeRt = MenuThemeFactory.CreateUIObject("CloseChestBtn", win);
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(0f, 1f);
            closeRt.anchoredPosition = new Vector2(12f, 0f);
            closeRt.sizeDelta = new Vector2(54f, 54f);
            var closeImg = closeRt.gameObject.AddComponent<Image>();
            closeImg.sprite = sprites?.closeButton;
            var closeBtn = closeRt.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            closeRt.gameObject.AddComponent<CozyButtonFeedback>();
            closeBtn.onClick.AddListener(CloseChestUI);

            var inner = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("Inner", win), 42f, 38f);
            var v = inner.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 12f;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            var chestTitle = MenuThemeFactory.CreateText("ChestTitle", inner, "Storage Chest", 30f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark, "house.chest_title");
            chestTitle.fontStyle = FontStyles.Bold;
            chestTitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

            var chestGrid = CreateChestGrid("ChestGrid", inner);
            chestSlots.Clear();
            for (int i = 0; i < ChestInteractable.DefaultCapacity; i++)
            {
                int idx = i;
                var slot = ChestSlotButton.Create(chestGrid, sprites, isSingle => activeChest?.TransferToPlayerInventory(activePlayerInv, idx, isSingle));
                chestSlots.Add(slot);
            }

            var hint = MenuThemeFactory.CreateText("ChestHint", inner, "", 17f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkMuted, "house.chest_hint");
            hint.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

            // Wooden divider
            var divRt = MenuThemeFactory.CreateUIObject("Divider", inner);
            divRt.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;
            var divImg = divRt.gameObject.AddComponent<Image>();
            divImg.sprite = sprites?.menuDividerH;
            divImg.type = divImg.sprite != null && divImg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            divImg.pixelsPerUnitMultiplier = 0.85f;

            var bagTitle = MenuThemeFactory.CreateText("BagTitle", inner, "Your Inventory", 26f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark, "house.player_bag_label");
            bagTitle.fontStyle = FontStyles.Bold;
            bagTitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

            var playerGrid = CreateChestGrid("PlayerGrid", inner);
            playerSlots.Clear();
            for (int i = 0; i < 20; i++)
            {
                int idx = i;
                var slot = ChestSlotButton.Create(playerGrid, sprites, isSingle => activeChest?.TransferFromPlayerSlot(activePlayerInv, idx, isSingle));
                playerSlots.Add(slot);
            }

            chestWindowRoot.SetActive(false);
        }

        private static RectTransform CreateChestGrid(string name, Transform parent)
        {
            var rt = MenuThemeFactory.CreateUIObject(name, parent);
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 196f;
            var g = rt.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(92f, 92f);
            g.spacing = new Vector2(6f, 8f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 10;
            g.childAlignment = TextAnchor.MiddleCenter;
            return rt;
        }

        private void BuildFadeOverlay(Transform parent)
        {
            var img = MenuThemeFactory.CreateDimBackdrop("DayFadeOverlay", parent, Color.black);
            fadeBackdrop = img;
            fadeRoot = img.gameObject;
            fadeGroup = fadeRoot.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;

            transitionTitle = MenuThemeFactory.CreateText("TransitionTitle", fadeRoot.transform, "", 48f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkGold);
            transitionTitle.fontStyle = FontStyles.Bold;
            var ttRt = transitionTitle.rectTransform;
            ttRt.anchorMin = ttRt.anchorMax = ttRt.pivot = new Vector2(0.5f, 0.5f);
            ttRt.anchoredPosition = new Vector2(0f, 34f);
            ttRt.sizeDelta = new Vector2(1200f, 76f);

            transitionSubtitle = MenuThemeFactory.CreateText("TransitionSubtitle", fadeRoot.transform, "", 28f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkLight);
            var tsRt = transitionSubtitle.rectTransform;
            tsRt.anchorMin = tsRt.anchorMax = tsRt.pivot = new Vector2(0.5f, 0.5f);
            tsRt.anchoredPosition = new Vector2(0f, -38f);
            tsRt.sizeDelta = new Vector2(1200f, 54f);

            fadeRoot.SetActive(false);
        }

        private sealed class ChestSlotButton : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
        {
            private Image bg;
            private Image icon;
            private TextMeshProUGUI amount;
            private Action<bool> onTransfer;

            public static ChestSlotButton Create(Transform parent, StardewMenuSprites sprites, Action<bool> onClickTransfer)
            {
                var go = new GameObject("ChestSlot", typeof(RectTransform), typeof(Image), typeof(ChestSlotButton));
                go.transform.SetParent(parent, false);
                var bgImg = go.GetComponent<Image>();
                bgImg.sprite = sprites?.itemSlotNormal;
                bgImg.color = bgImg.sprite != null ? Color.white : new Color(0.95f, 0.80f, 0.56f, 1f);

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(go.transform, false);
                var irt = iconGo.GetComponent<RectTransform>();
                irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f);
                irt.sizeDelta = new Vector2(64f, 64f);
                var iconImg = iconGo.GetComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                iconImg.enabled = false;

                var qty = MenuThemeFactory.CreateText("Qty", go.transform, "", 22f, TextAlignmentOptions.BottomRight, Color.white);
                qty.textWrappingMode = TextWrappingModes.NoWrap;
                StardewInventorySlotUI.ApplyCrispQuantityStyle(qty);
                var qrt = qty.rectTransform;
                qrt.anchorMin = new Vector2(0f, 0f);
                qrt.anchorMax = new Vector2(1f, 0f);
                qrt.pivot = new Vector2(1f, 0f);
                qrt.offsetMin = new Vector2(4f, 3f);
                qrt.offsetMax = new Vector2(-6f, 30f);

                var slot = go.GetComponent<ChestSlotButton>();
                slot.bg = bgImg;
                slot.icon = iconImg;
                slot.amount = qty;
                slot.onTransfer = onClickTransfer;
                return slot;
            }

            public void SetStack(ItemStack stack)
            {
                if (stack == null || stack.item == null || stack.quantity <= 0)
                {
                    icon.enabled = false;
                    icon.sprite = null;
                    amount.text = "";
                    return;
                }
                icon.enabled = stack.item.icon != null;
                icon.sprite = stack.item.icon;
                amount.text = stack.quantity > 1 ? stack.quantity.ToString() : "";
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (eventData.button == PointerEventData.InputButton.Left)
                    onTransfer?.Invoke(false);
                else if (eventData.button == PointerEventData.InputButton.Right)
                    onTransfer?.Invoke(true);
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (bg != null) bg.color = new Color(1.08f, 1.04f, 0.94f, 1f);
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                if (bg != null) bg.color = Color.white;
            }
        }
    }
}

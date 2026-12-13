// ============================================================================
// [CHỨC NĂNG]: CraftingStationInteractable — Hệ thống Chế tạo (Lò nung & Bếp nấu)
// [MODULE]:    Assets/Script/Core/Crafting/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Chế tạo (Lò nung & Bếp nấu) trong dự án FarmGame.
// ============================================================================
using FarmDungeon;
using FarmGame.Farmhouse;
using FarmGame.MenuSystem;
using FarmGame.NPCShop;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarmGame.Crafting
{
    /// <summary>
    /// World interactable station for both:
    /// 1) Smelting Furnace (Craftables._9 -> lit furnace while active)
    /// 2) Cooking Oven (Craftables._17)
    /// Displays live proximity prompts, golden ready-to-collect badge, and warm fire glow.
    /// </summary>
    [DefaultExecutionOrder(-255)]
    public sealed class CraftingStationInteractable : MonoBehaviour
    {
        [Header("Station Configuration")]
        public string stationId = "smelting_furnace_outdoor";
        public CraftingStationKind stationKind = CraftingStationKind.SmeltingFurnace;
        [Min(0.8f)] public float interactRange = 2.15f;
        public bool requiresInsideFarmhouse = false;

        [Header("Visual References")]
        public SpriteRenderer visualRenderer;
        public SpriteRenderer glowRenderer;
        public Vector3 promptOffset = new Vector3(0f, 1.95f, 0f);
        public Vector3 readyBadgeOffset = new Vector3(0f, 2.35f, 0f);

        private GameObject promptRoot;
        private TMP_Text promptText;
        private GameObject readyBadgeRoot;
        private float interactCooldown;
        private float lastStatusCheck;

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            if (visualRenderer == null) visualRenderer = GetComponent<SpriteRenderer>();
            if (visualRenderer == null) visualRenderer = GetComponentInChildren<SpriteRenderer>();

            var sg = GetComponent<SortingGroup>();
            if (sg == null) sg = gameObject.AddComponent<SortingGroup>();
            sg.sortingLayerName = "NguoiChoi";
            if (GetComponent<WorldDepthSorting>() == null)
                gameObject.AddComponent<WorldDepthSorting>();

            BuildWorldPrompts();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            CraftingStationManager.OnJobsChanged += RefreshVisualState;
            RefreshVisualState();
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            CraftingStationManager.OnJobsChanged -= RefreshVisualState;
            SetPromptVisible(false);
            if (DungeonPlayer.Instance != null)
                DungeonPlayer.Instance.HUD?.ClearHint(this);
        }

        public void RefreshVisualState()
        {
            var mgr = CraftingStationManager.Instance;
            var db = mgr != null ? mgr.Database : CraftingStationDatabase.LoadDefault();
            if (db == null) return;

            bool smeltingActive = stationKind == CraftingStationKind.SmeltingFurnace &&
                                  mgr != null && mgr.HasActiveJob(stationId);
            bool smeltingDone = smeltingActive && mgr.IsJobCompleted(stationId);

            if (visualRenderer != null)
            {
                if (stationKind == CraftingStationKind.SmeltingFurnace)
                {
                    Sprite target = smeltingActive && !smeltingDone
                        ? (db.furnaceLitSprite != null ? db.furnaceLitSprite : db.furnaceIdleSprite)
                        : db.furnaceIdleSprite;
                    if (target != null) visualRenderer.sprite = target;
                }
                else
                {
                    if (db.cookingOvenSprite != null) visualRenderer.sprite = db.cookingOvenSprite;
                }
            }

            if (glowRenderer != null)
            {
                if (stationKind == CraftingStationKind.SmeltingFurnace)
                    glowRenderer.enabled = smeltingActive;
                else
                    glowRenderer.enabled = true;
            }
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            var mgr = CraftingStationManager.EnsureInstance();
            var job = stationKind == CraftingStationKind.SmeltingFurnace ? mgr.GetJob(stationId) : null;
            bool jobCompleted = job != null && job.IsCompleted(mgr.CurrentGameMinute);

            if (Time.unscaledTime >= lastStatusCheck)
            {
                lastStatusCheck = Time.unscaledTime + 0.35f;
                RefreshVisualState();
            }

            // Animate fire glow pulse
            if (glowRenderer != null && glowRenderer.enabled)
            {
                float baseAlpha = stationKind == CraftingStationKind.SmeltingFurnace
                    ? (jobCompleted ? 0.32f : 0.28f)
                    : 0.18f;
                float pulse = Mathf.Sin(Time.time * 5.2f) * 0.06f;
                var c = glowRenderer.color;
                c.a = Mathf.Clamp01(baseAlpha + pulse);
                glowRenderer.color = c;
            }

            // Animate ready badge above Smelting Furnace
            if (readyBadgeRoot != null)
            {
                bool showBadge = jobCompleted && !CraftingStationState.AnyOpen;
                if (readyBadgeRoot.activeSelf != showBadge)
                    readyBadgeRoot.SetActive(showBadge);
                if (showBadge)
                {
                    float bob = Mathf.Sin(Time.time * 4.2f) * 0.08f;
                    readyBadgeRoot.transform.localPosition = readyBadgeOffset + new Vector3(0f, bob, 0f);
                }
            }

            var dp = DungeonPlayer.Instance;
            if (dp == null || !dp.Ready)
            {
                SetPromptVisible(false);
                return;
            }

            // Indoor/outdoor gate matching FarmhouseController
            bool insideHouse = FarmhouseController.Instance != null && FarmhouseController.Instance.IsPlayerInside;
            if (requiresInsideFarmhouse && !insideHouse)
            {
                SetPromptVisible(false);
                dp.HUD?.ClearHint(this);
                return;
            }
            if (!requiresInsideFarmhouse && insideHouse)
            {
                SetPromptVisible(false);
                dp.HUD?.ClearHint(this);
                return;
            }

            bool blocked = DungeonPlayer.ControlBlocked || CraftingStationState.AnyOpen ||
                           NPCShopState.AnyOpen || TradingUI.AnyOpen || CalendarUI.IsOpen ||
                           FarmGame.Fishing.PlayerFishingController.IsFishingActive ||
                           (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueOpen());

            float dist = Vector2.Distance(dp.transform.position, transform.position);
            if (dist > interactRange || blocked)
            {
                SetPromptVisible(false);
                dp.HUD?.ClearHint(this);
                return;
            }

            UpdatePrompts(dp, mgr, job, jobCompleted);
            SetPromptVisible(true);

            if (Time.unscaledTime >= interactCooldown &&
                Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame &&
                !DungeonInteraction.Consumed)
            {
                DungeonInteraction.Consume();
                interactCooldown = Time.unscaledTime + 0.25f;
                HandleInteract(dp, mgr, jobCompleted);
            }
        }

        private void UpdatePrompts(DungeonPlayer dp, CraftingStationManager mgr, FurnaceJobRecord job, bool jobCompleted)
        {
            if (stationKind == CraftingStationKind.SmeltingFurnace)
            {
                if (job != null && jobCompleted)
                {
                    var outItem = mgr.ResolveItem(job.outputItemId);
                    string outName = outItem != null ? outItem.itemName : "Phôi kim loại";
                    SetPromptText($"★ [E] Nhận {outName} ×{job.outputAmount}");
                    dp.HUD?.Hint($"★ [E] LÒ NUNG QUẶNG · Nhận {outName} ×{job.outputAmount}!", this);
                }
                else if (job != null)
                {
                    var outItem = mgr.ResolveItem(job.outputItemId);
                    string outName = outItem != null ? outItem.itemName : "Phôi";
                    int rem = Mathf.Max(1, Mathf.CeilToInt((float)job.GetRemainingMinutes(mgr.CurrentGameMinute)));
                    SetPromptText($"[E] Lò Nung ({rem}p)");
                    dp.HUD?.Hint($"[E] LÒ NUNG QUẶNG · Đang nung {outName} ×{job.outputAmount} (còn {rem} phút)", this);
                }
                else
                {
                    SetPromptText("[E] Lò Nung Quặng");
                    dp.HUD?.Hint("[E] LÒ NUNG QUẶNG · Nung quặng & than đá thành phôi thỏi", this);
                }
            }
            else
            {
                SetPromptText("[E] Lò Nấu Ăn");
                dp.HUD?.Hint("[E] LÒ NẤU ĂN · Nấu món ăn (Hồi HP/Thể lực & bán cho Sigma)", this);
            }
        }

        private void HandleInteract(DungeonPlayer dp, CraftingStationManager mgr, bool jobCompleted)
        {
            if (stationKind == CraftingStationKind.SmeltingFurnace && jobCompleted)
            {
                if (mgr.CollectSmeltingResult(stationId, dp.Inventory, out string collectMsg))
                {
                    UIAudioController.PlayConfirm();
                    dp.HUD?.Toast(collectMsg);
                    RefreshVisualState();
                    return;
                }
                else
                {
                    UIAudioController.PlayError();
                    dp.HUD?.Toast(collectMsg);
                }
            }

            var ui = CraftingStationUIController.EnsureInstance();
            ui.Open(stationId, stationKind, this, onClosed: () =>
            {
                interactCooldown = Time.unscaledTime + 0.20f;
                RefreshVisualState();
            });
        }

        private void BuildWorldPrompts()
        {
            var existing = transform.Find("InteractPrompt");
            if (existing != null)
            {
                promptRoot = existing.gameObject;
                promptText = promptRoot.GetComponentInChildren<TMP_Text>();
                promptRoot.SetActive(false);
            }
            else
            {
                var go = new GameObject("InteractPrompt");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = promptOffset;

                var sg = go.AddComponent<SortingGroup>();
                sg.sortingLayerName = "NguoiChoi";
                sg.sortingOrder = 5000;

                var textGo = new GameObject("Label");
                textGo.transform.SetParent(go.transform, false);
                var tmp = textGo.AddComponent<TextMeshPro>();
                tmp.font = MenuThemeFactory.GetFont();
                tmp.fontSize = 2.5f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = new Color(1f, 0.95f, 0.74f, 1f);
                tmp.outlineWidth = 0.30f;
                tmp.outlineColor = new Color(0.18f, 0.09f, 0.04f, 1f);
                tmp.text = stationKind == CraftingStationKind.SmeltingFurnace ? "[E] Lò Nung Quặng" : "[E] Lò Nấu Ăn";
                tmp.rectTransform.sizeDelta = new Vector2(6.5f, 1.0f);

                promptRoot = go;
                promptText = tmp;
                promptRoot.SetActive(false);
            }

            if (stationKind == CraftingStationKind.SmeltingFurnace)
            {
                var existingBadge = transform.Find("FurnaceReadyBadge");
                if (existingBadge != null)
                {
                    readyBadgeRoot = existingBadge.gameObject;
                    readyBadgeRoot.SetActive(false);
                }
                else
                {
                    var badgeGo = new GameObject("FurnaceReadyBadge");
                    badgeGo.transform.SetParent(transform, false);
                    badgeGo.transform.localPosition = readyBadgeOffset;

                    var sg = badgeGo.AddComponent<SortingGroup>();
                    sg.sortingLayerName = "NguoiChoi";
                    sg.sortingOrder = 5010;

                    var btmp = badgeGo.AddComponent<TextMeshPro>();
                    btmp.font = MenuThemeFactory.GetFont();
                    btmp.fontSize = 3.2f;
                    btmp.alignment = TextAlignmentOptions.Center;
                    btmp.color = new Color(1f, 0.88f, 0.16f, 1f);
                    btmp.outlineWidth = 0.32f;
                    btmp.outlineColor = new Color(0.24f, 0.10f, 0.02f, 1f);
                    btmp.text = "★ XONG!";
                    btmp.rectTransform.sizeDelta = new Vector2(3.8f, 1.0f);

                    readyBadgeRoot = badgeGo;
                    readyBadgeRoot.SetActive(false);
                }
            }
        }

        private void SetPromptVisible(bool visible)
        {
            if (promptRoot != null && promptRoot.activeSelf != visible)
                promptRoot.SetActive(visible);
        }

        private void SetPromptText(string text)
        {
            if (promptText != null && promptText.text != text)
                promptText.text = text;
        }
    }
}

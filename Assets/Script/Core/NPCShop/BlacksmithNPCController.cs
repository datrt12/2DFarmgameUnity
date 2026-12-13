// ============================================================================
// [CHỨC NĂNG]: BlacksmithNPCController — Cửa hàng NPC & Thợ rèn Nâng cấp
// [MODULE]:    Assets/Script/Core/NPCShop/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Cửa hàng NPC & Thợ rèn Nâng cấp trong dự án FarmGame.
// ============================================================================
using FarmDungeon;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarmGame.NPCShop
{
    /// <summary>
    /// Blacksmith / Tool Upgrade NPC (Sandy) world interaction, ready-to-collect badge,
    /// and 4-direction Idle/Walk animation controller.
    /// Pressing [E] opens the Blacksmith UI (Tool Upgrades + Mineral Buy/Sell + Tool Pickup).
    /// </summary>
    [DefaultExecutionOrder(-260)]
    public sealed class BlacksmithNPCController : MonoBehaviour
    {
        [Header("Blacksmith Configuration")]
        public ToolUpgradeConfig upgradeConfig;
        public ShopCatalogData mineralCatalog;
        [Min(0.8f)] public float interactRange = 2.35f;

        [Header("Visual Prompt")]
        public Vector3 promptOffset = new Vector3(0f, 2.05f, 0f);
        public Vector3 readyBadgeOffset = new Vector3(0f, 2.48f, 0f);

        private NPCController npcMover;
        private Animator animator;
        private GameObject promptRoot;
        private TMP_Text promptText;
        private GameObject readyBadgeRoot;
        private bool playerInRange;
        private float interactCooldown;

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            npcMover = GetComponent<NPCController>();
            animator = GetComponent<Animator>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (upgradeConfig == null) upgradeConfig = ToolUpgradeConfig.Load();
            if (mineralCatalog == null) mineralCatalog = ShopCatalogData.LoadBlacksmithMinerals();
            BuildWorldPrompts();
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            var mgr = ToolUpgradeManager.Instance;
            bool toolReady = mgr != null && mgr.HasCompletedJobReady;

            // Animate golden ready badge above Blacksmith whenever a forged tool is ready for pickup!
            if (readyBadgeRoot != null)
            {
                bool showBadge = toolReady && !NPCShopState.AnyOpen;
                if (readyBadgeRoot.activeSelf != showBadge)
                    readyBadgeRoot.SetActive(showBadge);
                if (showBadge)
                {
                    float bob = Mathf.Sin(Time.time * 4f) * 0.08f;
                    readyBadgeRoot.transform.localPosition = readyBadgeOffset + new Vector3(0f, bob, 0f);
                }
            }

            var dp = DungeonPlayer.Instance;
            if (dp == null || !dp.Ready)
            {
                SetPromptVisible(false);
                return;
            }

            bool blocked = DungeonPlayer.ControlBlocked || NPCShopState.AnyOpen || TradingUI.AnyOpen || CalendarUI.IsOpen ||
                           (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueOpen());

            float dist = Vector2.Distance(dp.transform.position, transform.position);
            playerInRange = dist <= interactRange;

            if (!playerInRange || blocked)
            {
                SetPromptVisible(false);
                dp.HUD?.ClearHint(this);
                return;
            }

            if (toolReady)
            {
                SetPromptText($"★ [E] Nhận {mgr.ActiveJob.toolDisplayName}!");
                dp.HUD?.Hint($"★ [E] CÔ GÁI BÁN THAN! · Nhận {mgr.ActiveJob.toolDisplayName} đã rèn xong!", this);
            }
            else if (mgr != null && mgr.HasActiveJob)
            {
                int rem = mgr.ActiveJob.RemainingDays(mgr.GetCurrentDaySerial());
                SetPromptText($"[E] Cô gái bán than! (còn {rem} ngày)");
                dp.HUD?.Hint($"[E] CÔ GÁI BÁN THAN! · Đang rèn {mgr.ActiveJob.toolDisplayName} (còn {rem} ngày) / Khoáng sản", this);
            }
            else
            {
                SetPromptText("[E] Cô gái bán than!");
                dp.HUD?.Hint("[E] CÔ GÁI BÁN THAN! · Nâng cấp công cụ / Mua bán khoáng sản", this);
            }

            SetPromptVisible(true);

            if (Time.unscaledTime >= interactCooldown &&
                Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame &&
                !DungeonInteraction.Consumed)
            {
                DungeonInteraction.Consume();
                interactCooldown = Time.unscaledTime + 0.25f;
                FacePlayer(dp.transform.position);
                var ui = NPCShopUIController.EnsureInstance();
                ui.OpenBlacksmith(upgradeConfig, mineralCatalog, this, onClosed: () =>
                {
                    interactCooldown = Time.unscaledTime + 0.20f;
                });
            }
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            SetPromptVisible(false);
            if (DungeonPlayer.Instance != null)
                DungeonPlayer.Instance.HUD?.ClearHint(this);
        }

        private void FacePlayer(Vector3 playerPos)
        {
            if (animator == null) return;
            Vector2 dir = (playerPos - transform.position);
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.down;
            Vector2 cardinal = Mathf.Abs(dir.x) > Mathf.Abs(dir.y)
                ? new Vector2(Mathf.Sign(dir.x), 0f)
                : new Vector2(0f, Mathf.Sign(dir.y));

            animator.SetBool("isWalking", false);
            animator.SetFloat("InputX", 0f);
            animator.SetFloat("InputY", 0f);
            animator.SetFloat("LastInputX", cardinal.x);
            animator.SetFloat("LastInputY", cardinal.y);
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
                tmp.font = FarmGame.MenuSystem.MenuThemeFactory.GetFont();
                tmp.fontSize = 2.6f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = new Color(1f, 0.94f, 0.72f, 1f);
                tmp.outlineWidth = 0.30f;
                tmp.outlineColor = new Color(0.18f, 0.09f, 0.04f, 1f);
                tmp.text = "[E] Cô gái bán than!";
                tmp.rectTransform.sizeDelta = new Vector2(6.0f, 1.0f);

                promptRoot = go;
                promptText = tmp;
                promptRoot.SetActive(false);
            }

            var existingBadge = transform.Find("ToolReadyBadge");
            if (existingBadge != null)
            {
                readyBadgeRoot = existingBadge.gameObject;
                readyBadgeRoot.SetActive(false);
            }
            else
            {
                var badgeGo = new GameObject("ToolReadyBadge");
                badgeGo.transform.SetParent(transform, false);
                badgeGo.transform.localPosition = readyBadgeOffset;

                var sg = badgeGo.AddComponent<SortingGroup>();
                sg.sortingLayerName = "NguoiChoi";
                sg.sortingOrder = 5010;

                var btmp = badgeGo.AddComponent<TextMeshPro>();
                btmp.font = FarmGame.MenuSystem.MenuThemeFactory.GetFont();
                btmp.fontSize = 3.4f;
                btmp.alignment = TextAlignmentOptions.Center;
                btmp.color = new Color(1f, 0.88f, 0.16f, 1f);
                btmp.outlineWidth = 0.32f;
                btmp.outlineColor = new Color(0.24f, 0.10f, 0.02f, 1f);
                btmp.text = "★ XONG!";
                btmp.rectTransform.sizeDelta = new Vector2(3.6f, 1.0f);

                readyBadgeRoot = badgeGo;
                readyBadgeRoot.SetActive(false);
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

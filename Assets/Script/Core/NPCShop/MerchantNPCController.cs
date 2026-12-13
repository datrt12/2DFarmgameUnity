// ============================================================================
// [CHỨC NĂNG]: MerchantNPCController — Cửa hàng NPC & Thợ rèn Nâng cấp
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
    /// General Merchant NPC (Abigail) world interaction & prompt controller.
    /// Integrates with NPCController for 4-direction Idle/Walk animation, faces the player on interact,
    /// displays a crisp Stardew floating [E] indicator, and opens the General Merchant Shop UI.
    /// </summary>
    [DefaultExecutionOrder(-260)]
    public sealed class MerchantNPCController : MonoBehaviour
    {
        [Header("Shop Configuration")]
        public ShopCatalogData shopCatalog;
        [Min(0.8f)] public float interactRange = 2.35f;

        [Header("Visual Prompt")]
        public Vector3 promptOffset = new Vector3(0f, 2.05f, 0f);
        public string promptLabel = "[E] Sigma";

        private NPCController npcMover;
        private Animator animator;
        private GameObject promptRoot;
        private TMP_Text promptText;
        private bool playerInRange;
        private float interactCooldown;

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            npcMover = GetComponent<NPCController>();
            animator = GetComponent<Animator>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (shopCatalog == null) shopCatalog = ShopCatalogData.LoadGeneralMerchant();
            BuildWorldPrompt();
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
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

            SetPromptVisible(true);
            dp.HUD?.Hint("[E] SIGMA - Mua bán hạt giống, vật nuôi & nông sản", this);

            if (Time.unscaledTime >= interactCooldown &&
                Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame &&
                !DungeonInteraction.Consumed)
            {
                DungeonInteraction.Consume();
                interactCooldown = Time.unscaledTime + 0.25f;
                FacePlayer(dp.transform.position);
                var ui = NPCShopUIController.EnsureInstance();
                ui.OpenGeneralMerchant(shopCatalog, this, onClosed: () =>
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

        private void BuildWorldPrompt()
        {
            var existing = transform.Find("InteractPrompt");
            if (existing != null)
            {
                promptRoot = existing.gameObject;
                promptText = promptRoot.GetComponentInChildren<TMP_Text>();
                promptRoot.SetActive(false);
                return;
            }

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
            tmp.color = new Color(1f, 0.96f, 0.78f, 1f);
            tmp.outlineWidth = 0.30f;
            tmp.outlineColor = new Color(0.18f, 0.09f, 0.04f, 1f);
            tmp.text = promptLabel;
            tmp.rectTransform.sizeDelta = new Vector2(5.5f, 1.0f);

            promptRoot = go;
            promptText = tmp;
            promptRoot.SetActive(false);
        }

        private void SetPromptVisible(bool visible)
        {
            if (promptRoot != null && promptRoot.activeSelf != visible)
                promptRoot.SetActive(visible);
        }
    }
}

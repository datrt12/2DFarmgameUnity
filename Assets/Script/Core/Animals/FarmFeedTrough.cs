// ============================================================================
// [CHỨC NĂNG]: Máng Cỏ Khô Chuồng Trại
// [MODULE]:    Assets/Script/Core/Animals/
// [MÔ TẢ]:     Cho phép người chơi nạp cỏ khô vào máng để tự động nuôi đàn gia súc qua ngày.
// ============================================================================
using FarmDungeon;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarmGame.Animals
{
    /// <summary>
    /// Interactive wooden Feed Trough inside the Animal Pasture.
    /// Players deposit Hay (Cỏ khô) bought from NPC Sigma so all farm animals auto-feed each morning.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SortingGroup))]
    public sealed class FarmFeedTrough : MonoBehaviour
    {
        public const int MaxTroughHay = 24;

        public SpriteRenderer visualRenderer;
        public AnimalDatabase database;

        private float interactCooldown;

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            if (database == null) database = AnimalDatabase.LoadDefault();
            if (visualRenderer == null) visualRenderer = GetComponentInChildren<SpriteRenderer>();
            var sg = GetComponent<SortingGroup>();
            if (sg != null) sg.sortingLayerName = "NguoiChoi";
            if (GetComponent<WorldDepthSorting>() == null)
                gameObject.AddComponent<WorldDepthSorting>();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            FarmAnimalManager.OnAnimalsChanged += RefreshVisual;
            RefreshVisual();
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            FarmAnimalManager.OnAnimalsChanged -= RefreshVisual;
            if (DungeonPlayer.Instance != null)
                DungeonPlayer.Instance.HUD?.ClearHint(this);
        }

        public void RefreshVisual()
        {
            if (visualRenderer == null) return;
            var db = database != null ? database : AnimalDatabase.LoadDefault();
            if (db == null) return;
            var mgr = FarmAnimalManager.Instance;
            int hay = mgr != null && mgr.State != null ? mgr.State.troughHayCount : 0;
            Sprite sp = hay > 0 ? db.troughFullSprite : db.troughEmptySprite;
            if (sp != null) visualRenderer.sprite = sp;
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            var dp = DungeonPlayer.Instance;
            if (dp == null || !dp.Ready) return;

            bool blocked = DungeonPlayer.ControlBlocked || FarmGame.NPCShop.NPCShopState.AnyOpen ||
                           TradingUI.AnyOpen || CalendarUI.IsOpen || FarmGame.Fishing.PlayerFishingController.IsFishingActive;
            if (blocked)
            {
                dp.HUD?.ClearHint(this);
                return;
            }

            float dist = Vector2.Distance(dp.transform.position, transform.position);
            if (dist > 2.0f)
            {
                dp.HUD?.ClearHint(this);
                return;
            }

            var mgr = FarmAnimalManager.EnsureInstance();
            int hayCount = mgr.State != null ? mgr.State.troughHayCount : 0;
            int hungryCount = mgr.HungryCount;
            bool hasHay = mgr.HasHayInInventory(dp, out _);

            string hungrySuffix = hungryCount > 0 ? $" ({hungryCount} vật nuôi đang đói)" : "";
            string hint = hasHay && hayCount < MaxTroughHay
                ? $"Máng cỏ ({hayCount}/{MaxTroughHay}){hungrySuffix} - [E] Đổ Cỏ khô vào máng"
                : $"Máng cỏ ({hayCount}/{MaxTroughHay}){hungrySuffix} - Mua Cỏ khô tại NPC Sigma";
            dp.HUD?.Hint(hint, this);

            if (Time.unscaledTime >= interactCooldown &&
                Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame &&
                !DungeonInteraction.Consumed)
            {
                DungeonInteraction.Consume();
                interactCooldown = Time.unscaledTime + 0.25f;

                if (hasHay && mgr.DepositHayFromPlayer(dp, out int deposited, out int autoFed))
                {
                    RefreshVisual();
                    string feedback = autoFed > 0
                        ? $"Đã đổ {deposited} Cỏ khô — {autoFed} vật nuôi đã ăn no! (Máng còn {mgr.State.troughHayCount}/{MaxTroughHay})"
                        : $"Đã thêm {deposited} Cỏ khô vào máng ({mgr.State.troughHayCount}/{MaxTroughHay})!";
                    dp.HUD?.Hint(feedback, this);
                }
            }
        }
    }
}

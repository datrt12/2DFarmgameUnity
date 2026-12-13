// ============================================================================
// [CHỨC NĂNG]: CharacterAppearanceApplier — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using FarmDungeon;
using FarmGame.Fishing;
using UnityEngine;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Drives authentic 16-PPU Stardew Valley layered Farmer sprites on Visual/Body across ALL states:
    /// Idle, Walk, Hoe/Axe/Pickaxe/Shovel overhead swing, Sword/Scythe/Dagger slash,
    /// Watering, Planting, Harvesting, and Fishing (Charge/Cast/Hold/Reel).
    /// Runs at execution order 80 (before PlayerHeldItem at 100 and PlayerCombatController at 150)
    /// so held tools & weapons stay 100% frame-locked to the farmer's real animated hands!
    /// </summary>
    [DefaultExecutionOrder(80)]
    [DisallowMultipleComponent]
    public sealed class CharacterAppearanceApplier : MonoBehaviour
    {
        public CharacterAppearanceData CurrentAppearance { get; private set; }
        public ComposedFarmerSpriteSet CurrentSpriteSet { get; private set; }

        public FarmerAnimAction ActiveAction { get; private set; } = FarmerAnimAction.Idle;
        public FarmerDirection ActiveDirection { get; private set; } = FarmerDirection.Down;
        public float ActiveProgress { get; private set; }
        public int ActiveFrame { get; private set; }
        public bool IsWalking { get; private set; }
        public float WalkPhase => walkCycleTimer;

        private SpriteRenderer bodyRenderer;
        private Transform bodyTransform;
        private Animator animator;
        private PlayerMovement movement;
        private PlayerFarmActions farmActions;
        private ToolActionController toolActions;
        private PlayerCombatController combat;
        private PlayerFishingController fishing;

        private float walkCycleTimer;
        private float fishStateTimer;
        private FishingState lastFishingState = FishingState.Idle;

        private static readonly int ParamIsWalking = Animator.StringToHash("isWalking");
        private static readonly int ParamLastX = Animator.StringToHash("LastInputX");
        private static readonly int ParamLastY = Animator.StringToHash("LastInputY");

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            CacheReferences();
        }

        // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
        private void Start()
        {
            // Ensure direct Editor Play Mode or legacy saves also get the proper 16-PPU Stardew Farmer rig.
            if (CurrentSpriteSet == null)
            {
                var fallback = CharacterAppearanceData.CreateDefault();
                fallback.useCustomAppearance = true;
                ApplyAppearance(fallback);
            }
        }

        private void CacheReferences()
        {
            if (bodyRenderer == null)
            {
                bodyTransform = transform.Find("Visual/Body");
                bodyRenderer = bodyTransform != null
                    ? bodyTransform.GetComponent<SpriteRenderer>()
                    : GetComponent<SpriteRenderer>();
                if (bodyTransform == null && bodyRenderer != null)
                    bodyTransform = bodyRenderer.transform;
            }
            if (animator == null) animator = GetComponent<Animator>();
            if (movement == null) movement = GetComponent<PlayerMovement>();
            if (farmActions == null) farmActions = GetComponent<PlayerFarmActions>();
            if (toolActions == null) toolActions = GetComponent<ToolActionController>();
            if (combat == null) combat = GetComponent<PlayerCombatController>();
            if (fishing == null) fishing = GetComponent<PlayerFishingController>();
        }

        public void ApplyAppearance(CharacterAppearanceData appearance)
        {
            CacheReferences();
            if (appearance == null || !appearance.useCustomAppearance)
            {
                var def = CharacterAppearanceData.CreateDefault();
                def.useCustomAppearance = true;
                appearance = def;
            }

            CurrentAppearance = appearance.Clone();
            CurrentSpriteSet = FarmerSpriteComposer.Compose(CurrentAppearance);
            if (CurrentSpriteSet != null && bodyRenderer != null)
            {
                bodyRenderer.sprite = CurrentSpriteSet.Portrait;
            }
        }

        // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
        private void LateUpdate()
        {
            CacheReferences();
            if (CurrentSpriteSet == null || bodyRenderer == null) return;

            Vector2 face = movement != null ? movement.Facing : Vector2.down;
            if (animator != null && face.sqrMagnitude < 0.01f)
                face = new Vector2(animator.GetFloat(ParamLastX), animator.GetFloat(ParamLastY));
            if (combat != null && combat.IsAttacking && combat.AttackDirection.sqrMagnitude > 0.01f)
                face = combat.AttackDirection;

            ActiveDirection = VectorToDirection(face);

            // Track elapsed time inside each fishing substate for crisp charge/cast/reel animation
            FishingState curFish = fishing != null ? fishing.State : FishingState.Idle;
            if (curFish != lastFishingState)
            {
                lastFishingState = curFish;
                fishStateTimer = 0f;
            }
            else if (curFish != FishingState.Idle)
            {
                fishStateTimer += Time.deltaTime;
            }

            // Priority resolution: Combat > ToolAction > FarmAction > Fishing > Walk > Idle
            IsWalking = false;
            ActiveProgress = 0f;
            ActiveFrame = 0;

            if (combat != null && combat.IsAttacking)
            {
                ActiveAction = FarmerAnimAction.WeaponSlash;
                ActiveProgress = combat.Progress;
                ActiveFrame = MapSwingFrame(ActiveProgress);
            }
            else if (toolActions != null && toolActions.Busy)
            {
                var toolKind = toolActions.ActiveTool != null ? toolActions.ActiveTool.kind : EquipmentKind.Hoe;
                ActiveAction = toolKind == EquipmentKind.Scythe
                    ? FarmerAnimAction.WeaponSlash
                    : FarmerAnimAction.ToolSwing;
                ActiveProgress = toolActions.Progress;
                ActiveFrame = MapSwingFrame(ActiveProgress);
            }
            else if (farmActions != null && farmActions.IsBusy)
            {
                var kind = farmActions.LockedTarget.Kind;
                ActiveProgress = farmActions.Progress;
                switch (kind)
                {
                    case FarmActionKind.Hoe:
                        ActiveAction = FarmerAnimAction.ToolSwing;
                        ActiveFrame = MapSwingFrame(ActiveProgress);
                        break;
                    case FarmActionKind.Water:
                    case FarmActionKind.Refill:
                        ActiveAction = FarmerAnimAction.Water;
                        ActiveFrame = ActiveProgress < 0.22f ? 0 : ActiveProgress < 0.80f ? 1 : 2;
                        break;
                    case FarmActionKind.Plant:
                        ActiveAction = FarmerAnimAction.Plant;
                        ActiveFrame = ActiveProgress < 0.18f ? 0 : ActiveProgress < 0.45f ? 1 : ActiveProgress < 0.78f ? 2 : 3;
                        break;
                    case FarmActionKind.Harvest:
                        ActiveAction = FarmerAnimAction.Harvest;
                        ActiveFrame = ActiveProgress < 0.24f ? 0 : ActiveProgress < 0.50f ? 1 : ActiveProgress < 0.68f ? 2 : 3;
                        break;
                    default:
                        ActiveAction = FarmerAnimAction.ToolSwing;
                        ActiveFrame = MapSwingFrame(ActiveProgress);
                        break;
                }
            }
            else if (curFish != FishingState.Idle)
            {
                switch (curFish)
                {
                    case FishingState.Charging:
                        ActiveAction = FarmerAnimAction.FishCharge;
                        ActiveProgress = fishing.CastPowerNormalized;
                        ActiveFrame = fishing.CastPowerNormalized > 0.45f ? 1 : 0;
                        break;
                    case FishingState.Casting:
                        ActiveAction = FarmerAnimAction.FishCast;
                        ActiveProgress = Mathf.Clamp01(fishStateTimer / 0.30f);
                        ActiveFrame = ActiveProgress < 0.20f ? 0 : ActiveProgress < 0.45f ? 1 : ActiveProgress < 0.75f ? 2 : 3;
                        break;
                    case FishingState.WaitingForBite:
                        ActiveAction = FarmerAnimAction.FishHold;
                        ActiveProgress = 0.5f;
                        ActiveFrame = 0;
                        break;
                    case FishingState.Biting:
                    case FishingState.Minigame:
                        ActiveAction = FarmerAnimAction.FishReel;
                        ActiveProgress = Mathf.Repeat(fishStateTimer * 4.5f, 1f);
                        ActiveFrame = Mathf.FloorToInt(fishStateTimer * 8f) % 2;
                        break;
                    case FishingState.ReelingResult:
                        ActiveAction = FarmerAnimAction.Harvest;
                        ActiveProgress = 1f;
                        ActiveFrame = 3; // Celebrate holding catch!
                        break;
                }
            }
            else if (animator != null && animator.GetBool(ParamIsWalking) && !UIStateManager.IsGameplayPaused)
            {
                IsWalking = true;
                ActiveAction = FarmerAnimAction.Walk;
                walkCycleTimer += Time.deltaTime * 7.2f;
                ActiveFrame = Mathf.FloorToInt(walkCycleTimer) % 4;
                ActiveProgress = (walkCycleTimer % 4f) / 4f;
            }
            else
            {
                walkCycleTimer = 0f;
                ActiveAction = FarmerAnimAction.Idle;
                ActiveFrame = 0;
                ActiveProgress = 0f;
            }

            var sprite = CurrentSpriteSet.GetActionFrame(ActiveAction, ActiveDirection, ActiveFrame);
            if (sprite != null)
                bodyRenderer.sprite = sprite;

            // Keep body crisp pixel-art with subtle weighty micro-impulse (ZERO jelly bounce/squash-stretch!)
            ApplyCrispBodyTransform(face);
        }

        private void ApplyCrispBodyTransform(Vector2 face)
        {
            if (bodyTransform == null) return;

            Vector3 pos = Vector3.zero;
            if (ActiveAction == FarmerAnimAction.ToolSwing || ActiveAction == FarmerAnimAction.WeaponSlash)
            {
                // Tiny grounded step-in at impact frame (max 0.05 units = ~0.8 pixel), zero stretch/tilt distortion!
                float impulse = ActiveFrame == 3 ? 0.05f : ActiveFrame == 2 ? 0.02f : ActiveFrame == 0 ? -0.02f : 0f;
                pos = new Vector3(face.x * impulse, face.y * impulse * 0.5f, 0f);
            }
            else if (ActiveAction == FarmerAnimAction.FishReel)
            {
                float tug = ActiveFrame == 1 ? -0.025f : 0.01f;
                pos = new Vector3(face.x * tug, 0f, 0f);
            }

            bodyTransform.localPosition = pos;
            bodyTransform.localRotation = Quaternion.identity;
            bodyTransform.localScale = Vector3.one;
        }

        /// <summary>
        /// Maps normalized action progress (0..1) into 5 weighted swing frames:
        /// 0: Windup (0.00-0.22), 1: Overhead/Back (0.22-0.38), 2: Fast Whip (0.38-0.50),
        /// 3: IMPACT Strike (0.50-0.74), 4: Follow-through (0.74-1.00).
        /// </summary>
        private static int MapSwingFrame(float t)
        {
            if (t < 0.22f) return 0;
            if (t < 0.38f) return 1;
            if (t < 0.50f) return 2;
            if (t < 0.74f) return 3;
            return 4;
        }

        public static FarmerDirection VectorToDirection(Vector2 dir)
        {
            if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y))
                return dir.x >= 0f ? FarmerDirection.Right : FarmerDirection.Left;
            return dir.y > 0.01f ? FarmerDirection.Up : FarmerDirection.Down;
        }
    }
}

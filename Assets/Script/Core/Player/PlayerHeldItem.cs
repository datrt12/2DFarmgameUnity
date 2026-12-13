// ============================================================================
// [CHỨC NĂNG]: Hiển thị Vật phẩm Cầm trên tay
// [MODULE]:    Assets/Script/Core/Player/
// [MÔ TẢ]:     Đồng bộ sprite công cụ/vật phẩm đang chọn trên Hotbar theo hướng nhìn của nhân vật.
// ============================================================================
using FarmGame.Fishing;
using FarmGame.MenuSystem;
using UnityEngine;

/// <summary>
/// Hand-locked tool & item grip system synchronized frame-for-frame with the 16-PPU Stardew Farmer
/// animated poses (Idle, Walk bob, Overhead Axe/Pickaxe/Hoe/Shovel Swing, Scythe Sweep,
/// Watering Can Pour, Planting Crouch, Harvest Overhead Lift, and Fishing Charge/Cast/Hold/Reel).
/// </summary>
[DefaultExecutionOrder(100)]
public class PlayerHeldItem : MonoBehaviour
{
    [SerializeField] private HotbarUI hotbarUI;
    [SerializeField] private SpriteRenderer heldItemRenderer;
    public SpriteRenderer ItemRenderer => heldItemRenderer;
    public Transform toolPivot;
    public Transform reachOffset;
    public Transform toolTip;
    public SpriteRenderer grip;
    public SpriteRenderer actionArm;

    private PlayerMovement movement;
    private PlayerFarmActions actions;
    private ToolActionController toolActions;
    private CharacterAppearanceApplier appearance;
    private PlayerFishingController fishing;

    private ItemData selected, harvestItem;
    private FarmActionKind kind;
    private bool inAction, impacted;
    private bool combatActive;

    public void SetCombatActive(bool active)
    {
        if (combatActive == active) return;
        combatActive = active;
        if (!active) Show(selected);
    }

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        actions = GetComponent<PlayerFarmActions>();
        toolActions = GetComponent<ToolActionController>();
        appearance = GetComponent<CharacterAppearanceApplier>();
        fishing = GetComponent<PlayerFishingController>();
    }

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start()
    {
        if (hotbarUI == null) hotbarUI = FindFirstObjectByType<HotbarUI>();
        if (hotbarUI != null)
        {
            hotbarUI.OnSelectedItemChanged += UpdateHeldItem;
            UpdateHeldItem(hotbarUI.GetSelectedItem());
        }
        HideLegacySquares();
    }

    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    private void OnDestroy()
    {
        if (hotbarUI != null) hotbarUI.OnSelectedItemChanged -= UpdateHeldItem;
    }

    private void UpdateHeldItem(ItemData item)
    {
        selected = item;
        if (!inAction) Show(item);
    }

    private void HideLegacySquares()
    {
        // Real animated pixel-art arms are drawn inside the Stardew Farmer sprite!
        // Never show legacy brown Square.png placeholder arm or grip dot.
        if (grip != null) grip.enabled = false;
        if (actionArm != null) actionArm.enabled = false;
    }

    /// <summary>
    /// Proportional Stardew Valley world size for held tools/weapons/items at 16 PPU
    /// (matched against the 1.69-unit tall Stardew Farmer).
    /// </summary>
    private float TargetWorldSize(ItemData item)
    {
        if (item == null) return 0.60f;
        switch (item.toolType)
        {
            case ToolType.WateringCan: return 0.80f;
            case ToolType.FishingRod:  return 1.32f;
            case ToolType.Dagger:      return 0.72f;
            case ToolType.Sword:       return 1.08f;
            case ToolType.Scythe:      return 1.12f;
            case ToolType.Axe:
            case ToolType.Pickaxe:
            case ToolType.Hoe:
            case ToolType.Shovel:      return 1.04f;
        }
        if (item.itemCategory == ItemCategory.Tool || item.equipment != null)
            return 1.02f;
        return 0.62f; // Seeds, harvested crops, fish, resources
    }

    private void ApplyNormalizedScale(ItemData item)
    {
        if (heldItemRenderer == null || heldItemRenderer.sprite == null) return;
        var b = heldItemRenderer.sprite.bounds.size;
        float maxDim = Mathf.Max(0.01f, Mathf.Max(b.x, b.y));
        float desired = TargetWorldSize(item);
        float s = desired / maxDim;
        heldItemRenderer.transform.localScale = new Vector3(s, s, 1f);
        heldItemRenderer.transform.localPosition = Vector3.zero;
        heldItemRenderer.transform.localRotation = Quaternion.identity;
        if (toolPivot != null) toolPivot.localScale = Vector3.one;
        if (toolTip != null)
        {
            // Exact tip pixel of diagonal tools/fishing rod (pivot at 0.22,0.22 -> tip at 0.93,0.93 = +0.71 * bounds)
            float dirX = heldItemRenderer.flipX ? -0.71f : 0.71f;
            toolTip.localPosition = new Vector3(dirX * b.x, 0.71f * b.y, 0f);
        }
    }

    public Vector3 GetToolTipWorldPosition()
    {
        if (toolTip != null && heldItemRenderer != null && heldItemRenderer.enabled)
            return toolTip.position;
        Vector2 face = movement != null ? movement.Facing : Vector2.down;
        return transform.position + new Vector3(face.x * 0.75f, 1.15f + face.y * 0.35f, 0f);
    }

    private void Show(ItemData item)
    {
        if (heldItemRenderer == null) return;
        heldItemRenderer.flipX = false;
        heldItemRenderer.sprite = item == null ? null : item.icon;
        heldItemRenderer.enabled = item != null && item.icon != null;
        if (heldItemRenderer.enabled)
            ApplyNormalizedScale(item);
        heldItemRenderer.sortingLayerName = "NguoiChoi";
        HideLegacySquares();
    }

    // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
    private void LateUpdate()
    {
        if (toolPivot == null || heldItemRenderer == null) return;
        HideLegacySquares();
        if (reachOffset != null) reachOffset.localPosition = Vector3.zero;

        if (combatActive)
        {
            heldItemRenderer.enabled = false;
            return;
        }

        if (appearance == null) appearance = GetComponent<CharacterAppearanceApplier>();
        if (toolActions == null) toolActions = GetComponent<ToolActionController>();
        if (fishing == null) fishing = GetComponent<PlayerFishingController>();

        Vector2 face = movement == null ? Vector2.down : movement.Facing;
        FarmerDirection dir = CharacterAppearanceApplier.VectorToDirection(face);
        FarmerAnimAction animAction = appearance != null ? appearance.ActiveAction : FarmerAnimAction.Idle;

        // 1. FISHING POSE (Charge -> Cast -> Hold -> Reel -> Celebrate Catch)
        if (fishing != null && fishing.State != FishingState.Idle)
        {
            UpdateFishingPose(dir, fishing.State);
            return;
        }

        // 2. ACTIVE FARM / TOOL ACTION
        if (inAction || (toolActions != null && toolActions.Busy) || (actions != null && actions.IsBusy))
        {
            UpdateActionPose(dir, animAction);
            return;
        }

        // 3. IDLE & WALK NATURAL RIGHT-HAND GRIP
        UpdateIdleWalkPose(dir);
    }

    private void UpdateIdleWalkPose(FarmerDirection dir)
    {
        if (selected == null || selected.icon == null)
        {
            heldItemRenderer.enabled = false;
            return;
        }

        if (!heldItemRenderer.enabled || heldItemRenderer.sprite != selected.icon)
            Show(selected);

        bool walking = appearance != null && appearance.IsWalking;
        float walkBobY = 0f;
        float walkSwayX = 0f;
        float walkSwayRot = 0f;
        if (walking)
        {
            float ph = appearance.WalkPhase * Mathf.PI * 0.5f;
            walkBobY = Mathf.Abs(Mathf.Sin(ph)) * 0.05f;
            walkSwayX = Mathf.Sin(ph) * 0.045f;
            walkSwayRot = Mathf.Sin(ph) * 7f;
        }

        bool isDiagonalTool = IsDiagonalHandleTool(selected);
        bool isWaterCan = selected.toolType == ToolType.WateringCan;

        Vector3 handPos;
        float angle;
        bool flipX;
        int sortOrder;

        switch (dir)
        {
            case FarmerDirection.Down:
                handPos = new Vector3(0.36f + walkSwayX * 0.3f, 0.54f + walkBobY, 0f);
                flipX = false;
                angle = isDiagonalTool ? -14f + walkSwayRot : (isWaterCan ? -6f : 0f);
                sortOrder = 3;
                break;
            case FarmerDirection.Right:
                handPos = new Vector3(0.24f + walkSwayX, 0.62f + walkBobY, 0f);
                flipX = false;
                angle = isDiagonalTool ? -14f + walkSwayRot : 0f;
                sortOrder = 3;
                break;
            case FarmerDirection.Left:
                handPos = new Vector3(-0.24f - walkSwayX, 0.62f + walkBobY, 0f);
                flipX = true;
                angle = isDiagonalTool ? 14f - walkSwayRot : 0f;
                sortOrder = 3;
                break;
            default: // Up
                handPos = new Vector3(0.32f - walkSwayX * 0.3f, 0.68f + walkBobY, 0f);
                flipX = false;
                angle = isDiagonalTool ? 12f - walkSwayRot : 0f;
                sortOrder = -2;
                break;
        }

        heldItemRenderer.flipX = flipX;
        heldItemRenderer.sortingOrder = sortOrder;
        ApplyNormalizedScale(selected);
        toolPivot.localPosition = handPos;
        toolPivot.localEulerAngles = new Vector3(0f, 0f, angle);
    }

    private void UpdateActionPose(FarmerDirection dir, FarmerAnimAction animAction)
    {
        float t = toolActions != null && toolActions.Busy
            ? toolActions.Progress
            : actions != null && actions.IsBusy
                ? actions.Progress
                : 0.5f;

        bool isScythe = toolActions != null && toolActions.Busy && toolActions.ActiveTool != null &&
                        toolActions.ActiveTool.kind == EquipmentKind.Scythe;

        // Harvest (bare hands grabbing crop -> raising harvested crop overhead!)
        if (kind == FarmActionKind.Harvest && !isScythe)
        {
            if (!impacted && t < 0.52f)
            {
                heldItemRenderer.enabled = false;
                return;
            }
            if (harvestItem != null && harvestItem.icon != null)
            {
                if (!heldItemRenderer.enabled || heldItemRenderer.sprite != harvestItem.icon)
                    Show(harvestItem);
                float liftT = Mathf.Clamp01((t - 0.50f) / 0.35f);
                float ease = 1f - (1f - liftT) * (1f - liftT);
                Vector3 pos = dir == FarmerDirection.Right ? new Vector3(0.16f, Mathf.Lerp(0.75f, 1.88f, ease), 0f)
                            : dir == FarmerDirection.Left  ? new Vector3(-0.16f, Mathf.Lerp(0.75f, 1.88f, ease), 0f)
                            : new Vector3(0f, Mathf.Lerp(0.80f, 1.94f, ease), 0f);
                heldItemRenderer.flipX = false;
                heldItemRenderer.sortingOrder = 5;
                toolPivot.localPosition = pos;
                toolPivot.localEulerAngles = Vector3.zero;
            }
            else
            {
                heldItemRenderer.enabled = false;
            }
            return;
        }

        // Planting seeds & applying fertilizer (crouch down & place on soil)
        if (kind == FarmActionKind.Plant || kind == FarmActionKind.Fertilize)
        {
            if (impacted || t >= 0.58f)
            {
                heldItemRenderer.enabled = false;
                return;
            }
            if (selected != null && selected.icon != null)
            {
                heldItemRenderer.enabled = true;
                float dip = Mathf.Sin(Mathf.Clamp01(t / 0.58f) * Mathf.PI);
                Vector3 pos = dir == FarmerDirection.Right ? new Vector3(0.36f + dip * 0.16f, 0.60f - dip * 0.28f, 0f)
                            : dir == FarmerDirection.Left  ? new Vector3(-0.36f - dip * 0.16f, 0.60f - dip * 0.28f, 0f)
                            : dir == FarmerDirection.Up    ? new Vector3(0f, 0.80f + dip * 0.12f, 0f)
                            : new Vector3(0f, 0.52f - dip * 0.26f, 0f);
                heldItemRenderer.sortingOrder = dir == FarmerDirection.Up ? -2 : 4;
                toolPivot.localPosition = pos;
                toolPivot.localEulerAngles = new Vector3(0f, 0f, dir == FarmerDirection.Left ? dip * 20f : -dip * 20f);
            }
            return;
        }

        // Watering Can (pour tilt synced with leaning watering frames!)
        if (kind == FarmActionKind.Water || kind == FarmActionKind.Refill || animAction == FarmerAnimAction.Water)
        {
            var waterCtrl = GetComponent<WateringCanController>();
            var pour = waterCtrl?.settings?.pouringCanSprite;
            bool pouring = t >= 0.20f && t <= 0.80f;
            if (pouring && pour != null && heldItemRenderer.sprite != pour)
            {
                heldItemRenderer.sprite = pour;
                heldItemRenderer.enabled = true;
            }
            else if (!pouring && selected != null && selected.icon != null && heldItemRenderer.sprite != selected.icon)
            {
                heldItemRenderer.sprite = selected.icon;
                heldItemRenderer.enabled = true;
            }

            float pourCurve = Mathf.Sin(Mathf.Clamp01((t - 0.10f) / 0.80f) * Mathf.PI);
            bool flip = dir == FarmerDirection.Left;
            heldItemRenderer.flipX = flip;
            ApplyNormalizedScale(selected);

            Vector3 pos;
            float tilt;
            int order = 4;
            switch (dir)
            {
                case FarmerDirection.Right:
                    pos = new Vector3(0.42f + pourCurve * 0.16f, 0.66f - pourCurve * 0.10f, 0f);
                    tilt = -pourCurve * 26f;
                    break;
                case FarmerDirection.Left:
                    pos = new Vector3(-0.42f - pourCurve * 0.16f, 0.66f - pourCurve * 0.10f, 0f);
                    tilt = pourCurve * 26f;
                    break;
                case FarmerDirection.Up:
                    pos = new Vector3(0.18f, 0.92f + pourCurve * 0.14f, 0f);
                    tilt = -pourCurve * 18f;
                    order = -2;
                    break;
                default: // Down
                    pos = new Vector3(0.16f, 0.48f - pourCurve * 0.12f, 0f);
                    tilt = -pourCurve * 28f;
                    break;
            }

            heldItemRenderer.sortingOrder = order;
            toolPivot.localPosition = pos;
            toolPivot.localEulerAngles = new Vector3(0f, 0f, tilt);
            return;
        }

        // Scythe (wide horizontal grass/crop sweep!)
        if (isScythe)
        {
            UpdateScytheSweepPose(dir, t);
            return;
        }

        // Heavy Overhead Tool Swing (Axe, Pickaxe, Hoe, Shovel) — frame-locked to 5-frame Stardew arm swing!
        UpdateOverheadToolSwingPose(dir, t);
    }

    private void UpdateOverheadToolSwingPose(FarmerDirection dir, float t)
    {
        ItemData activeItem = toolActions != null && toolActions.Busy && toolActions.ActiveTool != null
            ? toolActions.ActiveTool.item
            : selected;
        if (activeItem == null || activeItem.icon == null) { heldItemRenderer.enabled = false; return; }
        if (!heldItemRenderer.enabled || heldItemRenderer.sprite != activeItem.icon)
            Show(activeItem);

        // 5-keyframe choreography matched to FarmerAnimAction.ToolSwing:
        // k0 (0.00): start -> k1 (0.24): peak windup overhead -> k2 (0.44): fast whip -> k3 (0.54): IMPACT! -> k4 (0.76): follow-through -> k5 (1.00): rest
        float[] kt = { 0f, 0.24f, 0.42f, 0.54f, 0.76f, 1f };

        Vector3 handPos;
        float angle;
        bool flipX;
        int sortOrder;

        if (dir == FarmerDirection.Right || dir == FarmerDirection.Left)
        {
            bool left = dir == FarmerDirection.Left;
            float sign = left ? -1f : 1f;
            // Exact hand pixel coordinates matching Stardew Row 5 (c0..c4) frames:
            // k0: arm raised behind head (-0.34, 1.46); k1: hand over temple (-0.14, 1.40);
            // k2: arm whipping forward (0.10, 1.12); k3: IMPACT extended (0.50, 0.72); k4: follow-through (0.46, 0.58)
            float[] hx = { -0.34f, -0.14f, 0.10f, 0.50f, 0.46f, 0.24f };
            float[] hy = {  1.46f,  1.40f, 1.12f, 0.72f, 0.58f, 0.62f };
            float[] rot = { 88f,    64f,   14f,  -62f,  -74f,  -14f };

            handPos = new Vector3(SampleKeyframes(kt, hx, t) * sign, SampleKeyframes(kt, hy, t), 0f);
            angle = SampleKeyframes(kt, rot, t) * sign;
            flipX = left;
            sortOrder = 4;
        }
        else if (dir == FarmerDirection.Down)
        {
            // Exact hand pixel coordinates matching Stardew Row 11/4 Down swing frames:
            // k0: right arm cocked left-up (-0.30, 1.32); k1: both hands overhead (0.00, 1.32);
            // k2: hands swinging down chest (0.04, 1.00); k3: IMPACT slammed down (0.04, 0.44); k4: follow-through (0.04, 0.40)
            float[] hx = { -0.30f, 0.00f, 0.04f, 0.04f, 0.04f, 0.36f };
            float[] hy = {  1.32f, 1.32f, 1.00f, 0.44f, 0.40f, 0.54f };
            float[] rot = { 76f,   45f,  -28f, -135f, -138f,  -14f };

            handPos = new Vector3(SampleKeyframes(kt, hx, t), SampleKeyframes(kt, hy, t), 0f);
            angle = SampleKeyframes(kt, rot, t);
            flipX = false;
            sortOrder = 4;
        }
        else // Up
        {
            float[] hx = { 0.28f, 0.14f, 0.04f, 0.02f, 0.06f, 0.32f };
            float[] hy = { 0.96f, 1.58f, 1.48f, 1.38f, 1.30f, 0.68f };
            // Windup raised behind -> thrust straight up (+45deg points straight UP!)
            float[] rot = { 10f, 78f, 52f, 42f, 46f, 12f };

            handPos = new Vector3(SampleKeyframes(kt, hx, t), SampleKeyframes(kt, hy, t), 0f);
            angle = SampleKeyframes(kt, rot, t);
            flipX = false;
            sortOrder = t < 0.35f ? 2 : -2;
        }

        heldItemRenderer.flipX = flipX;
        heldItemRenderer.sortingOrder = sortOrder;
        ApplyNormalizedScale(activeItem);
        toolPivot.localPosition = handPos;
        toolPivot.localEulerAngles = new Vector3(0f, 0f, angle);
    }

    private void UpdateScytheSweepPose(FarmerDirection dir, float t)
    {
        ItemData activeItem = toolActions != null && toolActions.Busy && toolActions.ActiveTool != null
            ? toolActions.ActiveTool.item
            : selected;
        if (activeItem == null || activeItem.icon == null) { heldItemRenderer.enabled = false; return; }
        if (!heldItemRenderer.enabled || heldItemRenderer.sprite != activeItem.icon)
            Show(activeItem);

        // Smooth wide horizontal sweep arc
        float sweep = t < 0.22f
            ? Mathf.Lerp(0f, 0.05f, t / 0.22f)
            : t < 0.72f
                ? SmoothStep(0.05f, 0.95f, (t - 0.22f) / 0.50f)
                : Mathf.Lerp(0.95f, 1f, (t - 0.72f) / 0.28f);

        bool left = dir == FarmerDirection.Left;
        float startDeg, endDeg;
        Vector3 center;
        int order = 4;

        switch (dir)
        {
            case FarmerDirection.Right:
                center = new Vector3(0.28f, 0.78f, 0f);
                startDeg = 75f; endDeg = -105f;
                break;
            case FarmerDirection.Left:
                center = new Vector3(-0.28f, 0.78f, 0f);
                startDeg = -75f; endDeg = 105f;
                break;
            case FarmerDirection.Up:
                center = new Vector3(0f, 1.15f, 0f);
                startDeg = 120f; endDeg = -30f;
                order = -2;
                break;
            default: // Down
                center = new Vector3(0f, 0.56f, 0f);
                startDeg = -30f; endDeg = -200f;
                break;
        }

        float rot = Mathf.Lerp(startDeg, endDeg, sweep);
        float rad = (rot + (left ? 135f : 45f)) * Mathf.Deg2Rad;
        Vector3 handOffset = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * 0.24f;

        heldItemRenderer.flipX = left;
        heldItemRenderer.sortingOrder = order;
        ApplyNormalizedScale(activeItem);
        toolPivot.localPosition = center + handOffset;
        toolPivot.localEulerAngles = new Vector3(0f, 0f, rot);
    }

    private void UpdateFishingPose(FarmerDirection dir, FishingState state)
    {
        if (state == FishingState.ReelingResult)
        {
            // Celebratory pose holding caught fish overhead!
            var catchItem = fishing.CurrentCatch != null ? fishing.CurrentCatch.item : null;
            if (catchItem != null && catchItem.icon != null)
            {
                if (!heldItemRenderer.enabled || heldItemRenderer.sprite != catchItem.icon)
                    Show(catchItem);
                heldItemRenderer.flipX = false;
                heldItemRenderer.sortingOrder = 5;
                toolPivot.localPosition = new Vector3(0f, 1.94f, 0f);
                toolPivot.localEulerAngles = Vector3.zero;
                return;
            }
        }

        if (selected == null || selected.icon == null) { heldItemRenderer.enabled = false; return; }
        if (!heldItemRenderer.enabled || heldItemRenderer.sprite != selected.icon)
            Show(selected);

        bool left = dir == FarmerDirection.Left;
        float sign = left ? -1f : 1f;
        Vector3 handPos;
        float angle;
        int order = dir == FarmerDirection.Up ? -2 : 4;

        switch (state)
        {
            case FishingState.Charging:
            {
                float p = fishing.CastPowerNormalized;
                float shake = Mathf.Sin(Time.time * 28f) * 2.5f * p;
                int chargeFrame = appearance != null ? appearance.ActiveFrame : (p > 0.45f ? 1 : 0);
                if (dir == FarmerDirection.Right || dir == FarmerDirection.Left)
                {
                    // Matches Stardew Row 5 c0 raised back hand (-0.34, 1.46)
                    handPos = new Vector3(-0.34f * sign, 1.46f, 0f);
                    angle = (82f + p * 22f + shake) * sign;
                }
                else if (dir == FarmerDirection.Down)
                {
                    // Frame 0 (11,0): right hand raised on viewer-left (-0.30, 1.32)
                    // Frame 1 (4,0): both hands raised overhead center (0.00, 1.32)
                    if (chargeFrame == 0)
                    {
                        handPos = new Vector3(-0.30f, 1.32f, 0f);
                        angle = 74f + shake;
                    }
                    else
                    {
                        handPos = new Vector3(0.00f, 1.32f, 0f);
                        angle = 45f + shake;
                    }
                }
                else // Up
                {
                    handPos = new Vector3(0.04f, 1.32f, 0f);
                    angle = 52f + p * 16f + shake;
                }
                break;
            }
            case FishingState.Casting:
            {
                float t = appearance != null ? appearance.ActiveProgress : 0.5f;
                float ease = SmoothStep(0f, 1f, t);
                if (dir == FarmerDirection.Right || dir == FarmerDirection.Left)
                {
                    handPos = new Vector3(Mathf.Lerp(-0.34f, 0.48f, ease) * sign, Mathf.Lerp(1.46f, 0.74f, ease), 0f);
                    angle = Mathf.Lerp(98f, -18f, ease) * sign;
                }
                else if (dir == FarmerDirection.Down)
                {
                    handPos = new Vector3(Mathf.Lerp(0.00f, 0.04f, ease), Mathf.Lerp(1.32f, 0.66f, ease), 0f);
                    angle = Mathf.Lerp(45f, -120f, ease);
                }
                else // Up
                {
                    handPos = new Vector3(0.04f, Mathf.Lerp(1.32f, 1.36f, ease), 0f);
                    angle = Mathf.Lerp(68f, 45f, ease);
                }
                break;
            }
            case FishingState.Biting:
            case FishingState.Minigame:
            {
                float tug = Mathf.Sin(Time.time * 22f);
                if (dir == FarmerDirection.Right || dir == FarmerDirection.Left)
                {
                    handPos = new Vector3((0.46f + tug * 0.03f) * sign, 0.74f + tug * 0.04f, 0f);
                    angle = (-16f + tug * 12f) * sign;
                }
                else if (dir == FarmerDirection.Down)
                {
                    handPos = new Vector3(0.04f, 0.66f + tug * 0.04f, 0f);
                    angle = -118f + tug * 12f;
                }
                else
                {
                    handPos = new Vector3(0.04f, 1.36f + tug * 0.04f, 0f);
                    angle = 45f + tug * 10f;
                }
                break;
            }
            default: // WaitingForBite
            {
                float breath = Mathf.Sin(Time.time * 2.2f) * 2f;
                if (dir == FarmerDirection.Right || dir == FarmerDirection.Left)
                {
                    handPos = new Vector3(0.48f * sign, 0.74f, 0f);
                    angle = (-18f + breath) * sign;
                }
                else if (dir == FarmerDirection.Down)
                {
                    handPos = new Vector3(0.04f, 0.66f, 0f);
                    angle = -120f + breath;
                }
                else
                {
                    handPos = new Vector3(0.04f, 1.36f, 0f);
                    angle = 45f + breath;
                }
                break;
            }
        }

        heldItemRenderer.flipX = left;
        heldItemRenderer.sortingOrder = order;
        ApplyNormalizedScale(selected);
        toolPivot.localPosition = handPos;
        toolPivot.localEulerAngles = new Vector3(0f, 0f, angle);
    }

    private static bool IsDiagonalHandleTool(ItemData item)
    {
        if (item == null) return false;
        if (item.toolType == ToolType.WateringCan) return false;
        return item.itemCategory == ItemCategory.Tool || item.equipment != null || item.toolType != ToolType.None;
    }

    private static float SampleKeyframes(float[] times, float[] values, float t)
    {
        t = Mathf.Clamp01(t);
        for (int i = 0; i < times.Length - 1; i++)
        {
            if (t <= times[i + 1])
            {
                float span = Mathf.Max(0.0001f, times[i + 1] - times[i]);
                float u = (t - times[i]) / span;
                return Mathf.Lerp(values[i], values[i + 1], SmoothStep(0f, 1f, u));
            }
        }
        return values[values.Length - 1];
    }

    private static float SmoothStep(float a, float b, float t)
    {
        t = Mathf.Clamp01(t);
        return Mathf.Lerp(a, b, t * t * (3f - 2f * t));
    }

    public void BeginAction(FarmActionKind action, ItemData item, ItemData harvest)
    {
        inAction = true;
        impacted = false;
        kind = action;
        harvestItem = harvest;
        Show(action == FarmActionKind.Harvest ? null : item);
        HideLegacySquares();
    }

    public void OnImpact()
    {
        impacted = true;
        if (kind == FarmActionKind.Harvest) Show(harvestItem);
        else if ((kind == FarmActionKind.Plant || kind == FarmActionKind.Fertilize) && heldItemRenderer != null) heldItemRenderer.enabled = false;
    }

    public void EndAction()
    {
        inAction = false;
        kind = FarmActionKind.None;
        if (hotbarUI != null) selected = hotbarUI.GetSelectedItem();
        Show(selected);
        if (reachOffset != null) reachOffset.localPosition = Vector3.zero;
    }
}

// ============================================================================
// [CHỨC NĂNG]: Bộ Điều khiển Công cụ Nâng cấp 4 Bậc
// [MODULE]:    Assets/Script/Core/Equipment/
// [MÔ TẢ]:     Xử lý thao tác sử dụng Rìu/Cúp/Xẻng theo cấp bậc công cụ và animation va chạm.
// ============================================================================
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using FarmDungeon;
using FarmGame.Audio;

/// <summary>
/// Unified Tool Action Controller for Hoe, Axe, Pickaxe, Scythe, and Shovel.
/// Enforces strict tool-to-target separation and drives dedicated 4-direction Animator triggers
/// synchronized with Animation Events (ApplyToolImpact / ApplyFarmAction).
/// </summary>
[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
public sealed class ToolActionController : MonoBehaviour
{
    public bool Busy { get; private set; }
    public bool Charging { get; private set; }
    public bool LastSucceeded { get; private set; }
    public ToolDefinition ActiveTool { get; private set; }
    public float Progress => Busy && activeDuration > 0.001f ? Mathf.Clamp01((Time.time - actionAt) / activeDuration) : 0f;

    DungeonPlayer player;
    Animator animator;
    PlayerHeldItem held;
    PlayerMovement movement;
    FarmInteractionTarget targeting;
    Vector3 target;
    float chargedAt, oldSpeed = 1f, actionAt, activeDuration = 0.6f;
    Coroutine action;

    readonly System.Collections.Generic.HashSet<int> affected = new();
    readonly Collider2D[] hits = new Collider2D[64];
    int attackID;
    bool committed, wide;

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    void Awake()
    {
        player = GetComponent<DungeonPlayer>();
        animator = GetComponent<Animator>();
        held = GetComponent<PlayerHeldItem>();
        movement = GetComponent<PlayerMovement>();
        targeting = GetComponent<FarmInteractionTarget>();
    }

    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    void OnEnable() => SceneManager.sceneLoaded += SceneLoaded;
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    void OnDisable() { SceneManager.sceneLoaded -= SceneLoaded; Cancel(); }
    void SceneLoaded(Scene s, LoadSceneMode m) => Cancel();

    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    void Update()
    {
        if (player == null || !player.Ready || Busy) return;

        if (Charging)
        {
            if (DungeonPlayer.ControlBlocked || player.Hotbar?.GetSelectedItem()?.equipment != ActiveTool)
            {
                Charging = false;
                return;
            }
            if (Mouse.current == null || Mouse.current.leftButton.wasReleasedThisFrame)
            {
                Charging = false;
                TryUse(ActiveTool, target, Time.time - chargedAt >= .35f);
            }
            return;
        }

        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame || DungeonPlayer.MovementBlocked || targeting.InputBlocked)
            return;

        var tool = player.Hotbar?.GetSelectedItem()?.equipment;
        if (tool == null || tool.kind == EquipmentKind.Sword || tool.kind == EquipmentKind.Dagger)
            return;

        var camera = Camera.main;
        if (camera == null) return;
        var ray = camera.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (!new Plane(Vector3.forward, Vector3.zero).Raycast(ray, out float distance)) return;
        target = ray.GetPoint(distance);

        if (tool.kind == EquipmentKind.Hoe && (tool.areaRadius > 0 || FarmGame.NPCShop.ToolUpgradeManager.GetToolTierFromItem(tool.item) >= FarmGame.NPCShop.ToolUpgradeTier.Copper))
        {
            ActiveTool = tool;
            Charging = true;
            chargedAt = Time.time;
            return;
        }
        TryUse(tool, target, false);
    }

    public bool TryUse(ToolDefinition tool, Vector3 point, bool charged = false)
    {
        if (tool == null || Busy || player == null || !player.Ready || DungeonPlayer.ControlBlocked ||
            player.Combat.IsAttacking || GetComponent<PlayerFarmActions>().IsBusy || Time.timeScale <= 0)
            return false;

        // Weapons must never run through ToolActionController
        if (tool.kind == EquipmentKind.Sword || tool.kind == EquipmentKind.Dagger)
            return false;

        if (Vector2.Distance(transform.position, point) > tool.reach + .4f)
            return false;

        if (tool.kind == EquipmentKind.Hoe)
        {
            if (targeting.ground == null) return false;
            var eval = targeting.EvaluateCell(targeting.ground.WorldToCell(point));
            if (!eval.Valid || eval.Kind != FarmActionKind.Hoe)
            {
                if (eval.Visible && eval.Notice != FarmingNotice.None) FarmHUDUI.Notify(eval.Notice);
                return false;
            }
        }

        if (!player.Stats.ConsumeEnergy(tool.stamina)) return false;

        ActiveTool = tool;
        target = point;
        actionAt = Time.time;
        Busy = true;
        LastSucceeded = false;
        committed = false;
        wide = charged;
        attackID++;

        movement?.Face(point - transform.position);
        var rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        float speedMult = tool.kind == EquipmentKind.Pickaxe && FarmGame.Skills.SkillManager.Instance != null
            ? FarmGame.Skills.SkillManager.Instance.GetMiningSpeedMultiplier()
            : 1f;
        float effectiveDuration = Mathf.Max(.18f, tool.duration / Mathf.Max(.1f, speedMult));
        activeDuration = effectiveDuration;

        if (animator != null)
        {
            oldSpeed = animator.speed;
            animator.speed = Mathf.Clamp(PlayerFarmActions.HoeDuration / effectiveDuration, 0.7f, 2.2f);
            animator.SetBool("isWalking", false);
            ResetAllToolTriggers();
            string trigger = ResolveTriggerForTool(tool.kind);
            animator.SetTrigger(trigger);
        }

        held?.BeginAction(tool.kind == EquipmentKind.Scythe ? FarmActionKind.Harvest : FarmActionKind.Hoe, tool.item, null);
        action = StartCoroutine(Finish(effectiveDuration));
        return true;
    }

    string ResolveTriggerForTool(EquipmentKind kind)
    {
        string preferred = kind switch
        {
            EquipmentKind.Axe => "Axe",
            EquipmentKind.Pickaxe => "Pickaxe",
            EquipmentKind.Scythe => "Scythe",
            EquipmentKind.Hoe => "Hoe",
            _ => "Hoe"
        };
        return HasTriggerParameter(preferred) ? preferred : "Hoe";
    }

    bool HasTriggerParameter(string name)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return false;
        var ps = animator.parameters;
        for (int i = 0; i < ps.Length; i++)
            if (ps[i].name == name && ps[i].type == AnimatorControllerParameterType.Trigger) return true;
        return false;
    }

    void ResetAllToolTriggers()
    {
        if (animator == null) return;
        foreach (var t in new[] { "Hoe", "Axe", "Pickaxe", "Scythe", "Water", "Plant", "Harvest" })
            if (HasTriggerParameter(t)) animator.ResetTrigger(t);
    }

    IEnumerator Finish(float seconds)
    {
        yield return new WaitForSeconds(seconds * .55f);
        // Animation event ApplyToolImpact / ApplyFarmAction fires at impact; fallback ensures completion.
        ApplyImpact();
        yield return new WaitForSeconds(seconds * .45f + .05f);
        Cancel();
    }

    /// <summary>Animation Event hook on Axe, Pickaxe, Scythe clips.</summary>
    public void ApplyToolImpact() => ApplyImpact();

    public void ApplyImpact()
    {
        if (!Busy || committed || ActiveTool == null) return;
        committed = true;
        var tool = ActiveTool;
        affected.Clear();

        switch (tool.kind)
        {
            case EquipmentKind.Hoe:
                ApplyHoeImpact(tool);
                break;
            case EquipmentKind.Pickaxe:
                ApplyPickaxeImpact(tool);
                break;
            case EquipmentKind.Axe:
                ApplyForestTreeImpact(tool);
                ApplyResourceNodeImpact(tool, ResourceNodeKind.Tree, ResourceNodeKind.Stump);
                break;
            case EquipmentKind.Shovel:
                ApplyResourceNodeImpact(tool, ResourceNodeKind.BuriedSoil, ResourceNodeKind.BuriedSand);
                break;
            case EquipmentKind.Scythe:
                ApplyResourceNodeImpact(tool, ResourceNodeKind.Grass, ResourceNodeKind.Grass);
                ApplyScytheCropHarvest(tool);
                break;
        }

        if (LastSucceeded)
        {
            held?.OnImpact();
            FarmActionFeedback.EmitTool(target, tool.kind);
            if (tool.kind != EquipmentKind.Hoe && tool.kind != EquipmentKind.Pickaxe && tool.kind != EquipmentKind.Scythe)
                PlayerExperience.Add(2);
        }

        if (tool.impact != null)
        {
            GameplaySFXManager.PlayClip(tool.impact, 0.60f, 0.92f, 1.08f, $"tool_{tool.kind}", 0.06f);
        }
        else
        {
            GameplaySFXManager.PlayToolImpact(tool.kind);
            if (GameplaySFXManager.Instance?.Library == null && player?.content?.hit != null)
                GameplaySFXManager.PlayClip(player.content.hit, 0.45f, 0.94f, 1.06f, $"tool_{tool.kind}", 0.06f);
        }
    }

    void ApplyHoeImpact(ToolDefinition tool)
    {
        if (targeting == null || targeting.ground == null || targeting.soil == null) return;
        var center = targeting.ground.WorldToCell(target);
        var tier = FarmGame.NPCShop.ToolUpgradeManager.GetToolTierFromItem(tool.item);
        Vector2 facing = movement != null ? movement.Facing : (Vector2)(target - transform.position);
        var cells = FarmGame.NPCShop.ToolAreaPattern.GetChargedCells(center, facing, tier, wide);
        for (int i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            if (targeting.soil.IsFrozenWinterOutdoor(cell) || targeting.soil.IsTilled(cell) || !targeting.soil.CanHoe(cell))
                continue;
            if (targeting.crops != null && targeting.crops.GetCrop(cell) != null)
                continue;
            if (targeting.soil.TryHoe(cell))
            {
                LastSucceeded = true;
                FarmActionFeedback.Emit(targeting.ground.GetCellCenterWorld(cell), FarmActionKind.Hoe);
                FarmGame.Skills.SkillManager.EnsureInstance().GrantActionExp(FarmGame.Skills.SkillActionSource.FarmTill);
            }
        }
    }

    void ApplyPickaxeImpact(ToolDefinition tool)
    {
        int count = Physics2D.OverlapCircle(target, .62f, new ContactFilter2D { useTriggers = true }, hits);
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit == null || Vector2.Distance(transform.position, hit.transform.position) > tool.reach + .40f) continue;
            var rock = hit.GetComponentInParent<DungeonRock>();
            if (rock == null || !affected.Add(rock.GetInstanceID())) continue;
            if (IsBlockedByWall(hit, rock.transform)) continue;
            LastSucceeded |= rock.TryMine(tool, attackID);
        }
    }

    void ApplyForestTreeImpact(ToolDefinition tool)
    {
        int count = Physics2D.OverlapCircle(target, .72f, new ContactFilter2D { useTriggers = true }, hits);
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit == null) continue;
            // Ignore CanopyFadeTrigger colliders so chopping only connects near trunk/hitbox
            if (hit.GetComponent<TreeCanopyFader>() != null) continue;
            var tree = hit.GetComponentInParent<ForestTree>();
            if (tree == null || !tree.IsChoppable) continue;
            Vector2 closest = hit.ClosestPoint(transform.position);
            if (Vector2.Distance(transform.position, closest) > tool.reach + .55f) continue;
            if (!affected.Add(tree.GetInstanceID())) continue;
            if (IsBlockedByWall(hit, tree.transform)) continue;
            LastSucceeded |= tree.Hit(tool, transform.position);
        }
    }

    void ApplyResourceNodeImpact(ToolDefinition tool, ResourceNodeKind allowedA, ResourceNodeKind allowedB)
    {
        float radius = tool.kind == EquipmentKind.Scythe ? tool.reach * .60f : .60f;
        int count = Physics2D.OverlapCircle(target, radius, new ContactFilter2D { useTriggers = true }, hits);
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit == null || Vector2.Distance(transform.position, hit.transform.position) > tool.reach + .40f) continue;
            var node = hit.GetComponentInParent<ToolResourceNode>();
            if (node == null || (node.kind != allowedA && node.kind != allowedB)) continue;
            if (!affected.Add(node.GetInstanceID())) continue;
            if (IsBlockedByWall(hit, node.transform)) continue;
            LastSucceeded |= node.Hit(tool);
        }
    }

    void ApplyScytheCropHarvest(ToolDefinition tool)
    {
        if (targeting == null || targeting.crops == null) return;
        var ripe = new System.Collections.Generic.List<CropPlant>();
        foreach (var entry in targeting.crops.PlantedCrops)
        {
            if (entry.Value != null && entry.Value.IsMature &&
                Vector2.Distance(transform.position, entry.Value.transform.position) <= tool.reach &&
                Vector2.Distance(target, entry.Value.transform.position) <= .65f + tool.areaRadius * .4f)
                ripe.Add(entry.Value);
        }
        foreach (var plant in ripe) LastSucceeded |= plant.TryHarvest(player.Inventory);
    }

    bool IsBlockedByWall(Collider2D targetCol, Transform targetRoot)
    {
        foreach (var wall in Physics2D.LinecastAll(transform.position, targetCol.transform.position))
        {
            if (wall.collider == null || wall.collider.isTrigger) continue;
            if (wall.transform.IsChildOf(transform) || wall.transform == transform) continue;
            if (wall.collider == targetCol || wall.transform.IsChildOf(targetRoot) || wall.transform == targetRoot) continue;
            return true;
        }
        return false;
    }

    public void Cancel()
    {
        if (action != null) StopCoroutine(action);
        action = null;
        if (Busy)
        {
            if (animator != null) animator.speed = oldSpeed;
            held?.EndAction();
        }
        Busy = false;
        Charging = false;
        committed = false;
        ActiveTool = null;
    }
}

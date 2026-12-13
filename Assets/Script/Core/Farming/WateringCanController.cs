// ============================================================================
// [CHỨC NĂNG]: Điều khiển Bình Tưới & Múc Nước
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Quản lý dung tích nước của bình tưới theo bậc và tưới ẩm vùng ô đất hoặc múc nước tại ao/giếng.
// ============================================================================
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using FarmGame.Audio;
using FarmGame.NPCShop;

/// <summary>The persistent player's single can reservoir. Supports Stardew Valley upgraded tier capacities and multi-tile charged watering.</summary>
public sealed class WateringCanController : MonoBehaviour
{
    public FarmingSettings settings;
    public InputActionReference interact;
    public int Capacity {get;private set;}
    public int CurrentWater {get;private set;}
    public bool Charging {get;private set;}
    public ToolUpgradeTier ActiveTier => ToolUpgradeManager.GetWateringCanTierFromItem(target?.hotbar?.GetSelectedItem());
    public event System.Action Changed;
    public WaterSourceDetector[] Sources {get;private set;}=System.Array.Empty<WaterSourceDetector>();
    FarmInteractionTarget target;PlayerFarmActions actions;PlayerMovement movement;
    float chargedAt;Vector3Int chargedCell;
    public bool Selected=>target!=null&&target.hotbar?.GetSelectedItem()?.toolType==ToolType.WateringCan;
    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    void Awake(){target=GetComponent<FarmInteractionTarget>();actions=GetComponent<PlayerFarmActions>();movement=GetComponent<PlayerMovement>();Capacity=Mathf.Max(1,settings!=null?settings.waterCapacity:20);CurrentWater=Capacity;}
    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    void OnEnable(){SceneManager.sceneLoaded+=Loaded;if(interact!=null)interact.action.Enable();}
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    void OnDisable(){SceneManager.sceneLoaded-=Loaded;Charging=false;}
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    void Start(){Bind();SyncCapacityFromSelectedTier();}
    void Loaded(Scene s,LoadSceneMode mode){Bind();Charging=false;}
    void Bind()=>Sources=FindObjectsByType<WaterSourceDetector>(FindObjectsSortMode.None);
    public WaterSourceDetector SourceAt(Vector3 p){foreach(var source in Sources)if(source!=null&&source.Contains(p))return source;return null;}
    public void Restore(int capacity,int water){Capacity=Mathf.Max(1,capacity);CurrentWater=Mathf.Clamp(water,0,Capacity);Changed?.Invoke();}

    public void SyncCapacityFromSelectedTier()
    {
        if (!Selected) return;
        int desired = ToolUpgradeConfig.GetWateringCanCapacity(ActiveTier);
        if (desired > Capacity)
        {
            int delta = desired - Capacity;
            Capacity = desired;
            CurrentWater = Mathf.Clamp(CurrentWater + delta, 0, Capacity);
            Publish();
        }
    }

    public bool Water(Vector3Int cell) => WaterArea(cell, charged: false);

    public bool WaterArea(Vector3Int originCell, bool charged)
    {
        SyncCapacityFromSelectedTier();
        if(!Selected||CurrentWater<=0||target.soil==null)return false;

        var tier = ActiveTier;
        Vector2 facing = movement != null ? movement.Facing : Vector2.down;
        var cells = ToolAreaPattern.GetChargedCells(originCell, facing, tier, charged);
        bool anyWatered = false;

        for (int i = 0; i < cells.Count && CurrentWater > 0; i++)
        {
            var c = cells[i];
            if (target.soil.IsFrozenWinterOutdoor(c) || !target.soil.IsTilled(c) || target.soil.IsWet(c))
                continue;
            if (target.soil.TryWater(c))
            {
                CurrentWater--;
                anyWatered = true;
                if (target.ground != null)
                    FarmActionFeedback.Emit(target.ground.GetCellCenterWorld(c), FarmActionKind.Water);
                FarmGame.Skills.SkillManager.EnsureInstance().GrantActionExp(
                    FarmGame.Skills.SkillActionSource.FarmWater, 1f, $"water_{c.x}_{c.y}");
            }
        }

        if (!anyWatered) return false;
        Publish();
        Play(settings!=null?settings.wateringSound:null, false);
        return true;
    }

    public bool Refill(Vector3 p)
    {
        SyncCapacityFromSelectedTier();
        var source=SourceAt(p);if(!Selected||source==null||CurrentWater==Capacity||!source.CanRefill(transform.position,p,target.Reach))return false;
        CurrentWater=Capacity;Publish();Play(settings!=null?settings.refillSound:null, true);FarmHUDUI.Notify(FarmingNotice.CanFull);return true;
    }
    void Play(AudioClip clip, bool isRefill = false)
    {
        if (clip != null) GameplaySFXManager.PlayClip(clip, 0.56f, 0.94f, 1.06f, isRefill ? "water_refill" : "water_pour", 0.08f);
        else if (isRefill) GameplaySFXManager.PlayWaterRefill();
        else GameplaySFXManager.PlayWaterPour();
    }
    void Publish(){Changed?.Invoke();FarmDungeon.DungeonPlayer.Instance?.MarkDirty();}
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    void Update()
    {
        if(target==null||actions==null||target.InputBlocked){Charging=false;return;}
        if(Selected) SyncCapacityFromSelectedTier();

        if(Charging)
        {
            if(!Selected||Mouse.current==null||Mouse.current.leftButton.wasReleasedThisFrame)
            {
                bool isCharged = Time.time - chargedAt >= 0.35f;
                Charging = false;
                if (Selected) actions.TryActOnCell(chargedCell, isCharged);
            }
            return;
        }

        if(interact!=null&&interact.action.WasPressedThisFrame()&&target.ground!=null)
        {
            var cell=target.ground.WorldToCell(transform.position+(Vector3)movement.Facing*.9f);
            var plant=target.crops?.GetCrop(cell);
            if(Selected)actions.TryActOnCell(cell, false);
            else if(plant!=null)FarmHUDUI.Inspect(plant);
        }
        if(Selected&&Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame&&target.Current.Visible)
        {
            if(target.Current.Kind==FarmActionKind.Water&&ActiveTier>=ToolUpgradeTier.Copper)
            {
                Charging=true;chargedAt=Time.time;chargedCell=target.Current.Cell;
                return;
            }
            actions.TryPerformCurrent();
        }
    }
}

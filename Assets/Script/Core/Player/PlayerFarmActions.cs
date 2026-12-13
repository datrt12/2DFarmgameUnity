// ============================================================================
// [CHỨC NĂNG]: Thực thi Hành động Nông trại theo Animation
// [MODULE]:    Assets/Script/Core/Player/
// [MÔ TẢ]:     Kích hoạt Animator cuốc/tưới/gieo và thực thi thay đổi dữ liệu đất/cây tại Animation Event.
// ============================================================================
using System.Collections;
using FarmGame.Audio;
using UnityEngine;

/// <summary>Locks a target at wind-up; the Animator's impact event commits exactly once.</summary>
[RequireComponent(typeof(FarmInteractionTarget))]
public sealed class PlayerFarmActions : MonoBehaviour
{
    public Sprite feedbackParticle;
    public const float HoeDuration = .72f, PlantDuration = .62f, HarvestDuration = .68f;
    public bool IsBusy { get; private set; }
    public bool LastActionSucceeded { get; private set; }
    public FarmTarget LockedTarget { get; private set; }
    public event System.Action<FarmActionKind, Vector3Int> OnActionCommitted;
    public float Progress => IsBusy ? Mathf.Clamp01((Time.time-started)/duration) : 0f;
    private FarmInteractionTarget targeting;
    private Animator animator;
    private PlayerMovement movement;
    private PlayerHeldItem held;
    private ItemData lockedItem;
    private int lockedSlot;
    private float started, duration;
    private bool committed, lockedCharged;
    private Coroutine sequence;

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake()
    {
        targeting=GetComponent<FarmInteractionTarget>();animator=GetComponent<Animator>();
        movement=GetComponent<PlayerMovement>();held=GetComponent<PlayerHeldItem>();
        FarmActionFeedback.ParticleSprite=feedbackParticle;
    }

    public bool TryPerformCurrent() => TryActOnCell(targeting.Current.Cell, false);

    public bool TryActOnCell(Vector3Int cell, bool charged = false)
    {
        if (GetComponent<ToolActionController>()?.Busy==true || IsBusy || targeting.InputBlocked || animator == null) return false;
        var target = targeting.EvaluateCell(cell);
        if (!target.Valid) {if(target.Visible)FarmHUDUI.Notify(target.Notice);return false;}
        var stats=GetComponent<FarmDungeon.PlayerStats>();
        if(target.Kind==FarmActionKind.Hoe && stats!=null && stats.Energy<2)return false;
        LockedTarget=target;lockedItem=targeting.hotbar.GetSelectedItem();lockedSlot=targeting.hotbar.GetSelectedIndex();
        lockedCharged=charged;
        LastActionSucceeded=false;committed=false;IsBusy=true;
        duration=target.Kind==FarmActionKind.Hoe?HoeDuration:(target.Kind==FarmActionKind.Plant||target.Kind==FarmActionKind.Fertilize)?PlantDuration:HarvestDuration;
        started=Time.time;
        movement.Face(target.Center-transform.position);
        var body=GetComponent<Rigidbody2D>();if(body!=null)body.linearVelocity=Vector2.zero;
        animator.SetBool("isWalking",false);
        held?.BeginAction(target.Kind,lockedItem,target.Crop==null?null:target.Crop.harvestItem);
        animator.ResetTrigger("Hoe");animator.ResetTrigger("Plant");animator.ResetTrigger("Harvest");
        if(HasTrigger("Water"))animator.ResetTrigger("Water");
        string trig=(target.Kind==FarmActionKind.Water||target.Kind==FarmActionKind.Refill)
            ?(HasTrigger("Water")?"Water":"Plant")
            :(target.Kind==FarmActionKind.Fertilize?"Plant":target.Kind.ToString());
        animator.SetTrigger(trig);
        sequence=StartCoroutine(FinishAfterAnimation());
        return true;
    }

    // Animation event on all four directional clips, at the actual contact pose.
    public void ApplyFarmAction()
    {
        if(!IsBusy){GetComponent<ToolActionController>()?.ApplyImpact();return;}
        if (committed) return;
        committed=true;
        var current=targeting.EvaluateCell(LockedTarget.Cell,lockedItem,lockedSlot);
        if(targeting.hotbar.GetSelectedItem()!=lockedItem||targeting.hotbar.GetSelectedIndex()!=lockedSlot)return;
        if (!current.Valid || current.Kind!=LockedTarget.Kind) return;
        switch(LockedTarget.Kind)
        {
            case FarmActionKind.Water:
                LastActionSucceeded=GetComponent<WateringCanController>()?.WaterArea(LockedTarget.Cell, lockedCharged)==true;break;
            case FarmActionKind.Refill:
                LastActionSucceeded=GetComponent<WateringCanController>()?.Refill(LockedTarget.Center)==true;break;
            case FarmActionKind.Hoe:
                LastActionSucceeded=targeting.soil.TryHoe(LockedTarget.Cell);break;
            case FarmActionKind.Plant:
                if (current.Crop!=LockedTarget.Crop || !targeting.crops.TryPlant(LockedTarget.Cell,current.Crop)) break;
                LastActionSucceeded=targeting.inventory.RemoveItemFromSlot(lockedSlot,1);
                if(!LastActionSucceeded)
                {
                    var plant=targeting.crops.GetCrop(LockedTarget.Cell);targeting.crops.RemoveCrop(LockedTarget.Cell);
                    if(plant!=null)Destroy(plant.gameObject);
                }
                break;
            case FarmActionKind.Fertilize:
                if (lockedItem == null || !targeting.soil.TryFertilize(LockedTarget.Cell, lockedItem.GetFertilizerType())) break;
                LastActionSucceeded = targeting.inventory.RemoveItemFromSlot(lockedSlot, 1);
                if (!LastActionSucceeded)
                {
                    targeting.soil.ClearFertilizer(LockedTarget.Cell);
                }
                else
                {
                    FarmDungeon.DungeonPlayer.Instance?.HUD?.Toast($"Đã bón {lockedItem.itemName}!");
                }
                break;
            case FarmActionKind.Harvest:
                if(current.Plant!=LockedTarget.Plant)break;
                LastActionSucceeded=current.Plant.TryHarvest(targeting.inventory);break;
        }
        if(LastActionSucceeded)
        {
            if(LockedTarget.Kind==FarmActionKind.Hoe)GetComponent<FarmDungeon.PlayerStats>()?.ConsumeEnergy(2);
            var skills=FarmGame.Skills.SkillManager.EnsureInstance();
            switch(LockedTarget.Kind)
            {
                case FarmActionKind.Hoe:
                    skills.GrantActionExp(FarmGame.Skills.SkillActionSource.FarmTill);
                    GameplaySFXManager.PlayHoeTill();
                    break;
                case FarmActionKind.Water:
                    skills.GrantActionExp(FarmGame.Skills.SkillActionSource.FarmWater,1f,$"water_{LockedTarget.Cell.x}_{LockedTarget.Cell.y}");
                    break;
                case FarmActionKind.Plant:
                case FarmActionKind.Fertilize:
                    skills.GrantActionExp(FarmGame.Skills.SkillActionSource.FarmPlant);
                    GameplaySFXManager.PlaySeedPlant();
                    break;
                // Harvest EXP is awarded once inside CropPlant.TryHarvest to prevent double EXP.
            }
            held?.OnImpact();
            FarmActionFeedback.Emit(LockedTarget.Center,LockedTarget.Kind);
            OnActionCommitted?.Invoke(LockedTarget.Kind,LockedTarget.Cell);
        }
    }

    private IEnumerator FinishAfterAnimation()
    {
        yield return new WaitForSeconds(duration*.60f);
        ApplyFarmAction(); // Fallback for custom clips; committed protects the animation event.
        yield return new WaitForSeconds(duration*.40f+.06f);
        IsBusy=false;sequence=null;held?.EndAction();
    }

    public void CancelAction()
    {
        if(sequence!=null)StopCoroutine(sequence);
        sequence=null;IsBusy=false;committed=true;
        held?.EndAction();
        if(animator!=null && animator.runtimeAnimatorController!=null)
        {
            animator.ResetTrigger("Hoe");animator.ResetTrigger("Plant");animator.ResetTrigger("Harvest");
            if(HasTrigger("Water"))animator.ResetTrigger("Water");
            if(Application.isPlaying && animator.isActiveAndEnabled && animator.isInitialized)
                animator.Play("Idle",0,0);
        }
    }
    private bool HasTrigger(string name)
    {
        if(animator==null||animator.runtimeAnimatorController==null)return false;
        var ps=animator.parameters;
        for(int i=0;i<ps.Length;i++)if(ps[i].name==name&&ps[i].type==AnimatorControllerParameterType.Trigger)return true;
        return false;
    }
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable() => CancelAction();
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update(){if(IsBusy&&targeting.hotbar!=null&&(targeting.hotbar.GetSelectedIndex()!=lockedSlot||targeting.hotbar.GetSelectedItem()!=lockedItem))CancelAction();}
}

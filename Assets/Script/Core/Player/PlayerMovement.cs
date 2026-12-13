// ============================================================================
// [CHỨC NĂNG]: Điều khiển Di chuyển & Animator 4 hướng
// [MODULE]:    Assets/Script/Core/Player/
// [MÔ TẢ]:     Đọc Input System, kiểm tra khóa modal, chuẩn hóa vận tốc Rigidbody2D và cập nhật Animator 4 hướng.
// ============================================================================
using UnityEngine;
using UnityEngine.InputSystem;
using FarmGame.Audio;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float footstepInterval = 0.34f;
    public Vector2 Facing { get; private set; } = Vector2.down;
    private Vector2 moveInput;
    private Rigidbody2D rb;
    private Animator animator;
    private PlayerFarmActions actions;
    private ToolActionController toolActions;
    private FarmDungeon.PlayerCombatController combat;
    private InventoryUI inventoryUI;
    private Vector2 knockback;
    private float knockbackUntil;
    private float footstepTimer = 0.08f;
    public void ApplyKnockback(Vector2 velocity,float duration=.15f){knockback=velocity;knockbackUntil=Time.time+duration;}

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake()
    {
        rb=GetComponent<Rigidbody2D>();animator=GetComponent<Animator>();actions=GetComponent<PlayerFarmActions>();
        toolActions=GetComponent<ToolActionController>();combat=GetComponent<FarmDungeon.PlayerCombatController>();
    }
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start() { inventoryUI=FindFirstObjectByType<InventoryUI>(); Face(Vector2.down); }
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        bool locked=FarmDungeon.DungeonPlayer.MovementBlocked || (CalendarUI.IsOpen || TradingUI.AnyOpen) || (actions!=null && actions.IsBusy) || (toolActions!=null && toolActions.Busy) || (combat!=null && combat.IsAttacking) || (inventoryUI!=null && inventoryUI.IsOpen);  // Khóa di chuyển khi mở UI modal hoặc đang thực hiện hành động
        var direction=locked?Vector2.zero:Vector2.ClampMagnitude(moveInput,1); 
        if(rb!=null)rb.linearVelocity=!locked&&Time.time<knockbackUntil?knockback:direction*moveSpeed;
        bool isWalkingNow = !locked && direction.sqrMagnitude > .01f && Time.time >= knockbackUntil && Time.timeScale > 0f;
        if (isWalkingNow)
        {
            footstepTimer -= Time.deltaTime;
            if (footstepTimer <= 0f)
            {
                GameplaySFXManager.PlayFootstepAt(transform.position);
                footstepTimer = Mathf.Max(0.18f, footstepInterval);
            }
        }
        else
        {
            footstepTimer = Mathf.Min(footstepTimer, 0.08f);
        }
        if(animator==null)return;
        animator.SetBool("isWalking",direction.sqrMagnitude>.01f);  // Bật/tắt trạng thái đi bộ trên Animator
        animator.SetFloat("InputX",direction.x);animator.SetFloat("InputY",direction.y);
        if(direction.sqrMagnitude>.01f)Face(direction);  // Cập nhật hướng quay cuối cùng khi dừng
    }
    public void Face(Vector2 direction)
    {
        if(direction.sqrMagnitude<.001f)return;
        Facing=Mathf.Abs(direction.x)>Mathf.Abs(direction.y)?new Vector2(Mathf.Sign(direction.x),0):new Vector2(0,Mathf.Sign(direction.y));
        if(animator!=null){animator.SetFloat("LastInputX",Facing.x);animator.SetFloat("LastInputY",Facing.y);}
    }
    public void Move(InputAction.CallbackContext context) { moveInput=context.ReadValue<Vector2>(); }
}

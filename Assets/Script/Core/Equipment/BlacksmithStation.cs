// ============================================================================
// [CHỨC NĂNG]: BlacksmithStation — Hệ thống Công cụ & Tài nguyên
// [MODULE]:    Assets/Script/Core/Equipment/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Công cụ & Tài nguyên trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using UnityEngine.InputSystem;
using FarmDungeon;

[DefaultExecutionOrder(-250)]
[RequireComponent(typeof(NPCMerchant))]
public sealed class BlacksmithStation : MonoBehaviour
{
    public float interactRange=2;
    NPCMerchant merchant;TradingUI trading;
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    void Start(){merchant=GetComponent<NPCMerchant>();trading=TradingUI.Instance??FindFirstObjectByType<TradingUI>(FindObjectsInactive.Include);}
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    void Update()
    {
        var p=DungeonPlayer.Instance;
        if(p==null||!p.Ready||DungeonPlayer.ControlBlocked)return;
        if(Vector2.Distance(p.transform.position,transform.position)>interactRange){p.HUD.ClearHint(this);return;}
        p.HUD.Hint("[E] THỢ RÈN · Chế tạo / nâng cấp",this);
        if(Keyboard.current!=null&&Keyboard.current.eKey.wasPressedThisFrame)
        {DungeonInteraction.Consume();trading?.OpenTrading(merchant);}
    }
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    void OnDisable(){if(DungeonPlayer.Instance!=null)DungeonPlayer.Instance.HUD?.ClearHint(this);}
}

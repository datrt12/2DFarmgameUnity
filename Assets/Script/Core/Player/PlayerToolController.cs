// ============================================================================
// [CHỨC NĂNG]: PlayerToolController — Điều khiển & Trạng thái Nhân vật
// [MODULE]:    Assets/Script/Core/Player/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Điều khiển & Trạng thái Nhân vật trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Mouse input adapter for hoeing and harvesting; targeting and timing live in PlayerFarmActions.</summary>
public class PlayerToolController : MonoBehaviour
{
    private PlayerFarmActions actions;
    private FarmInteractionTarget targeting;
    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake(){actions=GetComponent<PlayerFarmActions>();targeting=GetComponent<FarmInteractionTarget>();}
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        if(actions==null||targeting==null||Mouse.current==null||!Mouse.current.leftButton.wasPressedThisFrame)return;
        var target=targeting.Current;
        if(targeting.hotbar?.GetSelectedItem()?.equipment!=null&&target.Kind!=FarmActionKind.Harvest)return;
        if(target.Visible && (target.Kind==FarmActionKind.Hoe||target.Kind==FarmActionKind.Harvest))actions.TryPerformCurrent();
    }
}

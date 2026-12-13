// ============================================================================
// [CHỨC NĂNG]: FarmPlantingController — Hệ thống Canh tác Nông nghiệp
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Canh tác Nông nghiệp trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Uses the same target, reach and animation commit path as the hoe.</summary>
public class FarmPlantingController : MonoBehaviour
{
    private PlayerFarmActions actions;
    private FarmInteractionTarget targeting;
    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake(){actions=GetComponent<PlayerFarmActions>();targeting=GetComponent<FarmInteractionTarget>();}
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        if(actions==null||targeting==null)return;
        bool lmb = Mouse.current!=null && Mouse.current.leftButton.wasPressedThisFrame;
        bool eKey = Keyboard.current!=null && Keyboard.current.eKey.wasPressedThisFrame;
        if(!lmb && !eKey)return;
        if(targeting.Current.Visible && (targeting.Current.Kind==FarmActionKind.Plant || targeting.Current.Kind==FarmActionKind.Fertilize))
        {
            if(lmb || targeting.Current.Kind==FarmActionKind.Fertilize)
                actions.TryPerformCurrent();
        }
    }
}

// ============================================================================
// [CHỨC NĂNG]: PersistentTradingCanvas — Hệ thống Công cụ & Tài nguyên
// [MODULE]:    Assets/Script/Core/Equipment/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Công cụ & Tài nguyên trong dự án FarmGame.
// ============================================================================
using UnityEngine;
[DefaultExecutionOrder(-5000)]
[DisallowMultipleComponent]
public sealed class PersistentTradingCanvas : MonoBehaviour
{
    static PersistentTradingCanvas instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()=>instance=null;
    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    void Awake(){if(instance!=null&&instance!=this){gameObject.SetActive(false);Destroy(gameObject);return;}instance=this;DontDestroyOnLoad(gameObject);}
    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    void OnDestroy(){if(instance==this)instance=null;}
}

// ============================================================================
// [CHỨC NĂNG]: UIManager — Thành phần Giao diện Dùng chung
// [MODULE]:    Assets/Script/Core/UI/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Thành phần Giao diện Dùng chung trong dự án FarmGame.
// ============================================================================
using UnityEngine;

[DefaultExecutionOrder(-5000)]
public class UIManager : MonoBehaviour
{
    private static UIManager instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => instance = null;

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }

        instance = this;

        DontDestroyOnLoad(gameObject);
    }

    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}

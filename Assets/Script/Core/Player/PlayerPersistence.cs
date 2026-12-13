// ============================================================================
// [CHỨC NĂNG]: Duy trì Nhân vật qua các Scene
// [MODULE]:    Assets/Script/Core/Player/
// [MÔ TẢ]:     Giữ đối tượng Player tồn tại xuyên suốt Vung1, Vung2 và Dungeon bằng DontDestroyOnLoad.
// ============================================================================
using UnityEngine;

[DefaultExecutionOrder(-5000)]
public class PlayerPersistence : MonoBehaviour
{
    private static PlayerPersistence instance;
    public static GameObject PersistentPlayer => instance != null ? instance.gameObject : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => instance = null;

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            gameObject.tag = "Untagged";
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

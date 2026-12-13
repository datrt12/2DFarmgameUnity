// ============================================================================
// [CHỨC NĂNG]: HUDWindowRoot — Giao diện HUD Thông tin Người chơi
// [MODULE]:    Assets/Script/Core/HUD/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Giao diện HUD Thông tin Người chơi trong dự án FarmGame.
// ============================================================================
using UnityEngine;
// Keeps full-screen modal scrims in sync without changing unrelated windows.
public sealed class HUDWindowRoot : MonoBehaviour
{
    public GameObject root;
    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    void OnEnable() { if (root != null) root.GetComponent<UnityEngine.UI.Image>().enabled = true; }
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    void OnDisable() { if (root != null) root.GetComponent<UnityEngine.UI.Image>().enabled = false; }
}


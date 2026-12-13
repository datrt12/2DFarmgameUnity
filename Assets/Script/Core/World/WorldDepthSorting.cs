// ============================================================================
// [CHỨC NĂNG]: WorldDepthSorting — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Sort characters and scenery by their feet, allowing the player to walk behind trees.</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(SortingGroup))]
public sealed class WorldDepthSorting : MonoBehaviour
{
    [SerializeField] private float feetOffset;
    private SortingGroup sortingGroup;

    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    private void OnEnable()
    {
        var sprite = GetComponent<SpriteRenderer>();
        if (sprite != null)
            sprite.sortingLayerName = "NguoiChoi";
        UpdateOrder();
    }
    // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
    private void LateUpdate() => UpdateOrder();

    private void UpdateOrder()
    {
        if (sortingGroup == null)
            sortingGroup = GetComponent<SortingGroup>();

        sortingGroup.sortingLayerName = "NguoiChoi";
        sortingGroup.sortingOrder = Mathf.Clamp(
            Mathf.RoundToInt(-(transform.position.y + feetOffset) * 100f), -32000, 32000);
    }
}

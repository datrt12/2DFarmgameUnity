// ============================================================================
// [CHỨC NĂNG]: WorldItemIndicator — Giao diện HUD Thông tin Người chơi
// [MODULE]:    Assets/Script/Core/HUD/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Giao diện HUD Thông tin Người chơi trong dự án FarmGame.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

/// <summary>Registered by Collectable, including pooled enable/disable lifecycles.</summary>
public sealed class WorldItemIndicator : MonoBehaviour
{
    internal static readonly List<WorldItemIndicator> Active = new();
    internal SpriteRenderer arrow, visual;
    internal Collectable pickup;
    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    void Awake() => pickup = GetComponent<Collectable>();
    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    void OnDisable() { Active.Remove(this); if (arrow != null) arrow.enabled = false; }
    internal void Prepare(Sprite sprite, float width)
    {
        if (arrow != null) return;
        visual = pickup != null ? pickup.VisualRenderer : null;
        arrow = new GameObject("Pickup chevron").AddComponent<SpriteRenderer>();
        arrow.transform.SetParent(transform, false); arrow.sprite = sprite;
        var parentScale = transform.lossyScale;
        float scale = width / Mathf.Max(.01f, sprite.bounds.size.x);
        arrow.transform.localScale = new Vector3(scale / Mathf.Max(.001f, Mathf.Abs(parentScale.x)), scale / Mathf.Max(.001f, Mathf.Abs(parentScale.y)), 1);
        arrow.sortingLayerName = "NguoiChoi"; arrow.sortingOrder = 30000;
        arrow.color = new Color(1, .83f, .36f); arrow.enabled = false;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Active.Clear();
}


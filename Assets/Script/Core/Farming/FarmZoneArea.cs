// ============================================================================
// [CHỨC NĂNG]: FarmZoneArea — Hệ thống Canh tác Nông nghiệp
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Canh tác Nông nghiệp trong dự án FarmGame.
// ============================================================================
using UnityEngine;

public enum FarmZoneType
{
    Outdoor = 0,
    Greenhouse = 1
}

/// <summary>
/// Authoritative world-space farming zone marker (Outdoor vs Greenhouse).
/// Avoids fragile GameObject name checks and works across Edit Mode, Play Mode, and Save/Load.
/// </summary>
[DisallowMultipleComponent]
public sealed class FarmZoneArea : MonoBehaviour
{
    [SerializeField] private FarmZoneType zoneType = FarmZoneType.Greenhouse;
    [SerializeField] private Collider2D areaCollider;
    [SerializeField] private Bounds fallbackBounds = new Bounds(Vector3.zero, new Vector3(24f, 20f, 4f));

    public FarmZoneType ZoneType => zoneType;
    public Collider2D AreaCollider => areaCollider;

    private void Reset()
    {
        areaCollider = GetComponent<Collider2D>();
    }

    public void Configure(FarmZoneType type, Collider2D collider, Bounds bounds)
    {
        zoneType = type;
        areaCollider = collider;
        fallbackBounds = bounds;
    }

    public bool ContainsWorldPoint(Vector3 worldPoint)
    {
        if (areaCollider != null)
        {
            if (areaCollider.OverlapPoint(worldPoint))
                return true;
            var b = areaCollider.bounds;
            if (b.size.sqrMagnitude > 0.001f)
            {
                return worldPoint.x >= b.min.x && worldPoint.x <= b.max.x &&
                       worldPoint.y >= b.min.y && worldPoint.y <= b.max.y;
            }
        }

        Vector3 center = transform.position + fallbackBounds.center;
        Vector3 ext = fallbackBounds.extents;
        return worldPoint.x >= center.x - ext.x && worldPoint.x <= center.x + ext.x &&
               worldPoint.y >= center.y - ext.y && worldPoint.y <= center.y + ext.y;
    }
}

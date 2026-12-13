// ============================================================================
// [CHỨC NĂNG]: WaterSourceDetector — Hệ thống Canh tác Nông nghiệp
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Canh tác Nông nghiệp trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using UnityEngine.Tilemaps;
/// <summary>Authored natural-water map and TileBase allowlist; decoration is never scanned.</summary>
public sealed class WaterSourceDetector : MonoBehaviour
{
    public Tilemap waterMap;
    public TileBase[] validWaterTiles;
    [Tooltip("Only these authored river boundary colliders may be reached through to fill the can.")]
    public Collider2D[] bankColliders;
    readonly System.Collections.Generic.List<RaycastHit2D> hits=new(16);
    public bool Contains(Vector3 world)
    {
        if(waterMap==null||validWaterTiles==null)return false;
        var tile=waterMap.GetTile(waterMap.WorldToCell(world));
        return tile!=null&&System.Array.IndexOf(validWaterTiles,tile)>=0;
    }
    public bool CanRefill(Vector3 player,Vector3 target,float reach)
    {
        if(!Contains(target)||Vector2.Distance(player,target)>reach)return false;
        Physics2D.Linecast(player,target,ContactFilter2D.noFilter,hits);
        foreach(var hit in hits)
        {
            if(hit.collider==null||hit.collider.isTrigger||hit.collider.GetComponentInParent<PlayerMovement>()!=null)continue;
            if(bankColliders==null||System.Array.IndexOf(bankColliders,hit.collider)<0)return false;
        }
        return true;
    }
}

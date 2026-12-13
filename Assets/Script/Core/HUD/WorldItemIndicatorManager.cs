// ============================================================================
// [CHỨC NĂNG]: WorldItemIndicatorManager — Giao diện HUD Thông tin Người chơi
// [MODULE]:    Assets/Script/Core/HUD/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Giao diện HUD Thông tin Người chơi trong dự án FarmGame.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

public sealed class WorldItemIndicatorManager : MonoBehaviour
{
    public Sprite arrowSprite;
    [Min(1)] public float range = 12;
    [Min(1)] public int maximumVisible = 48;
    [Min(.1f)] public float arrowWidth = .34f;
    [Min(.05f)] public float itemGap = .16f;
    readonly List<Vector3> occupied = new();
    readonly List<WorldItemIndicator> nearby = new();
    Vector3 playerPosition;
    float next;
    int CompareDistance(WorldItemIndicator a, WorldItemIndicator b) =>
        (a.transform.position-playerPosition).sqrMagnitude.CompareTo((b.transform.position-playerPosition).sqrMagnitude);
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    void Update()
    {
        if (Time.unscaledTime < next || arrowSprite == null) return;
        next = Time.unscaledTime + .05f;
        var player = FarmDungeon.DungeonPlayer.Instance;
        occupied.Clear(); nearby.Clear();
        if(player != null) playerPosition=player.transform.position;
        foreach (var item in WorldItemIndicator.Active)
        {
            if (item == null) continue;
            if(item.arrow != null) item.arrow.enabled=false;
            if(player != null && item.pickup != null && item.pickup.Item != null &&
                (playerPosition-item.transform.position).sqrMagnitude <= range*range) nearby.Add(item);
        }
        nearby.Sort(CompareDistance);
        float bob = Mathf.Round(Mathf.Sin(Time.unscaledTime*3)*2)/32f;
        for(int i=0;i<Mathf.Min(maximumVisible,nearby.Count);i++)
        {
            var item=nearby[i];item.Prepare(arrowSprite,arrowWidth);
            if(item.visual==null) item.visual=item.pickup.VisualRenderer;
            if(item.visual==null || !item.visual.enabled) continue;
            var bounds=item.visual.bounds;
            var point=new Vector3(bounds.center.x,bounds.max.y+itemGap+item.arrow.bounds.extents.y+bob,item.transform.position.z);
            // Lift close markers into lanes instead of silently hiding a neighbouring item's arrow.
            for(int lane=0;lane<nearby.Count;lane++)
            {
                bool collision=false;
                foreach(var neighbour in nearby)
                {
                    var renderer=neighbour.pickup.VisualRenderer;
                    if(renderer==null || !renderer.enabled)continue;
                    var otherBounds=renderer.bounds;
                    float halfHeight=item.arrow.bounds.extents.y;
                    if(point.x+arrowWidth*.5f>otherBounds.min.x && point.x-arrowWidth*.5f<otherBounds.max.x &&
                        point.y+halfHeight>otherBounds.min.y && point.y-halfHeight<otherBounds.max.y+.04f)
                    { point.y=otherBounds.max.y+itemGap+halfHeight+.0625f;collision=true;break; }
                }
                if(collision)continue;
                foreach(var other in occupied)
                    if(Mathf.Abs(other.x-point.x)<arrowWidth+.04f && Mathf.Abs(other.y-point.y)<.18f){collision=true;break;}
                if(!collision)break;
                point.y+=.2f;
            }
            item.arrow.transform.position=point;item.arrow.enabled=true;occupied.Add(point);
        }
    }
}

// ============================================================================
// [CHỨC NĂNG]: PixelArtGeometry — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using UnityEngine;

/// <summary>Preserves source pixel aspect, anchors feet and leaves physics geometry unchanged.</summary>
public static class PixelArtGeometry
{
    public const float PixelsPerUnit=16;
    public static float Snap(float value)=>Mathf.Round(value*PixelsPerUnit)/PixelsPerUnit;
    public static Vector2 Snap(Vector2 value)=>new(Snap(value.x),Snap(value.y));
    public static void Fit(SpriteRenderer renderer,Vector2 region,Vector3 feet)
    {
        if(renderer==null||renderer.sprite==null)return;
        var sprite=renderer.sprite;
        float scale=Mathf.Min(region.x/sprite.bounds.size.x,region.y/sprite.bounds.size.y);
        scale=Mathf.Max(1f/16,Mathf.Floor(scale*16+.0001f)/16);
        var boxes=renderer.GetComponents<BoxCollider2D>();
        var centers=new Vector3[boxes.Length];var sizes=new Vector2[boxes.Length];
        for(int i=0;i<boxes.Length;i++){centers[i]=renderer.transform.TransformPoint(boxes[i].offset);sizes[i]=Vector2.Scale(boxes[i].size,renderer.transform.lossyScale);}
        renderer.transform.localScale=Vector3.one*scale;
        renderer.transform.position=new Vector3(Snap(feet.x),Snap(feet.y+sprite.bounds.size.y*scale/2),feet.z);
        for(int i=0;i<boxes.Length;i++)
        {
            boxes[i].offset=renderer.transform.InverseTransformPoint(centers[i]);
            var lossy=renderer.transform.lossyScale;boxes[i].size=new Vector2(sizes[i].x/Mathf.Abs(lossy.x),sizes[i].y/Mathf.Abs(lossy.y));
        }
    }
}

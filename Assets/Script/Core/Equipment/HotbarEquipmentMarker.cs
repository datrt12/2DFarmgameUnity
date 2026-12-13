// ============================================================================
// [CHỨC NĂNG]: HotbarEquipmentMarker — Hệ thống Công cụ & Tài nguyên
// [MODULE]:    Assets/Script/Core/Equipment/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Công cụ & Tài nguyên trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using UnityEngine.UI;

/// <summary>Selection marker is separate from the world pickup marker and preserves the existing frame.</summary>
public sealed class HotbarEquipmentMarker : MonoBehaviour
{
    public Sprite chevron;
    FarmInventoryPresentation bag;RectTransform marker;Canvas canvas;
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    void Start()
    {
        bag=GetComponent<FarmInventoryPresentation>();canvas=GetComponent<Canvas>();
        var go=new GameObject("Equipped slot chevron",typeof(RectTransform),typeof(Image));go.transform.SetParent(transform,false);
        marker=(RectTransform)go.transform;marker.sizeDelta=new Vector2(28,18);
        var image=go.GetComponent<Image>();image.sprite=chevron;image.color=new Color(1,.83f,.3f);image.raycastTarget=false;
        var outline=go.AddComponent<Outline>();outline.effectColor=new Color(.18f,.10f,.07f);outline.effectDistance=Vector2.one;
    }
    // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
    void LateUpdate()
    {
        if(bag==null||marker==null)return;int selected=bag.hotbar.GetSelectedIndex();if(selected>=bag.quickSlots.Length)return;
        var slot=(RectTransform)bag.quickSlots[selected].transform;
        var target=slot.TransformPoint(new Vector3(slot.rect.center.x,slot.rect.yMax+10+Mathf.Round(Mathf.Sin(Time.unscaledTime*4)*2),0));
        marker.position=Vector3.Lerp(marker.position,target,1-Mathf.Exp(-Time.unscaledDeltaTime*25));
    }
}

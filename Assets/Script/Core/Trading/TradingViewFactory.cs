// ============================================================================
// [CHỨC NĂNG]: TradingViewFactory — Dịch vụ Trao đổi Thương nhân
// [MODULE]:    Assets/Script/Core/Trading/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Dịch vụ Trao đổi Thương nhân trong dự án FarmGame.
// ============================================================================
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class TradingViewFactory
{
    public static RectTransform Rect(string name,Transform parent,float x=0,float y=0,float w=0,float h=0)
    {
        var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
    }
    public static TMP_Text Label(Transform parent,string text,TMP_FontAsset font,int size,float x,float y,float w,float h)
    {var r=Rect(text,parent,x,y,w,h);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.fontSize=size;t.text=text;t.color=new Color(1,.94f,.82f);t.raycastTarget=false;t.alignment=TextAlignmentOptions.Center;GameText.Apply(t);return t;}
    public static Button Button(Transform parent,string text,TMP_FontAsset font,Vector2 size)
    {var r=Rect(text,parent,0,0,size.x,size.y);r.gameObject.AddComponent<LayoutElement>().preferredHeight=size.y;var image=r.gameObject.AddComponent<Image>();image.color=new Color(.35f,.27f,.17f);var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;Label(r,text,font,18,4,2,size.x-8,size.y-4);return b;}
    public static TradingSlotUI Slot(Transform parent,TradingUI owner,TMP_FontAsset font,Sprite frame)
    {
        var r=Rect("Trade slot",parent,0,0,72,72);var bg=r.gameObject.AddComponent<Image>();bg.sprite=frame;bg.type=Image.Type.Sliced;bg.color=new Color(.65f,.59f,.43f);
        var ui=r.gameObject.AddComponent<TradingSlotUI>();ui.Configure(owner);
        var icon=Rect("Icon",r,12,8,48,48).gameObject.AddComponent<Image>();icon.preserveAspect=true;icon.raycastTarget=false;ui.itemIcon=icon;
        ui.quantityText=Label(r,"",font,16,0,49,68,22);return ui;
    }
}

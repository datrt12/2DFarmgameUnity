// ============================================================================
// [CHỨC NĂNG]: TradingSlotUI — Dịch vụ Trao đổi Thương nhân
// [MODULE]:    Assets/Script/Core/Trading/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Dịch vụ Trao đổi Thương nhân trong dự án FarmGame.
// ============================================================================
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>Drag only carries an item reference; inventory is never removed/reserved by pointer operations.</summary>
public class TradingSlotUI : MonoBehaviour,IPointerClickHandler,IPointerEnterHandler,IPointerExitHandler,IBeginDragHandler,IDragHandler,IEndDragHandler,IDropHandler
{
    public Image itemIcon;
    public TMP_Text quantityText;
    private TradingUI owner;
    private int index=-1;
    private ItemData item;
    private long quantity;
    private bool input;
    private static ItemData dragged;
    private static GameObject ghost;
    public static void CancelDrag(){dragged=null;if(ghost!=null)Destroy(ghost);ghost=null;}
    public void Setup(TradingUI owner,int index,ItemStack stack)
    {this.owner=owner;this.index=index;input=false;Set(stack?.item,stack?.quantity??0);}
    public void Configure(TradingUI owner){this.owner=owner;}
    public void SetVirtual(ItemData item,long quantity,bool input){this.input=input;index=-1;Set(item,quantity);}
    private void Set(ItemData item,long quantity)
    {this.item=item;this.quantity=quantity;itemIcon.sprite=item==null?null:item.icon;itemIcon.enabled=itemIcon.sprite!=null;quantityText.text=item==null?"":quantity.ToString();}
    public void OnPointerClick(PointerEventData e)
    {if(e.button==PointerEventData.InputButton.Right && input){owner.ClearVirtual(item);return;}if(index>=0)owner.SelectItem(index);else if(input)owner.VirtualDrop(item,item);}
    public void OnPointerEnter(PointerEventData e)=>owner.ShowTooltip(item,quantity);
    public void OnPointerExit(PointerEventData e)=>owner.ShowTooltip(null,0);
    public void OnBeginDrag(PointerEventData e)
    {
        if(item==null || !owner.IsOpen())return;
        CancelDrag();dragged=item;
        if(input)owner.ClearVirtual(item);
        ghost=new GameObject("Virtual drag",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
        ghost.transform.SetParent(owner.tradingWindow.transform,false);
        var image=ghost.GetComponent<Image>();image.sprite=item.icon;image.raycastTarget=false;image.preserveAspect=true;image.rectTransform.sizeDelta=new Vector2(48,48);
        ghost.transform.position=e.position;
    }
    public void OnDrag(PointerEventData e){if(ghost!=null)ghost.transform.position=e.position;}
    public void OnEndDrag(PointerEventData e){CancelDrag();}
    public void OnDrop(PointerEventData e){if(input && dragged!=null)owner.VirtualDrop(dragged,item);}
}

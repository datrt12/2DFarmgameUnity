// ============================================================================
// [CHỨC NĂNG]: HUDSlotTooltip — Giao diện HUD Thông tin Người chơi
// [MODULE]:    Assets/Script/Core/HUD/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Giao diện HUD Thông tin Người chơi trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
public sealed class HUDSlotTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    Color previous;
    bool hovered;
    public void OnPointerEnter(PointerEventData e)
    {
        var slot=GetComponent<InventorySlotUI>();var stack=slot.Stack;
        var image=GetComponent<Image>();if(image!=null){previous=image.color;image.color=new Color(1,.92f,.73f);hovered=true;}
        if(!FarmGame.MenuSystem.SettingsManager.TooltipsEnabled)return;
        string tip;
        if (stack?.item == null)
            tip = "Ô " + (slot.SlotIndex + 1) + " · Trống";
        else if (stack.item.equipment != null)
            tip = stack.item.equipment.Tooltip;
        else if (stack.item.IsEdible)
            tip = stack.item.itemName + "\n" + stack.item.GetEdibleSummary() + (string.IsNullOrWhiteSpace(stack.item.description) ? "" : "\n" + stack.item.description);
        else
            tip = stack.item.itemName + "\n" + stack.item.description;
        PlayerHUDController.Instance?.ShowTooltip(tip);
    }
    public void OnPointerExit(PointerEventData e){RestoreColor();PlayerHUDController.Instance?.ShowTooltip(null);}
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    void OnDisable(){RestoreColor();PlayerHUDController.Instance?.ShowTooltip(null);}
    void RestoreColor(){if(!hovered)return;hovered=false;var image=GetComponent<Image>();if(image!=null)image.color=previous;}
}


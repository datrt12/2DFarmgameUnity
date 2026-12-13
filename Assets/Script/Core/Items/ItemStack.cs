// ============================================================================
// [CHỨC NĂNG]: ItemStack — Dữ liệu & Vật phẩm Thế giới
// [MODULE]:    Assets/Script/Core/Items/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Dữ liệu & Vật phẩm Thế giới trong dự án FarmGame.
// ============================================================================
using System;

[Serializable]
public class ItemStack
{
    public ItemData item;
    public int quantity;

    public ItemStack(ItemData item, int quantity)
    {
        this.item = item;
        this.quantity = quantity;
    }
}

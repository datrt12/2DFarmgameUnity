// ============================================================================
// [CHỨC NĂNG]: TradeOffer — Dịch vụ Trao đổi Thương nhân
// [MODULE]:    Assets/Script/Core/Trading/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Dịch vụ Trao đổi Thương nhân trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public class TradeIngredient
{
    public ItemData item;
    [Min(1)] public int quantity = 1;
    public TradeIngredient(ItemData item, int quantity) { this.item=item; this.quantity=quantity; }
}
[CreateAssetMenu(menuName="FarmGame/Trade Offer")]
public class TradeOffer : ScriptableObject
{
    [Min(0)] public int minimumDungeonFloor;
    public string id;
    public string displayName;
    [TextArea] public string description;
    public bool active = true;
    public List<TradeIngredient> inputs = new List<TradeIngredient>();
    public List<TradeIngredient> outputs = new List<TradeIngredient>();
    [Min(0)] public int moneyCost, moneyReward;
    [Tooltip("0 = unlimited")] [Min(0)] public int useLimit;
    private void OnValidate() { if(string.IsNullOrWhiteSpace(id)) id=Guid.NewGuid().ToString("N"); }
}

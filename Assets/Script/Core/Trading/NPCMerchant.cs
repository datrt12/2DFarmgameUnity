// ============================================================================
// [CHỨC NĂNG]: NPCMerchant — Dịch vụ Trao đổi Thương nhân
// [MODULE]:    Assets/Script/Core/Trading/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Dịch vụ Trao đổi Thương nhân trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

public class NPCMerchant : MonoBehaviour
{
    public string merchantId;
    public string merchantName = "Thương nhân";
    public List<TradeOffer> offers = new List<TradeOffer>();
    public bool CanTrade => offers != null && offers.Exists(o=>o!=null && o.active);
    private void OnValidate() { if(string.IsNullOrWhiteSpace(merchantId)) merchantId=Guid.NewGuid().ToString("N"); }
}


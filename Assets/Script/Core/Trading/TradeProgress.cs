// ============================================================================
// [CHỨC NĂNG]: TradeProgress — Dịch vụ Trao đổi Thương nhân
// [MODULE]:    Assets/Script/Core/Trading/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Dịch vụ Trao đổi Thương nhân trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
/// <summary>Save integration DTOs contain IDs only. Owner is the existing persistent player.</summary>
[Serializable] public class TradeUsageRecord { public string merchantId, offerId; public int count; }
public class TradeProgress : MonoBehaviour
{
    [SerializeField] private List<TradeUsageRecord> records = new List<TradeUsageRecord>();
    public int Used(string merchant,string offer) => records.Find(r=>r.merchantId==merchant && r.offerId==offer)?.count ?? 0;
    internal void Record(string merchant,string offer,int count)
    {
        var r=records.Find(x=>x.merchantId==merchant && x.offerId==offer);
        if(r==null) { r=new TradeUsageRecord {merchantId=merchant,offerId=offer};records.Add(r); }
        r.count=count;
    }
    public List<TradeUsageRecord> Capture() => records.ConvertAll(r=>new TradeUsageRecord{merchantId=r.merchantId,offerId=r.offerId,count=r.count});
    public void Restore(List<TradeUsageRecord> saved)
    {
        var next=new List<TradeUsageRecord>();
        if(saved!=null) foreach(var r in saved)
        {
            if(r==null || string.IsNullOrWhiteSpace(r.merchantId) || string.IsNullOrWhiteSpace(r.offerId) || r.count<0 || next.Exists(x=>x.merchantId==r.merchantId && x.offerId==r.offerId)) throw new ArgumentException("Invalid trade progress");
            next.Add(new TradeUsageRecord{merchantId=r.merchantId,offerId=r.offerId,count=r.count});
        }
        records=next;
    }
}

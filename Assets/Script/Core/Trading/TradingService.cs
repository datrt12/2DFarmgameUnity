// ============================================================================
// [CHỨC NĂNG]: TradingService — Dịch vụ Trao đổi Thương nhân
// [MODULE]:    Assets/Script/Core/Trading/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Dịch vụ Trao đổi Thương nhân trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmGame.Audio;
using UnityEngine;

/// <summary>Plan on a detached snapshot, then publish inventory, money and usage together before callbacks.</summary>
public static class TradingService
{
    private static bool committing;
    public static bool Check(Inventory inventory, PlayerCurrency wallet, NPCMerchant merchant, TradeOffer offer, int count, TradeProgress progress, out string error)
        => Plan(inventory,wallet,merchant,offer,count,progress,out _,out _,out error);
    private static bool Plan(Inventory inv,PlayerCurrency wallet,NPCMerchant merchant,TradeOffer offer,int count,TradeProgress progress,out List<ItemStack> slots,out int balance,out string error)
    {
        slots=null;balance=0;error="";
        if(inv==null || wallet==null || merchant==null || progress==null || offer==null || !merchant.isActiveAndEnabled || merchant.offers==null || !merchant.offers.Contains(offer)) {error="Công thức không tồn tại.";return false;}
        if(committing) {error="Đang xử lý giao dịch.";return false;}
        if(!offer.active || count<=0 || string.IsNullOrWhiteSpace(merchant.merchantId) || string.IsNullOrWhiteSpace(offer.id) || merchant.offers.FindAll(o=>o!=null && o.id==offer.id).Count!=1) {error="Công thức hoặc số lần không hợp lệ.";return false;}
        if(offer.minimumDungeonFloor>0 && (FarmDungeon.DungeonPlayer.Instance?.Data?.deepest??0)<offer.minimumDungeonFloor){error="Cần khám phá tầng "+offer.minimumDungeonFloor;return false;}
        long used=(long)progress.Used(merchant.merchantId,offer.id)+count;
        if(offer.useLimit<0 || used>int.MaxValue || (offer.useLimit>0 && used>offer.useLimit)) {error="Đã đạt giới hạn giao dịch.";return false;}
        if(offer.moneyCost<0 || offer.moneyReward<0 || offer.inputs==null || offer.outputs==null || (offer.inputs.Count==0 && offer.moneyCost==0) || (offer.outputs.Count==0 && offer.moneyReward==0)) {error="Dữ liệu công thức không hợp lệ.";return false;}
        long cost=(long)offer.moneyCost*count, reward=(long)offer.moneyReward*count;
        long money=(long)wallet.Money-cost+reward;
        if(wallet.Money<cost) {error="Không đủ tiền.";return false;}
        if(money<0 || money>int.MaxValue) {error="Tiền vượt giới hạn.";return false;}
        var inputs=new Dictionary<ItemData,long>();var outputs=new Dictionary<ItemData,long>();
        if(!Aggregate(offer.inputs,count,inputs) || !Aggregate(offer.outputs,count,outputs)) {error="Nguyên liệu hoặc số lượng không hợp lệ.";return false;}
        slots=inv.CaptureTradeSnapshot();
        foreach(var s in slots) if(s!=null && (s.item==null || s.quantity<=0 || s.quantity>Math.Max(1,s.item.maxStack))) {error="Inventory có dữ liệu không hợp lệ.";return false;}
        foreach(var pair in inputs)
        {
            long remaining=pair.Value;
            for(int i=0;i<slots.Count && remaining>0;i++) if(slots[i]!=null && slots[i].item==pair.Key)
            {int take=(int)Math.Min(remaining,slots[i].quantity);slots[i].quantity-=take;remaining-=take;if(slots[i].quantity==0)slots[i]=null;}
            if(remaining>0) {error="Không đủ " + pair.Key.itemName + ".";return false;}
        }
        foreach(var pair in outputs)
        {
            long remaining=pair.Value;int max=Math.Max(1,pair.Key.maxStack);
            for(int i=0;i<slots.Count && remaining>0;i++) if(slots[i]!=null && slots[i].item==pair.Key)
            {int add=(int)Math.Min(remaining,max-slots[i].quantity);slots[i].quantity+=add;remaining-=add;}
            for(int i=0;i<slots.Count && remaining>0;i++) if(slots[i]==null)
            {int add=(int)Math.Min(remaining,max);slots[i]=new ItemStack(pair.Key,add);remaining-=add;}
            if(remaining>0) {error="Inventory không đủ chỗ.";return false;}
        }
        balance=(int)money;return true;
    }
    private static bool Aggregate(List<TradeIngredient> list,int count,Dictionary<ItemData,long> totals)
    {
        foreach(var entry in list)
        {if(entry==null || entry.item==null || entry.quantity<=0)return false;totals.TryGetValue(entry.item,out long n);n+=(long)entry.quantity*count;if(n>int.MaxValue)return false;totals[entry.item]=n;}
        return true;
    }
    public static bool Execute(Inventory inv,PlayerCurrency wallet,NPCMerchant merchant,TradeOffer offer,int count,TradeProgress progress,out string error)
    {
        if(!Plan(inv,wallet,merchant,offer,count,progress,out var slots,out int balance,out error))return false;
        var before=inv.CaptureTradeSnapshot();int oldMoney=wallet.Money,oldUsed=progress.Used(merchant.merchantId,offer.id);
        committing=true;
        try
        {
            try {inv.ApplyTradeSnapshot(slots);wallet.ApplyTradeBalance(balance);progress.Record(merchant.merchantId,offer.id,oldUsed+count);}
            catch(Exception ex) {inv.ApplyTradeSnapshot(before);wallet.ApplyTradeBalance(oldMoney);progress.Record(merchant.merchantId,offer.id,oldUsed);error="Không thể hoàn tất giao dịch.";Debug.LogException(ex);return false;}
            inv.PublishTradeChange();wallet.PublishTradeChange();
            if(offer.moneyReward>0)FarmGame.Skills.SkillManager.Instance?.RecordFarmEarnings((long)offer.moneyReward*count);
            if(merchant!=null && (merchant.GetComponent<BlacksmithStation>()!=null || (!string.IsNullOrEmpty(merchant.merchantId) && merchant.merchantId.IndexOf("blacksmith",StringComparison.OrdinalIgnoreCase)>=0)))
                GameplaySFXManager.PlayBlacksmithAnvil();
            else if(offer.moneyReward>0) GameplaySFXManager.PlayCoinSell();
            else if(offer.moneyCost>0) GameplaySFXManager.PlayCoinBuy();
            else GameplaySFXManager.PlayCraft();
            return true;
        }
        finally {committing=false;}
    }
    // Capacity after consuming materials is not monotonic: use an exact bounded search for UI quantities.
    public static int Maximum(Inventory inv,PlayerCurrency wallet,NPCMerchant merchant,TradeOffer offer,TradeProgress progress,int ceiling=999)
    {for(int n=ceiling;n>0;n--)if(Check(inv,wallet,merchant,offer,n,progress,out _))return n;return 0;}
}

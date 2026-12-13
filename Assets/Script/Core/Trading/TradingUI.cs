// ============================================================================
// [CHỨC NĂNG]: TradingUI — Dịch vụ Trao đổi Thương nhân
// [MODULE]:    Assets/Script/Core/Trading/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Dịch vụ Trao đổi Thương nhân trong dự án FarmGame.
// ============================================================================
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class TradingUI : MonoBehaviour
{
    public static TradingUI Instance {get;private set;}
    public GameObject tradingWindow;
    public TMP_Text moneyText, merchantText, recipeText, countText, statusText, tooltipText;
    public TradingSlotUI[] itemSlots;
    public Transform offerContent, inputContent, outputContent;
    public Button confirmButton, minusButton, plusButton, closeButton;
    public TMP_FontAsset font;
    public Sprite slotSprite;
    public static bool AnyOpen { get; private set; }
    public NPCMerchant Merchant {get;private set;}
    public NPCInteraction Interaction {get;private set;}
    public TradeOffer Selected {get;private set;}
    public int Count {get;private set;}=1;
    public Inventory Inventory {get;private set;}
    private PlayerCurrency wallet;
    private TradeProgress progress;
    private readonly List<Button> offerButtons=new List<Button>();
    private bool refreshing;
    private readonly HashSet<ItemData> clearedInputs=new HashSet<ItemData>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState(){AnyOpen=false;Instance=null;}
    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake()
    {
        if(Instance!=null&&Instance!=this){enabled=false;return;}Instance=this;
        // Older scenes left a full-screen white Image on the controller object after
        // the actual trading window moved to its own canvas. It must not veil gameplay
        // or intercept clicks while the real window is closed.
        var legacyBackdrop = GetComponent<Image>();
        if (legacyBackdrop != null && tradingWindow != gameObject)
        {
            legacyBackdrop.enabled = false;
            legacyBackdrop.raycastTarget = false;
        }
        if(tradingWindow!=null)tradingWindow.SetActive(false);
        confirmButton?.onClick.AddListener(Confirm);
        minusButton?.onClick.AddListener(()=>ChangeCount(-1));
        plusButton?.onClick.AddListener(()=>ChangeCount(1));
        closeButton?.onClick.AddListener(CloseTrading);
        SceneManager.activeSceneChanged+=SceneChanged;
    }
    private void SceneChanged(Scene a,Scene b)=>CloseTrading();
    public void OpenTrading() { if(Merchant!=null)OpenTrading(Merchant,Interaction); }
    public void OpenTrading(NPCMerchant merchant,NPCInteraction npc=null)
    {
        if(GameTestMenu.BlocksInput || PlayerHUDController.ModalOpen || FarmDungeon.DungeonPlayer.DungeonModalOpen || AnyOpen || CalendarUI.IsOpen || merchant==null || !merchant.CanTrade || tradingWindow==null)return;
        var player=GameObject.FindGameObjectWithTag("Player");if(player==null)return;
        Inventory=player.GetComponent<Inventory>();wallet=player.GetComponent<PlayerCurrency>();
        if(Inventory==null || wallet==null)return;
        progress=player.GetComponent<TradeProgress>() ?? player.AddComponent<TradeProgress>();
        FindFirstObjectByType<InventoryUI>()?.SetOpen(false);
        player.GetComponent<PlayerFarmActions>()?.CancelAction();player.GetComponent<ToolActionController>()?.Cancel();
        Merchant=merchant;Interaction=npc;npc?.BeginTrading();merchant.GetComponent<NPCController>()?.SetTalking(true);
        AnyOpen=true;tradingWindow.SetActive(true);Count=1;Selected=null;
        merchantText.text=merchant.merchantName;
        Inventory.OnInventoryChanged+=Refresh;wallet.OnMoneyChanged+=MoneyChanged;
        ClearChildren(offerContent);offerButtons.Clear();
        foreach(var offer in merchant.offers)
        {
            if(offer==null)continue;
            bool equipment=offer.outputs.Exists(i=>i?.item?.equipment!=null);
            var button=TradingViewFactory.Button(offerContent,offer.displayName,font,new Vector2(390,equipment?86:70));
            if(equipment){var label=button.GetComponentInChildren<TMP_Text>();label.fontSize=16;label.textWrappingMode=TextWrappingModes.Normal;}
            var chosen=offer;button.onClick.AddListener(()=>SelectOffer(chosen));offerButtons.Add(button);
        }
        if(merchant.offers.Count>0)Selected=merchant.offers.Find(o=>o!=null);
        Refresh();
    }
    private void MoneyChanged(int _) => Refresh();
    public void SelectOffer(TradeOffer offer) {if(!IsOpen() || !Merchant.offers.Contains(offer))return;Selected=offer;Count=1;clearedInputs.Clear();Refresh();}
    public void SelectItem(int index)
    {
        if(!IsOpen() || index<0 || index>=Inventory.GetItems().Count)return;
        var stack=Inventory.GetItems()[index];if(stack==null)return;
        var match=Merchant.offers.Find(o=>o!=null && o.inputs.Exists(i=>i!=null && i.item==stack.item));
        if(match!=null)SelectOffer(match);
    }
    private void ChangeCount(int delta)
    {Count=Mathf.Clamp(Count+delta,1,999);Refresh();}
    public void Confirm()
    {
        if(!IsOpen())return;
        if(clearedInputs.Count>0){statusText.text="Hãy đặt lại nguyên liệu ảo đã hủy.";return;}
        bool result=TradingService.Execute(Inventory,wallet,Merchant,Selected,Count,progress,out string error);
        Refresh();statusText.text=result?"Giao dịch thành công!":error;
    }
    public void Refresh()
    {
        if(refreshing || !IsOpen())return;refreshing=true;
        try
        {
            moneyText.text="Tiền: "+wallet.Money.ToString("N0")+" xu";
            for(int i=0;i<itemSlots.Length;i++)itemSlots[i].Setup(this,i,i<Inventory.GetItems().Count?Inventory.GetItems()[i]:null);
            int index=0;
            foreach(var offer in Merchant.offers)
            {
                if(offer==null)continue;
                var b=offerButtons[index++];
                bool available=TradingService.Check(Inventory,wallet,Merchant,offer,1,progress,out _);
                b.GetComponent<Image>().color=offer==Selected?new Color(.58f,.46f,.20f):available?new Color(.30f,.34f,.22f):new Color(.28f,.24f,.22f);
                b.GetComponentInChildren<TMP_Text>().text=offer.displayName+"\n"+Summary(offer.inputs,offer.moneyCost,1)+" → "+Summary(offer.outputs,offer.moneyReward,1);
            }
            ClearChildren(inputContent);ClearChildren(outputContent);
            if(Selected==null){confirmButton.interactable=false;return;}
            BuildIngredients(inputContent,Selected.inputs,true);BuildIngredients(outputContent,Selected.outputs,false);
            recipeText.text=Selected.displayName+"\n"+Summary(Selected.inputs,Selected.moneyCost,Count)+"\n↓\n"+Summary(Selected.outputs,Selected.moneyReward,Count)+"\n"+"Có: "+OwnedIngredients(Selected.inputs)+"\n"+Selected.description;
            if(Selected.outputs.Exists(i=>i?.item?.equipment!=null))
                recipeText.text=Selected.displayName+"\n"+Selected.description+"\nChi phí: "+Selected.moneyCost.ToString("N0")+" xu";
            countText.text="Số lần: "+Count;
            bool valid=TradingService.Check(Inventory,wallet,Merchant,Selected,Count,progress,out string error);
            if(clearedInputs.Count>0){valid=false;error="Hãy đặt lại nguyên liệu ảo đã hủy.";}
            statusText.text=valid?"Sẵn sàng trao đổi":error;confirmButton.interactable=valid;
            minusButton.interactable=Count>1;
            plusButton.interactable=Count<999 && TradingService.Check(Inventory,wallet,Merchant,Selected,Count+1,progress,out _);
        }
        finally {refreshing=false;}
    }
    private void BuildIngredients(Transform parent,List<TradeIngredient> entries,bool input)
    {
        foreach(var entry in entries)
        {
            if(entry==null || entry.item==null)continue;
            var slot=TradingViewFactory.Slot(parent,this,font,slotSprite);
            slot.SetVirtual(entry.item,(long)entry.quantity*Count,input);
        }
    }
    private string OwnedIngredients(List<TradeIngredient> entries)
    {
        var text=new StringBuilder();
        foreach(var entry in entries)
        {
            if(entry==null || entry.item==null)continue;
            long owned=0;foreach(var stack in Inventory.GetItems())if(stack!=null && stack.item==entry.item)owned+=stack.quantity;
            if(text.Length>0)text.Append(" • ");text.Append(entry.item.itemName).Append(" ×").Append(owned);
        }
        return text.Length==0?wallet.Money+" xu":text.ToString();
    }
    public static string Summary(List<TradeIngredient> items,int money,int times)
    {
        var s=new StringBuilder();foreach(var i in items)if(i!=null && i.item!=null){if(s.Length>0)s.Append(" + ");s.Append(i.item.itemName).Append(" ×").Append((long)i.quantity*times);}
        if(money>0){if(s.Length>0)s.Append(" + ");s.Append((long)money*times).Append(" xu");}return s.ToString();
    }
    public void ShowTooltip(ItemData item,long quantity)
    {
        if(tooltipText==null)return;
        long owned=0;if(Inventory!=null)foreach(var s in Inventory.GetItems())if(s!=null && s.item==item)owned+=s.quantity;
        tooltipText.text=item==null?"":(item.equipment!=null?item.equipment.Tooltip:item.itemName+"\n"+item.description)+"\n×"+quantity+" • Có: "+owned;
    }
    public void ClearVirtual(ItemData item)
    {
        if(item==null)return;
        clearedInputs.Add(item);confirmButton.interactable=false;
        statusText.text="Đã hủy chọn nguyên liệu ảo. Kéo lại để xác nhận; Inventory không đổi.";
    }
    public void VirtualDrop(ItemData item,ItemData required)
    {
        if(item!=required){statusText.text="Vật phẩm không đúng công thức.";return;}
        clearedInputs.Remove(item);
        Refresh();
        if(confirmButton.interactable)statusText.text="Đã chọn nguyên liệu ảo. Nhấn TRAO ĐỔI để xác nhận.";
    }
    public bool IsOpen()=>AnyOpen && tradingWindow!=null && tradingWindow.activeSelf && Merchant!=null;
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        if(AnyOpen && (Merchant==null || !Merchant.isActiveAndEnabled)){CloseTrading();return;}
        if(!GameTestMenu.BlocksInput && IsOpen() && Keyboard.current!=null && Keyboard.current.escapeKey.wasPressedThisFrame)CloseTrading();
    }
    public void CloseTrading()
    {
        if(Inventory!=null)Inventory.OnInventoryChanged-=Refresh;
        if(wallet!=null)wallet.OnMoneyChanged-=MoneyChanged;
        if(Merchant!=null)Merchant.GetComponent<NPCController>()?.SetTalking(false);
        if(Interaction!=null)Interaction.EndInteraction();
        if(tradingWindow!=null)tradingWindow.SetActive(false);
        TradingSlotUI.CancelDrag();clearedInputs.Clear();AnyOpen=false;Merchant=null;Interaction=null;Selected=null;Inventory=null;wallet=null;progress=null;
        if(tooltipText!=null)tooltipText.text="";
    }
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable(){if(Instance==this)CloseTrading();}
    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    private void OnDestroy(){if(Instance!=this)return;CloseTrading();SceneManager.activeSceneChanged-=SceneChanged;Instance=null;}
    private static void ClearChildren(Transform parent)
    {foreach(Transform child in parent){child.gameObject.SetActive(false);Destroy(child.gameObject);}}
}

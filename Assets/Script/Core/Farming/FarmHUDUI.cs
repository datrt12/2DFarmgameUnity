// ============================================================================
// [CHỨC NĂNG]: FarmHUDUI — Hệ thống Canh tác Nông nghiệp
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Canh tác Nông nghiệp trong dự án FarmGame.
// ============================================================================
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One passive overlay shared by every crop and the selected can.</summary>
public sealed class FarmHUDUI : MonoBehaviour
{
    public FarmingSettings settings;
    public TMP_FontAsset font;
    Canvas canvas;RectTransform root,bubble,tail,waterPanel,toastPanel;
    TMP_Text detail,waterText,toast;Image growthFill,waterFill;
    FarmInteractionTarget target;WateringCanController can;
    CropPlant shown,pinned;float pinnedUntil,toastUntil,nextText;
    Camera worldCamera;
    readonly Vector3[] slotCorners=new Vector3[4];
    public bool TooltipVisible=>bubble!=null&&bubble.gameObject.activeSelf;
    public string TooltipText=>detail!=null?detail.text:"";
    public static void Notify(FarmingNotice notice){if(notice!=FarmingNotice.None)FarmDungeon.DungeonPlayer.Instance?.GetComponent<FarmHUDUI>()?.ShowNotice(notice);}
    public static void Inspect(CropPlant plant){var ui=FarmDungeon.DungeonPlayer.Instance?.GetComponent<FarmHUDUI>();if(ui!=null){ui.pinned=plant;ui.pinnedUntil=Time.unscaledTime+3;}}
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    void Start()
    {
        target=GetComponent<FarmInteractionTarget>();can=GetComponent<WateringCanController>();
        var go=new GameObject("Farming information",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));go.transform.SetParent(transform,false);
        canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=125;root=go.GetComponent<RectTransform>();
        var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
        bubble=Panel("Crop speech bubble",root,new Vector2(324,174),Color.white,settings?.bubble);
        tail=Panel("Pointer to crop",root,new Vector2(20,20),Color.white,settings?.tail);
        detail=Label(bubble,new Vector2(296,142),16);detail.alignment=TextAlignmentOptions.TopLeft;detail.richText=true;
        var track=Panel("Growth track",bubble,new Vector2(290,5),new Color(.83f,.85f,.82f));track.anchoredPosition=new Vector2(0,-71);
        growthFill=Panel("Growth progress",track,new Vector2(290,5),new Color(.39f,.64f,.24f)).GetComponent<Image>();SetupFill(growthFill);
        waterPanel=Panel("Selected watering can",root,new Vector2(148,42),Color.white,settings?.bubble);
        waterText=Label(waterPanel,new Vector2(138,25),16);waterText.rectTransform.anchoredPosition=new Vector2(0,5);
        var waterTrack=Panel("Water track",waterPanel,new Vector2(120,5),new Color(.78f,.83f,.85f));waterTrack.anchoredPosition=new Vector2(0,-11);
        waterFill=Panel("Water remaining",waterTrack,new Vector2(120,5),new Color(.22f,.65f,.87f)).GetComponent<Image>();SetupFill(waterFill);
        var noticeObject=new GameObject("Farming notice",typeof(RectTransform));noticeObject.transform.SetParent(root,false);
        toastPanel=noticeObject.GetComponent<RectTransform>();toastPanel.sizeDelta=new Vector2(620,52);toastPanel.anchorMin=toastPanel.anchorMax=new Vector2(.5f,0);toastPanel.anchoredPosition=new Vector2(0,124);
        toast=Label(toastPanel,new Vector2(600,38),18);toast.fontStyle=FontStyles.Bold;
        var shadow=toast.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(0,0,0,.9f);shadow.effectDistance=new Vector2(1,-1);
        if(can!=null)can.Changed+=RefreshWater;
        if(target?.hotbar!=null)target.hotbar.OnSelectedItemChanged+=Selected;
        RefreshWater();Hide();toastPanel.gameObject.SetActive(false);
    }
    void Selected(ItemData item)=>RefreshWater();
    void SetupFill(Image image){image.rectTransform.anchorMin=Vector2.zero;image.rectTransform.anchorMax=Vector2.one;image.rectTransform.offsetMin=image.rectTransform.offsetMax=Vector2.zero;}
    static void Fill(Image image,float amount){image.fillAmount=Mathf.Clamp01(amount);image.rectTransform.anchorMax=new Vector2(image.fillAmount,1);}
    RectTransform Panel(string name,Transform parent,Vector2 size,Color color,Sprite sprite=null)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
        var rect=go.GetComponent<RectTransform>();rect.sizeDelta=size;rect.anchorMin=rect.anchorMax=Vector2.one*.5f;
        var image=go.GetComponent<Image>();image.color=color;image.raycastTarget=false;
        if(sprite!=null){image.sprite=sprite;image.type=Image.Type.Sliced;}
        return rect;
    }
    TMP_Text Label(RectTransform parent,Vector2 size,float fontSize)
    {
        var go=new GameObject("Text",typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(parent,false);
        var t=go.GetComponent<TextMeshProUGUI>();if(font!=null)t.font=font;if(settings!=null)t.spriteAsset=settings.noticeIcons;t.fontSize=fontSize;t.color=new Color(.10f,.12f,.1f);t.raycastTarget=false;t.alignment=TextAlignmentOptions.Center;t.rectTransform.sizeDelta=size;GameText.Apply(t);return t;
    }
    void RefreshWater(){if(waterPanel==null)return;waterPanel.gameObject.SetActive(can!=null&&can.Selected);if(can==null)return;waterText.text=$"NƯỚC   {can.CurrentWater} / {can.Capacity}";Fill(waterFill,can.CurrentWater/(float)can.Capacity);PositionWater();}
    void PositionWater()
    {
        var slot=target?.hotbar?.SelectedSlotRect;if(slot==null||waterPanel==null||!waterPanel.gameObject.activeSelf)return;
        slot.GetWorldCorners(slotCorners);var slotCanvas=slot.GetComponentInParent<Canvas>();var camera=slotCanvas!=null&&slotCanvas.renderMode!=RenderMode.ScreenSpaceOverlay?slotCanvas.worldCamera:null;
        var screen=RectTransformUtility.WorldToScreenPoint(camera,(slotCorners[0]+slotCorners[2])*.5f);
        var right=RectTransformUtility.WorldToScreenPoint(camera,slotCorners[2]);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root,screen,null,out var point);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root,right,null,out var edge);
        var position=screen.y<Screen.height*.25f?new Vector2(point.x,edge.y+30):new Vector2(edge.x+82,point.y);
        waterPanel.anchoredPosition=new Vector2(Mathf.Clamp(position.x,root.rect.xMin+78,root.rect.xMax-78),Mathf.Clamp(position.y,root.rect.yMin+24,root.rect.yMax-24));
    }
    public void ShowNotice(FarmingNotice notice)
    {
        if(toast==null||notice==FarmingNotice.None)return;
        toast.text=notice switch
        {
            FarmingNotice.CannotHoe=>"Không thể cuốc đất!",
            FarmingNotice.CanFull=>"Bình tưới đã đầy!",
            FarmingNotice.CanEmpty=>"Bình tưới đã cạn! Hãy đến sông để lấy thêm nước.",
            FarmingNotice.WinterFrozen=>"Mùa đông không thể canh tác ngoài trời! Hãy dùng Nhà kính.",
            FarmingNotice.WrongSeason=>"Cây trồng này không phù hợp với mùa hiện tại! Hãy trồng trong Nhà kính.",
            FarmingNotice.AlreadyFertilized=>"Ô đất này đã được bón phân rồi!",
            FarmingNotice.FertilizeNeedsTilled=>"Bạn cần cuốc đất trước khi bón phân!",
            _=>""
        };
        toast.color=notice==FarmingNotice.CanFull?new Color(1,.9f,.55f):new Color(1,.6f,.4f);
        toastUntil=Time.unscaledTime+3;toastPanel.gameObject.SetActive(true);
    }
    void Hide(){bubble.gameObject.SetActive(false);tail.gameObject.SetActive(false);shown=null;}
    public static string Duration(double minutes)
    {
        long value=(long)Math.Ceiling(Math.Max(0,minutes));long days=value/1440,hours=value%1440/60,mins=value%60;
        if(days>0)return $"{days} ngày {hours} giờ";
        if(hours>0)return $"{hours} giờ {mins} phút";
        return $"{mins} phút";
    }
    // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
    void LateUpdate()
    {
        if(root==null)return;
        PositionWater();
        if(toastPanel.gameObject.activeSelf&&Time.unscaledTime>toastUntil)toastPanel.gameObject.SetActive(false);
        var plant=target!=null?target.Current.Plant:null;
        if(plant==null&&Time.unscaledTime<pinnedUntil)plant=pinned;
        if(plant==null||!plant.gameObject.activeInHierarchy||target==null||target.InputBlocked){Hide();return;}
        worldCamera=Camera.main;if(worldCamera==null){Hide();return;}
        Vector3 screen=worldCamera.WorldToScreenPoint(plant.transform.position+Vector3.up*.42f);
        if(screen.z<0||!Screen.safeArea.Contains(screen)){Hide();return;}
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root,screen,null,out var point);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root,Screen.safeArea.min,null,out var min);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root,Screen.safeArea.max,null,out var max);
        bool hasFert = plant.ActiveFertilizer != FertilizerType.None;
        float height=plant.IsMature?126:(hasFert?194:174),half=height*.5f;
        bubble.sizeDelta=new Vector2(324,height);detail.rectTransform.sizeDelta=new Vector2(296,height-32);growthFill.transform.parent.gameObject.SetActive(!plant.IsMature);
        bool below=point.y+height+28>max.y;
        var center=point+new Vector2(0,below?-(half+26):half+26);center.x=Mathf.Clamp(center.x,min.x+168,max.x-168);center.y=Mathf.Clamp(center.y,min.y+half+10,max.y-half-10);
        bubble.anchoredPosition=center;tail.anchoredPosition=new Vector2(Mathf.Clamp(point.x,center.x-140,center.x+140),center.y+(below?half+8:-(half+8)));tail.localRotation=Quaternion.Euler(0,0,below?180:0);
        bubble.gameObject.SetActive(true);tail.gameObject.SetActive(true);
        if(shown!=plant||Time.unscaledTime>=nextText)
        {
            shown=plant;nextText=Time.unscaledTime+.2f;
            string zoneTag = plant.IsInGreenhouse ? " · Nhà kính" : "";
            string regrowTag = plant.Data.regrowsAfterHarvest ? " · Thu nhiều lần" : "";
            string fertLine = hasFert ? $"\n<color=#2E7D32>Phân bón: {FarmSoilManager.GetFertilizerDisplayName(plant.ActiveFertilizer)}</color>" : "";
            string etaBlock = plant.NeedsWater
                ? "Trạng thái: <color=#C45A1A>Đất khô · Cần tưới nước để lớn</color>"
                : $"Giai đoạn tiếp: {Duration(plant.NextStageMinutes)}\nThu hoạch dự kiến: {Duration(plant.HarvestMinutes)}\nĐất: Đã tưới{zoneTag} · Tốc độ: {plant.GrowthMultiplier:P0}";
            detail.text=plant.IsMature?$"<b>{plant.Data.cropName.ToUpperInvariant()}</b>{regrowTag}\n\n<b>ĐÃ TRƯỞNG THÀNH!</b>\n\nCó thể thu hoạch ngay.":$"<b>{plant.Data.cropName.ToUpperInvariant()}</b>{regrowTag}\nGiai đoạn: {plant.CurrentStage+1} / {plant.StageCount}\nTiến trình phát triển: {plant.Progress:P0}\n{etaBlock}{fertLine}\n<size=11>Dự kiến theo điều kiện đất hiện tại</size>";
            Fill(growthFill,plant.Progress);
        }
    }
    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    void OnDestroy(){if(can!=null)can.Changed-=RefreshWater;if(target?.hotbar!=null)target.hotbar.OnSelectedItemChanged-=Selected;}
}

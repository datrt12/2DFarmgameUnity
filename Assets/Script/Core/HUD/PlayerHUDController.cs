// ============================================================================
// [CHỨC NĂNG]: PlayerHUDController — Giao diện HUD Thông tin Người chơi
// [MODULE]:    Assets/Script/Core/HUD/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Giao diện HUD Thông tin Người chơi trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using FarmDungeon;

/// <summary>One persistent presentation. Inventory, calendar, combat and saves remain their existing owners.</summary>
[DefaultExecutionOrder(-150)]
public sealed class PlayerHUDController : MonoBehaviour
{
    public static PlayerHUDController Instance { get; private set; }
    public static bool ModalOpen => Instance != null && (Instance.guide.activeSelf || Instance.mapWindow.activeSelf);
    public Sprite wood, paper, inset, book, circle, ring, avatar;
    public TMP_FontAsset font;
    public TMP_Text clockText, levelText, expText, contentText, mapTitle, sceneLabel;
    public Image expFill, avatarImage;
    public RawImage minimap, largeMap;
    public Texture MapTexture => render;
    public void RequestMapRender() { nextMap = 0f; }
    public GameObject guide, mapWindow, tooltip;
    public TMP_Text tooltipText;
    public ScrollRect guideScroll;
    Camera mapCamera;
    RenderTexture render;
    FarmGameTime clock;
    InventoryUI bag;
    DialogueManager dialogue;
    Transform player;
    float nextMap, targetExp, expVelocity, levelNoticeUntil;
    int previousLevel;
    SpriteRenderer body;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Instance = null;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance == null) { var prefab = Resources.Load<GameObject>("PlayerHUD"); if (prefab != null) Instantiate(prefab); }
    }
    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this; DontDestroyOnLoad(gameObject);
        HideLegacyCharacterInfoPanel();
        if (FarmGame.MenuSystem.UIStateManager.IsMainMenuScene) HideForMainMenu();
    }
    void HideLegacyCharacterInfoPanel()
    {
        var charInfo = transform.Find("Character information");
        if (charInfo != null) charInfo.gameObject.SetActive(false);
    }
    public void HideForMainMenu()
    {
        Close();
        if (tooltip != null) tooltip.SetActive(false);
        var canvas = GetComponent<Canvas>();
        if (canvas != null) canvas.enabled = false;
        player = null;
        body = null;
    }
    public void ShowForGameplay()
    {
        var canvas = GetComponent<Canvas>();
        if (canvas != null) canvas.enabled = true;
    }
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    IEnumerator Start()
    {
        foreach(var b in GetComponentsInChildren<Button>(true))
        {
            b.onClick.RemoveAllListeners();
            if(b.name=="Guide book G") b.onClick.AddListener(ToggleGuide);
            else if(b.name=="Minimap rim") b.onClick.AddListener(ToggleMap);
            else if(b.name=="X") b.onClick.AddListener(Close);
            else if(b.name.Length>2 && int.TryParse(b.name.Substring(0,2),out int category))
                b.onClick.AddListener(()=>SetCategory(category-1));
        }
        var go = new GameObject("Minimap camera"); go.transform.SetParent(transform, false);
        mapCamera = go.AddComponent<Camera>(); mapCamera.enabled = false; mapCamera.orthographic = true;
        mapCamera.orthographicSize = 14; mapCamera.clearFlags = CameraClearFlags.SolidColor;
        mapCamera.backgroundColor = new Color(.18f,.23f,.12f); mapCamera.cullingMask = ~(1 << LayerMask.NameToLayer("UI"));
        render = new RenderTexture(384,384,24) { filterMode = FilterMode.Point, name = "Farm minimap" };
        render.Create(); mapCamera.targetTexture = render; minimap.texture = largeMap.texture = render;
        clock = FarmGameTime.Instance;
        if (clock != null) { clock.StateChanged += RefreshClock; RefreshClock(); }
        PlayerExperience.Changed += RefreshExperience;
        FarmGame.MenuSystem.LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        SceneManager.sceneLoaded += SceneLoaded;
        yield return BindToActivePlayer();
    }
    IEnumerator BindToActivePlayer()
    {
        if (FarmGame.MenuSystem.UIStateManager.IsMainMenuScene) { HideForMainMenu(); yield break; }
        while (!FarmGame.MenuSystem.UIStateManager.IsMainMenuScene && (DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready)) yield return null;
        if (FarmGame.MenuSystem.UIStateManager.IsMainMenuScene || DungeonPlayer.Instance == null) { HideForMainMenu(); yield break; }
        ShowForGameplay();
        HideLegacyCharacterInfoPanel();
        player = DungeonPlayer.Instance.transform;
        body = player.Find("Visual/Body")?.GetComponent<SpriteRenderer>();
        RefreshClock();
        RefreshExperience();
        if (expFill != null) expFill.fillAmount = targetExp;
        previousLevel = PlayerExperience.Level;
        BindScene();
    }
    void OnLanguageChanged(FarmGame.MenuSystem.GameLanguage _) { RefreshClock(); BindScene(); }
    void SceneLoaded(Scene s, LoadSceneMode m)
    {
        Close();
        if (FarmGame.MenuSystem.UIStateManager.IsMainMenuScene) { HideForMainMenu(); return; }
        if (player == null) StartCoroutine(BindToActivePlayer());
        else { ShowForGameplay(); BindScene(); }
    }
    void BindScene()
    {
        bag = FindFirstObjectByType<InventoryUI>(); dialogue = FindFirstObjectByType<DialogueManager>();
        sceneLabel.text = SceneManager.GetActiveScene().name.ToUpperInvariant() + "  ·  M";
        mapTitle.text = "BẢN ĐỒ · " + SceneManager.GetActiveScene().name;
        // Hide only the former clock face/labels, keeping world lighting and calendar alive.
        var time = FindFirstObjectByType<FarmTimePresentation>();
        if (time != null) foreach (Transform child in time.GetComponentsInChildren<Transform>(true))
            if(child.name=="Clock hotbar") child.gameObject.SetActive(false);
        // Keep Minimap rim at its original Top-Right corner (independent of Top-Left Stardew DateTime/Currency HUD).
        var miniRim = transform.Find("Minimap rim") as RectTransform;
        if (miniRim != null)
        {
            miniRim.anchorMin = new Vector2(1f, 1f);
            miniRim.anchorMax = new Vector2(1f, 1f);
            miniRim.pivot = new Vector2(1f, 1f);
            miniRim.anchoredPosition = new Vector2(-18f, -18f);
            miniRim.localScale = Vector3.one;
        }
        HideLegacyCharacterInfoPanel();
        // The existing MoneyUI owns the wallet display and its authored Scene layout.
    }
    void RefreshClock() { if (clockText != null && clock != null) clockText.text = "GIỜ  " + clock.ClockText + "    NGÀY  " + clock.Date; }
    void RefreshExperience()
    {
        targetExp = (float)PlayerExperience.Current / PlayerExperience.Required;
        int lv = PlayerExperience.Level;
        if (levelText != null) levelText.text = "LV " + lv;
        if (lv > previousLevel && previousLevel > 0) levelNoticeUntil = Time.unscaledTime + 2;
        previousLevel = lv;
        if (expText != null) expText.text = levelNoticeUntil > Time.unscaledTime ? "LÊN CẤP!" : PlayerExperience.Current + " / " + PlayerExperience.Required + " EXP";
    }
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    void Update()
    {
        if (levelNoticeUntil > 0 && Time.unscaledTime >= levelNoticeUntil)
        { levelNoticeUntil = 0; if (expText != null) expText.text = PlayerExperience.Current + " / " + PlayerExperience.Required + " EXP"; }
        if (expFill != null && Mathf.Abs(expFill.fillAmount - targetExp) > .0001f)
            expFill.fillAmount = Mathf.SmoothDamp(expFill.fillAmount, targetExp, ref expVelocity, .16f, 10, Time.unscaledDeltaTime);
        var keys = Keyboard.current;
        if (keys != null && !GameTestMenu.BlocksInput && !FarmGame.MenuSystem.PauseMenuController.IsPaused && !FarmGame.MenuSystem.UIStateManager.IsMainMenuScene)
        {
            if (keys.escapeKey.wasPressedThisFrame && ModalOpen) Close();
            else if (keys.gKey.wasPressedThisFrame) ToggleGuide();
            else if (keys.mKey.wasPressedThisFrame) ToggleMap();
        }
        if (mapCamera != null && player != null && !FarmGame.Fishing.PlayerFishingController.IsFishingActive && Time.unscaledTime >= nextMap)
        {
            nextMap = Time.unscaledTime + .2f;
            mapCamera.transform.SetPositionAndRotation(new Vector3(player.position.x, player.position.y, -50), Quaternion.identity);
            mapCamera.orthographicSize = mapWindow.activeSelf ? 32 : 14;
            mapCamera.Render();
            if (avatarImage != null && body != null && body.sprite != null) avatarImage.sprite = body.sprite;
        }
    }
    bool CanOpen() => !GameTestMenu.BlocksInput && !CalendarUI.IsOpen && !TradingUI.AnyOpen && !DungeonPlayer.DungeonModalOpen &&
        !FarmGame.Fishing.PlayerFishingController.IsFishingActive && !FarmGame.MenuSystem.KeybindingUtils.IsCapturing &&
        !(dialogue != null && dialogue.IsDialogueOpen()) && !SceneTransition.IsTransitioning && !InventorySlotUI.IsDragging;
    public void ToggleGuide()
    {
        if (guide.activeSelf) { Close(); return; } if (!CanOpen()) return;
        FarmDungeon.DungeonPlayer.Instance?.Tools?.Cancel();
        bag?.SetOpen(false); mapWindow.SetActive(false); guide.SetActive(true); SetCategory(0); tooltip.SetActive(false);
    }
    public void ToggleMap()
    {
        if (mapWindow.activeSelf) { Close(); return; } if (!CanOpen()) return;
        FarmDungeon.DungeonPlayer.Instance?.Tools?.Cancel();
        bag?.SetOpen(false); guide.SetActive(false); mapWindow.SetActive(true); tooltip.SetActive(false); nextMap=0;
    }
    public void Close() { guide.SetActive(false); mapWindow.SetActive(false); }
    public void SetCategory(int index) { contentText.text = GuideContentData.Pages[index]; guideScroll.verticalNormalizedPosition = 1; }
    public void ShowTooltip(string text)
    {
        if (!FarmGame.MenuSystem.SettingsManager.TooltipsEnabled) text = null;
        tooltipText.text=text;tooltip.SetActive(!string.IsNullOrEmpty(text));if(string.IsNullOrEmpty(text))return;
        float height=Mathf.Clamp(62+text.Split('\n').Length*28,130,340);
        var frame=(RectTransform)tooltip.transform;frame.sizeDelta=new Vector2(420,height);
        tooltipText.fontSize=19;tooltipText.rectTransform.sizeDelta=new Vector2(384,height-24);
        if(Mouse.current!=null&&RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,Mouse.current.position.ReadValue(),null,out var point))
        {
            var area=((RectTransform)transform).rect;
            frame.anchoredPosition=new Vector2(Mathf.Clamp(point.x+area.width*.5f+20,12,area.width-432),Mathf.Clamp(point.y-area.height*.5f-12,-area.height+height+12,-12));
        }
    }
    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    void OnDestroy()
    {
        if (Instance != this) return; Instance=null;
        if(clock!=null)clock.StateChanged-=RefreshClock;
        PlayerExperience.Changed-=RefreshExperience; SceneManager.sceneLoaded-=SceneLoaded;
        FarmGame.MenuSystem.LocalizationManager.OnLanguageChanged-=OnLanguageChanged;
        if(render!=null){render.Release();Destroy(render);}
    }

    // Called by the authoring builder: the entire layout is serialized into an editable prefab.
    public void Build()
    {
        var canvas=gameObject.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=70;canvas.pixelPerfect=true;
        var scaler=gameObject.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        var info=Panel("Character information",transform,wood,18,18,560,156);
        var portrait=Panel("Portrait frame",info,paper,12,12,124,132);
        avatarImage=Panel("Character portrait",portrait,avatar,18,10,88,108).GetComponent<Image>();avatarImage.preserveAspect=true;
        Label("Profile heading",info,"NHẬT KÝ NÔNG TRẠI",20,156,14,375,28,true);
        Label("Experience caption",info,"EXP",17,156,54,48,26);
        var track=Panel("Experience track",info,inset,208,57,320,18);
        expFill=Panel("Experience fill",track,paper,3,3,314,12).GetComponent<Image>();
        expFill.color=new Color(.53f,.72f,.32f);expFill.type=Image.Type.Filled;expFill.fillMethod=Image.FillMethod.Horizontal;expFill.fillAmount=0;
        expText=Label("Experience amount",info,"0 / 100 EXP",13,352,81,180,22);
        levelText=Label("Level",info,"LV 1",21,156,80,195,28,true);
        clockText=Label("Game clock",info,"",19,156,119,390,26);
        var miniFrame=Panel("Minimap rim",transform,ring,0,18,240,240);Right(miniFrame,-18,-18);
        var mask=Panel("Circular map mask",miniFrame,circle,12,12,216,216);mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
        minimap=Raw("World map",mask,0,0,216,216);
        var marker=Panel("Player marker",mask,circle,101,101,14,14);marker.GetComponent<Image>().color=new Color(1,.85f,.2f);
        miniFrame.GetComponent<Image>().raycastTarget=true; var openMap=miniFrame.gameObject.AddComponent<Button>();openMap.onClick.AddListener(ToggleMap);
        sceneLabel=Label("Current area",miniFrame,"",17,-30,244,300,30,true);sceneLabel.alignment=TextAlignmentOptions.Center;
        var help=Panel("Guide book G",transform,wood,18,0,92,86);Bottom(help,18,18);
        var bi=Panel("Book icon",help,book,10,8,58,58).GetComponent<Image>();bi.preserveAspect=true;
        Label("Guide shortcut",help,"G",22,65,51,24,29,true);
        help.GetComponent<Image>().raycastTarget=true; help.gameObject.AddComponent<Button>().onClick.AddListener(ToggleGuide);
        tooltip=Panel("Item tooltip",transform,paper,126,210,390,130).gameObject;
        tooltipText=Label("Tooltip content",tooltip.transform,"",20,18,12,354,108);tooltipText.textWrappingMode=TextWrappingModes.Normal;
        tooltip.SetActive(false);
        guide=Modal("Adventure handbook",1140,770);
        Label("Guide title",guide.transform,"HƯỚNG DẪN CHƠI",32,38,25,960,54,true);
        Button("X",guide.transform,1042,26,58,50,Close);
        string[] titles={"01  Dieu khien","02  Trong trot","03  Tui do","04  Giao dich","05  Ham mo"};
        for(int i=0;i<titles.Length;i++){int category=i;Button(titles[i],guide.transform,28,112+i*94,270,74,()=>SetCategory(category));}
        var viewport=Panel("Guide viewport",guide.transform,inset,320,110,790,610);viewport.gameObject.AddComponent<RectMask2D>();
        var content=Label("Guide content",viewport,"",23,24,18,738,900);content.alignment=TextAlignmentOptions.TopLeft;
        content.textWrappingMode=TextWrappingModes.Normal;content.overflowMode=TextOverflowModes.Overflow;
        var fitter=content.gameObject.AddComponent<ContentSizeFitter>();fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        content.rectTransform.anchorMin=new Vector2(0,1);content.rectTransform.anchorMax=new Vector2(1,1);content.rectTransform.sizeDelta=new Vector2(-48,0);
        contentText=content;guideScroll=viewport.gameObject.AddComponent<ScrollRect>();guideScroll.viewport=viewport;guideScroll.content=content.rectTransform;guideScroll.horizontal=false;guideScroll.movementType=ScrollRect.MovementType.Clamped;
        Label("Guide footer",guide.transform,"Lăn chuột để cuộn     •     G / ESC để đóng",17,323,731,780,26);
        guide.SetActive(false);
        mapWindow=Modal("Area map",980,900);mapTitle=Label("Area map title",mapWindow.transform,"",30,38,22,810,50,true);
        Button("X",mapWindow.transform,884,22,58,50,Close);
        var mapBack=Panel("Map parchment",mapWindow.transform,inset,90,104,800,728);
        largeMap=Raw("Large world map",mapBack,36,0,728,728);
        Panel("Player on large map",mapBack,circle,393,357,14,14).GetComponent<Image>().color=new Color(1,.85f,.2f);
        Label("Map footer",mapWindow.transform,"Vị trí của bạn   •   M / ESC để đóng",18,120,850,760,28);
        mapWindow.SetActive(false);
        foreach(var t in GetComponentsInChildren<Transform>(true))t.gameObject.layer=LayerMask.NameToLayer("UI");
    }
    GameObject Modal(string name,float width,float height)
    {
        var blocker=Panel(name+" overlay",transform,null,0,0,1920,1080);blocker.anchorMin=Vector2.zero;blocker.anchorMax=Vector2.one;blocker.offsetMin=blocker.offsetMax=Vector2.zero;
        blocker.GetComponent<Image>().color=new Color(.07f,.09f,.06f,.78f);blocker.GetComponent<Image>().raycastTarget=true;
        var window=Panel(name,blocker,paper,0,0,width,height);window.anchorMin=window.anchorMax=Vector2.one*.5f;window.pivot=Vector2.one*.5f;window.anchoredPosition=Vector2.zero;
        // The overlay shares the window's active state via this root, so keep the panel centered under it.
        var root=blocker.gameObject;window.gameObject.AddComponent<HUDWindowRoot>().root=root;
        return window.gameObject;
    }
    public RectTransform Panel(string name,Transform parent,Sprite sprite,float x,float y,float width,float height)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
        var r=(RectTransform)go.transform;Place(r,x,y,width,height);
        var im=go.GetComponent<Image>();im.sprite=sprite;im.color=Color.white;im.raycastTarget=false;
        if(sprite!=null&&sprite.border.sqrMagnitude>0)im.type=Image.Type.Sliced;return r;
    }
    public TMP_Text Label(string name,Transform parent,string text,float size,float x,float y,float width,float height,bool bold=false)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(parent,false);Place((RectTransform)go.transform,x,y,width,height);
        var t=go.GetComponent<TMP_Text>();t.font=font;t.text=text;t.fontSize=size;t.color=new Color(.98f,.88f,.67f);t.raycastTarget=false;
        t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;t.textWrappingMode=TextWrappingModes.NoWrap;
        if(parent.GetComponent<Image>()?.sprite==paper||parent.GetComponent<Image>()?.sprite==inset)t.color=new Color(.27f,.18f,.12f);
        GameText.Apply(t);
        return t;
    }
    void Button(string title,Transform parent,float x,float y,float w,float h,UnityEngine.Events.UnityAction action)
    {
        var r=Panel(title,parent,wood,x,y,w,h);r.GetComponent<Image>().raycastTarget=true;
        var b=r.gameObject.AddComponent<Button>();b.onClick.AddListener(action);
        var label=Label(title+" label",r,title,21,4,4,w-8,h-8,true);label.alignment=TextAlignmentOptions.Center;
    }
    RawImage Raw(string name,Transform parent,float x,float y,float w,float h)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(RawImage));go.transform.SetParent(parent,false);Place((RectTransform)go.transform,x,y,w,h);
        var raw=go.GetComponent<RawImage>();raw.raycastTarget=false;return raw;
    }
    static void Place(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    static void Right(RectTransform r,float x,float y){r.anchorMin=r.anchorMax=new Vector2(1,1);r.pivot=new Vector2(1,1);r.anchoredPosition=new Vector2(x,y);}
    static void Bottom(RectTransform r,float x,float y){r.anchorMin=r.anchorMax=Vector2.zero;r.pivot=Vector2.zero;r.anchoredPosition=new Vector2(x,y);}
}



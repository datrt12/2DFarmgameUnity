// ============================================================================
// [CHỨC NĂNG]: Giao diện Lịch Tháng (Phím C)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Hiển thị bảng lịch 30 ngày của mùa hiện tại và đánh dấu ngày hiện tại.
// ============================================================================
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>View month is independent of the clock. All 42 cells are prefab objects reused in place.</summary>
[DefaultExecutionOrder(-200)]
public sealed class CalendarUI : MonoBehaviour
{
    public GameObject window;
    public RectTransform boards, sidebar;
    private Rect lastSafeArea;
    private float lastCanvasScale;
    private Canvas canvas;
    public TMP_Text title, seasonLabel, yearLabel;
    public TMP_Text[] days;
    public Image[] backgrounds;
    public Button previousButton, nextButton, todayButton, closeButton, openButton;
    public Key toggleKey = Key.L;
    public static bool IsOpen { get; private set; }
    public int ViewedYear { get; private set; }
    public int ViewedMonth { get; private set; }
    private FarmGameTime clock;
    private bool listening;
    private InventoryUI inventory;
    private TradingUI trading;
    private DialogueManager dialogue;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => IsOpen=false;
    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    private void OnEnable()
    {
        if(GetComponent<FarmGameTime>()!=FarmGameTime.Instance)return;
        listening=true;
        BindClock();
        SceneManager.sceneLoaded+=SceneLoaded;
        previousButton.onClick.AddListener(PreviousMonth); nextButton.onClick.AddListener(NextMonth);
        todayButton.onClick.AddListener(Today); closeButton.onClick.AddListener(Close);
        if (openButton != null) openButton.onClick.AddListener(Open);
    }
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start()
    {
        if(!listening)return;
        BindClock();
        Bind(); Close(); Today();
    }
    private void BindClock()
    {
        if(clock!=null)return;
        clock=FarmGameTime.Instance;
        if(clock!=null)clock.DayChanged+=RefreshOpenMonth;
    }
    private void SceneLoaded(Scene scene,LoadSceneMode mode) { Close(); Bind(); }
    private void Bind()
    {
        inventory=FindFirstObjectByType<InventoryUI>();
        trading=FindFirstObjectByType<TradingUI>(FindObjectsInactive.Include);
        dialogue=FindFirstObjectByType<DialogueManager>();
    }
    private bool OtherWindowOpen => GameTestMenu.BlocksInput || PlayerHUDController.ModalOpen || FarmDungeon.DungeonPlayer.DungeonModalOpen || (inventory!=null && inventory.IsOpen) || (trading!=null && trading.IsOpen()) || (dialogue!=null && dialogue.IsDialogueOpen());
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        if (FarmGame.MenuSystem.UIStateManager.IsMainMenuScene || FarmGame.MenuSystem.PauseMenuController.IsPaused)
        {
            if (IsOpen) Close();
            if (openButton != null && openButton.gameObject.activeSelf) openButton.gameObject.SetActive(false);
            return;
        }
        bool otherWindow = OtherWindowOpen;
        if (IsOpen && otherWindow) Close();
        bool showShortcut = !IsOpen && !otherWindow && PlayerHUDController.Instance == null;
        if (openButton != null && openButton.gameObject.activeSelf != showShortcut)
            openButton.gameObject.SetActive(showShortcut);
        if (IsOpen) FitBoards();
        var keyboard=Keyboard.current;
        if(keyboard==null || FarmGame.Fishing.PlayerFishingController.IsFishingActive || FarmGame.MenuSystem.KeybindingUtils.IsCapturing)return;
        if(toggleKey!=Key.None && keyboard[toggleKey].wasPressedThisFrame)
        {
            if(IsOpen)Close();else Open();
        }
        else if(IsOpen && keyboard.escapeKey.wasPressedThisFrame)Close();
    }
    public void Open()
    {
        if (clock == null || OtherWindowOpen || InventorySlotUI.IsDragging) return;
        Today();
        IsOpen = true;
        window.SetActive(true);
        FitBoards();
    }
    private void FitBoards()
    {
        if (boards == null || sidebar == null) return;
        if (canvas == null) canvas = boards.GetComponentInParent<Canvas>().rootCanvas;
        var safe = Screen.safeArea;
        float scale = canvas.scaleFactor;
        if (scale <= 0 || safe.width <= 0 || safe.height <= 0) return;
        if (safe == lastSafeArea && scale == lastCanvasScale) return;
        lastSafeArea = safe;
        lastCanvasScale = scale;
        bool portrait = safe.height > safe.width;
        var design = portrait ? new Vector2(753, 884) : new Vector2(1170, 500);
        sidebar.anchoredPosition = portrait ? new Vector2(174, -517) : new Vector2(765, -57);
        boards.sizeDelta = design;
        var available = safe.size / scale - new Vector2(32, 32);
        boards.localScale = Vector3.one * Mathf.Min(available.x / design.x, available.y / design.y, portrait ? 1.6f : 1f);
        boards.anchoredPosition = (safe.center - new Vector2(Screen.width, Screen.height) * .5f) / scale;
    }
    public void Close() { IsOpen=false; if(window!=null)window.SetActive(false); }
    public void Today() { if(clock==null)return; ViewedYear=clock.Date.year; ViewedMonth=clock.Date.month; Refresh(); }
    public void PreviousMonth() => MoveMonth(-1);
    public void NextMonth() => MoveMonth(1);
    private void RefreshOpenMonth() { if (IsOpen) Refresh(); }
    private void MoveMonth(int delta)
    {
        int index=(ViewedYear-1)*12+ViewedMonth-1+delta;
        if(index<0 || index>=9999*12)return;
        ViewedYear=index/12+1; ViewedMonth=index%12+1; Refresh();
    }
    public void Refresh()
    {
        if(clock==null || ViewedYear==0)return;
        var first=new GameDate(ViewedYear,ViewedMonth,1);
        title.text=$"Tháng {ViewedMonth}";
        if (yearLabel != null) yearLabel.text = $"Năm {ViewedYear:0000}";
        seasonLabel.text=GameDate.SeasonName(first.Season);
        int offset=first.MondayIndex, count=GameDate.DaysInMonth(ViewedYear,ViewedMonth);
        int rows = (offset + count + 6) / 7;
        for(int i=0;i<days.Length;i++)
        {
            int day=i-offset+1;
            bool valid=day>=1 && day<=count;
            bool today=valid && clock.Date.year==ViewedYear && clock.Date.month==ViewedMonth && clock.Day==day;
            var cell = backgrounds[i].rectTransform;
            int row = i / 7;
            cell.gameObject.SetActive(row < rows);
            if (row < rows)
            {
                int top = Mathf.RoundToInt(row * 320f / rows);
                int bottom = Mathf.RoundToInt((row+1) * 320f / rows);
                cell.anchoredPosition = new Vector2(2 + i % 7 * 80, -41 - top);
                cell.sizeDelta = new Vector2(78, bottom - top - 2);
            }
            days[i].text=valid?day.ToString():"";
            days[i].color = today ? Color.white : new Color32(57, 36, 25, 255);
            backgrounds[i].color = today ? new Color32(140, 64, 38, 255) :
                valid ? new Color32(251, 235, 194, 255) : new Color32(237, 217, 171, 255);
        }
        previousButton.interactable=ViewedYear>1 || ViewedMonth>1;
        nextButton.interactable=ViewedYear<9999 || ViewedMonth<12;
        previousButton.targetGraphic.color = previousButton.interactable ? Color.white : Color.gray;
        nextButton.targetGraphic.color = nextButton.interactable ? Color.white : Color.gray;
    }
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable()
    {
        if(!listening)return;
        listening=false;
        Close(); SceneManager.sceneLoaded-=SceneLoaded;
        if(clock!=null)clock.DayChanged-=RefreshOpenMonth;
        clock=null;
        previousButton.onClick.RemoveListener(PreviousMonth); nextButton.onClick.RemoveListener(NextMonth);
        todayButton.onClick.RemoveListener(Today); closeButton.onClick.RemoveListener(Close);
        if (openButton != null) openButton.onClick.RemoveListener(Open);
    }
}

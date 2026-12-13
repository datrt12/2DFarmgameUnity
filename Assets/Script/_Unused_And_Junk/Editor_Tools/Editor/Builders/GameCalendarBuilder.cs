using TMPro;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TextCore.LowLevel;

public static class GameCalendarBuilder
{
    const string Theme = "Assets/UI/FarmTheme/";
    const string Starter = "Assets/Titemap/CocotasFarm_Starter/png/";
    static readonly Color Ink = new Color32(65, 41, 29, 255);
    static readonly Color Paper = new Color32(251, 235, 194, 255);

    [MenuItem("FarmGame/UI/Bake m5x7 Font")]
    public static void BakeFont()
    {
        GameFontBuilder.EnsureFont(true);
    }

    [MenuItem("FarmGame/Time/Upgrade Calendar")]
    public static void Build()
    {
        if (Application.isPlaying) throw new System.InvalidOperationException("Use Edit Mode");
        const string path = "Assets/Resources/FarmTimeSystem.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var analog = root.GetComponent<FarmTimePresentation>();
            var view = root.GetComponent<GameTimeUI>() ?? root.AddComponent<GameTimeUI>();
            if (analog.timeText != null)
            {
                view.timeLabel = analog.timeText;
                view.dateLabel = analog.dayText;
                view.seasonLabel = analog.periodText;
                analog.timeText = analog.dayText = analog.periodText = null;
            }
            if (analog.growthText != null) analog.growthText.gameObject.SetActive(false);
            var hud = view.timeLabel.GetComponentInParent<Canvas>();
            if (hud.GetComponent<GraphicRaycaster>() == null) hud.gameObject.AddComponent<GraphicRaycaster>();
            var clockPanel = view.timeLabel.transform.parent.GetComponent<RectTransform>();
            clockPanel.sizeDelta = new Vector2(322, 100);
            clockPanel.anchoredPosition = new Vector2(-18, -59);
            var clockFrame = clockPanel.GetComponent<Image>();
            clockFrame.sprite = SpriteAt(Starter + "hotbar_background.png");
            clockFrame.type = Image.Type.Sliced;
            clockFrame.color = Color.white;
            clockFrame.raycastTarget = true;
            Place(clockPanel.Find("Clock icon") as RectTransform, 12, 12, 76, 76);
            StyleHud(view.dateLabel, 16, 96, 9, 216, 25);
            StyleHud(view.timeLabel, 34, 95, 29, 210, 39);
            StyleHud(view.seasonLabel, 15, 96, 68, 216, 24);
            var ui = root.GetComponent<CalendarUI>() ?? root.AddComponent<CalendarUI>();
            if (ui.window != null) Object.DestroyImmediate(ui.window);
            ui.openButton = clockPanel.GetComponent<Button>() ?? clockPanel.gameObject.AddComponent<Button>();
            ui.openButton.targetGraphic = clockFrame;

            var overlay = Rect("Calendar window", hud.transform);
            Stretch(overlay);
            var scrim = overlay.gameObject.AddComponent<Image>();
            scrim.color = new Color(.09f,.06f,.04f,.66f);
            var layer = overlay.gameObject.AddComponent<Canvas>();
            layer.overrideSorting = true;
            layer.sortingOrder = 120;
            overlay.gameObject.AddComponent<GraphicRaycaster>();
            ui.window = overlay.gameObject;
            var spread = Rect("Boards", overlay);
            ui.boards = spread;
            spread.sizeDelta = new Vector2(1170, 500);
            var board = Art("Month board", spread, Theme+"MonthBoard.png", 0, 0, 752.5f, 497.5f);
            var sidebar = Rect("Month and navigation", spread);
            Place(sidebar, 765, 57, 406, 369);
            ui.sidebar = sidebar;
            var notice = Art("Notice board", sidebar, Theme+"NoticeBoard.png", 0, 0, 405.6f, 237.6f);
            GameFontBuilder.LocalizeCalendarPoster(notice);
            ui.seasonLabel = Label("Season", notice, "", 19, 88, 49, 225, 30);
            ui.title = Label("Month", notice, "", 32, 87, 82, 226, 49);
            ui.yearLabel = Label("Year", notice, "", 21, 88, 141, 225, 34);

            // The source paper has a 224-by-144 pixel ruled area, starting 37 pixels in.
            // Scale it uniformly and let the real month determine its number of rows.
            var table = Rect("Ruled paper", board);
            Place(table, 92, 82, 562, 362);
            var rule = table.gameObject.AddComponent<Image>();
            rule.color = Ink;
            rule.raycastTarget = false;
            string[] weekdays = { "T2","T3","T4","T5","T6","T7","CN" };
            for (int col = 0; col < 7; col++)
            {
                var head = Label("Weekday "+col, table, weekdays[col], 20, 2+80*col, 2, 78, 37);
                var backing = Rect("Paper", table);
                Place(backing, 2+80*col, 2, 78, 37);
                var bg = backing.gameObject.AddComponent<Image>();
                bg.color = Paper;
                bg.raycastTarget = false;
                head.transform.SetAsLastSibling();
            }
            ui.days = new TMP_Text[42];
            ui.backgrounds = new Image[42];
            for (int i = 0; i < 42; i++)
            {
                var cell = Rect("Day " + i, table);
                Place(cell, 2+i%7*80, 41+i/7*53, 78, 51);
                var bg = cell.gameObject.AddComponent<Image>();
                bg.raycastTarget = false;
                ui.backgrounds[i] = bg;
                var day = Label("Number", cell, "", 23, 6, 1, 69, 36);
                day.alignment = TextAlignmentOptions.TopLeft;
                ui.days[i] = day;
            }

            ui.previousButton = Button("Previous", sidebar, "<  Trước", 19, 261, 166);
            ui.nextButton = Button("Next", sidebar, "Sau  >", 213, 261, 166);
            ui.todayButton = Button("Today", sidebar, "Hôm nay", 19, 317, 166);
            ui.closeButton = Button("Close", sidebar, "Đóng", 213, 317, 166);
            overlay.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static Sprite SpriteAt(string path)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) throw new System.InvalidOperationException("Missing sprite " + path);
        return sprite;
    }

    static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    static void Place(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
    }

    static RectTransform Art(string name, Transform parent, string path, float x, float y, float w, float h)
    {
        var r = Rect(name, parent);
        Place(r, x, y, w, h);
        var image = r.gameObject.AddComponent<Image>();
        image.sprite = SpriteAt(path);
        image.raycastTarget = false;
        return r;
    }

    static void StyleHud(TMP_Text t, int size, float x, float y, float w, float h)
    {
        Place(t.rectTransform,x,y,w,h);
        t.fontSize = size;
        t.fontStyle = FontStyles.Normal;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.color = new Color32(255,244,218,255);
        t.raycastTarget = false;
    }

    static TMP_Text Label(string name, Transform parent, string value, int size, float x, float y, float w, float h)
    {
        var r = Rect(name,parent);
        Place(r,x,y,w,h);
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = GameFontBuilder.EnsureFont();
        t.text = value;
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.color = Ink;
        t.raycastTarget = false;
        GameText.Apply(t);
        return t;
    }

    static Button Button(string name, Transform parent, string value, float x, float y, float width)
    {
        var r = Art(name, parent, Starter+"button_text_normal.png", x,y,width,48);
        var bg = r.GetComponent<Image>();
        bg.raycastTarget = true;
        var b = r.gameObject.AddComponent<Button>();
        b.targetGraphic = bg;
        b.transition = Selectable.Transition.SpriteSwap;
        b.spriteState = new SpriteState {
            highlightedSprite = SpriteAt(Starter+"button_text_hover.png"),
            selectedSprite = SpriteAt(Starter+"button_text_hover.png"),
            pressedSprite = SpriteAt(Starter+"button_text_pressed.png")
        };
        Label("Label",r,value,20,0,0,width,42).color = Color.white;
        return b;
    }
}

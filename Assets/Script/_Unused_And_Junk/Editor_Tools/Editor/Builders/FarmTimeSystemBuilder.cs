using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Builds an editable prefab that boots in every gameplay scene and in builds.</summary>
public static class FarmTimeSystemBuilder
{
    [MenuItem("FarmGame/Time/Build Time System")]
    public static void Build()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Use Edit Mode.");
        System.IO.Directory.CreateDirectory("Assets/Resources");
        foreach (string name in new[] { "clock_frame", "hour_hand", "minute_hand", "nub" })
        {
            string path = "Assets/clock/" + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
        var root = new GameObject("Farm Time System",typeof(FarmGameTime),typeof(FarmTimePresentation));
        var view = root.GetComponent<FarmTimePresentation>();
        var tintCanvas = Canvas("World pixel lighting",root.transform,-100);
        var tint = Image("Day night multiply",tintCanvas.transform,null,Color.white);
        tint.material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/DayNightMultiply.mat");
        tint.maskable = false;
        Stretch(tint.rectTransform); view.worldTint = tint;
        var hud = Canvas("Clock HUD",root.transform,21);
        var safe = Rect("Safe area",hud.transform); Stretch(safe); view.safeArea = safe;
        var panel = Image("Clock hotbar",safe,AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/FarmTheme/WalnutFrame.png"),Color.white);
        panel.type = UnityEngine.UI.Image.Type.Sliced;
        var p = panel.rectTransform;
        p.anchorMin = p.anchorMax = p.pivot = new Vector2(1,1);
        p.anchoredPosition = new Vector2(-18,-18); p.sizeDelta = new Vector2(286,110);
        var icon = Rect("Clock icon",p); Place(icon,14,17,76,76);
        Image("Frame",icon,ClockSprite("clock_frame"),Color.white).rectTransform.sizeDelta = new Vector2(76,76);
        // The source textures are full clock-sized layers, with their pivots at the center.
        view.hourHand = Image("Hour hand",icon,ClockSprite("hour_hand"),Color.white).rectTransform;
        view.hourHand.sizeDelta = new Vector2(76,76);
        view.minuteHand = Image("Minute hand",icon,ClockSprite("minute_hand"),Color.white).rectTransform;
        view.minuteHand.sizeDelta = new Vector2(76,76);
        Image("Nub",icon,ClockSprite("nub"),Color.white).rectTransform.sizeDelta = new Vector2(76,76);
        view.dayText = Label("Day",p,"Ngày 1",13,103,10,162,19);
        view.timeText = Label("24 hour time",p,"06:00",32,101,27,167,39);
        view.timeText.fontStyle = FontStyles.Bold;
        view.periodText = Label("Period",p,"Buổi sáng",14,103,65,162,20);
        view.growthText = Label("Growth rate",p,"Tăng trưởng bình thường",11,103,86,172,17);
        PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/FarmTimeSystem.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        GameCalendarBuilder.Build();
    }

    private static Sprite ClockSprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/clock/" + name + ".png");
    private static RectTransform Rect(string name,Transform parent)
    {
        var rect = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);return rect;
    }
    private static void Stretch(RectTransform r) { r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero; }
    private static void Place(RectTransform r,float x,float y,float w,float h)
    {
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);
    }
    private static Canvas Canvas(string name,Transform parent,int order)
    {
        var r=Rect(name,parent);var canvas=r.gameObject.AddComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=order;
        var scaler=r.gameObject.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1280,720);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        return canvas;
    }
    private static Image Image(string name,Transform parent,Sprite sprite,Color color)
    {
        var r=Rect(name,parent);var image=r.gameObject.AddComponent<Image>();
        image.sprite=sprite;image.color=color;image.raycastTarget=false;return image;
    }
    private static TMP_Text Label(string name,Transform parent,string text,int size,float x,float y,float w,float h)
    {
        var r=Rect(name,parent);Place(r,x,y,w,h);var label=r.gameObject.AddComponent<TextMeshProUGUI>();
        label.font=GameFontBuilder.EnsureFont();
        label.text=text;label.fontSize=size;label.color=new Color(1f,.94f,.82f);label.raycastTarget=false;
        label.textWrappingMode=TextWrappingModes.NoWrap;return label;
    }
}

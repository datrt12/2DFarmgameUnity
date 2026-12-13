using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Builds editable UI in the open scene, preserving the existing gameplay controller references.</summary>
public static class FarmInventoryUIDesigner
{
    private const string Folder = "Assets/UI/FarmTheme";
    private static readonly Color Ink = C("49392E"), Muted = C("746047"), Cream = C("FFF0D2");
    private static TMP_FontAsset font;
    private static Sprite wood, paper, slot, selected, inset, bag;

    [MenuItem("FarmGame/UI/Apply Farm Inventory Theme")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Use Edit Mode.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != "Assets/Vung1.unity") throw new InvalidOperationException("Open Vung1 first.");
        System.IO.Directory.CreateDirectory("Temp/FarmUI");
        if (!System.IO.File.Exists("Temp/FarmUI/Vung1.before-ui.unity"))
            EditorSceneManager.SaveScene(scene,"Temp/FarmUI/Vung1.before-ui.unity",true);
        System.IO.Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        wood = Frame("WalnutFrame", C("3B2923"),C("B57D45"),C("64432F"),C("8E603C"));
        paper = Frame("ParchmentPanel", C("69472E"),C("EBC58A"),C("B88B55"),C("F5E4C2"));
        slot = StarterSprite("hotbar_slot");
        inset = Frame("InsetPanel", C("BE9867"),C("E7CCA2"),C("C8A776"),C("EAD3AC"));
        selected = Selection(); bag = Backpack(); font = Font();

        var hotbar = Object.FindObjectsByType<HotbarUI>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(c=>c.name=="HotbarController");
        var inventoryUI = Object.FindObjectsByType<InventoryUI>(FindObjectsInactive.Include,FindObjectsSortMode.None).First();
        var hs = new SerializedObject(hotbar); var inv = new SerializedObject(inventoryUI);
        var hotbarPanel = (GameObject)hs.FindProperty("hotbarPanel").objectReferenceValue;
        var inventoryPanel = (GameObject)inv.FindProperty("inventoryPanel").objectReferenceValue;
        var inventory = (Inventory)hs.FindProperty("inventory").objectReferenceValue;

        var previous = Object.FindObjectsByType<FarmInventoryPresentation>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault();
        // Detach original objects before replacing the generated layout.
        hotbar.transform.SetParent(null,true);inventoryUI.transform.SetParent(null,true);
        hotbarPanel.transform.SetParent(null,true);inventoryPanel.transform.SetParent(null,true);
        if(previous!=null) Object.DestroyImmediate(previous.gameObject);
        var hud = new GameObject("Farm Inventory HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas = hud.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=20;
        var scaler = hud.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1280,720);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        var presentation=hud.AddComponent<FarmInventoryPresentation>();
        var safe=Rect("Safe area",hud.transform);Stretch(safe);presentation.safeArea=safe;
        hotbar.transform.SetParent(hud.transform,false);inventoryUI.transform.SetParent(hud.transform,false);
        hotbarPanel.transform.SetParent(safe,false);inventoryPanel.transform.SetParent(safe,false);
        Clear(hotbarPanel);Clear(inventoryPanel);
        foreach(var duplicate in hotbarPanel.GetComponents<HotbarUI>()) Object.DestroyImmediate(duplicate);
        foreach(var layout in hotbarPanel.GetComponents<LayoutGroup>()) Object.DestroyImmediate(layout);
        foreach(var layout in inventoryPanel.GetComponents<LayoutGroup>()) Object.DestroyImmediate(layout);
        var oldImage=inventoryPanel.GetComponent<Image>();if(oldImage!=null) Object.DestroyImmediate(oldImage);

        var bar=(RectTransform)hotbarPanel.transform;
        bar.anchorMin=bar.anchorMax=new Vector2(.5f,0);bar.pivot=new Vector2(.5f,0);bar.anchoredPosition=new Vector2(0,18);bar.sizeDelta=new Vector2(610,116);bar.localScale=Vector3.one;
        ImageStyle(hotbarPanel,StarterSprite("hotbar_background"),Color.white,true);
        var caption=Text("Selected item",bar,"1  ·  Ô trống",14,Cream,18,7,480,20);
        caption.fontStyle=FontStyles.Bold;
        var hint=Text("Hotbar hint",bar,"1–6",12,C("D6B57F"),514,8,66,18);hint.alignment=TextAlignmentOptions.Center;
        var quick=new InventorySlotUI[6];var highlights=new GameObject[6];
        for(int i=0;i<6;i++) quick[i]=Slot(bar,i,true,18+i*80,30,72,out highlights[i]);
        var bagButton=Image("Open backpack",bar,wood,Color.white,518,30,72,72,true);
        var bagIcon=Image("Backpack icon",bagButton.transform,bag,Color.white,18,8,36,40,false);bagIcon.preserveAspect=true;
        Text("Backpack shortcut",bagButton.transform,"TAB",11,Cream,0,51,72,15).alignment=TextAlignmentOptions.Center;
        var open=bagButton.gameObject.AddComponent<Button>();TintButton(open);
        UnityEventTools.AddPersistentListener(open.onClick,inventoryUI.ToggleInventory);

        var overlay=(RectTransform)inventoryPanel.transform;Stretch(overlay);overlay.localScale=Vector3.one;
        var scrim=Image("Click outside to close",overlay,null,new Color(.12f,.16f,.14f,.48f),0,0,0,0,true);Stretch(scrim.rectTransform);
        var dismiss=scrim.gameObject.AddComponent<Button>();dismiss.transition=Selectable.Transition.None;
        UnityEventTools.AddBoolPersistentListener(dismiss.onClick,inventoryUI.SetOpen,false);
        var window=Image("Backpack window",overlay,paper,Color.white,0,0,870,644,true).rectTransform;
        window.anchorMin=window.anchorMax=new Vector2(.5f,.5f);window.pivot=new Vector2(.5f,.5f);window.anchoredPosition=Vector2.zero;
        var header=Image("Wooden title bar",window,wood,Color.white,10,10,850,68,false);
        Image("Backpack emblem",header.transform,bag,Color.white,17,14,34,38,false).preserveAspect=true;
        Text("Title",header.transform,"TÚI ĐỒ",28,Cream,65,8,400,34).fontStyle=FontStyles.Bold;
        Text("Subtitle",header.transform,"Mọi thứ cho một ngày ở nông trại",12,C("E7C99D"),66,43,500,17);
        var close=Image("Close button",header.transform,wood,Color.white,795,16,38,36,true).gameObject.AddComponent<Button>();TintButton(close);
        Text("Close label",close.transform,"×",25,Cream,0,0,38,36).alignment=TextAlignmentOptions.Center;
        UnityEventTools.AddBoolPersistentListener(close.onClick,inventoryUI.SetOpen,false);

        Text("Storage label",window,"VẬT PHẨM",16,Ink,28,96,300,24).fontStyle=FontStyles.Bold;
        var count=Text("Capacity",window,"0 / 20 ô",16,Muted,434,96,148,24);count.alignment=TextAlignmentOptions.Right;
        var slots=new InventorySlotUI[20];
        for(int i=0;i<20;i++) {GameObject unused;slots[i]=Slot(window,i,false,28+(i%5)*110,132+(i/5)*94,84,out unused);}
        Image("Divider",window,null,C("CEAD7D"),601,96,2,402,false);
        Text("Quick access tip",window,"Kéo thả để chuyển, đổi chỗ hoặc gộp vật phẩm",14,Muted,28,516,548,22);
        Text("Pointer tip",window,"Chọn ô · Q: thả 1 · Ctrl + Q: thả cả chồng",14,Muted,28,544,548,22);
        var footer=Image("Footer",window,inset,Color.white,20,596,830,32,false);
        Text("Footer hint",footer.transform,"TAB  Mở / đóng túi đồ                         ESC  Đóng",14,Muted,14,6,800,20);

        var details=Image("Item details",window,inset,Color.white,620,96,222,402,false).rectTransform;
        var well=Image("Icon display",details,slot,Color.white,75,16,72,72,false);
        var detailIcon=Image("Large item icon",well.transform,null,Color.white,12,12,48,48,false);detailIcon.enabled=false;detailIcon.preserveAspect=true;
        var name=Text("Item name",details,"Hành trang của bạn",20,Ink,14,102,194,52);name.fontStyle=FontStyles.Bold;name.alignment=TextAlignmentOptions.Center;name.textWrappingMode=TextWrappingModes.Normal;
        var kind=Text("Item category",details,"SẴN SÀNG CHO MỘT NGÀY MỚI",12,C("5A6841"),12,151,198,24);kind.alignment=TextAlignmentOptions.Center;
        var desc=Text("Description",details,"Rê chuột lên vật phẩm để xem thông tin.",14,Muted,16,179,190,150);desc.textWrappingMode=TextWrappingModes.Normal;
        var quantity=Text("Quantity",details,"20 ô chứa đồ",15,Ink,16,342,190,20);
        var price=Text("Sell price",details,"6 ô đầu dùng với phím 1–6",13,Muted,16,371,190,20);

        Array(hs,"hotbarSlots",quick);Array(hs,"highlightOverlays",highlights);hs.ApplyModifiedPropertiesWithoutUndo();
        Array(inv,"slots",slots);inv.ApplyModifiedPropertiesWithoutUndo();
        presentation.inventory=inventory;presentation.inventoryUI=inventoryUI;presentation.hotbar=hotbar;
        presentation.slots=slots;presentation.quickSlots=quick;presentation.usedSlots=count;presentation.selectedName=caption;
        presentation.detailIcon=detailIcon;presentation.itemName=name;presentation.itemKind=kind;presentation.itemDescription=desc;
        presentation.itemQuantity=quantity;presentation.itemPrice=price;
        inventoryPanel.SetActive(false);hotbarPanel.SetActive(true);highlights[0].SetActive(true);
        foreach(var child in hud.GetComponentsInChildren<Transform>(true)) child.gameObject.layer=LayerMask.NameToLayer("UI");
        CorrectIcons();
        EditorUtility.SetDirty(presentation);EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);Canvas.ForceUpdateCanvases();
        Debug.Log("Farm inventory UI applied: centered bottom hotbar, 20-slot backpack, consistent pixel icons.");
    }

    private static InventorySlotUI Slot(Transform parent,int index,bool hotbar,float x,float y,float size,out GameObject highlight)
    {
        var background=Image((hotbar?"Quick slot ":"Bag slot ")+(index+1),parent,slot,Color.white,x,y,size,size,true);
        var icon=Image("Item icon",background.transform,null,Color.white,0,0,48,48,false);
        icon.rectTransform.anchorMin=icon.rectTransform.anchorMax=new Vector2(.5f,.5f);icon.rectTransform.pivot=new Vector2(.5f,.5f);icon.rectTransform.anchoredPosition=new Vector2(0,-1);icon.preserveAspect=true;icon.enabled=false;
        if(index<6) Text("Key",background.transform,(index+1).ToString(),11,C("93734E"),7,5,18,16).fontStyle=FontStyles.Bold;
        var badge=Image("Quantity badge",background.transform,wood,Color.white,size-36,size-25,30,19,false);
        var amount=Text("Amount",badge.transform,"",13,Cream,0,0,30,19);amount.fontStyle=FontStyles.Bold;amount.alignment=TextAlignmentOptions.Center;
        badge.gameObject.SetActive(false);
        var focus=Image("Selected frame",background.transform,selected,Color.white,-3,-3,size+6,size+6,false);focus.gameObject.SetActive(false);highlight=focus.gameObject;
        var component=background.gameObject.AddComponent<InventorySlotUI>();component.SlotIndex=index;component.IsHotbar=hotbar;
        var so=new SerializedObject(component);so.FindProperty("icon").objectReferenceValue=icon;so.FindProperty("amountText").objectReferenceValue=amount;
        so.FindProperty("quantityBadge").objectReferenceValue=badge.gameObject;so.FindProperty("iconSize").floatValue=hotbar?44:48;so.ApplyModifiedPropertiesWithoutUndo();
        var focusSettings=new SerializedObject(component);focusSettings.FindProperty("focusFrame").objectReferenceValue=focus.gameObject;focusSettings.ApplyModifiedPropertiesWithoutUndo();
        return component;
    }

    public static string CapturePreview(string path,int width,int height)
    {
        var ui=Object.FindFirstObjectByType<FarmInventoryPresentation>();
        var canvas=ui.GetComponent<Canvas>();var scaler=ui.GetComponent<CanvasScaler>();
        var mode=canvas.renderMode;var camera=canvas.worldCamera;float distance=canvas.planeDistance;
        var go=new GameObject("Temporary UI preview camera");var preview=go.AddComponent<Camera>();
        preview.CopyFrom(Camera.main);preview.transform.SetPositionAndRotation(Camera.main.transform.position,Camera.main.transform.rotation);
        var render=new RenderTexture(width,height,24);var before=RenderTexture.active;var texture=new Texture2D(width,height,TextureFormat.RGB24,false);
        try
        {
            preview.targetTexture=render;
            preview.cullingMask &= ~(1<<LayerMask.NameToLayer("UI"));preview.Render();
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=preview;canvas.planeDistance=1;
            preview.cullingMask=1<<LayerMask.NameToLayer("UI");preview.clearFlags=CameraClearFlags.Depth;
            scaler.SendMessage("Update");Canvas.ForceUpdateCanvases();preview.Render();
            RenderTexture.active=render;texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));System.IO.File.WriteAllBytes(path,texture.EncodeToPNG());
            return path;
        }
        finally
        {
            canvas.renderMode=mode;canvas.worldCamera=camera;canvas.planeDistance=distance;RenderTexture.active=before;
            preview.targetTexture=null;Object.DestroyImmediate(go);Object.DestroyImmediate(render);Object.DestroyImmediate(texture);
            scaler.SendMessage("Update");Canvas.ForceUpdateCanvases();
        }
    }
    private static void CorrectIcons()
    {
        foreach(var guid in AssetDatabase.FindAssets("t:ItemData",new[]{"Assets/Data/Item"}))
        {
            var item=AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
            if(item.name=="Carrot") item.icon=StarterSprite("carrot");
            if(item.name=="BeetrootSeed") item.icon=AssetDatabase.LoadAllAssetsAtPath("Assets/nong-pham/beetroot_00.png").OfType<Sprite>().FirstOrDefault();
            if(item.icon!=null && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(item.icon)) is TextureImporter texture)
            {
                if(texture.filterMode!=FilterMode.Point || texture.textureCompression!=TextureImporterCompression.Uncompressed)
                {texture.filterMode=FilterMode.Point;texture.textureCompression=TextureImporterCompression.Uncompressed;texture.SaveAndReimport();}
            }
            EditorUtility.SetDirty(item);
        }
    }
    public static Sprite StarterSprite(string name) =>
        AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Titemap/CocotasFarm_Starter/png/" + name + ".png");

    private static TMP_FontAsset Font()
    {
        return GameFontBuilder.EnsureFont();
    }
    private static void Clear(GameObject go)
    {
        for(int i=go.transform.childCount-1;i>=0;i--) Object.DestroyImmediate(go.transform.GetChild(i).gameObject);
    }
    private static RectTransform Rect(string name,Transform parent)
    {
        var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);return go.GetComponent<RectTransform>();
    }
    private static void Stretch(RectTransform r)
    {
        r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.pivot=new Vector2(.5f,.5f);r.offsetMin=r.offsetMax=Vector2.zero;
    }
    private static void Place(RectTransform r,float x,float y,float width,float height)
    {
        r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(width,height);
    }
    private static Image Image(string name,Transform parent,Sprite sprite,Color color,float x,float y,float width,float height,bool raycast)
    {
        var r=Rect(name,parent);Place(r,x,y,width,height);return ImageStyle(r.gameObject,sprite,color,raycast);
    }
    private static Image ImageStyle(GameObject go,Sprite sprite,Color color,bool raycast)
    {
        var image=go.GetComponent<Image>();if(image==null)image=go.AddComponent<Image>();image.sprite=sprite;image.color=color;
        image.type=sprite!=null&&sprite.border.sqrMagnitude>0?UnityEngine.UI.Image.Type.Sliced:UnityEngine.UI.Image.Type.Simple;image.raycastTarget=raycast;return image;
    }
    private static TMP_Text Text(string name,Transform parent,string text,float size,Color color,float x,float y,float width,float height)
    {
        var r=Rect(name,parent);Place(r,x,y,width,height);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=text;
        t.fontSize=size;t.color=color;t.alignment=TextAlignmentOptions.Left;t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;
        return t;
    }
    private static void Array(SerializedObject so,string name,System.Collections.IEnumerable objects)
    {
        var list=objects.Cast<Object>().ToArray();var p=so.FindProperty(name);p.arraySize=list.Length;
        for(int i=0;i<list.Length;i++)p.GetArrayElementAtIndex(i).objectReferenceValue=list[i];
    }
    private static void TintButton(Button button)
    {
        var colors=button.colors;colors.highlightedColor=C("FFE4AC");colors.pressedColor=C("D3A66A");colors.selectedColor=Color.white;colors.fadeDuration=.08f;button.colors=colors;
    }
    private static Color C(string hex) {ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
    private static Sprite Frame(string name,Color edge,Color light,Color dark,Color fill)
    {
        return Texture(name,32,(x,y)=>
        {
            int d=Mathf.Min(x,y,31-x,31-y);if(d<1)return edge;if(d<3)return y>16||x<16?light:dark;
            if(d==3)return edge;if(d==4)return light;return fill;
        },new Vector4(6,6,6,6));
    }
    private static Sprite Selection()
    {
        return Texture("SelectedSlot",32,(x,y)=>
        {
            int d=Mathf.Min(x,y,31-x,31-y);if(d>4)return Color.clear;
            if(d<1)return C("6B4324");if(d<3)return C("FFCE65");if(d==3)return C("FFF3B3");return C("C58033");
        },new Vector4(6,6,6,6));
    }
    private static Sprite Backpack()
    {
        return Texture("Backpack",32,(x,y)=>
        {
            bool handle=x>=11&&x<=20&&y>=26&&y<=30;
            bool body=x>=5&&x<=26&&y>=3&&y<=26;
            if(handle&&!body)return x==11||x==20||y==30?C("4A3025"):C("A27042");
            if(!body)return Color.clear;
            if(x==5||x==26||y==3||y==26)return C("493027");
            if(y>=19)return y==19?C("704627"):C("D2A462");
            if(x>=10&&x<=21&&y>=6&&y<=15)return x==10||x==21||y==6||y==15?C("704627"):C("BB874C");
            if(x==15||x==16)return C("E8C782");return C("A87540");
        },Vector4.zero);
    }
    private static Sprite Texture(string name,int size,Func<int,int,Color> paint,Vector4 border)
    {
        string path=Folder+"/"+name+".png";
        if(AssetDatabase.LoadAssetAtPath<Sprite>(path)!=null)return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);var pixels=new Color[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)pixels[y*size+x]=paint(x,y);
        texture.SetPixels(pixels);texture.Apply();System.IO.File.WriteAllBytes(path,texture.EncodeToPNG());Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=100;
        importer.spriteBorder=border;importer.filterMode=FilterMode.Point;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=false;
        importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}

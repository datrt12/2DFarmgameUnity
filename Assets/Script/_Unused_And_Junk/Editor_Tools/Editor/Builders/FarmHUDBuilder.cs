using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class FarmHUDBuilder
{
    static FarmHUDBuilder(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        if(!File.Exists("Temp/hud-build.request"))return;
        File.Delete("Temp/hud-build.request");
        try{Apply();File.WriteAllText("Docs/HUD/build-result.txt","PASS: HUD prefab authored; scene hotbar migrated to 7 slots.");}
        catch(Exception e){File.WriteAllText("Docs/HUD/build-result.txt",e.ToString());Debug.LogException(e);}
    }
    [MenuItem("FarmGame/UI/Build Complete HUD")]
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new Exception("Edit mode required");
        Directory.CreateDirectory("Docs/HUD");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Vung1.unity")throw new Exception("Open Vung1 to migrate the authored inventory safely.");
        if(!File.Exists("Docs/HUD/Vung1.before-hud.unity"))EditorSceneManager.SaveScene(scene,"Docs/HUD/Vung1.before-hud.unity",true);
        Sprite Asset(string path)=>AssetDatabase.LoadAssetAtPath<Sprite>(path);
        var wood=Asset("Assets/UI/FarmTheme/WalnutFrame.png");
        var paper=Asset("Assets/UI/FarmTheme/ParchmentPanel.png");
        var inset=Asset("Assets/UI/FarmTheme/InsetPanel.png");
        var font=GameFontBuilder.EnsureFont();
        var book=Import("Assets/UI/Book_JE2_BE2.png");var arrow=Import("Assets/UI/arrow_chevron_down.png");
        var circle=Circle("HUDCircle",false);var ring=Circle("HUDRing",true);
        var presentation=Object.FindFirstObjectByType<FarmInventoryPresentation>();
        if(presentation==null)throw new Exception("Existing inventory presentation missing");
        var hot=presentation.hotbar;var so=new SerializedObject(hot);
        var panel=(GameObject)so.FindProperty("hotbarPanel").objectReferenceValue;
        var bar=(RectTransform)panel.transform;
        bar.anchorMin=bar.anchorMax=new Vector2(0,1);bar.pivot=new Vector2(0,1);bar.anchoredPosition=new Vector2(18,-194);bar.sizeDelta=new Vector2(96,700);
        panel.GetComponent<Image>().sprite=wood;
        var quick=presentation.quickSlots.ToList();
        if(quick.Count==6){var seventh=Object.Instantiate(quick[5],bar);seventh.name="Quick slot 7";seventh.SlotIndex=6;seventh.GetComponentsInChildren<TMP_Text>(true).First(t=>t.name=="Key").text="7";quick.Add(seventh);}
        foreach(Transform child in bar)if(child.GetComponent<InventorySlotUI>()==null)child.gameObject.SetActive(false);
        for(int i=0;i<quick.Count;i++)
        {
            var r=(RectTransform)quick[i].transform;r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.sizeDelta=new Vector2(76,76);r.anchoredPosition=new Vector2(10,-12-i*98);
            var ss=new SerializedObject(quick[i]);ss.FindProperty("iconSize").floatValue=48;ss.ApplyModifiedPropertiesWithoutUndo();
            var hover=quick[i].GetComponent<HUDSlotTooltip>();if(hover==null)hover=quick[i].gameObject.AddComponent<HUDSlotTooltip>();
        }
        var slots=so.FindProperty("hotbarSlots");var highlights=so.FindProperty("highlightOverlays");slots.arraySize=highlights.arraySize=7;
        for(int i=0;i<7;i++){slots.GetArrayElementAtIndex(i).objectReferenceValue=quick[i];highlights.GetArrayElementAtIndex(i).objectReferenceValue=quick[i].transform.Find("Selected frame").gameObject;}
        so.ApplyModifiedPropertiesWithoutUndo();presentation.quickSlots=quick.ToArray();
        // Preserve the existing backpack size in screen pixels when changing its reference canvas.
        var scale=presentation.GetComponent<CanvasScaler>();scale.referenceResolution=new Vector2(1920,1080);scale.screenMatchMode=CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;scale.matchWidthOrHeight=.5f;
        var inv=new SerializedObject(presentation.inventoryUI);var bag=(GameObject)inv.FindProperty("inventoryPanel").objectReferenceValue;
        var bagWindow=bag.transform.Find("Backpack window");if(bagWindow!=null)bagWindow.localScale=Vector3.one*1.35f;
        EditorUtility.SetDirty(presentation);
        var previous=Object.FindFirstObjectByType<PlayerHUDController>();if(previous!=null)Object.DestroyImmediate(previous.gameObject);
        var go=new GameObject("Player HUD",typeof(RectTransform));var hud=go.AddComponent<PlayerHUDController>();
        hud.wood=wood;hud.paper=paper;hud.inset=inset;hud.font=font;hud.book=book;hud.circle=circle;hud.ring=ring;
        var player=Object.FindFirstObjectByType<PlayerMovement>();
        hud.avatar=player.transform.Find("Visual/Body")?.GetComponent<SpriteRenderer>()?.sprite ?? player.GetComponentInChildren<SpriteRenderer>().sprite;
        hud.Build();hud.guide.transform.parent.GetComponent<Image>().enabled=false;hud.mapWindow.transform.parent.GetComponent<Image>().enabled=false;
        var manager=go.AddComponent<WorldItemIndicatorManager>();manager.arrowSprite=arrow;
        PrefabUtility.SaveAsPrefabAsset(go,"Assets/Resources/PlayerHUD.prefab");Object.DestroyImmediate(go);
        PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PlayerHUD.prefab"));
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        Debug.Log("HUD authored: character, 7 quick slots, circular live map, guide and pickup indicators.");
    }
    static Sprite Import(string path)
    {
        var t=(TextureImporter)AssetImporter.GetAtPath(path);t.textureType=TextureImporterType.Sprite;t.spriteImportMode=SpriteImportMode.Single;t.filterMode=FilterMode.Point;t.textureCompression=TextureImporterCompression.Uncompressed;t.mipmapEnabled=false;t.spritePixelsPerUnit=32;t.alphaIsTransparency=true;t.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    static Sprite Circle(string name,bool ring)
    {
        const int n=96;var t=new Texture2D(n,n,TextureFormat.RGBA32,false);var colors=new Color[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
        {float d=Vector2.Distance(new Vector2(x+.5f,y+.5f),Vector2.one*48);colors[y*n+x]=d>47||ring&&d<42?Color.clear:ring?(d>45?new Color(.24f,.14f,.1f):d>43?new Color(.89f,.64f,.32f):new Color(.43f,.26f,.14f)):Color.white;}
        t.SetPixels(colors);t.Apply();string path="Assets/UI/FarmTheme/"+name+".png";File.WriteAllBytes(path,t.EncodeToPNG());Object.DestroyImmediate(t);AssetDatabase.ImportAsset(path);return Import(path);
    }
}

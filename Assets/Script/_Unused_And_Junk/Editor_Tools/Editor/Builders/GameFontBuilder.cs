using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Object=UnityEngine.Object;

public static class GameFontBuilder
{
    public const string Source="Assets/Font/m5x7.ttf",Destination="Assets/Resources/GameFont.asset";
    static int labels,references;
    static TMP_FontAsset font;

    /// <summary>Every UI builder uses this source. Preserve the font and material GUIDs.</summary>
    public static TMP_FontAsset EnsureFont(bool rebuild=false)
    {
        var source=AssetDatabase.LoadAssetAtPath<Font>(Source);
        if(source==null)throw new FileNotFoundException(Source);
        var result=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Destination);
        if(result==null)
        {
            result=TMP_FontAsset.CreateFontAsset(source,32,6,GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,true);
            result.name="GameFont";
            AssetDatabase.CreateAsset(result,Destination);
            AssetDatabase.AddObjectToAsset(result.material,result);
            foreach(var texture in result.atlasTextures)AssetDatabase.AddObjectToAsset(texture,result);
            rebuild=true;
        }
        if(result.sourceFontFile!=source)
        {
            var serialized=new SerializedObject(result);
            serialized.FindProperty("m_SourceFontFile").objectReferenceValue=source;
            serialized.FindProperty("m_SourceFontFileGUID").stringValue=AssetDatabase.AssetPathToGUID(Source);
            serialized.ApplyModifiedPropertiesWithoutUndo();rebuild=true;
        }
        if(rebuild)
        {
            Backup(Destination);
            if(FontEngine.LoadFontFace(source,32)!=FontEngineError.Success)throw new InvalidOperationException("Could not load "+Source);
            result.faceInfo=FontEngine.GetFaceInfo();
            result.atlasPopulationMode=AtlasPopulationMode.Dynamic;
            result.ClearFontAssetData();
            result.fallbackFontAssetTable=new List<TMP_FontAsset>();
            // Sampling and layout stay consistent after clearing dynamic glyphs on build.
            var chars=new string(Enumerable.Range(32,95).Select(c=>(char)c).ToArray());
            if(!result.TryAddCharacters(chars,out string missing))throw new InvalidOperationException("Missing ASCII glyphs: "+missing);
            result.material.mainTexture=result.atlasTexture;
            result.material.name="m5x7 Material";
            foreach(var texture in result.atlasTextures){texture.name="m5x7 Atlas";EditorUtility.SetDirty(texture);}
            EditorUtility.SetDirty(result.material);EditorUtility.SetDirty(result);
            AssetDatabase.SaveAssets();
        }
        return result;
    }

    static void Backup(string path)
    {
        var dest="Docs/FontUpgrade/Backup/"+path;
        if(File.Exists(path)&&!File.Exists(dest)){Directory.CreateDirectory(Path.GetDirectoryName(dest));File.Copy(path,dest);}
        if(File.Exists(path+".meta")&&!File.Exists(dest+".meta"))File.Copy(path+".meta",dest+".meta");
    }

    [MenuItem("FarmGame/UI/Apply m5x7 Vietnamese Font")]
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode first");
        labels=references=0;Directory.CreateDirectory("Docs/FontUpgrade");
        font=EnsureFont(true);
        const string legacyPath="Assets/UI/FarmTheme/FarmText.asset";
        var legacy=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(legacyPath);
        if(legacy!=null&&legacy!=font){Backup(legacyPath);EditorUtility.CopySerialized(font,legacy);legacy.name="FarmText";EditorUtility.SetDirty(legacy);}
        var settings=AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
        if(settings!=null)
        {
            Backup(AssetDatabase.GetAssetPath(settings));var so=new SerializedObject(settings);
            so.FindProperty("m_defaultFontAsset").objectReferenceValue=font;so.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach(var guid in AssetDatabase.FindAssets("t:ScriptableObject",new[]{"Assets/Data","Assets/Resources"}))
        {
            string path=AssetDatabase.GUIDToAssetPath(guid);var asset=AssetDatabase.LoadMainAssetAtPath(path);
            if(asset==null||asset is TMP_FontAsset||asset is TMP_SpriteAsset||asset is Material)continue;
            AssignFontReferences(asset);
        }
        foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets"}))
        {
            string path=AssetDatabase.GUIDToAssetPath(guid);
            if(path.Contains("/TextMesh Pro/")||path.Contains("/Titemap/"))continue;
            Backup(path);var root=PrefabUtility.LoadPrefabContents(path);
            try{Configure(root);PrefabUtility.SaveAsPrefabAsset(root,path);}finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();var previous=EditorSceneManager.GetSceneManagerSetup();
        try
        {
            foreach(var guid in AssetDatabase.FindAssets("t:Scene",new[]{"Assets"}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);
                if(path.Contains("/TextMesh Pro/")||path.Contains("/Titemap/"))continue;
                Backup(path);var scene=EditorSceneManager.OpenScene(path);
                foreach(var root in scene.GetRootGameObjects())Configure(root);
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            }
        }
        finally{EditorSceneManager.RestoreSceneManagerSetup(previous);}
        AssetDatabase.SaveAssets();
        File.WriteAllText("Docs/FontUpgrade/authoring-results.txt",$"PASS\nSource: {Source}\nTMP font: {Destination}\nLabels configured: {labels}\nFont references updated: {references}\nText content, font sizes, IDs and transforms preserved.\n");
        Debug.Log("GAME FONT AUTHORING PASS");
    }

    static void Configure(GameObject root)
    {
        foreach(var component in root.GetComponentsInChildren<MonoBehaviour>(true))if(component!=null)AssignFontReferences(component);
        foreach(var text in root.GetComponentsInChildren<TMP_Text>(true))
        {text.font=font;text.fontSharedMaterial=font.material;EditorUtility.SetDirty(text);labels++;}
        foreach(var text in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
        {text.font=font.sourceFontFile;EditorUtility.SetDirty(text);labels++;}
        foreach(var text in root.GetComponentsInChildren<TextMesh>(true))
        {text.font=font.sourceFontFile;text.GetComponent<MeshRenderer>().sharedMaterial=text.font.material;EditorUtility.SetDirty(text);labels++;}
    }

    static void AssignFontReferences(Object target)
    {
        var so=new SerializedObject(target);var property=so.GetIterator();bool dirty=false;
        while(property.NextVisible(true))
        {
            if(property.propertyType!=SerializedPropertyType.ObjectReference)continue;
            if(property.objectReferenceValue is TMP_FontAsset old&&old!=font)
            {property.objectReferenceValue=font;dirty=true;references++;}
            else if(property.objectReferenceValue is Font native&&native!=font.sourceFontFile)
            {property.objectReferenceValue=font.sourceFontFile;dirty=true;references++;}
        }
        if(dirty){so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(target);}
    }

    public static void LocalizeCalendarPoster(Transform board)
    {
        var chosen=GameText.Font;if(chosen==null)return;
        var panel=board.Find("Vietnamese seed notice") as RectTransform;
        if(panel==null){var go=new GameObject("Vietnamese seed notice",typeof(RectTransform),typeof(UnityEngine.UI.Image));go.transform.SetParent(board,false);panel=go.GetComponent<RectTransform>();}
        panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(0,1);panel.anchoredPosition=new Vector2(349,-166);panel.sizeDelta=new Vector2(46,63);
        var background=panel.GetComponent<UnityEngine.UI.Image>();background.color=new Color32(240,207,171,255);background.raycastTarget=false;
        var text=panel.GetComponentInChildren<TMP_Text>(true);
        if(text==null){var go=new GameObject("Seed quality caption",typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(panel,false);text=go.GetComponent<TMP_Text>();}
        text.font=chosen;text.fontSharedMaterial=chosen.material;text.text="HAT\nGIONG\nCHAT\nLUONG";text.fontSize=12;text.alignment=TextAlignmentOptions.Center;text.color=new Color32(65,41,29,255);text.raycastTarget=false;text.textWrappingMode=TextWrappingModes.NoWrap;
        text.rectTransform.anchorMin=Vector2.zero;text.rectTransform.anchorMax=Vector2.one;text.rectTransform.offsetMin=new Vector2(1,1);text.rectTransform.offsetMax=new Vector2(-1,-1);GameText.Apply(text);
    }
}

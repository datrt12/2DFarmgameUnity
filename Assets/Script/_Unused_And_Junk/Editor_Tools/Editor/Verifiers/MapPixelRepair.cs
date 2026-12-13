using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object=UnityEngine.Object;

public static class MapPixelRepair
{
    public static void RebuildAndApply(){TownBuilderEditor.Build();Apply();}
    public static void RestoreSpringAndValidate()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Vung2.unity");
        var controller=Object.FindFirstObjectByType<TownSeasonController>();controller.ApplySeason(SeasonType.Spring);
        EditorUtility.SetDirty(controller);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        TownBuilderEditor.Validate();
    }
    [Serializable] class Audit { public List<string> scenes=new(); public List<string> changedTextures=new(); public List<string> inspectedTextures=new(); }
    public static void Apply()
    {
        Directory.CreateDirectory("Docs/Town/PixelFixBackup/Imports");var result=new Audit();var textures=new HashSet<string>();
        foreach(string path in new[]{"Assets/Vung1.unity","Assets/Vung2.unity","Assets/Scenes/Vung2.unity"})
        {
            var scene=EditorSceneManager.OpenScene(path);int fixedCount=0,checkedCount=0;
            foreach(var map in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                var tiles=new TileBase[map.GetUsedTilesCount()];map.GetUsedTilesNonAlloc(tiles);
                foreach(var tile in tiles.OfType<Tile>())if(tile.sprite!=null)textures.Add(AssetDatabase.GetAssetPath(tile.sprite));
            }
            foreach(var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(r.sprite==null||r.GetComponentInParent<Canvas>()!=null||r.GetComponentInParent<Animator>()!=null||r.GetComponentInParent<Rigidbody2D>()!=null)continue;
                string label=r.name.ToLowerInvariant();if(label.Contains("shadow")||label.Contains("light")||label.Contains("cursor"))continue;
                string source=AssetDatabase.GetAssetPath(r.sprite);
                if(!source.StartsWith("Assets/Titemap/")&&!source.StartsWith("Assets/Art/TownGenerated/")&&!source.StartsWith("Assets/Art/FarmDesign/"))continue;
                textures.Add(source);checkedCount++;
                if(Mathf.Abs(Mathf.Abs(r.transform.lossyScale.x)-Mathf.Abs(r.transform.lossyScale.y))>.0001f)
                {
                    Vector2 size=r.bounds.size;var feet=r.bounds.center-new Vector3(0,size.y/2,0);PixelArtGeometry.Fit(r,size,feet);fixedCount++;
                }
            }
            result.scenes.Add(path+": "+checkedCount+" environment sprites inspected; "+fixedCount+" nonuniform transforms repaired");
            if(fixedCount>0){EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);}
        }
        foreach(string path in textures)
        {
            if(!path.StartsWith("Assets/Titemap/")&&!path.StartsWith("Assets/Art/TownGenerated/")&&!path.StartsWith("Assets/Art/FarmDesign/"))continue;
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;if(importer==null)continue;
            result.inspectedTextures.Add(path);
            if(importer.filterMode==FilterMode.Point && !importer.mipmapEnabled && importer.textureCompression==TextureImporterCompression.Uncompressed && Mathf.Approximately(importer.spritePixelsPerUnit,16))continue;
            string meta=path+".meta";if(File.Exists(meta))File.Copy(meta,"Docs/Town/PixelFixBackup/Imports/"+meta.Replace('/','_'),true);
            importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.spritePixelsPerUnit=16;importer.SaveAndReimport();result.changedTextures.Add(path);
        }
        AssetDatabase.SaveAssets();EditorSceneManager.OpenScene("Assets/Vung2.unity");
        File.WriteAllText("Docs/Town/pixel-map-audit.json",JsonUtility.ToJson(result,true));
        Debug.Log("MAP PIXEL AUDIT PASS: "+result.inspectedTextures.Count+" source textures checked");
    }
}

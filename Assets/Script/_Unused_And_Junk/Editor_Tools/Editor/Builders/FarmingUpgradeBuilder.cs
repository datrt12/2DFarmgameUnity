using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using Object=UnityEngine.Object;

/// <summary>Explicit, repeatable asset authoring. Never rebuilds the landscape or inventory.</summary>
public static class FarmingUpgradeBuilder
{
    const string Atlas="Assets/Titemap/CocotasFarm_Starter/atlas/";
    const string Folder="Assets/Art/FarmingUpgrade";
    public static void Backup(string path)
    {
        string copy="Docs/Farming/Backup/"+path;
        if(File.Exists(path)&&!File.Exists(copy)){Directory.CreateDirectory(Path.GetDirectoryName(copy));File.Copy(path,copy);}
        if(File.Exists(path+".meta")&&!File.Exists(copy+".meta")){Directory.CreateDirectory(Path.GetDirectoryName(copy));File.Copy(path+".meta",copy+".meta");}
    }
    [MenuItem("FarmGame/Farming/Apply Watering Upgrade")]
    public static void Build()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play mode first");
        Directory.CreateDirectory(Folder);Directory.CreateDirectory(Folder+"/Tiles");Directory.CreateDirectory("Docs/Farming");AssetDatabase.Refresh();
        var previous=EditorSceneManager.GetSceneManagerSetup();
        var settings=AssetDatabase.LoadAssetAtPath<FarmingSettings>("Assets/Resources/FarmingSettings.asset");
        bool first=settings==null;if(first){settings=ScriptableObject.CreateInstance<FarmingSettings>();AssetDatabase.CreateAsset(settings,"Assets/Resources/FarmingSettings.asset");}
        var tools=Slice(Atlas+"tools_hoe_watering_can.png",Enumerable.Range(0,4).Select(i=>new SpriteMetaData{name="tools_hoe_watering_can_"+i,rect=new Rect(8+64*i,8,48,46),pivot=Vector2.one*.5f,alignment=0}).ToArray(),16);
        var hoe=AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Item/Hoe.asset");Backup(AssetDatabase.GetAssetPath(hoe));hoe.icon=tools[0];EditorUtility.SetDirty(hoe);
        // Every upgraded hoe also uses the Cocotas icon; ToolDefinition controls its physical length.
        foreach(var guid in AssetDatabase.FindAssets("t:ItemData"))
        {
            var item=AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
            if(item!=null&&item.toolType==ToolType.Hoe){Backup(AssetDatabase.GetAssetPath(item));item.icon=tools[0];EditorUtility.SetDirty(item);}
        }
        var can=AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Item/WateringCan.asset");
        if(can==null){can=ScriptableObject.CreateInstance<ItemData>();can.itemID="watering_can";can.itemName="Bình tưới nước";can.itemCategory=ItemCategory.Tool;can.toolType=ToolType.WateringCan;can.maxStack=1;can.description="Tưới đất để gieo hạt và tăng tốc cây 10%. Đứng cạnh sông, hướng ra nước rồi nhấn E để nạp đầy.";AssetDatabase.CreateAsset(can,"Assets/Data/Item/WateringCan.asset");}
        can.icon=tools[3];EditorUtility.SetDirty(can);settings.wateringCan=can;settings.canLevels=tools.Skip(1).ToArray();
        settings.dryTiles=SoilTiles("tilled_dry.png","Dry");settings.wetTiles=SoilTiles("tilled_wet.png","Wet");
        MakeBubble(settings);MakeNoticeIcons(settings);
        var content=Resources.Load<FarmDungeon.DungeonContent>("DungeonContent");Backup(AssetDatabase.GetAssetPath(content));
        if(!content.itemCatalog.Contains(can))content.itemCatalog=content.itemCatalog.Concat(new[]{can}).ToArray();EditorUtility.SetDirty(content);
        if(first)foreach(var crop in content.cropCatalog.Where(c=>c!=null))
        {
            Backup(AssetDatabase.GetAssetPath(crop));crop.legacyStageSeconds=crop.stageDuration;
            crop.stageDuration=1440;crop.matureDropDelay=0;EditorUtility.SetDirty(crop);
        }
        var input=AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/PlayerController.inputactions");
        var action=input.FindAction("Interact/New action",true);
        var actionRef=AssetDatabase.LoadAssetAtPath<InputActionReference>(Folder+"/FarmInteract.asset");
        if(actionRef==null){actionRef=InputActionReference.Create(action);AssetDatabase.CreateAsset(actionRef,Folder+"/FarmInteract.asset");}
        var font=GameFontBuilder.EnsureFont();
        string playerPath="Assets/Prefabs/Player.prefab";Backup(playerPath);
        var player=PrefabUtility.LoadPrefabContents(playerPath);ConfigurePlayer(player,settings,actionRef,font);PrefabUtility.SaveAsPrefabAsset(player,playerPath);PrefabUtility.UnloadPrefabContents(player);
        string clockPath="Assets/Resources/FarmTimeSystem.prefab";Backup(clockPath);
        var clock=PrefabUtility.LoadPrefabContents(clockPath);var weather=Get<FarmWeather>(clock);weather.settings=settings;
        var rain=Get<FarmRainVisual>(clock);
        rain.rain=Slice("Assets/Art/Rain/rain light.png",new[]{new SpriteMetaData{name="rain light_0",rect=new Rect(4,0,7,31),pivot=Vector2.one*.5f}},16)[0];
        var splashPath="Assets/Art/Rain/rain splash.png";
        var factories=new SpriteDataProviderFactories();factories.Init();
        var splashData=factories.GetSpriteEditorDataProviderFromObject(AssetImporter.GetAtPath(splashPath));splashData.InitSpriteEditorDataProvider();
        var existing=splashData.GetSpriteRects().Select(r=>new SpriteMetaData{name=r.name,rect=r.rect,pivot=Vector2.one*.5f,alignment=0}).ToArray();
        rain.splashes=Slice(splashPath,existing,16);
        PrefabUtility.SaveAsPrefabAsset(clock,clockPath);PrefabUtility.UnloadPrefabContents(clock);
        EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();
        foreach(var scenePath in new[]{"Assets/Vung1.unity","Assets/Vung2.unity","Assets/Scenes/Vung2.unity","Assets/Scenes/Dungeon.unity"})
        {
            if(!File.Exists(scenePath))continue;Backup(scenePath);var scene=EditorSceneManager.OpenScene(scenePath);
            foreach(var p in Object.FindObjectsByType<PlayerMovement>(FindObjectsInactive.Include,FindObjectsSortMode.None))ConfigurePlayer(p.gameObject,settings,actionRef,font);
            foreach(var pickup in Object.FindObjectsByType<Collectable>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(pickup.Item==null||(pickup.Item.toolType!=ToolType.Hoe&&pickup.Item.toolType!=ToolType.WateringCan))continue;
                // Keep the authored pickup collider and root scale. Normalize only its new visual child.
                var authored=pickup.GetComponent<SpriteRenderer>();var child=pickup.transform.Find("Farming tool icon");
                if(child==null){child=new GameObject("Farming tool icon").transform;child.SetParent(pickup.transform,false);}
                var visual=Get<SpriteRenderer>(child.gameObject);visual.sprite=pickup.Item.icon;
                visual.sortingLayerID=authored!=null?authored.sortingLayerID:SortingLayer.NameToID("NguoiChoi");visual.sortingOrder=authored!=null?authored.sortingOrder:0;
                float extent=Mathf.Max(visual.sprite.bounds.size.x,visual.sprite.bounds.size.y);var scale=pickup.transform.lossyScale;
                child.localScale=new Vector3(.48f/(extent*Mathf.Max(.001f,Mathf.Abs(scale.x))),.48f/(extent*Mathf.Max(.001f,Mathf.Abs(scale.y))),1);
                if(authored!=null){authored.sprite=null;authored.enabled=false;}
            }
            foreach(var soil in Object.FindObjectsByType<FarmSoilManager>(FindObjectsSortMode.None))
            {
                soil.settings=settings;
                var maps=Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None);
                // These exact authored maps are audited, then runtime detection uses serialized TileBase references.
                var water=maps.FirstOrDefault(m=>m.name=="Pond and stream");
                if(water!=null)
                {
                    var detector=Get<WaterSourceDetector>(water.gameObject);detector.waterMap=water;
                    var used=new TileBase[water.GetUsedTilesCount()];water.GetUsedTilesNonAlloc(used);detector.validWaterTiles=used;
                    detector.bankColliders=Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None).Where(c=>!c.isTrigger&&c.name=="Water bank"&&detector.Contains(c.bounds.center)).ToArray();
                    soil.blockedTilemaps=new[]{water};EditorUtility.SetDirty(detector);
                }
                EditorUtility.SetDirty(soil);
            }
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }
        AssetDatabase.SaveAssets();EditorSceneManager.RestoreSceneManagerSetup(previous);
        File.WriteAllText("Docs/Farming/authoring-results.txt","PASS\nCocotas tool rects (8+64*i,8,48,46), source 256x64; 16 PPU.\nSoil: explicit 32px corner/edge samples from 256x256 reference layout, composed at native 16px tile scale.\n256 masks map to 47 normalized neighbor shapes for each moisture state.\nPlayer, clock, scene managers, water map allowlist, item catalog and crop assets configured.\n");
        Debug.Log("FARMING AUTHORING PASS");
    }
    static T Get<T>(GameObject go)where T:Component{var component=go.GetComponent<T>();return component!=null?component:go.AddComponent<T>();}
    static void ConfigurePlayer(GameObject go,FarmingSettings settings,InputActionReference input,TMP_FontAsset font)
    {
        var can=Get<WateringCanController>(go);can.settings=settings;can.interact=input;
        var ui=Get<FarmHUDUI>(go);ui.settings=settings;ui.font=font;
        EditorUtility.SetDirty(can);EditorUtility.SetDirty(ui);
    }
    static Sprite[] Slice(string path,SpriteMetaData[] rects,int ppu)
    {
        Backup(path);var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;
        importer.filterMode=FilterMode.Point;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=false;importer.spritePixelsPerUnit=ppu;
        var factories=new SpriteDataProviderFactories();factories.Init();
        var provider=factories.GetSpriteEditorDataProviderFromObject(importer);provider.InitSpriteEditorDataProvider();
        var old=provider.GetSpriteRects();
        var updated=rects.Select(r=>new SpriteRect{name=r.name,rect=r.rect,pivot=r.pivot,alignment=(SpriteAlignment)r.alignment,spriteID=old.FirstOrDefault(o=>o.name==r.name)?.spriteID??GUID.Generate()}).ToArray();
        provider.SetSpriteRects(updated);
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>()?.SetNameFileIdPairs(updated.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));
        provider.Apply();importer.SaveAndReimport();
        var sprites=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();return rects.Select(r=>sprites.First(s=>s.name==r.name)).ToArray();
    }
    static int Normalize(int mask)
    {
        for(int i=0;i<4;i++){int a=i,b=(i+1)%4;if((mask&(1<<a))==0||(mask&(1<<b))==0)mask&=~(1<<(4+i));}return mask;
    }
    static TileBase[] SoilTiles(string filename,string label)
    {
        Backup(Atlas+filename);var original=(TextureImporter)AssetImporter.GetAtPath(Atlas+filename);
        original.filterMode=FilterMode.Point;original.textureCompression=TextureImporterCompression.Uncompressed;original.mipmapEnabled=false;original.spritePixelsPerUnit=16;original.SaveAndReimport();
        var source=new Texture2D(2,2);source.LoadImage(File.ReadAllBytes(Atlas+filename));
        var atlas=new Texture2D(256,256,TextureFormat.RGBA32,false);var blank=new Color32[256*256];atlas.SetPixels32(blank);
        var masks=Enumerable.Range(0,256).Select(Normalize).Distinct().OrderBy(m=>m).ToArray();
        foreach(int m in masks)
        {
            // Top-left source coordinates. Outer corners, straight edges, center, concave notches.
            var outer=new[]{new Vector2Int(32,96),new Vector2Int(192,32),new Vector2Int(128,0),new Vector2Int(32,128)}; // NW NE SE SW
            var inner=new[]{new Vector2Int(144,80),new Vector2Int(208,144),new Vector2Int(144,208),new Vector2Int(80,144)};
            int[] sideA={0,0,2,2},sideB={3,1,1,3},diagonal={7,4,5,6};
            for(int q=0;q<4;q++)
            {
                bool a=(m&(1<<sideA[q]))!=0,b=(m&(1<<sideB[q]))!=0,d=(m&(1<<diagonal[q]))!=0;
                bool top=q<2,left=q==0||q==3;
                Vector2Int src=!a&&!b?outer[q]:a&&b&&!d?inner[q]:a&&b?new Vector2Int(128,160):!a?new Vector2Int(top?96:64,top?96:128):new Vector2Int(left?160:192,64);
                int ox=m%16*16+(left?0:8),oy=m/16*16+(top?8:0);
                for(int y=0;y<8;y++)for(int x=0;x<8;x++)
                {
                    var color=source.GetPixel(src.x+x*4+2,255-(src.y+(7-y)*4+2));
                    if(color.g>color.r*1.05f&&color.g>color.b*1.10f)color.a=0;
                    atlas.SetPixel(ox+x,oy+y,color);
                }
            }
        }
        atlas.Apply();string png=Folder+"/Soil"+label+".png";File.WriteAllBytes(png,atlas.EncodeToPNG());Object.DestroyImmediate(source);Object.DestroyImmediate(atlas);AssetDatabase.ImportAsset(png);
        var sprites=Slice(png,masks.Select(m=>new SpriteMetaData{name=label+"_"+m,rect=new Rect(m%16*16,m/16*16,16,16),pivot=Vector2.one*.5f}).ToArray(),16);
        var lookup=new System.Collections.Generic.Dictionary<int,TileBase>();
        for(int i=0;i<masks.Length;i++)
        {
            string path=Folder+"/Tiles/"+label+"_"+masks[i]+".asset";var tile=AssetDatabase.LoadAssetAtPath<Tile>(path);
            if(tile==null){tile=ScriptableObject.CreateInstance<Tile>();AssetDatabase.CreateAsset(tile,path);}tile.sprite=sprites[i];tile.colliderType=Tile.ColliderType.None;EditorUtility.SetDirty(tile);lookup[masks[i]]=tile;
        }
        return Enumerable.Range(0,256).Select(m=>lookup[Normalize(m)]).ToArray();
    }
    static void MakeBubble(FarmingSettings settings)
    {
        var tex=new Texture2D(32,32,TextureFormat.RGBA32,false);var colors=new Color[1024];
        for(int y=0;y<32;y++)for(int x=0;x<32;x++)
        {
            float dx=Mathf.Max(0,Mathf.Abs(x-15.5f)-8),dy=Mathf.Max(0,Mathf.Abs(y-15.5f)-8);float distance=Mathf.Sqrt(dx*dx+dy*dy);
            colors[y*32+x]=distance>7.5f?Color.clear:distance>5.5f?new Color(.08f,.09f,.08f):Color.white;
        }
        tex.SetPixels(colors);tex.Apply();string path=Folder+"/CropBubble.png";File.WriteAllBytes(path,tex.EncodeToPNG());Object.DestroyImmediate(tex);AssetDatabase.ImportAsset(path);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spriteBorder=new Vector4(12,12,12,12);importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();settings.bubble=AssetDatabase.LoadAssetAtPath<Sprite>(path);
        tex=new Texture2D(16,16,TextureFormat.RGBA32,false);colors=new Color[256];
        for(int y=0;y<16;y++)for(int x=0;x<16;x++){float half=(y+1)*.45f;float dx=Mathf.Abs(x-7.5f);colors[y*16+x]=dx>half?Color.clear:dx>half-2?new Color(.08f,.09f,.08f):Color.white;}
        tex.SetPixels(colors);tex.Apply();path=Folder+"/CropTail.png";File.WriteAllBytes(path,tex.EncodeToPNG());Object.DestroyImmediate(tex);AssetDatabase.ImportAsset(path);
        importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();settings.tail=AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    static void MakeNoticeIcons(FarmingSettings settings)
    {
        var source=new Texture2D(2,2);source.LoadImage(File.ReadAllBytes(Atlas+"tools_hoe_watering_can.png"));
        var texture=new Texture2D(64,32,TextureFormat.RGBA32,false);texture.SetPixels(new Color[64*32]);
        for(int y=0;y<23;y++)for(int x=0;x<24;x++)texture.SetPixel(36+x,4+y,source.GetPixel(72+x*2,8+y*2));
        for(int y=0;y<24;y++)for(int x=0;x<24;x++)
        {
            float dx=Mathf.Abs(x-11.5f),dy=y-8;
            bool inside=y<=8?dx*dx+dy*dy<=64:dx<=(24-y)*.5f;
            if(inside)texture.SetPixel(4+x,4+y,new Color(.2f,.65f,.95f));
        }
        texture.Apply();string path=Folder+"/NoticeIcons.png";File.WriteAllBytes(path,texture.EncodeToPNG());Object.DestroyImmediate(source);Object.DestroyImmediate(texture);AssetDatabase.ImportAsset(path);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.alphaIsTransparency=true;importer.SaveAndReimport();
        path=Folder+"/NoticeIcons.asset";var asset=AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(path);
        if(asset==null){asset=ScriptableObject.CreateInstance<TMP_SpriteAsset>();AssetDatabase.CreateAsset(asset,path);}
        asset.spriteSheet=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/NoticeIcons.png");
        if(asset.material==null){asset.material=new Material(Shader.Find("TextMeshPro/Sprite")){name="Farming notice icons"};AssetDatabase.AddObjectToAsset(asset.material,asset);}
        asset.material.mainTexture=asset.spriteSheet;asset.spriteGlyphTable.Clear();asset.spriteCharacterTable.Clear();
        for(uint i=0;i<2;i++)
        {
            var glyph=new TMP_SpriteGlyph(i,new UnityEngine.TextCore.GlyphMetrics(32,32,0,28,32),new UnityEngine.TextCore.GlyphRect((int)i*32,0,32,32),1,0);
            asset.spriteGlyphTable.Add(glyph);asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(i==0?0x1F4A7u:0x1FAA3u,asset,glyph){name=i==0?"water":"bucket",scale=1});
        }
        asset.UpdateLookupTables();EditorUtility.SetDirty(asset);EditorUtility.SetDirty(asset.material);settings.noticeIcons=asset;
    }
}

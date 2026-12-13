using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Unity.Cinemachine;
using FarmDungeon;
using Object=UnityEngine.Object;

/// <summary>Idempotent authoring from audited, supplied PNGs. Originals are never resliced destructively.</summary>
public static class DungeonBuilder
{
    const string Root="Assets/Art/DungeonGenerated",Data="Assets/Data/Dungeon",Source="Assets/Titemap/Dugeon/";
    static readonly Dictionary<string,Texture2D> sources=new();
    static readonly List<string> audit=new();
    [MenuItem("FarmGame/Dungeon/Build and Integrate")]
    public static void Build()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Use Edit Mode");
        Directory.CreateDirectory(Root+"/Sprites");Directory.CreateDirectory(Root+"/Tiles");Directory.CreateDirectory(Root+"/Audio");Directory.CreateDirectory(Data);Directory.CreateDirectory("Assets/Prefabs/Dungeon");Directory.CreateDirectory("Assets/Resources");Directory.CreateDirectory("Docs/Dungeon");
        var original=EditorSceneManager.GetActiveScene();
        if(original.isDirty)EditorSceneManager.SaveScene(original);
        AssetDatabase.Refresh();
        var content=LoadOrCreate<DungeonContent>("Assets/Resources/DungeonContent.asset");
        content.difficulty=LoadOrCreate<DungeonDifficultyConfig>(Data+"/Difficulty.asset");
        string[] sheets={"mine..png","mine_frost..png","mine_lava..png","mine_lava_dark..png"};
        content.themes=new DungeonTiles[4];
        for(int i=0;i<4;i++)
        {
            string path=Source+sheets[i],prefix="Theme"+i;
            var theme=new DungeonTiles();
            theme.floors=new TileBase[]{Tile(prefix+"FloorA",Slice(path,160,160,16,16),false),Tile(prefix+"FloorB",Slice(path,176,160,16,16),false),Tile(prefix+"FloorC",Slice(path,160,176,16,16),false)};
            theme.wall=Tile(prefix+"Wall",Slice(path,144,96,16,16),true);
            theme.wallTop=Tile(prefix+"WallTop",Slice(path,144,80,16,16),true);
            theme.wallLeft=Tile(prefix+"WallLeft",Slice(path,64,112,16,16),true);
            theme.wallRight=Tile(prefix+"WallRight",Slice(path,224,128,16,16),true);
            content.themes[i]=theme;
        }
        content.redFloor=Tile("RedFloor",Slice(Source+"darkroom_tiles..png",32,96,16,16),false);
        content.redWall=Tile("RedWall",Slice(Source+"darkroom_tiles..png",16,16,16,16),true);
        content.stairs=Slice(Source+"mine..png",48,96,16,16);
        content.elevator=Slice(Source+"mine..png",0,96,16,32);
        content.entrance=Slice(Source+"mine..png",64,16,48,48);
        content.rock=Slice(Source+"Monsters/Rock Crab..png",0,0,16,16);
        content.ore=Slice(Source+"Monsters/Lava Crab..png",0,0,16,16);
        content.projectile=Slice(Source+"Monsters/Fireball..png",0,0,8,8);
        var chestFrames=new List<Sprite>();
        for(int i=0;i<5;i++)chestFrames.Add(Slice(Source+"Animated Chests/Chests.png",i*48,0,32,32,32));
        chestFrames.Add(Slice(Source+"Animated Chests/Chests.png",0,32,32,32,32));chestFrames.Add(Slice(Source+"Animated Chests/Chests.png",48,32,32,32,32));content.chestFrames=chestFrames.ToArray();
        int[] damages={5,6,8,10,12,14,16,19,22,25,28,32,36,40,45,50,57,64,72,80};
        content.weapons=new WeaponData[20];
        for(int i=0;i<20;i++)
        {
            var weapon=LoadOrCreate<WeaponData>(Data+"/Sword"+(i+1).ToString("00")+".asset");
            string source=Source+"Fantasy Swords 16X16 pack 1.0/sprites/Slice "+(i+1)+".png";
            weapon.icon=Slice(source,0,0,16,16);weapon.itemID="dungeon_sword_"+(i+1).ToString("00");weapon.itemName=i==0?"Kiem tap su / Rusty Sword":"Deep Mine Sword "+(i+1);
            weapon.maxStack=1;weapon.itemCategory=ItemCategory.Tool;weapon.toolType=ToolType.Sword;weapon.damage=damages[i];weapon.criticalMultiplier=2;
            weapon.criticalChance=i<=4?Mathf.Lerp(.1f,.12f,i/4f):i<=9?Mathf.Lerp(.12f,.14f,(i-4)/5f):i<=14?Mathf.Lerp(.14f,.16f,(i-9)/5f):Mathf.Lerp(.16f,.2f,(i-14)/5f);
            weapon.attackDuration=Mathf.Lerp(.48f,.40f,i/19f);weapon.range=Mathf.Lerp(1.35f,1.65f,i/19f);weapon.knockback=Mathf.Lerp(3.5f,5,i/19f);
            weapon.description=$"Physical | Short range\nDamage: {weapon.damage} | Critical: {weapon.criticalChance:P0} | x2\nAttack: {weapon.attackDuration:0.00}s | Knockback: {weapon.knockback:0.0}\nLeft click / Space. Normal attacks cost no energy.";
            content.weapons[i]=weapon;EditorUtility.SetDirty(weapon);
        }
        content.enemies=new[]{Enemy("Cave Slime","Green Slime..png",EnemyKind.Slime,1,16,1,1,.75f),Enemy("Cave Bat","Bat..png",EnemyKind.Bat,4,16,.65f,.8f,1.45f),Enemy("Cave Insect","Bug..png",EnemyKind.Insect,12,16,.85f,1,1.1f),Enemy("Skeleton","Skeleton..png",EnemyKind.Skeleton,21,32,1,1,.85f),Enemy("Shadow Brute","Shadow Brute..png",EnemyKind.Shadow,51,32,1.2f,1.1f,1.18f)};
        content.ration=AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Item/Carrot.asset");
        var stone=LoadOrCreate<ItemData>(Data+"/CaveStone.asset");stone.itemID="dungeon_cave_stone";stone.itemName="Da hang / Cave Stone";stone.icon=content.rock;stone.maxStack=99;stone.itemCategory=ItemCategory.Resource;stone.description="Brittle stone from the deep mine.";EditorUtility.SetDirty(stone);content.stone=stone;
        content.swing=Sound("SwordSwing",.14f,220,80,.35f);content.hit=Sound("SwordHit",.1f,170,70,.5f);content.critical=Sound("CriticalHit",.18f,620,280,.15f);content.chestSound=Sound("ChestOpen",.32f,390,780,.05f);
        content.enemyPrefab=EnemyPrefab();content.chestPrefab=ChestPrefab(content.chestFrames[0]);
        content.itemCatalog=AssetDatabase.FindAssets("t:ItemData",new[]{"Assets"}).Select(g=>AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g))).Where(x=>x!=null).ToArray();
        content.cropCatalog=AssetDatabase.FindAssets("t:CropData",new[]{"Assets/Data"}).Select(g=>AssetDatabase.LoadAssetAtPath<CropData>(AssetDatabase.GUIDToAssetPath(g))).Where(x=>x!=null).ToArray();
        var invalid=content.itemCatalog.Where(x=>string.IsNullOrWhiteSpace(x.itemID)).ToArray();
        if(invalid.Length>0)throw new InvalidOperationException("Items without persistent IDs: "+string.Join(",",invalid.Select(x=>x.name)));
        var duplicate=content.itemCatalog.GroupBy(x=>x.itemID).Where(g=>g.Count()>1).ToArray();
        if(duplicate.Length>0)throw new InvalidOperationException("Duplicate item IDs: "+string.Join(",",duplicate.Select(g=>g.Key)));
        EditorUtility.SetDirty(content);AssetDatabase.SaveAssets();
        IntegratePlayer(content);
        BuildScene(content);
        IntegrateFarm(content);
        DungeonVisualRepair.Apply();
        var builds=EditorBuildSettings.scenes.ToList();if(!builds.Exists(x=>x.path==DungeonEntrance.ScenePath))builds.Add(new EditorBuildSettingsScene(DungeonEntrance.ScenePath,true));EditorBuildSettings.scenes=builds.ToArray();
        AssetDatabase.SaveAssets();
        foreach(var texture in sources.Values)Object.DestroyImmediate(texture);sources.Clear();
        File.WriteAllLines("Docs/Dungeon/sprite-slices.txt",audit);audit.Clear();
        Debug.Log("DUNGEON BUILD PASS: 100-floor configuration, 20 weapons, 5 enemy families, authored scene and original player integration.");
    }
    static T LoadOrCreate<T>(string path)where T:ScriptableObject
    {var asset=AssetDatabase.LoadAssetAtPath<T>(path);if(asset==null){asset=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(asset,path);}return asset;}
    static Sprite Slice(string source,int x,int y,int width,int height,float ppu=16)
    {
        if(!File.Exists(source))throw new FileNotFoundException(source);
        string key=Path.GetFileNameWithoutExtension(source).Replace(" ","_").Replace(".","")+"_"+x+"_"+y+"_"+width+"_"+height;
        string output=Root+"/Sprites/"+key+".png";audit.Add(source+$" | top-left ({x},{y}), {width}x{height}, PPU {ppu} => "+output);
        if(!File.Exists(output))
        {
            if(!sources.TryGetValue(source,out var texture)){texture=new Texture2D(2,2,TextureFormat.RGBA32,false);texture.LoadImage(File.ReadAllBytes(source));sources.Add(source,texture);}
            if(x<0||y<0||x+width>texture.width||y+height>texture.height)throw new InvalidOperationException("Slice outside image: "+source);
            var crop=new Texture2D(width,height,TextureFormat.RGBA32,false);crop.SetPixels(texture.GetPixels(x,texture.height-y-height,width,height));crop.Apply();File.WriteAllBytes(output,crop.EncodeToPNG());Object.DestroyImmediate(crop);
            AssetDatabase.ImportAsset(output);
        }
        var importer=(TextureImporter)AssetImporter.GetAtPath(output);bool dirty=importer.textureType!=TextureImporterType.Sprite||importer.spritePixelsPerUnit!=ppu||importer.filterMode!=FilterMode.Point||importer.textureCompression!=TextureImporterCompression.Uncompressed||importer.mipmapEnabled;
        if(dirty){importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=ppu;importer.filterMode=FilterMode.Point;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.wrapMode=TextureWrapMode.Clamp;importer.SaveAndReimport();}
        return AssetDatabase.LoadAssetAtPath<Sprite>(output);
    }
    static Tile Tile(string name,Sprite sprite,bool solid)
    {var tile=LoadOrCreate<Tile>(Root+"/Tiles/"+name+".asset");tile.sprite=sprite;tile.colliderType=solid?UnityEngine.Tilemaps.Tile.ColliderType.Grid:UnityEngine.Tilemaps.Tile.ColliderType.None;EditorUtility.SetDirty(tile);return tile;}
    static EnemyDefinition Enemy(string name,string file,EnemyKind kind,int first,int height,float hp,float damage,float speed)
    {
        var frames=new Sprite[16];for(int row=0;row<4;row++)for(int f=0;f<4;f++)frames[row*4+f]=Slice(Source+"Monsters/"+file,f*16,row*height,16,height);
        return new EnemyDefinition{name=name,kind=kind,firstFloor=first,frames=frames,deathFrames=Array.Empty<Sprite>(),healthScale=hp,damageScale=damage,speedScale=speed};
    }
    static AudioClip Sound(string name,float seconds,float from,float to,float noise)
    {
        string path=Root+"/Audio/"+name+".wav";
        if(!File.Exists(path))
        {
            const int rate=22050;int samples=(int)(rate*seconds);var rng=new System.Random(name.Length*173);using var stream=File.Create(path);using var writer=new BinaryWriter(stream);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+samples*2);writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(samples*2);
            float phase=0;for(int i=0;i<samples;i++){float t=i/(float)samples;phase+=Mathf.Lerp(from,to,t)/rate;float value=(Mathf.Sin(phase*Mathf.PI*2)*(1-noise)+(float)(rng.NextDouble()*2-1)*noise)*Mathf.Sin(t*Mathf.PI)*(1-t)*.5f;writer.Write((short)(value*short.MaxValue));}
        }
        AssetDatabase.ImportAsset(path);return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
    static GameObject EnemyPrefab()
    {
        var go=new GameObject("Dungeon Enemy",typeof(SpriteRenderer),typeof(CircleCollider2D),typeof(Rigidbody2D),typeof(DungeonEnemy));
        go.GetComponent<Rigidbody2D>().bodyType=RigidbodyType2D.Kinematic;go.GetComponent<Rigidbody2D>().gravityScale=0;go.GetComponent<CircleCollider2D>().isTrigger=true;
        var asset=PrefabUtility.SaveAsPrefabAsset(go,"Assets/Prefabs/Dungeon/Enemy.prefab");Object.DestroyImmediate(go);return asset;
    }
    static GameObject ChestPrefab(Sprite sprite)
    {
        var go=new GameObject("Red Room Treasure",typeof(SpriteRenderer),typeof(BoxCollider2D),typeof(TreasureChest));go.GetComponent<SpriteRenderer>().sprite=sprite;
        var asset=PrefabUtility.SaveAsPrefabAsset(go,"Assets/Prefabs/Dungeon/TreasureChest.prefab");Object.DestroyImmediate(go);return asset;
    }
    static void ConfigurePlayer(GameObject player,DungeonContent content)
    {
        // The farm scene had a second local currency alongside the prefab component.
        // Preserve its authored balance and rebind every serialized reference to one owner.
        var currencies=player.GetComponents<PlayerCurrency>();
        if(currencies.Length>1)
        {
            var canonical=currencies.FirstOrDefault(c=>PrefabUtility.GetCorrespondingObjectFromSource(c)!=null)??currencies[0];
            int balance=currencies.Max(c=>c.Money);
            foreach(var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(behaviour==null)continue;var so=new SerializedObject(behaviour);var prop=so.GetIterator();bool changed=false;
                while(prop.NextVisible(true))if(prop.propertyType==SerializedPropertyType.ObjectReference&&prop.objectReferenceValue is PlayerCurrency other&&currencies.Contains(other)&&other!=canonical){prop.objectReferenceValue=canonical;changed=true;}
                if(changed)so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach(var c in currencies)if(c!=canonical)Object.DestroyImmediate(c);canonical.SetMoney(balance);EditorUtility.SetDirty(canonical);
        }
        if(player.GetComponent<PlayerStats>()==null)player.AddComponent<PlayerStats>();
        if(player.GetComponent<PlayerCombatController>()==null)player.AddComponent<PlayerCombatController>();
        var integration=player.GetComponent<DungeonPlayer>();if(integration==null)integration=player.AddComponent<DungeonPlayer>();integration.content=content;EditorUtility.SetDirty(integration);
    }
    static void IntegratePlayer(DungeonContent content)
    {
        var prefab=PrefabUtility.LoadPrefabContents("Assets/Prefabs/Player.prefab");try{ConfigurePlayer(prefab,content);PrefabUtility.SaveAsPrefabAsset(prefab,"Assets/Prefabs/Player.prefab");}finally{PrefabUtility.UnloadPrefabContents(prefab);}
    }
    static Tilemap Map(string name,Transform parent,int sorting)
    {var go=new GameObject(name,typeof(Tilemap),typeof(TilemapRenderer));go.transform.SetParent(parent,false);go.GetComponent<TilemapRenderer>().sortingLayerName="Default";go.GetComponent<TilemapRenderer>().sortingOrder=sorting;return go.GetComponent<Tilemap>();}
    static void BuildScene(DungeonContent content)
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var eventSystem=new GameObject("Dungeon EventSystem",typeof(UnityEngine.EventSystems.EventSystem),typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        eventSystem.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
        var root=new GameObject("Dungeon - one active floor",typeof(DungeonManager));var m=root.GetComponent<DungeonManager>();m.content=content;
        var grid=new GameObject("Dungeon Grid 16px",typeof(Grid));grid.transform.SetParent(root.transform);
        m.ground=Map("Ground",grid.transform,-20);m.walls=Map("Solid cave",grid.transform,-19);
        var rb=m.walls.gameObject.AddComponent<Rigidbody2D>();rb.bodyType=RigidbodyType2D.Static;
        var tileCollider=m.walls.gameObject.AddComponent<TilemapCollider2D>();tileCollider.compositeOperation=Collider2D.CompositeOperation.Merge;
        m.walls.gameObject.AddComponent<CompositeCollider2D>();
        var camera=new GameObject("Dungeon Cinemachine",typeof(CinemachineCamera),typeof(CinemachinePositionComposer),typeof(CinemachineConfiner2D));camera.transform.position=new Vector3(8,8,-10);m.dungeonCamera=camera.GetComponent<CinemachineCamera>();m.dungeonCamera.Priority=30;
        var bounds=new GameObject("Dungeon camera bounds",typeof(PolygonCollider2D));m.cameraBounds=bounds.GetComponent<PolygonCollider2D>();m.cameraBounds.isTrigger=true;m.cameraBounds.points=new[]{Vector2.zero,new Vector2(60,0),new Vector2(60,48),new Vector2(0,48)};camera.GetComponent<CinemachineConfiner2D>().BoundingShape2D=m.cameraBounds;
        EditorSceneManager.SaveScene(scene,DungeonEntrance.ScenePath);
    }
    static void IntegrateFarm(DungeonContent content)
    {
        var scene=EditorSceneManager.OpenScene("Assets/Vung1.unity");var player=GameObject.FindGameObjectWithTag("Player");ConfigurePlayer(player,content);
        var entrance=GameObject.Find("Deep Mine Entrance");if(entrance==null)entrance=new GameObject("Deep Mine Entrance",typeof(SpriteRenderer),typeof(DungeonEntrance));
        entrance.transform.position=new Vector3(-3,2.5f,0);var r=entrance.GetComponent<SpriteRenderer>();r.sprite=content.entrance;r.sortingLayerName="NguoiChoi";r.sortingOrder=-250;
        var spawn=GameObject.Find("Dungeon Return Spawn");if(spawn==null)spawn=new GameObject("Dungeon Return Spawn",typeof(SceneSpawnManager));spawn.transform.position=new Vector3(-3,1,0);spawn.GetComponent<SceneSpawnManager>().Configure("dungeon-return",spawn.transform);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
    }
}

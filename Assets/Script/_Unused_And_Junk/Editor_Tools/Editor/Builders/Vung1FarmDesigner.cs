using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

/// <summary>Explicit editor command. Produces editable scene objects, never generates the map at runtime.</summary>
public static class Vung1FarmDesigner
{
    private const string TileFolder = "Assets/Art/FarmDesign/Tiles";
    private static readonly Dictionary<string, Dictionary<Vector2Int, Sprite>> Sheets = new();
    private static readonly Dictionary<string, Tile> Tiles = new();
    private static readonly HashSet<Vector2Int> Paths = new();
    private static readonly HashSet<Vector2Int> Water = new();
    private static readonly HashSet<Vector2Int> Reserved = new();
    private static System.Random random;
    private static Transform scenery, buildings, props, obstacles;
    private static Tilemap background, ground, paths, detail, waterMap;

    [MenuItem("FarmGame/Map/Rebuild Vung1 Farm")]
    public static void Rebuild()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != "Assets/Vung1.unity" || EditorApplication.isPlaying)
            throw new InvalidOperationException("Open Vung1 in Edit Mode before rebuilding.");

        random = new System.Random(271828);
        Sheets.Clear(); Tiles.Clear(); Paths.Clear(); Water.Clear(); Reserved.Clear();
        System.IO.Directory.CreateDirectory(TileFolder);
        AssetDatabase.Refresh();
        PrepareReliefSprites();
        // Preserve gameplay actors when explicitly rebuilding an already designed scene.
        foreach (var pickup in Object.FindObjectsByType<Collectable>(FindObjectsSortMode.None))
            pickup.transform.SetParent(null, true);
        var existingWander = GameObject.Find("NPC_WanderArea");
        if (existingWander != null) existingWander.transform.SetParent(null, true);
        var previous = GameObject.Find("Farm Landscape");
        if (previous != null) Object.DestroyImmediate(previous);
        var root = new GameObject("Farm Landscape").transform;
        scenery = Child(root, "01 Trees and woodland");
        buildings = Child(root, "02 Homestead and barn");
        props = Child(root, "03 Farm furnishings");
        obstacles = Child(root, "04 Physical boundaries");
        foreach (var t in Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            t.ClearAllTiles();
            t.transform.position = Vector3.zero;
        }
        background = GameObject.Find("Background").GetComponent<Tilemap>();
        ground = GameObject.Find("Ground").GetComponent<Tilemap>();
        paths = GameObject.Find("Ground2").GetComponent<Tilemap>();
        SetLayer(background, "Default", 0);
        SetLayer(ground, "MatDat", 2);
        SetLayer(paths, "MatDat", 1);
        SetLayer(GameObject.Find("DirtSoil").GetComponent<Tilemap>(), "MatDat", 3);
        // Keep all existing farming references; Ground now contains ONLY cultivable beds.
        detail = NewMap("Meadow details", 4);
        waterMap = NewMap("Pond and stream", 2);
        waterMap.color = new Color(.78f,.93f,1f,1f);
        var oldCollision = GameObject.Find("Collision").GetComponent<TilemapCollider2D>();
        oldCollision.enabled = false;

        for (int y = -40; y < 12; y++)
            for (int x = -16; x < 48; x++)
            {
                bool tuft=random.Next(8)==0;
                background.SetTile(new Vector3Int(x, y), TileAt("TilesetFloor", tuft?3:0, tuft?11:12));
            }

        // A connected walking loop: farmhouse -> fields -> market -> pond -> bridge -> woods.
        PathRect(-8, -3, 2, 7);
        PathRect(-11, -2, 12, 4);
        PathRect(-5, -19, 2, 19);
        PathRect(-12, -11, 31, 2);
        PathRect(16, -38, 3, 40);
        PathRect(-4, -3, 29, 2);
        PathRect(20, -6, 8, 7);
        PathRect(18, 3, 22, 2);
        PathRect(18, -21, 14, 2);
        PathRect(18, -34, 17, 2);
        PathRect(-7, -35, 25, 2);
        PathRect(-3, -20, 21, 2);
        // Rounded branching approaches, rather than isolated decorative paths.
        PathRect(24, -10, 5, 2);
        PathRect(27, -9, 2, 6);
        PaintPaths();

        // Four beds; space between them is an accessible service lane.
        Bed(-12, -8, 6, 4);
        Bed(-2, -8, 6, 4);
        Bed(-12, -15, 6, 3);
        Bed(-2, -15, 6, 3);
        Fence(-13, -4, 18, true, new[] {8, 9});
        Fence(-13, -16, 18, true, new[] {8, 9});
        Fence(-13, -15, 11, false, new[] {4, 5});
        Fence(5, -15, 11, false, new[] {4, 5});

        Farmhouse(-11, 8);
        Stamp("Barn - hay loft", "TilesetHouse", 25, 8, 4, 6, 5, 8, buildings, true);
        Stamp("Tool shed", "TilesetHouse", 22, 9, 3, 5, 11, 7, buildings, true);
        Stamp("Shipping crate", "TilesetElement", 0, 0, 1, 1, -2, 2, props, true);
        Stamp("Courtyard supply barrels", "TilesetHouse", 16, 15, 2, 1, 1, 2, props, true);
        Stamp("Market stall", "TilesetHouse", 16, 16, 6, 2, 21, 1, buildings, true);
        Stamp("Market produce", "TilesetHouse", 16, 15, 3, 1, 22, 2, props, false);
        Stamp("Seed barrels", "TilesetHouse", 16, 15, 2, 1, 10, 1, props, true);
        Stamp("Picnic table by the pond", "TilesetHouse", 16, 16, 4, 2, 38, -3, props, true);
        Stamp("Woodpile", "TilesetHouse", 14, 18, 1, 2, 14, 4, props, true);
        Stamp("Camp shelter", "TilesetHouse", 0, 7, 3, 3, 30, -29, props, true);
        Stamp("Forest picnic table", "TilesetHouse", 16, 16, 4, 2, 26, -34, props, true);
        Stamp("Old woodland shrine", "TilesetHouse", 0, 15, 3, 3, -8, -31, props, true);

        // An irregular pond, small island and a reed-lined stream cut across the southern woods.
        for (int y = -14; y <= -5; y++)
            for (int x = 29; x <= 43; x++)
            {
                float dx = (x - 36f) / 7f, dy = (y + 9.5f) / 4.6f;
                if (dx * dx + dy * dy < 1f + .07f * Mathf.Sin(x * 2f + y)) Water.Add(new Vector2Int(x, y));
            }
        Water.Remove(new Vector2Int(38, -9));
        Water.Remove(new Vector2Int(38, -10));
        Water.Remove(new Vector2Int(39, -9));
        for (int x = -16; x < 48; x++)
        {
            int cy = -25 + Mathf.RoundToInt(1.4f * Mathf.Sin(x * .15f));
            for (int y = cy - 1; y <= cy + 1; y++) Water.Add(new Vector2Int(x, y));
        }
        PaintWater();
        Bridge();
        Dock();

        // Structured orchard, contrasted with irregular, denser forest edges.
        for (int row = 0; row < 2; row++)
            for (int col = 0; col < 5; col++)
                Tree(24 + col * 4, 7 + row * 3, false, col % 3 == 0);
        Fence(22, 5, 23, true, new[] {9,10,11});
        for (int x = -16; x < 48; x += 3)
        {
            Tree(x, 11, x % 2 == 0, false);
            Tree(x + .7f, -39.5f, true, false);
        }
        for (int y = -36; y <= 8; y += 4)
        {
            Tree(-15, y, y % 3 == 0, false);
            Tree(46, y, true, false);
        }
        for (int i = 0; i < 95; i++)
        {
            int x = random.Next(-13, 45), y = random.Next(-37, -17);
            if (NearRoute(x, y, 3) || NearWater(x, y, 2) || Reserved.Contains(new Vector2Int(x, y))) continue;
            Tree(x + .2f * (float)random.NextDouble(), y, i % 3 == 0, false);
        }
        // Northern garden pockets and a buffer around the farm buildings.
        foreach (var p in new[] {new Vector2(-13,5),new Vector2(-14,0),new Vector2(2,7),new Vector2(16,8),new Vector2(19,8),new Vector2(44,1),new Vector2(43,-17),new Vector2(9,-16),new Vector2(12,-15)})
            Tree(p.x, p.y, false, false);

        for (int i = 0; i < 560; i++)
        {
            int x = random.Next(-14, 46), y = random.Next(-38, 10);
            if (Paths.Contains(new Vector2Int(x,y)) || NearWater(x,y,0) || ground.HasTile(new Vector3Int(x,y)) || Reserved.Contains(new Vector2Int(x,y))) continue;
            int kind = random.Next(10);
            detail.SetTile(new Vector3Int(x,y), TileAt("TilesetNature", kind < 6 ? 3 + kind % 6 : kind % 3, kind < 6 ? 10 : 11));
        }
        // Flowers by the house and edges of paths; reeds and rocks make water edges readable.
        for (int x = -11; x < -3; x++)
            detail.SetTile(new Vector3Int(x,3), TileAt("TilesetNature", (x & 1) == 0 ? 0 : 2, 11));
        for (int x = 29; x <= 43; x += 2)
            if (!Water.Contains(new Vector2Int(x,-4)))
                detail.SetTile(new Vector3Int(x,-4), TileAt("TilesetNature", 7, 11));
        foreach (var p in new[] {new Vector2(29,-14), new Vector2(42,-12),new Vector2(32,-16),new Vector2(-10,-20),new Vector2(35,-35),new Vector2(-1,-34)})
            Stamp("Mossy boulder", "TilesetNature", 15, 14, 2, 2, (int)p.x, (int)p.y+1, props, true);

        // Two raised shelves backed by trees. Their front faces sit above the lower courtyard.
        Ledge(-12, 10, 9);
        Ledge(2, 10, 15);
        Ledge(-12, -28, 12);
        ConfigureStartingCrops();

        Boundary("West boundary", -16.5f, -14, 1, 54);
        Boundary("East boundary", 48.5f, -14, 1, 54);
        Boundary("North boundary", 16, 12.5f, 66, 1);
        Boundary("South boundary west", 0, -40.5f, 33, 1);
        Boundary("South boundary east", 34, -40.5f, 30, 1);
        // There is no walkable void beyond the exit trigger.
        Boundary("South exit backstop", 17.5f, -40.5f, 4, 1);
        ConfigureActors();
        ConfigureCameras();
        foreach (var t in Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None)) { t.CompressBounds(); EditorUtility.SetDirty(t); }
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        SceneView.RepaintAll();
        Debug.Log("Vung1 farm rebuilt: editable scenery, four cultivable beds, pond, forest and three camera regions.");
    }

    private static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); return go.transform;
    }
    private static Tilemap NewMap(string name, int order)
    {
        var old = GameObject.Find(name);
        if (old != null) Object.DestroyImmediate(old);
        var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
        go.transform.SetParent(GameObject.Find("Grid").transform, false);
        var map = go.GetComponent<Tilemap>(); SetLayer(map,"MatDat",order); return map;
    }
    private static void SetLayer(Tilemap map, string layer, int order)
    {
        var r = map.GetComponent<TilemapRenderer>(); r.sortingLayerName=layer; r.sortingOrder=order;
    }
    private static Sprite SpriteAt(string sheet, int x, int y)
    {
        if (!Sheets.TryGetValue(sheet, out var sprites))
        {
            sprites = new Dictionary<Vector2Int, Sprite>();
            string spritePath=sheet=="FarmRelief"?"Assets/Art/FarmDesign/FarmRelief.png":"Assets/Titemap/"+sheet+".png";
            foreach (var s in AssetDatabase.LoadAllAssetsAtPath(spritePath).OfType<Sprite>())
                sprites[new Vector2Int(Mathf.RoundToInt(s.rect.x/16),Mathf.RoundToInt((s.texture.height-s.rect.yMax)/16))]=s;
            Sheets[sheet] = sprites;
        }
        sprites.TryGetValue(new Vector2Int(x,y), out var result); return result;
    }
    private static Tile TileAt(string sheet, int x, int y)
    {
        string key = sheet+"_"+x+"_"+y;
        if (Tiles.TryGetValue(key, out var result)) return result;
        var sprite = SpriteAt(sheet,x,y);
        if (sprite == null) throw new InvalidOperationException("Missing sprite: "+key);
        string path = TileFolder+"/"+key+".asset";
        result = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (result == null) { result=ScriptableObject.CreateInstance<Tile>(); AssetDatabase.CreateAsset(result,path); }
        result.sprite=sprite; result.colliderType=Tile.ColliderType.None;
        EditorUtility.SetDirty(result); Tiles[key]=result; return result;
    }
    private static void PathRect(int x, int y, int width, int height)
    {
        for(int i=x;i<x+width;i++) for(int j=y;j<y+height;j++) Paths.Add(new Vector2Int(i,j));
    }
    private static void PaintPaths()
    {
        foreach(var p in Paths)
        {
            bool left=Paths.Contains(p+Vector2Int.left),right=Paths.Contains(p+Vector2Int.right);
            bool up=Paths.Contains(p+Vector2Int.up),down=Paths.Contains(p+Vector2Int.down);
            paths.SetTile(new Vector3Int(p.x,p.y),TileAt("TilesetFloor",!left?0:!right?2:1,!up?7:!down?9:8));
        }
    }
    private static void Bed(int x, int y, int width, int height)
    {
        for(int i=x;i<x+width;i++) for(int j=y;j<y+height;j++)
        {
            ground.SetTile(new Vector3Int(i,j),TileAt("TilesetFloor",i==x?0:i==x+width-1?2:1,j==y?9:j==y+height-1?7:8));
            Reserved.Add(new Vector2Int(i,j));
        }
    }
    private static GameObject Stamp(string name, string sheet, int sx,int sy,int width,int height,float x,float top,Transform parent,bool solid)
    {
        var root=new GameObject(name);root.transform.SetParent(parent,false);
        root.transform.position=new Vector3(x,top-height+1,0);
        root.AddComponent<WorldDepthSorting>();
        for(int row=0;row<height;row++) for(int col=0;col<width;col++)
        {
            var s=SpriteAt(sheet,sx+col,sy+row); if(s==null) continue;
            var tile=new GameObject("Sprite "+col+","+row,typeof(SpriteRenderer));
            tile.transform.SetParent(root.transform,false);
            tile.transform.localPosition=new Vector3(col+.5f,height-row-.5f,0);
            var r=tile.GetComponent<SpriteRenderer>();r.sprite=s;r.sortingLayerName="NguoiChoi";
        }
        for(int i=0;i<width;i++) for(int j=0;j<height;j++) Reserved.Add(new Vector2Int(Mathf.FloorToInt(x+i),Mathf.FloorToInt(top-j)));
        if(solid)
        {
            var box=root.AddComponent<BoxCollider2D>();box.size=new Vector2(Mathf.Max(.5f,width-.3f),Mathf.Min(1.4f,height-.2f));
            box.offset=new Vector2(width*.5f,box.size.y*.5f);
        }
        return root;
    }
    private static void Tree(float x,float y,bool pine,bool fruit)
    {
        int sx=pine?0:fruit?0:4, sy=pine?2:fruit?18:2, w=pine?4:fruit?3:4,h=3;
        var tree=Stamp(fruit?"Blossom orchard tree":pine?"Forest fir":"Broadleaf tree","TilesetNature",sx,sy,w,h,x-w*.5f,y+h-1,scenery,false);
        var box=tree.AddComponent<BoxCollider2D>();box.size=new Vector2(.65f,.5f);box.offset=new Vector2(w*.5f,.35f);
        var shadow=Child(scenery,"Canopy shadow").gameObject;
        shadow.transform.position=new Vector3(x,y+.35f,0);shadow.transform.localScale=new Vector3(w*.78f,.8f,1);
        var r=shadow.AddComponent<SpriteRenderer>();
        r.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2/Circle.png");
        r.color=new Color(.12f,.2f,.1f,.18f);r.sortingLayerName="MatDat";r.sortingOrder=5;
    }
    private static void Farmhouse(int x,int top)
    {
        var root=Child(buildings,"Farmhouse - front courtyard");root.position=new Vector3(x,top-3,0);root.gameObject.AddComponent<WorldDepthSorting>();
        for(int row=0;row<4;row++) for(int col=0;col<7;col++)
        {
            int sx=col==0?0:col==6?3:col%2==0?2:1;
            if(row==3) sx=col==3?1:col==1||col==5?3:2;
            var t=Child(root,"House tile");t.localPosition=new Vector3(col+.5f,3.5f-row,0);
            var r=t.gameObject.AddComponent<SpriteRenderer>();r.sprite=SpriteAt("TilesetHouse",sx,row);r.sortingLayerName="NguoiChoi";
            Reserved.Add(new Vector2Int(x+col,top-row));
        }
        var box=root.gameObject.AddComponent<BoxCollider2D>();box.offset=new Vector2(3.5f,1.2f);box.size=new Vector2(6.6f,2.1f);
    }
    private static void Fence(int x,int y,int length,bool horizontal,int[] gates)
    {
        for(int i=0;i<length;i++)
        {
            if(gates.Contains(i)) continue;
            Stamp("Timber fence","TilesetHouse",horizontal?11:14,horizontal?5:6,1,1,x+(horizontal?i:0),y+(horizontal?0:i),props,true);
        }
    }
    private static bool NearRoute(int x,int y,int radius)
    {
        for(int i=-radius;i<=radius;i++) for(int j=-radius;j<=radius;j++)
            if(Paths.Contains(new Vector2Int(x+i,y+j))) return true;
        return false;
    }
    private static bool NearWater(int x,int y,int radius)
    {
        for(int i=-radius;i<=radius;i++) for(int j=-radius;j<=radius;j++)
            if(Water.Contains(new Vector2Int(x+i,y+j))) return true;
        return false;
    }
    private static bool OnBridge(int x,int y) => x>=16 && x<=19 && y>=-29 && y<=-21;
    private static void PaintWater()
    {
        foreach(var p in Water)
        {
            bool left=Water.Contains(p+Vector2Int.left),right=Water.Contains(p+Vector2Int.right);
            bool up=Water.Contains(p+Vector2Int.up),down=Water.Contains(p+Vector2Int.down);
            waterMap.SetTile(new Vector3Int(p.x,p.y),TileAt("TilesetWater",!left?0:!right?2:1,!up?6:!down?8:7));
        }
        // Horizontal runs use far fewer physics shapes than one collider per water cell.
        for(int y=-39;y<=11;y++)
        {
            int start=int.MinValue;
            for(int x=-16;x<=48;x++)
            {
                bool blocked=x<48 && Water.Contains(new Vector2Int(x,y)) && !OnBridge(x,y);
                if(blocked && start==int.MinValue) start=x;
                if(!blocked && start!=int.MinValue)
                { Boundary("Water bank",(start+x)*.5f,y+.5f,x-start,1);start=int.MinValue; }
            }
        }
    }
    private static void Bridge()
    {
        for(int y=-29;y<=-21;y++) for(int x=16;x<=19;x++)
        {
            paths.SetTile(new Vector3Int(x,y),TileAt("TilesetHouse",x==16?9:x==19?12:x==17?10:11,y==-21?15:y==-29?17:16));
            waterMap.SetTile(new Vector3Int(x,y),null);
        }
        Boundary("Bridge west rail",16.15f,-25,.25f,7);
        Boundary("Bridge east rail",19.85f,-25,.25f,7);
    }
    private static void Dock()
    {
        for(int x=27;x<=31;x++) for(int y=-10;y<=-9;y++)
        {
            paths.SetTile(new Vector3Int(x,y),TileAt("TilesetHouse",10,y==-9?15:17));
            waterMap.SetTile(new Vector3Int(x,y),null);
        }
        // Dock extends over water; remove the matching bank colliders and rebuild split runs.
        foreach(var c in obstacles.GetComponentsInChildren<BoxCollider2D>().Where(c=>c.name=="Water bank").ToArray())
        {
            if(c.bounds.max.x<=27 || c.bounds.min.x>=32 || c.bounds.max.y<=-10 || c.bounds.min.y>=-8) continue;
            var b=c.bounds; Object.DestroyImmediate(c.gameObject);
            if(b.min.x<27) Boundary("Water bank",(b.min.x+27)*.5f,b.center.y,27-b.min.x,1);
            if(b.max.x>32) Boundary("Water bank",(32+b.max.x)*.5f,b.center.y,b.max.x-32,1);
        }
        Boundary("Dock end",32.05f,-9,.1f,2);
        Boundary("Dock north edge",30,-7.95f,4,.1f);
        Boundary("Dock south edge",30,-10.05f,4,.1f);
    }
    private static BoxCollider2D Boundary(string name,float x,float y,float width,float height)
    {
        var go=Child(obstacles,name).gameObject;go.transform.position=new Vector3(x,y,0);
        var c=go.AddComponent<BoxCollider2D>();c.size=new Vector2(width,height);return c;
    }
    private static void ConfigureActors()
    {
        GameObject.Find("Player").transform.position=new Vector3(-7,2.5f,0);
        var npc=GameObject.Find("NPC");npc.transform.position=new Vector3(23,-3.5f,0);
        var wander=GameObject.Find("NPC_WanderArea");wander.transform.SetParent(props,true);wander.transform.position=new Vector3(23.5f,-4,0);wander.transform.localScale=Vector3.one;
        var wc=wander.GetComponent<BoxCollider2D>();wc.offset=Vector2.zero;wc.size=new Vector2(4,2.5f);wc.isTrigger=true;
        var npcSettings=new SerializedObject(npc.GetComponent<NPCController>());
        npcSettings.FindProperty("moveSpeed").floatValue=1.2f;npcSettings.ApplyModifiedPropertiesWithoutUndo();
        var roots=UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        var itemRoot=Child(props,"Pickups - starting supplies and harvest");
        int carrot=0,beet=0,wheat=0,seed=0;
        foreach(var go in roots)
        {
            Vector3? pos=null;
            if(go.name=="Hoe") pos=new Vector3(-3,1,0);
            else if(go.name.StartsWith("CarrotCollectable")) pos=new Vector3(-11+(carrot++)*1.2f,-9.1f,0);
            else if(go.name.StartsWith("BettrootCollectable")) pos=new Vector3(-1+(beet++)*1.2f,-9.1f,0);
            else if(go.name.StartsWith("WheatCollectable")) pos=new Vector3(21.5f+(wheat++)*.9f,-6.4f,0);
            else if(go.name.Contains("SeedCollectable")) pos=new Vector3(7.5f+(seed%3)*1.1f,-.4f-(seed++/3)*1.2f,0);
            if(pos.HasValue) {go.transform.position=pos.Value;go.transform.SetParent(itemRoot,true);}
        }
        foreach(var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            if(r.GetComponentInParent<WorldDepthSorting>()!=null || r.name=="Vung2Teleport") continue;
            if(r.name=="Player"||r.name=="NPC"||r.GetComponent<Collectable>()!=null||r.GetComponent<CropPlant>()!=null)
                r.gameObject.AddComponent<WorldDepthSorting>();
        }
        var teleport=GameObject.Find("Vung2Teleport");teleport.transform.position=new Vector3(17.5f,-38.5f,0);
        var tc=teleport.GetComponent<BoxCollider2D>();tc.offset=Vector2.zero;tc.size=new Vector2(3,.8f);
        teleport.GetComponent<SpriteRenderer>().enabled=false;
    }
    private static void PrepareReliefSprites()
    {
        const string path="Assets/Art/FarmDesign/FarmRelief.png";
        if(AssetDatabase.LoadAssetAtPath<Texture2D>(path)!=null) return;
        System.IO.File.Copy("Assets/Titemap/TilesetRelief.png",path,true);
        AssetDatabase.ImportAsset(path);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit=16;importer.filterMode=FilterMode.Point;
        importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=false;
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var slices=new List<SpriteMetaData>();
        for(int row=5;row<=7;row++) for(int col=0;col<4;col++)
            slices.Add(new SpriteMetaData {name="FarmRelief_"+col+"_"+row,rect=new Rect(col*16,texture.height-(row+1)*16,16,16),pivot=new Vector2(.5f,.5f),alignment=0});
#pragma warning disable CS0618
        importer.spritesheet=slices.ToArray();
#pragma warning restore CS0618
        importer.SaveAndReimport();
    }
    private static void Ledge(int x,int top,int width)
    {
        for(int col=0;col<width;col++) for(int row=0;row<2;row++)
            detail.SetTile(new Vector3Int(x+col,top-row),TileAt("FarmRelief",col==0?0:col==width-1?3:1,row==0?5:7));
        Boundary("Raised earth face",x+width*.5f,top-.5f,width,1.7f);
    }
    private static void ConfigureStartingCrops()
    {
        var system=GameObject.Find("FarmSystem");
        var starter=system.GetComponent<FarmStartingCrops>();if(starter==null) starter=system.AddComponent<FarmStartingCrops>();
        starter.crop=AssetDatabase.LoadAssetAtPath<CropData>("Assets/Data/Crop/CarrotCrop.asset");
        starter.soil=system.GetComponent<FarmSoilManager>();starter.crops=system.GetComponent<FarmCropManager>();
        var previews=Child(props,"Starting garden - editor preview");starter.editorPreview=previews.gameObject;
        var cells=new List<Vector3Int>();
        for(int x=-11;x<=-7;x+=2) for(int y=-7;y<=-6;y++)
        {
            var cell=new Vector3Int(x,y,0);cells.Add(cell);
            var go=Child(previews,"Carrot preview").gameObject;go.transform.position=ground.GetCellCenterWorld(cell);
            go.AddComponent<SpriteRenderer>().sprite=starter.crop.growthSprites[4];go.AddComponent<WorldDepthSorting>();
        }
        starter.cells=cells.ToArray();EditorUtility.SetDirty(starter);
        var sunflower=AssetDatabase.LoadAllAssetsAtPath("Assets/nong-pham/sunflower_05.png").OfType<Sprite>().FirstOrDefault();
        for(int x=5;x<=13;x+=2)
        {
            var flower=Child(props,"Barn sunflower border").gameObject;
            flower.transform.position=new Vector3(x,3,0);flower.AddComponent<SpriteRenderer>().sprite=sunflower;
            flower.AddComponent<WorldDepthSorting>();
        }
    }
    private static void ConfigureCameras()
    {
        ConfigureRegion("Area1_Boudry","Area1",new Rect(-16,-16,32,28),new Rect(-16,-25,41,37),true);
        ConfigureRegion("Area2_Boudry","Area2",new Rect(16,-16,32,28),new Rect(7,-25,41,37),false);
        ConfigureRegion("Area3_Boudry","Area3",new Rect(-16,-40,64,24),new Rect(-16,-40,64,33),false);
        var main=Camera.main;
        if(main!=null)
        {
            main.backgroundColor=new Color(.22f,.32f,.22f);
            var brain=main.GetComponent<CinemachineBrain>();
            if(brain!=null) brain.DefaultBlend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut,.65f);
        }
    }
    private static void ConfigureRegion(string regionName,string cameraName,Rect area,Rect frame,bool initial)
    {
        var region=GameObject.Find(regionName);
        foreach(var old in region.GetComponents<Collider2D>()) Object.DestroyImmediate(old);
        region.transform.position=new Vector3(area.center.x,area.center.y,0);region.transform.localScale=Vector3.one;
        var trigger=region.AddComponent<BoxCollider2D>();trigger.isTrigger=true;trigger.size=area.size;
        var cam=GameObject.Find(cameraName).GetComponent<CinemachineCamera>();
        cam.Follow=GameObject.Find("Player").transform;cam.Priority=initial?20:0;
        var lens=cam.Lens;lens.OrthographicSize=4.6f;cam.Lens=lens;
        if(cam.GetComponent<CinemachineTargetSetup>()==null) cam.gameObject.AddComponent<CinemachineTargetSetup>();
        var composer=cam.GetComponent<CinemachinePositionComposer>();
        if(composer!=null) {composer.Damping=new Vector3(.55f,.55f,0);composer.TargetOffset=new Vector3(0,1,0);}
        var oldBounds=region.transform.Find("Camera frame limits");if(oldBounds!=null) Object.DestroyImmediate(oldBounds.gameObject);
        var limits=Child(region.transform,"Camera frame limits").gameObject;limits.transform.position=new Vector3(frame.center.x,frame.center.y,0);
        var box=limits.AddComponent<BoxCollider2D>();box.isTrigger=true;box.size=frame.size;
        var confiner=cam.GetComponent<CinemachineConfiner2D>();if(confiner==null) confiner=cam.gameObject.AddComponent<CinemachineConfiner2D>();
        confiner.BoundingShape2D=box;confiner.Damping=.35f;confiner.SlowingDistance=1;
        confiner.InvalidateBoundingShapeCache();
        var transition=region.GetComponent<MapTransition>();transition.roomCamera=cam;
        EditorUtility.SetDirty(cam);EditorUtility.SetDirty(confiner);EditorUtility.SetDirty(transition);
    }
}

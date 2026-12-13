using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Unity.Cinemachine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class TownBuilderEditor
{
    const string Folder="Assets/Art/TownGenerated";
    const string DataPath="Assets/Data/TownDefinition.asset";
    static TownDefinition data;
    static Transform root;
    static Tilemap terrain,roads;
    static Dictionary<string,Sprite> art=new();
    static System.Random rng;
    static TownBuilderEditor(){EditorApplication.delayCall+=RequestedBuild;}
    static void RequestedBuild()
    {
        if(!File.Exists("Docs/Town/build.request")||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete("Docs/Town/build.request");
        try{EditorSceneManager.SaveOpenScenes();Build();File.WriteAllText("Docs/Town/build.success",DateTime.Now.ToString());}
        catch(Exception e){File.WriteAllText("Docs/Town/build.error",e.ToString());Debug.LogException(e);}
    }
    [MenuItem("FarmGame/Town/Build Vung2 (saved seed)")]
    public static void Build()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode first.");
        Directory.CreateDirectory(Folder);Directory.CreateDirectory("Docs/Town");
        AssetDatabase.Refresh();PrepareArt();
        data=AssetDatabase.LoadAssetAtPath<TownDefinition>(DataPath);
        if(data==null){data=ScriptableObject.CreateInstance<TownDefinition>();AssetDatabase.CreateAsset(data,DataPath);}
        rng=new System.Random(data.seed);
        var locked=data.houses.Where(h=>h.locked).ToDictionary(h=>h.houseID);
        data.houses.Clear();data.floor=art["floor"];data.wall=art["wall"];
        var scene=EditorSceneManager.OpenScene("Assets/Vung2.unity",OpenSceneMode.Single);
        var preserved=new Dictionary<string,Transform>();
        var old=GameObject.Find("Generated Town");
        if(old!=null)
        {
            foreach(var door in old.GetComponentsInChildren<TownDoor>())
                if(locked.ContainsKey(door.houseID))
                {
                    var building=door.transform.parent;preserved[door.houseID]=building;
                    var record=locked[door.houseID];var delta=building.position-record.exteriorPosition;
                    record.exteriorPosition=building.position;record.entrancePosition=door.transform.position;record.exitSpawnPoint+=delta;
                    building.SetParent(null,true);
                }
            Object.DestroyImmediate(old);
        }
        // Keep original authored terrain, but disable it below the new 512-square map.
        var legacy=GameObject.Find("Grid");if(legacy!=null)legacy.SetActive(false);
        root=new GameObject("Generated Town").transform;
        var runtime=root.gameObject.AddComponent<TownRuntime>();runtime.definition=data;
        var grid=Child(root,"Town Grid");grid.gameObject.AddComponent<Grid>();
        terrain=Map(grid,"Grass",-20);roads=Map(grid,"Connected streets",-19);
        var grass=TileAsset("grass",art["grass"]);
        var stone=TileAsset("road",art["road"]);
        var cells=new TileBase[512*512];for(int i=0;i<cells.Length;i++)cells[i]=grass;
        terrain.SetTilesBlock(new BoundsInt(-256,-256,0,512,512,1),cells);
        Road(-6,-254,12,508,stone);Road(-254,-6,508,12,stone);
        foreach(int y in new[]{-240,-192,-128,-64,64,128,192,240})Road(-242,y-2,484,5,stone);
        foreach(int x in new[]{-240,-192,-128,-64,64,128,192,240})Road(x-2,-242,5,484,stone);
        Road(-24,-24,48,48,stone);
        Visual(root,"Central fountain",art["fountain"],Vector2.zero,new Vector2(5,5),true);
        Label("A - QUANG TRUONG",new Vector2(-15,23));
        Label("B - KHU DAN CU",new Vector2(-190,207));Label("C - CHO VA CUA HANG",new Vector2(65,207));
        Label("D - NGOAI O",new Vector2(-190,-207));Label("E - DAT MO RONG",new Vector2(90,-180));
        // Curated neighborhood parcels with staggered positions and clear perimeter streets.
        var parcels=new List<Vector2>();
        int[] centers={-216,-160,-96,-32,32,96,160,216};
        for(int by=0;by<8;by++)for(int bx=0;bx<8;bx++)
        {
            if(Mathf.Abs(centers[bx])<64 && Mathf.Abs(centers[by])<64)continue;
            if(bx==6 && by<2)continue; // future expansion parcels
            int count=bx==0||bx==7?1:2;
            for(int slot=0;slot<count;slot++)
                parcels.Add(new Vector2(centers[bx]+(count==1?0:slot==0?-14:14)+rng.Next(-1,2),centers[by]+(slot==0?-5:5)+rng.Next(-2,3)));
        }
        parcels=parcels.OrderBy(_=>rng.Next()).ToList();
        int number=0,civic=0;
        for(int row=0;row<10;row++)for(int col=0;col<10;col++)
        {
            float x=parcels[number].x,y=parcels[number].y;
            int district=Mathf.Abs(x)<115 && Mathf.Abs(y)<115?0:y<0?3:x<0?1:2;
            string id="V2-H"+(++number).ToString("000");
            var h=locked.TryGetValue(id,out var keep)?keep:new TownHouse{houseID=id,randomSeed=data.seed+number*7919,houseType=new[]{"Cottage","Two rooms","Family","Two bedrooms","Large home","Shop home","Shared home"}[number%7],district="ABCDE"[district].ToString(),exteriorPosition=new Vector3(x,y),entrancePosition=new Vector3(x,y-1.2f),exitSpawnPoint=new Vector3(x,y-2.5f),interiorLayoutID="L"+(number%14).ToString("00")};
            int landmark=district==0 && civic<3?civic++:-1;
            if(!h.locked)
            {
                if(landmark>=0){h.houseType=new[]{"Town hall","Clinic","Market house"}[landmark];h.interiorLayoutID="Civic"+landmark;}
                Layout(h,number);
            }
            data.houses.Add(h);
            Transform house;
            if(preserved.TryGetValue(id,out house))house.SetParent(root,true);
            else
            {
            house=Child(root,id+" "+h.houseType);house.position=h.exteriorPosition;
            int variant=landmark==0?9:landmark==1?7:landmark==2?8:number%7;float width=variant==9?12:variant==4?10:variant==5?9:8;
            float doorX=new[]{1.4f,-.6f,-1f,0,.8f,-2.8f,-1.7f,-.2f,0,-.25f}[variant];
            if(!h.locked){h.entrancePosition=h.exteriorPosition+new Vector3(doorX,-1.2f);h.exitSpawnPoint=h.exteriorPosition+new Vector3(doorX,-2.5f);}
            Visual(house,"Facade",art["house"+variant],(Vector2)h.exteriorPosition+new Vector2(0,5),new Vector2(width,10),false);
            // Split frontage leaves a genuine doorway, with walk-behind roof above.
            float leftWidth=doorX+width/2-1,rightWidth=width/2-doorX-1;
            Collider(house,"Left body",(Vector2)h.exteriorPosition+new Vector2(-width/2+leftWidth/2,2),new Vector2(leftWidth,4));
            Collider(house,"Right body",(Vector2)h.exteriorPosition+new Vector2(doorX+1+rightWidth/2,2),new Vector2(rightWidth,4));
            Collider(house,"Rear wall",(Vector2)h.exteriorPosition+new Vector2(0,4),new Vector2(width,.4f));
            var door=Child(house,"Door E");door.position=h.entrancePosition;door.gameObject.AddComponent<TownDoor>().houseID=id;
            Visual(house,"Garden tree",art["tree"],(Vector2)h.exteriorPosition+new Vector2(width/2+3,3),new Vector2(3,4),true);
            Visual(house,"Bench",art["bench"],(Vector2)h.exteriorPosition+new Vector2(-width/2-2,0),new Vector2(2,1),true);
            }
            // Every parcel connects to both the street lattice and the central spine.
            int streetY=new[]{-240,-192,-128,-64,0,64,128,192,240}.Where(v=>v<h.exitSpawnPoint.y-1).Max();
            Road(Mathf.RoundToInt(h.exitSpawnPoint.x)-1,Mathf.Min(streetY,Mathf.RoundToInt(h.exitSpawnPoint.y))-1,3,Mathf.Abs(streetY-Mathf.RoundToInt(h.exitSpawnPoint.y))+2,stone);
        }
        // Park groves around the plaza; outer boundary prevents leaving the drawn world.
        for(int i=0;i<40;i++){float angle=i*Mathf.PI*2/40;Visual(root,"Park tree "+i,art["tree"],new Vector2(Mathf.Cos(angle)*36,Mathf.Sin(angle)*36),new Vector2(3,4),true);}
        for(int i=0;i<280;i++)
        {
            int x=rng.Next(-246,247),y=rng.Next(-246,247);
            if(new Vector2(x,y).magnitude<48||data.houses.Any(h=>new Rect(h.exteriorPosition.x-14,h.exteriorPosition.y-7,29,23).Contains(new Vector2(x,y))))continue;
            bool nearRoad=false;for(int dy=-4;dy<=4;dy++)for(int dx=-4;dx<=4;dx++)if(roads.HasTile(new Vector3Int(x+dx,y+dy)))nearRoad=true;
            if(!nearRoad)Visual(root,"Neighborhood grove "+i,art["tree"],new Vector2(x,y),new Vector2(3,4),true);
        }
        var details=Map(grid,"Meadow flowers and grass",-18);
        var flowers=Enumerable.Range(0,6).Select(i=>TileAsset("flower"+i,Existing("TilesetNature",3+i,10))).ToArray();
        for(int i=0;i<14000;i++)
        {
            int x=rng.Next(-250,250),y=rng.Next(-250,250);
            if(roads.HasTile(new Vector3Int(x,y))||data.houses.Any(h=>new Rect(h.exteriorPosition.x-7,h.exteriorPosition.y-3,15,14).Contains(new Vector2(x,y))))continue;
            details.SetTile(new Vector3Int(x,y),flowers[rng.Next(flowers.Length)]);
        }
        Collider(root,"West edge",new Vector2(-255,0),new Vector2(1,512));Collider(root,"East edge",new Vector2(255,0),new Vector2(1,512));
        Collider(root,"North edge",new Vector2(0,255),new Vector2(512,1));Collider(root,"South edge",new Vector2(0,-255),new Vector2(512,1));
        var bounds=Child(root,"Camera bounds").gameObject.AddComponent<PolygonCollider2D>();bounds.isTrigger=true;
        bounds.points=new[]{new Vector2(-255,-255),new Vector2(255,-255),new Vector2(255,255),new Vector2(-255,255)};runtime.exteriorBounds=bounds;
        var camera=Object.FindFirstObjectByType<CinemachineCamera>();runtime.townCamera=camera;
        if(camera!=null)
        {
            if(camera.GetComponent<CinemachinePositionComposer>()==null)camera.gameObject.AddComponent<CinemachinePositionComposer>();
            var conf=camera.GetComponent<CinemachineConfiner2D>()??camera.gameObject.AddComponent<CinemachineConfiner2D>();conf.BoundingShape2D=bounds;conf.InvalidateBoundingShapeCache();
            var lens=camera.Lens;lens.OrthographicSize=8;camera.Lens=lens;
        }
        var spawn=Object.FindFirstObjectByType<SceneSpawnManager>();if(spawn!=null)spawn.Configure("town-entry",Point(root,"Town safe arrival",new Vector2(0,-235)));
        Gate(root,new Vector2(0,-246),"Assets/Vung1.unity","farm-return");
        EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
        BuildFarmGate();
        EditorSceneManager.OpenScene("Assets/Vung2.unity");
        Validate();
    }
    static void BuildFarmGate()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Vung1.unity");
        var old=GameObject.Find("Town Gate");if(old!=null)Object.DestroyImmediate(old);
        var gate=new GameObject("Town Gate").transform;
        Gate(gate,new Vector2(32,-35),"Assets/Vung2.unity","town-entry");
        var point=Point(gate,"Farm safe return",new Vector2(32,-31));
        point.gameObject.AddComponent<SceneSpawnManager>().Configure("farm-return",point);
        EditorSceneManager.SaveScene(scene);
    }
    static void Gate(Transform parent,Vector2 p,string scene,string spawn)
    {
        var g=Child(parent,"Village Gate");
        Visual(g,"Moss pillar left",art["pillar"],p+new Vector2(-2,1),new Vector2(1.5f,3),true);
        Visual(g,"Moss pillar right",art["pillar"],p+new Vector2(2,1),new Vector2(1.5f,3),true);
        var trigger=Child(g,"Two way portal");trigger.position=p;var box=trigger.gameObject.AddComponent<BoxCollider2D>();box.isTrigger=true;box.size=new Vector2(2,1);
        trigger.gameObject.AddComponent<SceneTransition>().Configure(scene,spawn);
    }
    static void Layout(TownHouse h,int index)
    {
        var random=new System.Random(h.randomSeed);int kind=index%7;
        int w=kind<2?14:kind<4?18:22, height=kind<2?12:16;
        h.roomSize=new Vector2Int(w,height);h.interiorSpawnPoint=new Vector3(w/2f,2);
        h.furnitureConfiguration.Clear();bool mirror=(index%2)==0;
        void Add(string role,string sprite,float x,float y,float sx,float sy)
        {h.furnitureConfiguration.Add(new TownFurniture{role=role,sprite=art[sprite],position=new Vector2(mirror?w-x:x,y),size=new Vector2(sx,sy)});}
        Add("Bedroom bed","bed",2.5f,height-3,2,3);Add("Wardrobe","wardrobe",2.5f,height-5.5f,2,1.5f);
        Add("Kitchen counter","kitchen",w-3,height-1.5f,4,1);
        Add("Dining table","table",w-3,height-5,2.5f,1.5f);Add("Dining chair","chair",w-3,height-7,1,1);
        Add("Living sofa","sofa",3,3,3,1.5f);Add("Bookcase","shelf",w-2,3,2,1.5f);
        Add("Plant","plant",w/2f+(float)random.NextDouble(),height-1.2f,1,1);
        if(kind>0)Add("Bedroom partition","wall",3.5f,height-7.5f,6,.4f);
        foreach(var f in h.furnitureConfiguration)
            if(f.role=="Dining table"||f.role=="Dining chair"||f.role=="Living sofa")
                f.position+=new Vector2((float)random.NextDouble()*.4f-.2f,0);
        if(kind>=3)Add("Second bed","bed",5.5f,height-3,2,3);
        if(kind==5)Add("Shop counter","table",w-6,5,2,1);
        if(h.houseType=="Town hall")
        {
            h.furnitureConfiguration.RemoveAll(f=>f.role.Contains("bed")||f.role=="Wardrobe"||f.role=="Bedroom partition");
            Add("Public service desk","table",3,height-4,3,2);
        }
        if(h.houseType=="Clinic" && kind<3)Add("Treatment bed","bed",5.5f,height-3,2,3);
        if(h.houseType=="Market house" && kind!=5)Add("Market counter","table",w-6,5,2,1);
    }
    [MenuItem("FarmGame/Town/Validate baked town")]
    public static void Validate()
    {
        if(data==null)data=AssetDatabase.LoadAssetAtPath<TownDefinition>(DataPath);
        var errors=new List<string>();var ids=new HashSet<string>();
        foreach(var h in data.houses)
        {
            if(!ids.Add(h.houseID))errors.Add("Duplicate ID "+h.houseID);
            int w=h.roomSize.x,ht=h.roomSize.y;var blocked=new bool[w,ht];
            foreach(var f in h.furnitureConfiguration)
            {
                if(f.sprite==null)errors.Add(h.houseID+" missing sprite "+f.role);
                var rect=new Rect(f.position-f.size/2,f.size);
                if(rect.xMin<.5f||rect.xMax>w-.5f||rect.yMin<.5f||rect.yMax>ht-.5f)errors.Add(h.houseID+" outside wall "+f.role);
                foreach(var other in h.furnitureConfiguration)if(!ReferenceEquals(f,other) && rect.Overlaps(new Rect(other.position-other.size/2,other.size)))errors.Add(h.houseID+" overlapping furniture");
                for(int y=0;y<ht;y++)for(int x=0;x<w;x++)if(new Rect(rect.position-Vector2.one*.35f,rect.size+Vector2.one*.7f).Contains(new Vector2(x+.5f,y+.5f)))blocked[x,y]=true;
            }
            var seen=new HashSet<Vector2Int>();var q=new Queue<Vector2Int>();var start=new Vector2Int(w/2,2);q.Enqueue(start);seen.Add(start);
            if(blocked[start.x,start.y])errors.Add(h.houseID+" blocked spawn");
            while(q.Count>0){var p=q.Dequeue();foreach(var d in new[]{Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right}){var n=p+d;if(n.x>0&&n.x<w-1&&n.y>0&&n.y<ht-1&&!blocked[n.x,n.y]&&seen.Add(n))q.Enqueue(n);}}
            if(!seen.Contains(new Vector2Int(w/2,ht-3)))errors.Add(h.houseID+" no central route");
        }
        Physics2D.SyncTransforms();
        var street=Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None).First(m=>m.name=="Connected streets");
        var reachable=new HashSet<Vector2Int>();var queue=new Queue<Vector2Int>();
        var entry=new Vector2Int(0,-235);queue.Enqueue(entry);reachable.Add(entry);
        while(queue.Count>0)
        {
            var p=queue.Dequeue();
            foreach(var d in new[]{Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right})
            {
                var n=p+d;if(reachable.Contains(n)||!street.HasTile(new Vector3Int(n.x,n.y)))continue;
                if(Physics2D.OverlapCircleAll(new Vector2(n.x+.5f,n.y+.5f),.35f).Any(c=>!c.isTrigger))continue;
                reachable.Add(n);queue.Enqueue(n);
            }
        }
        foreach(var h in data.houses)
            if(!reachable.Contains(new Vector2Int(Mathf.FloorToInt(h.exitSpawnPoint.x),Mathf.FloorToInt(h.exitSpawnPoint.y))))errors.Add(h.houseID+" not connected to town gate");
        File.WriteAllText("Docs/Town/validation.txt",$"Map: 512 x 512 tiles\nHouses: {data.houses.Count}\nUnique IDs: {ids.Count}\nLayout families: 14 residential + 3 civic\nReachable street cells: {reachable.Count}\nErrors: {errors.Count}\n"+string.Join("\n",errors));
        if(errors.Count>0)throw new InvalidOperationException("Town validation failed: "+string.Join("; ",errors.Take(10)));
        Debug.Log("TOWN VALIDATION PASS: "+data.houses.Count+" furnished houses");
    }
    static Transform Child(Transform p,string name){var t=new GameObject(name).transform;t.SetParent(p,false);return t;}
    static Transform Point(Transform p,string name,Vector2 pos){var t=Child(p,name);t.position=pos;return t;}
    static void Collider(Transform p,string name,Vector2 pos,Vector2 size){var t=Point(p,name,pos);t.gameObject.AddComponent<BoxCollider2D>().size=size;}
    static void Visual(Transform p,string name,Sprite sprite,Vector2 pos,Vector2 size,bool solid)
    {
        var t=Point(p,name,pos);var r=t.gameObject.AddComponent<SpriteRenderer>();r.sprite=sprite;r.sortingLayerName="NguoiChoi";r.sortingOrder=2;
        var sorting=t.gameObject.AddComponent<SortingGroup>();sorting.sortingLayerName="NguoiChoi";sorting.sortingOrder=Mathf.RoundToInt(-(pos.y-size.y/2)*100);
        t.localScale=new Vector3(size.x/sprite.bounds.size.x,size.y/sprite.bounds.size.y,1);
        if(solid)t.gameObject.AddComponent<BoxCollider2D>().size=sprite.bounds.size;
    }
    static void Label(string text,Vector2 pos){var t=Point(root,text,pos);var label=t.gameObject.AddComponent<TextMesh>();label.text=text;label.characterSize=.35f;label.fontSize=32;label.color=new Color(.2f,.18f,.12f);}
    static Tilemap Map(Transform p,string name,int order){var t=Child(p,name);var m=t.gameObject.AddComponent<Tilemap>();var r=t.gameObject.AddComponent<TilemapRenderer>();r.sortingOrder=order;r.mode=TilemapRenderer.Mode.Chunk;return m;}
    static void Road(int x,int y,int w,int h,Tile tile){for(int j=y;j<y+h;j++)for(int i=x;i<x+w;i++)roads.SetTile(new Vector3Int(i,j),tile);}
    static Tile TileAsset(string name,Sprite s){string path=Folder+"/"+name+".asset";var t=AssetDatabase.LoadAssetAtPath<Tile>(path);if(t==null){t=ScriptableObject.CreateInstance<Tile>();AssetDatabase.CreateAsset(t,path);}t.sprite=s;t.colliderType=Tile.ColliderType.None;EditorUtility.SetDirty(t);return t;}
    static Sprite Existing(string name,int x,int y){return AssetDatabase.LoadAllAssetsAtPath("Assets/Titemap/"+name+".png").OfType<Sprite>().First(s=>Mathf.RoundToInt(s.rect.x/16)==x&&Mathf.RoundToInt((s.texture.height-s.rect.yMax)/16)==y);}
    static void PrepareArt()
    {
        art.Clear();
        art["grass"]=CropSingle("GrassTile","Assets/Titemap/TilesetFloor.png",0,192,16,16);
        art["road"]=CropSingle("RoadTile","Assets/Titemap/TilesetFloor.png",16,128,16,16);
        Slice("Exterior","Assets/Titemap/Towel/summer_town.es-ES..png",new[]{
            ("house0",0,0,128,150),("house1",128,8,128,168),("house2",256,10,144,166),("house3",400,0,112,144),
            ("house4",80,176,160,144),("house5",240,192,112,128),("house6",352,144,160,240),
            ("house7",0,176,80,144),("house8",80,320,144,128),("house9",0,640,192,160),
            ("tree",224,384,64,112),("bench",432,528,48,32),("fountain",256,496,80,96)});
        Slice("Interior","Assets/Titemap/Towel/townInterior..png",new[]{
            ("bed",0,112,48,64),("wardrobe",64,112,32,64),("table",192,312,48,32),("chair",176,336,16,32),
            ("sofa",160,280,32,40),("shelf",16,288,32,48),("kitchen",256,224,64,32),("plant",176,160,16,32),
            ("floor",128,80,16,16),("wall",336,0,16,16)});
        Slice("Gate","Assets/Titemap/TilesetVillageAbandoned.png",new[]{("pillar",0,48,32,48)});
    }
    static void Slice(string name,string source,(string id,int x,int y,int w,int h)[] rects)
    {
        string path=Folder+"/"+name+".png";
        if(!File.Exists(path))File.Copy(source,path);
        AssetDatabase.ImportAsset(path);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;importer.spritePixelsPerUnit=16;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=4096;
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
#pragma warning disable 618
        importer.spritesheet=rects.Select(r=>new SpriteMetaData{name=r.id,rect=new Rect(r.x,tex.height-r.y-r.h,r.w,r.h),alignment=0,pivot=new Vector2(.5f,.5f)}).ToArray();
#pragma warning restore 618
        importer.SaveAndReimport();foreach(var s in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())art[s.name]=s;
    }
    static Sprite CropSingle(string name,string source,int x,int y,int w,int h)
    {
        // Dedicated clamped textures prevent adjacent atlas pixels leaking between
        // repeated terrain tiles when the camera moves at sub-pixel coordinates.
        var image=new Texture2D(2,2,TextureFormat.RGBA32,false);image.LoadImage(File.ReadAllBytes(source));
        var crop=new Texture2D(w,h,TextureFormat.RGBA32,false);crop.SetPixels(image.GetPixels(x,image.height-y-h,w,h));crop.Apply();
        string path=Folder+"/"+name+".png";File.WriteAllBytes(path,crop.EncodeToPNG());Object.DestroyImmediate(image);Object.DestroyImmediate(crop);
        AssetDatabase.ImportAsset(path);var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=16;
        importer.filterMode=FilterMode.Point;importer.wrapMode=TextureWrapMode.Clamp;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}



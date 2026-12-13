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
public static partial class TownBuilderEditor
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
    public static void Build() => BuildOrganic();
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
        {
            var visual=art[sprite];
            var size=role=="Bedroom partition"?new Vector2(6,1):visual.rect.size/16;
            h.furnitureConfiguration.Add(new TownFurniture{role=role,sprite=visual,position=PixelArtGeometry.Snap(new Vector2(mirror?w-x:x,y)),size=size});
        }
        Add("Bedroom bed","bed",2.5f,height-3,2,3);Add("Wardrobe","wardrobe",2.5f,height-5.5f,2,1.5f);
        Add("Kitchen counter","kitchen",w-3,height-2,4,2);
        Add("Dining table","table",w-3,height-4.5f,3,2);Add("Dining chair","chair",w-3,height-6.5f,1,2);
        Add("Living sofa","sofa",3,3,3,1.5f);Add("Bookcase","shelf",w-2,3,2,1.5f);
        Add("Plant","plant",w/2f+2,2,1,2);
        if(kind>0)Add("Bedroom partition","wall",3.5f,height-7.5f,6,.4f);
        foreach(var f in h.furnitureConfiguration)
            if(f.role=="Dining table"||f.role=="Dining chair"||f.role=="Living sofa")
                f.position=PixelArtGeometry.Snap(f.position+new Vector2((float)random.NextDouble()*.4f-.2f,0));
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
                foreach(var other in h.furnitureConfiguration)if(!ReferenceEquals(f,other) && rect.Overlaps(new Rect(other.position-other.size/2,other.size)))errors.Add(h.houseID+" overlapping furniture: "+f.role+" / "+other.role);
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
        var entry=Vector2Int.FloorToInt(data.townSpawn);queue.Enqueue(entry);reachable.Add(entry);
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
        File.WriteAllText("Docs/Town/validation.txt",$"Map: {data.mapSize.x} x {data.mapSize.y} tiles\nHouses: {data.houses.Count}\nUnique IDs: {ids.Count}\nLayout families: 14 residential + 3 civic\nReachable street cells: {reachable.Count}\nErrors: {errors.Count}\n"+string.Join("\n",errors));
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
        PixelArtGeometry.Fit(r,size,new Vector3(pos.x,pos.y-size.y/2,0));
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
        Slice("Exterior","Assets/Titemap/Towel/summer/summer_town.es-ES..png",new[]{
            ("house0",0,0,128,150),("house1",128,8,128,168),("house2",256,10,144,166),("house3",400,0,112,144),
            ("house4",80,176,160,144),("house5",240,192,112,128),("house6",352,144,160,240),
            ("house7",0,176,80,144),("house8",80,320,144,128),("house9",0,640,192,160),
            ("tree",224,384,64,112),("bench",432,528,48,32),("fountain",256,496,80,96)});
        var furniture=new[]{("bed",0,176,32,48),("wardrobe",32,240,32,32),("table",192,320,48,32),("chair",176,336,16,32),
            ("sofa",192,240,48,32),("shelf",16,288,32,48),("kitchen",256,224,64,32),("plant",176,160,16,32),
            ("floor",128,80,16,16),("wall",336,0,16,16)};
        foreach(var f in furniture)art[f.Item1]=CropSingle("Interior16_"+f.Item1,"Assets/Titemap/Towel/townInterior..png",f.Item2,f.Item3,f.Item4,f.Item5,f.Item1!="floor"&&f.Item1!="wall");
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
        var textureSettings=new TextureImporterSettings();importer.ReadTextureSettings(textureSettings);textureSettings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(textureSettings);
        importer.SaveAndReimport();foreach(var s in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())art[s.name]=s;
    }
    static Sprite CropSingle(string name,string source,int x,int y,int w,int h,bool clean=false)
    {
        // Dedicated clamped textures prevent adjacent atlas pixels leaking between
        // repeated terrain tiles when the camera moves at sub-pixel coordinates.
        var image=new Texture2D(2,2,TextureFormat.RGBA32,false);image.LoadImage(File.ReadAllBytes(source));
        var crop=new Texture2D(w,h,TextureFormat.RGBA32,false);crop.SetPixels(image.GetPixels(x,image.height-y-h,w,h));crop.Apply();
        if(clean)
        {
            // Packed sheets have unrelated icons in empty corners of a facade's
            // rectangular crop. Retain the connected building, not floating scraps.
            var pixels=crop.GetPixels32();var visited=new bool[pixels.Length];var largest=new List<int>();
            for(int index=0;index<pixels.Length;index++)
            {
                if(visited[index]||pixels[index].a<16)continue;
                var component=new List<int>();var pending=new Queue<int>();pending.Enqueue(index);visited[index]=true;
                while(pending.Count>0)
                {
                    int p=pending.Dequeue();component.Add(p);int px=p%w,py=p/w;
                    for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                    {
                        int nx=px+dx,ny=py+dy;if(nx<0||nx>=w||ny<0||ny>=h)continue;int n=ny*w+nx;
                        if(visited[n]||pixels[n].a<16)continue;visited[n]=true;pending.Enqueue(n);
                    }
                }
                if(component.Count>largest.Count)largest=component;
            }
            var keep=new HashSet<int>(largest);for(int i=0;i<pixels.Length;i++)if(!keep.Contains(i))pixels[i]=new Color32(0,0,0,0);
            crop.SetPixels32(pixels);crop.Apply();
        }
        string path=Folder+"/"+name+".png";File.WriteAllBytes(path,crop.EncodeToPNG());Object.DestroyImmediate(image);Object.DestroyImmediate(crop);
        AssetDatabase.ImportAsset(path);var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=16;
        importer.filterMode=FilterMode.Point;importer.wrapMode=TextureWrapMode.Clamp;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;
        var textureSettings=new TextureImporterSettings();importer.ReadTextureSettings(textureSettings);textureSettings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(textureSettings);
        importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}







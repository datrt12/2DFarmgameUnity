using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;
using Unity.Cinemachine;
using Object=UnityEngine.Object;

public static partial class TownBuilderEditor
{
    const int VillageSize=224, VillageHalf=112;
    static TownSeasonLibrary seasons;
    static TownSeasonController seasonal;
    static readonly List<Rect> houseFootprints=new();
    static readonly HashSet<Vector2Int> pathCells=new();
    static readonly Dictionary<string,int> styleIDs=new();
    static readonly List<Vector2> treeFeet=new();
    static int treesCreated;
    static readonly Vector2Int[] directions={Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right};
    static readonly Vector2Int[] trailDirections={Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right,new(1,1),new(1,-1),new(-1,1),new(-1,-1)};
    [MenuItem("FarmGame/Town/Preview season/Spring")] static void PreviewSpring()=>PreviewSeason(SeasonType.Spring);
    [MenuItem("FarmGame/Town/Preview season/Summer")] static void PreviewSummer()=>PreviewSeason(SeasonType.Summer);
    [MenuItem("FarmGame/Town/Preview season/Autumn")] static void PreviewAutumn()=>PreviewSeason(SeasonType.Autumn);
    [MenuItem("FarmGame/Town/Preview season/Winter")] static void PreviewWinter()=>PreviewSeason(SeasonType.Winter);
    static void PreviewSeason(SeasonType season)
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("In Play Mode scenery follows FarmGameTime. Preview is Edit Mode only.");
        var controller=Object.FindFirstObjectByType<TownSeasonController>();
        if(controller==null)throw new InvalidOperationException("Open the built Vung2 scene first.");
        controller.ApplySeason(season);EditorUtility.SetDirty(controller);EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);SceneView.RepaintAll();
    }

    static void BuildOrganic()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode before building.");
        Directory.CreateDirectory(Folder);Directory.CreateDirectory("Docs/Town");
        AssetDatabase.Refresh();PrepareArt();PrepareSeasons();
        data=AssetDatabase.LoadAssetAtPath<TownDefinition>(DataPath);
        if(data==null){data=ScriptableObject.CreateInstance<TownDefinition>();AssetDatabase.CreateAsset(data,DataPath);}
        var previous=data.houses.ToDictionary(h=>h.houseID);
        data.houses=new List<TownHouse>();data.mapSize=new Vector2Int(VillageSize,VillageSize);
        data.townSpawn=new Vector2(0,-100);data.townPortal=new Vector2(0,-107);
        data.floor=art["floor"];data.wall=art["wall"];
        rng=new System.Random(data.seed);houseFootprints.Clear();pathCells.Clear();treeFeet.Clear();treesCreated=0;
        var scene=EditorSceneManager.OpenScene("Assets/Vung2.unity",OpenSceneMode.Single);
        var preserved=new Dictionary<string,Transform>();
        var old=GameObject.Find("Generated Town");
        if(old!=null)
        {
            foreach(var door in old.GetComponentsInChildren<TownDoor>())
                if(previous.TryGetValue(door.houseID,out var record)&&record.locked)
                {
                    var building=door.transform.parent;var delta=building.position-record.exteriorPosition;
                    record.exteriorPosition=building.position;record.entrancePosition=door.transform.position;record.exitSpawnPoint+=delta;
                    preserved[door.houseID]=building;building.SetParent(null,true);
                }
            Object.DestroyImmediate(old);
        }
        var legacy=GameObject.Find("Grid");if(legacy!=null)legacy.SetActive(false);
        root=new GameObject("Generated Town").transform;
        var runtime=root.gameObject.AddComponent<TownRuntime>();runtime.definition=data;runtime.exteriorZoom=4.6f;
        seasonal=root.gameObject.AddComponent<TownSeasonController>();seasonal.library=seasons;
        var grid=Child(root,"Town Grid");grid.gameObject.AddComponent<Grid>();
        terrain=Map(grid,"Grass",-20);roads=Map(grid,"Connected streets",-19);
        seasonal.ground=terrain;seasonal.paths=roads;
        var cells=new TileBase[VillageSize*VillageSize];for(int i=0;i<cells.Length;i++)cells[i]=seasons.ground[0];
        terrain.SetTilesBlock(new BoundsInt(-VillageHalf,-VillageHalf,0,VillageSize,VillageSize,1),cells);
        var trail=TileAsset("road",art["road"]);
        // A modest village green and a winding arrival lane, never a city street lattice.
        for(int y=-108;y<=-8;y++)
        {
            int x=y<-98?0:Mathf.RoundToInt(Mathf.Sin(y*.065f)*5+Mathf.Sin(y*.13f)*2);
            PathDisc(new Vector2Int(x,y),2,trail);
        }
        PathDisc(new Vector2Int(0,-1),7,trail);
        var plots=new List<Rect>();
        var planned=new Dictionary<string,Vector2>();
        var order=Enumerable.Range(1,100).OrderBy(i=>previous.TryGetValue("V2-H"+i.ToString("000"),out var h)&&h.houseType=="Town hall"?0:previous.TryGetValue("V2-H"+i.ToString("000"),out h)&&h.houseType=="Clinic"?1:previous.TryGetValue("V2-H"+i.ToString("000"),out h)&&h.houseType=="Market house"?2:3).ThenBy(i=>i).ToArray();
        Vector2[] clusters={new(-57,53),new(-5,61),new(51,48),new(-58,-3),new(48,-8),new(-52,-58),new(51,-62)};
        foreach(int number in order)
        {
            int clusterChoice=rng.Next(clusters.Length);
            string id="V2-H"+number.ToString("000");previous.TryGetValue(id,out var record);
            int variant=FacadeIndex(record,number);float width=FacadeWidth(variant);
            Vector2 p=default;Rect parcel=default;bool found=false;
            for(int attempt=0;attempt<50000;attempt++)
            {
                if(record!=null&&record.locked)p=record.exteriorPosition;
                else if(record!=null&&record.houseType=="Town hall")p=new Vector2(-18,13);
                else if(record!=null&&record.houseType=="Clinic")p=new Vector2(5,21);
                else if(record!=null&&record.houseType=="Market house")p=new Vector2(23,5);
                else
                {
                    Vector2 cluster=clusters[(clusterChoice+attempt/100)%clusters.Length];
                    p=attempt<6000?cluster+new Vector2(Bell()*24,Bell()*24):new Vector2(rng.Next(-97,98),rng.Next(-96,87));
                    p=new Vector2(Mathf.Round(p.x*2)/2,Mathf.Round(p.y*2)/2);
                }
                parcel=new Rect(p.x-width/2-1.3f,p.y-4,width+2.6f,15.5f);
                bool invalid=parcel.xMin<-101||parcel.xMax>101||parcel.yMin<-98||parcel.yMax>101||plots.Any(r=>r.Overlaps(parcel));
                if(p.magnitude<19)invalid=true;
                for(int y=Mathf.FloorToInt(parcel.yMin);y<parcel.yMax&&!invalid;y++)for(int x=Mathf.FloorToInt(parcel.xMin);x<parcel.xMax;x++)
                    if(pathCells.Contains(new Vector2Int(x,y))){invalid=true;break;}
                if(!invalid){found=true;break;}
                if(record!=null&&(record.locked||record.houseType=="Town hall"||record.houseType=="Clinic"||record.houseType=="Market house"))break;
            }
            if(!found)throw new InvalidOperationException("No safe compact parcel for "+id+". Unlock any old out-of-bounds buildings first.");
            planned[id]=p;plots.Add(parcel);
            houseFootprints.Add(new Rect(p.x-width/2-.8f,p.y-.1f,width+1.6f,10.9f));
        }
        // Preserve IDs, existing furniture configurations, seeds and house functions.
        for(int number=1;number<=100;number++)
        {
            string id="V2-H"+number.ToString("000");var p=planned[id];
            var h=previous.TryGetValue(id,out var record)?record:new TownHouse{houseID=id,randomSeed=data.seed+number*7919,houseType=new[]{"Cottage","Two rooms","Family","Two bedrooms","Large home","Shop home","Shared home"}[number%7],interiorLayoutID="L"+(number%14).ToString("00")};
            int variant=FacadeIndex(h,number);float width=FacadeWidth(variant);
            float doorX=new[]{1.4f,-.6f,-1f,0,.8f,-2.8f,-1.7f,-.2f,0,-.25f}[variant];
            if(!h.locked)
            {
                h.exteriorPosition=p;h.entrancePosition=(Vector3)p+new Vector3(doorX,-1.2f);h.exitSpawnPoint=(Vector3)p+new Vector3(doorX,-2.5f);
                h.district=p.magnitude<40?"A":p.y<-30?"D":p.x<0?"B":"C";
            }
            if(!h.locked || h.furnitureConfiguration.Count==0)Layout(h,number);
            data.houses.Add(h);
            if(preserved.TryGetValue(id,out var saved))
            {
                saved.SetParent(root,true);
                var facade=saved.Find("Facade")?.GetComponent<SpriteRenderer>();if(facade!=null)Bind(facade,"house"+variant);
                continue;
            }
            var house=Child(root,id+" "+h.houseType);house.position=p;
            SeasonalVisual(house,"Facade","house"+variant,p+new Vector2(0,5),new Vector2(width,10),false);
            float left=doorX+width/2-1,right=width/2-doorX-1;
            Collider(house,"Left body",p+new Vector2(-width/2+left/2,2),new Vector2(left,4));
            Collider(house,"Right body",p+new Vector2(doorX+1+right/2,2),new Vector2(right,4));
            Collider(house,"Rear wall",p+new Vector2(0,4),new Vector2(width,.4f));
            Collider(house,"Door threshold",p+new Vector2(doorX,.05f),new Vector2(2,.2f));
            var door=Child(house,"Door E");door.position=h.entrancePosition;door.gameObject.AddComponent<TownDoor>().houseID=id;
            if(number%3==0)SeasonalVisual(house,"Garden bench","bench",p+new Vector2(-width/2-.2f,-1.4f),new Vector2(1.7f,.8f),false);
        }
        // Organic paths find their way around buildings and reuse existing trails.
        foreach(var h in data.houses.OrderBy(h=>h.exitSpawnPoint.sqrMagnitude))
        {
            var start=Vector2Int.FloorToInt(h.exitSpawnPoint);
            foreach(var cell in FindTrail(start,new Vector2Int(0,-8)))PathDisc(cell,1,trail);
        }
        SeasonalVisual(root,"Village fountain","fountain",new Vector2(0,2),new Vector2(4,4),true);
        for(int i=0;i<4;i++)SeasonalVisual(root,"Village green bench "+i,"bench",new Vector2(i%2==0?-6:6,i<2?3:-4),new Vector2(2,1),false);
        var details=Map(grid,"Meadow flowers and grass",-18);seasonal.details=details;
        var flowers=Enumerable.Range(0,6).Select(i=>TileAsset("flower"+i,Existing("TilesetNature",3+i,10)))
            .Concat(new[]{0,1,3,6}.Select(i=>TileAsset("bloom"+i,Existing("TilesetNature",i,11)))).ToArray();
        for(int i=0;i<5600;i++)
        {
            int x=rng.Next(-109,110),y=rng.Next(-109,110);
            if(NearTrail(new Vector2(x+.5f,y+.5f),1)||houseFootprints.Any(r=>r.Contains(new Vector2(x,y))))continue;
            details.SetTile(new Vector3Int(x,y),flowers[rng.Next(flowers.Length)]);
        }
        // Tall trees shelter the edges; small garden trees and shrubs fill village gaps.
        for(int attempt=0;attempt<40000&&treesCreated<1050;attempt++)
        {
            int family=rng.Next(100)<60?rng.Next(0,5):rng.Next(5,7);
            bool gardenPhase=treesCreated<350 && attempt<20000;
            Vector2 foot=gardenPhase?new Vector2((float)rng.NextDouble()*174-87,(float)rng.NextDouble()*174-87):new Vector2((float)rng.NextDouble()*216-108,(float)rng.NextDouble()*216-108);
            if(!gardenPhase && attempt%3!=0)
            {
                var c=new Vector2(attempt%2==0?-100:100,(attempt%7-3)*30);
                foot=c+new Vector2(Bell()*16,Bell()*16);
            }
            float width=family==0?3:family==1?3.7f:family==2?3.3f:family==3?2.7f:family==4?2.1f:family==5?1.7f:1.2f;
            float height=family==0?4.5f:family==1?4.7f:family==2?3.6f:family==3?3:family==4?2.1f:family==5?1.5f:1;
            var canopy=new Rect(foot.x-width/2,foot.y,width,height);
            if(canopy.xMin<-110||canopy.xMax>110||canopy.yMin<-109||canopy.yMax>110||foot.magnitude<12)continue;
            if(NearTrail(foot,2.2f)||houseFootprints.Any(r=>r.Overlaps(canopy))||treeFeet.Any(p=>(p-foot).sqrMagnitude<2.8f))continue;
            var tree=SeasonalVisual(root,"Vegetation "+treesCreated+" type "+family,"tree"+family,foot+new Vector2(0,height/2),new Vector2(width,height),false);
            // Only the trunk blocks walking, not the whole canopy.
            var box=tree.gameObject.AddComponent<BoxCollider2D>();box.size=new Vector2(.5f/tree.localScale.x,.35f/tree.localScale.y);box.offset=tree.InverseTransformPoint(foot+new Vector2(0,.17f));
            treeFeet.Add(foot);treesCreated++;
        }
        Collider(root,"West edge",new Vector2(-111,0),new Vector2(1,224));Collider(root,"East edge",new Vector2(111,0),new Vector2(1,224));
        Collider(root,"North edge",new Vector2(0,111),new Vector2(224,1));Collider(root,"South edge",new Vector2(0,-111),new Vector2(224,1));
        var bounds=Child(root,"Camera bounds").gameObject.AddComponent<PolygonCollider2D>();bounds.isTrigger=true;
        bounds.points=new[]{new Vector2(-111,-111),new Vector2(111,-111),new Vector2(111,111),new Vector2(-111,111)};runtime.exteriorBounds=bounds;
        var camera=Object.FindFirstObjectByType<CinemachineCamera>();runtime.townCamera=camera;
        if(camera!=null)
        {
            if(camera.GetComponent<CinemachinePositionComposer>()==null)camera.gameObject.AddComponent<CinemachinePositionComposer>();
            var conf=camera.GetComponent<CinemachineConfiner2D>()??camera.gameObject.AddComponent<CinemachineConfiner2D>();conf.BoundingShape2D=bounds;conf.InvalidateBoundingShapeCache();
            var lens=camera.Lens;lens.OrthographicSize=runtime.exteriorZoom;camera.Lens=lens;
        }
        var spawn=Object.FindFirstObjectByType<SceneSpawnManager>();if(spawn!=null)spawn.Configure("town-entry",Point(root,"Town safe arrival",data.townSpawn));
        Gate(root,data.townPortal,"Assets/Vung1.unity","farm-return");
        seasonal.ApplySeason(SeasonType.Spring);
        Physics2D.SyncTransforms();Validate();
        var nearest=data.houses.Select(h=>data.houses.Where(o=>o!=h).Min(o=>Vector2.Distance(h.exteriorPosition,o.exteriorPosition))).ToArray();
        File.WriteAllText("Docs/Town/compact-layout.txt",$"Map: 224 x 224\nHouses: {data.houses.Count}\nTree and shrub instances: {treesCreated}\nVegetation families: 7\nNearest neighbor average: {nearest.Average():F2} units\nNearest neighbor minimum: {nearest.Min():F2} units\nSeasonal sprite bindings: {seasonal.bindings.Count}\nTrail tiles: {pathCells.Count}\n");
        EditorUtility.SetDirty(data);EditorUtility.SetDirty(seasons);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
        // Farm gate destination ID stays unchanged; only the town endpoint moved.
        Debug.Log("COMPACT SEASONAL VILLAGE BUILT");
    }
    static int FacadeIndex(TownHouse h,int number)=>h?.houseType=="Town hall"?9:h?.houseType=="Clinic"?7:h?.houseType=="Market house"?8:number%7;
    static float FacadeWidth(int variant)=>variant==9?12:variant==4?10:variant==5?9:8;
    static float Bell()=>((float)rng.NextDouble()+(float)rng.NextDouble()+(float)rng.NextDouble()-1.5f)*1.6f;
    static bool NearTrail(Vector2 position,float radius)
    {
        var p=Vector2Int.FloorToInt(position);int r=Mathf.CeilToInt(radius);
        for(int y=-r;y<=r;y++)for(int x=-r;x<=r;x++)if(pathCells.Contains(p+new Vector2Int(x,y)))return true;
        return false;
    }
    static void PathDisc(Vector2Int center,int radius,Tile tile)
    {
        for(int y=-radius;y<=radius;y++)for(int x=-radius;x<=radius;x++)
        {
            if(x*x+y*y>radius*radius+.5f)continue;var p=center+new Vector2Int(x,y);
            if(p.x<=-110||p.x>=110||p.y<=-110||p.y>=110)continue;
            roads.SetTile(new Vector3Int(p.x,p.y),tile);pathCells.Add(p);
        }
    }
    static IEnumerable<Vector2Int> FindTrail(Vector2Int start,Vector2Int goal)
    {
        var blocked=new bool[VillageSize,VillageSize];
        foreach(var rect in houseFootprints)
            for(int y=Mathf.FloorToInt(rect.yMin)-1;y<=rect.yMax+1;y++)for(int x=Mathf.FloorToInt(rect.xMin)-1;x<=rect.xMax+1;x++)
                if(x>-110&&x<110&&y>-110&&y<110&&new Rect(rect.position-Vector2.one*.7f,rect.size+Vector2.one*1.4f).Contains(new Vector2(x+.5f,y+.5f)))blocked[x+112,y+112]=true;
        var open=new SortedSet<(float cost,int serial,Vector2Int point)>(Comparer<(float cost,int serial,Vector2Int point)>.Create((a,b)=>a.cost!=b.cost?a.cost.CompareTo(b.cost):a.serial.CompareTo(b.serial)));
        var cost=new Dictionary<Vector2Int,float>{{start,0}};var parent=new Dictionary<Vector2Int,Vector2Int>();int sequence=0;
        open.Add((0,sequence++,start));bool found=false;
        while(open.Count>0)
        {
            var item=open.Min;open.Remove(item);var p=item.point;
            if(p==goal){found=true;break;}
            foreach(var delta in trailDirections)
            {
                var n=p+delta;if(n.x<=-109||n.x>=109||n.y<=-109||n.y>=109||blocked[n.x+112,n.y+112])continue;
                bool diagonal=delta.x!=0&&delta.y!=0;
                if(diagonal&&(blocked[p.x+delta.x+112,p.y+112]||blocked[p.x+112,p.y+delta.y+112]))continue;
                float noise=Mathf.PerlinNoise((n.x+300)*.07f,(n.y+300)*.07f);
                float next=cost[p]+(diagonal?1.4142f:1)*(pathCells.Contains(n)?.75f:1+noise*1.9f);
                if(cost.TryGetValue(n,out float known)&&known<=next)continue;
                cost[n]=next;parent[n]=p;open.Add((next+Vector2Int.Distance(n,goal)*.7f,sequence++,n));
            }
        }
        if(!found)throw new InvalidOperationException("No walkable trail from house at "+start);
        var result=new List<Vector2Int>{goal};var current=goal;
        while(current!=start){current=parent[current];result.Add(current);}return result;
    }
    static Transform SeasonalVisual(Transform p,string name,string key,Vector2 pos,Vector2 size,bool solid)
    {
        var sprite=seasons.styles[styleIDs[key]].sprites[0];
        var t=Point(p,name,pos);var r=t.gameObject.AddComponent<SpriteRenderer>();r.sprite=sprite;r.sortingLayerName="NguoiChoi";
        var group=t.gameObject.AddComponent<SortingGroup>();group.sortingLayerName="NguoiChoi";group.sortingOrder=Mathf.RoundToInt(-(pos.y-size.y/2)*100);
        t.localScale=new Vector3(size.x/sprite.bounds.size.x,size.y/sprite.bounds.size.y,1);
        if(solid)t.gameObject.AddComponent<BoxCollider2D>().size=sprite.bounds.size;
        Bind(r,key);return t;
    }
    static void Bind(SpriteRenderer target,string key)
    {
        var region=(Vector2)target.bounds.size;var feet=target.transform.position-new Vector3(0,region.y/2,0);
        seasonal.bindings.Add(new TownSeasonBinding{target=target,style=styleIDs[key],region=region,feet=feet});
        PixelArtGeometry.Fit(target,region,feet);
    }
    static void PrepareSeasons()
    {
        string path="Assets/Data/TownSeasonLibrary.asset";seasons=AssetDatabase.LoadAssetAtPath<TownSeasonLibrary>(path);
        if(seasons==null){seasons=ScriptableObject.CreateInstance<TownSeasonLibrary>();AssetDatabase.CreateAsset(seasons,path);}
        seasons.styles.Clear();styleIDs.Clear();
        var rectangles=new[]{("house0",0,0,128,150),("house1",128,8,128,168),("house2",256,10,144,166),("house3",400,0,112,144),
            ("house4",80,176,160,144),("house5",240,192,112,128),("house6",352,144,160,240),("house7",0,176,80,144),
            ("house8",80,320,144,128),("house9",0,640,192,160),("tree0",224,384,64,112),("tree5",288,384,48,48),("tree6",288,432,32,32),
            ("bench",432,528,48,32),("fountain",256,496,80,96)};
        string[] sheets={"spring/spring_town..png","summer/summer_town.es-ES..png","fall/fall_town..png","winter/winter_town..png"};
        for(int season=0;season<4;season++)
        {
            Slice("Season"+season,"Assets/Titemap/Towel/"+sheets[season],rectangles);
            foreach(var rect in rectangles)
            {
                if(!styleIDs.TryGetValue(rect.Item1,out int index)){index=seasons.styles.Count;styleIDs[rect.Item1]=index;seasons.styles.Add(new TownSeasonStyle{key=rect.Item1});}
                seasons.styles[index].sprites[season]=rect.Item1.StartsWith("house")
                    ?CropSingle(rect.Item1+"_season"+season,"Assets/Titemap/Towel/"+sheets[season],rect.Item2,rect.Item3,rect.Item4,rect.Item5,true)
                    :art[rect.Item1];
            }
        }
        // Native, visually inspected Nature/tree sheets provide more than the village's one tree shape.
        AddNature("tree1",new[]{(0,32,64,48),(0,32,64,48),(0,32,64,48),(64,80,64,48)});
        AddNature("tree2",new[]{(192,32,64,48),(64,32,64,48),(144,288,48,48),(128,32,64,48)});
        AddNature("tree3",new[]{(0,288,48,48),(48,288,48,48),(144,288,48,48),(96,288,48,48)});
        AddNature("tree4",new[]{(224,0,32,32),(0,0,32,32),(144,288,48,48),(192,0,32,32)});
        seasons.ground=new TileBase[4];
        for(int i=0;i<4;i++)
        {
            var sprite=CropSingle("SeasonGrass"+i,"Assets/Titemap/TilesetFloor.png",i==3?16:0,i==3?240:192,16,16);
            seasons.ground[i]=TileAsset("seasonGround"+i,sprite);
        }
        seasons.groundColors=new[]{new Color(.93f,1,.88f),Color.white,new Color(1,.84f,.6f),Color.white};
        seasons.roadColors=new[]{Color.white,Color.white,new Color(.97f,.86f,.75f),new Color(.8f,.85f,.88f)};
    }
    static void AddNature(string key,(int x,int y,int w,int h)[] rects)
    {
        var style=new TownSeasonStyle{key=key};
        for(int i=0;i<4;i++){var r=rects[i];style.sprites[i]=CropSingle(key+"_"+i,"Assets/Titemap/TilesetNature.png",r.x,r.y,r.w,r.h);}
        styleIDs[key]=seasons.styles.Count;seasons.styles.Add(style);
    }
}


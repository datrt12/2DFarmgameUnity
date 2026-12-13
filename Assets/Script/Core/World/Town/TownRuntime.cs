// ============================================================================
// [CHỨC NĂNG]: TownRuntime — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using System.Collections.Generic;
using FarmGame.Audio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using Unity.Cinemachine;
using UnityEngine.Rendering;

/// <summary>One active furnished interior, deterministic data baked by the editor.</summary>
public class TownRuntime : MonoBehaviour
{
    public TownDefinition definition;
    public PolygonCollider2D exteriorBounds;
    public CinemachineCamera townCamera;
    public float exteriorZoom=6.8f;
    public bool IsInside=>current!=null;
    private GameObject interior;
    private TownHouse current;
    private TownDoor nearby;
    private TownDoor cachedInteriorDoor;
    private InventoryUI cachedInventoryUI;
    private Transform player;
    private readonly Dictionary<string,TownDoor> doors=new();
    private float cooldown;
    private readonly Vector3 origin = new(1024,0,0);
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    void Start(){foreach(var door in GetComponentsInChildren<TownDoor>())doors[door.houseID]=door;cachedInventoryUI=FindFirstObjectByType<InventoryUI>();SetBounds(exteriorBounds,exteriorZoom);TownDirectStart.EnsurePlayer();}
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    void OnDisable(){GameplayEnvironment.SetIndoor(this,false);}
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    void Update()
    {
        if(player==null){var p=GameObject.FindGameObjectWithTag("Player");if(p!=null)player=p.transform;return;}
        nearby=null;
        if(current!=null)
        {
            if(Vector2.Distance(player.position,origin+new Vector3(current.roomSize.x/2f,1,0))<2)
                nearby=cachedInteriorDoor;
        }
        else
        {
            // 100 records: no per-house Update, trigger or interior instance.
            foreach(var h in definition.houses)
                if(Vector2.Distance(player.position,h.entrancePosition)<1.8f)
                { nearby=FindDoor(h.houseID);break; }
        }
        if(cachedInventoryUI==null)cachedInventoryUI=FindFirstObjectByType<InventoryUI>();
        if(!GameTestMenu.BlocksInput && nearby!=null && Time.unscaledTime>cooldown && Keyboard.current!=null && Keyboard.current.eKey.wasPressedThisFrame
           && !CalendarUI.IsOpen && !TradingUI.AnyOpen && !(cachedInventoryUI?.IsOpen??false))
        {if(current==null)Enter(nearby.houseID);else Exit();cooldown=Time.unscaledTime+.4f;}
    }
    TownDoor FindDoor(string id)
    {doors.TryGetValue(id,out var door);return door;}
    private GUIStyle doorHint;
    void OnGUI()
    {
        if (GameTestMenu.BlocksInput || nearby == null || CalendarUI.IsOpen || TradingUI.AnyOpen) return;
        doorHint ??= new GUIStyle(GUI.skin.box) { font = GameText.NativeFont, fontSize = 24 };
        GUI.Box(new Rect(Screen.width / 2f - 140, Screen.height - 152, 280, 34),
            current == null ? "[E] Vao nha " + nearby.houseID : "[E] Ra ngoai", doorHint);
    }
    public bool Enter(string id)
    {
        if(current!=null)return false;
        current=definition.houses.Find(h=>h.houseID==id);if(current==null)return false;
        GameplayEnvironment.SetIndoor(this,true);
        interior=new GameObject("Interior "+id);
        var grid=new GameObject("Grid",typeof(Grid));grid.transform.SetParent(interior.transform);grid.transform.position=origin;
        var map=new GameObject("Floor",typeof(Tilemap),typeof(TilemapRenderer));map.transform.SetParent(grid.transform,false);
        var tile=ScriptableObject.CreateInstance<Tile>();tile.sprite=definition.floor;tile.colliderType=Tile.ColliderType.None;
        floorTile=tile;
        for(int y=0;y<current.roomSize.y;y++)for(int x=0;x<current.roomSize.x;x++)map.GetComponent<Tilemap>().SetTile(new Vector3Int(x,y),tile);
        map.GetComponent<TilemapRenderer>().sortingOrder=-5;
        int w=current.roomSize.x,h=current.roomSize.y;
        var walls=new GameObject("Walls 16x16",typeof(Tilemap),typeof(TilemapRenderer));walls.transform.SetParent(grid.transform,false);
        wallTile=ScriptableObject.CreateInstance<Tile>();wallTile.sprite=definition.wall;wallTile.colliderType=Tile.ColliderType.None;
        var wallMap=walls.GetComponent<Tilemap>();walls.GetComponent<TilemapRenderer>().sortingOrder=-4;
        for(int x=0;x<w;x++){wallMap.SetTile(new Vector3Int(x,h-1),wallTile);if(x!=w/2-1&&x!=w/2)wallMap.SetTile(new Vector3Int(x,0),wallTile);}
        for(int y=1;y<h-1;y++){wallMap.SetTile(new Vector3Int(0,y),wallTile);wallMap.SetTile(new Vector3Int(w-1,y),wallTile);}
        WallCollider("North wall",new Vector2(w/2f,h-.5f),new Vector2(w,1));
        WallCollider("West wall",new Vector2(.5f,h/2f),new Vector2(1,h));
        WallCollider("East wall",new Vector2(w-.5f,h/2f),new Vector2(1,h));
        WallCollider("South west",new Vector2(w/4f-.5f,.5f),new Vector2(w/2f-1,1));
        WallCollider("South east",new Vector2(3*w/4f+.5f,.5f),new Vector2(w/2f-1,1));
        // The doorway is an interaction boundary; walking through it must not strand
        // the player outside the furnished room before E has returned them outdoors.
        var threshold=new GameObject("Exit threshold",typeof(BoxCollider2D));
        threshold.transform.SetParent(interior.transform);threshold.transform.position=origin+new Vector3(w/2f,.1f);
        threshold.GetComponent<BoxCollider2D>().size=new Vector2(2,.4f);
        foreach(var f in current.furnitureConfiguration)Block(f.role,f.position,f.size,f.sprite);
        var door=new GameObject("Exit",typeof(TownDoor));door.transform.SetParent(interior.transform);door.transform.position=origin+new Vector3(w/2f,1);cachedInteriorDoor=door.GetComponent<TownDoor>();cachedInteriorDoor.exit=true;
        var bounds=interior.AddComponent<PolygonCollider2D>();bounds.isTrigger=true;
        bounds.points=new[]{(Vector2)origin,(Vector2)origin+new Vector2(w,0),(Vector2)origin+new Vector2(w,h),(Vector2)origin+new Vector2(0,h)};
        SetBounds(bounds,Mathf.Min(exteriorZoom,h/2f-1));Warp(origin+current.interiorSpawnPoint);GameplaySFXManager.PlayDoorOpen();return true;
    }
    private Tile floorTile,wallTile;
    void WallCollider(string label,Vector2 position,Vector2 size)
    {var go=new GameObject(label,typeof(BoxCollider2D));go.transform.SetParent(interior.transform);go.transform.position=origin+(Vector3)position;go.GetComponent<BoxCollider2D>().size=size;}
    void Block(string label,Vector2 p,Vector2 size,Sprite sprite)
    {
        var go=new GameObject(label,typeof(SpriteRenderer),typeof(BoxCollider2D));go.transform.SetParent(interior.transform);go.transform.position=origin+(Vector3)p;
        var r=go.GetComponent<SpriteRenderer>();r.sprite=sprite;r.sortingLayerName="NguoiChoi";r.sortingOrder=5;
        // A 16-source-pixel tile is exactly one world unit; furniture keeps its source aspect.
        go.transform.localScale=Vector3.one;
        if(label=="Bedroom partition"){r.drawMode=SpriteDrawMode.Tiled;r.size=size;}
        go.GetComponent<BoxCollider2D>().size=size;
        var sorting=go.AddComponent<SortingGroup>();sorting.sortingLayerName="NguoiChoi";sorting.sortingOrder=Mathf.RoundToInt(-(p.y-size.y/2)*100);
    }
    public void Exit()
    {
        if(current==null)return;var p=current.exitSpawnPoint;current=null;cachedInteriorDoor=null;
        GameplayEnvironment.SetIndoor(this,false);
        GameplaySFXManager.PlayDoorClose();
        interior.SetActive(false);SetBounds(exteriorBounds,exteriorZoom);Warp(p);Destroy(interior);Destroy(floorTile);Destroy(wallTile);
    }
    void SetBounds(PolygonCollider2D bounds,float zoom)
    {
        if(townCamera==null)return;
        var confiner=townCamera.GetComponent<CinemachineConfiner2D>();
        if(confiner!=null){confiner.BoundingShape2D=bounds;confiner.InvalidateBoundingShapeCache();}
        var main=Camera.main;float aspect=Mathf.Max(16f/9,main!=null?main.aspect:16f/9);
        var lens=townCamera.Lens;lens.OrthographicSize=Mathf.Min(zoom,(bounds.bounds.size.x-1)/(2*aspect),(bounds.bounds.size.y-1)/2);townCamera.Lens=lens;
    }
    void Warp(Vector3 destination)
    {
        if(player==null){var p=GameObject.FindGameObjectWithTag("Player");if(p!=null)player=p.transform;}
        if(player==null)return;
        Vector3 delta=destination-player.position;player.position=destination;
        var rb=player.GetComponent<Rigidbody2D>();if(rb!=null){rb.position=destination;rb.linearVelocity=Vector2.zero;}
        Physics2D.SyncTransforms();
        if(townCamera!=null){townCamera.Follow=player;townCamera.OnTargetObjectWarped(player,delta);townCamera.PreviousStateIsValid=false;}
        var brain=player.GetComponentInChildren<CinemachineBrain>();if(brain!=null)brain.ResetState();
    }
}

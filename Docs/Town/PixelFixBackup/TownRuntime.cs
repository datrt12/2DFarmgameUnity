using System.Collections.Generic;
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
    private GameObject interior;
    private TownHouse current;
    private TownDoor nearby;
    private Transform player;
    private readonly Dictionary<string,TownDoor> doors=new();
    private float cooldown;
    private readonly Vector3 origin = new(1024,0,0);
    void Start(){foreach(var door in GetComponentsInChildren<TownDoor>())doors[door.houseID]=door;TownDirectStart.EnsurePlayer();}
    void Update()
    {
        if(player==null){var p=GameObject.FindGameObjectWithTag("Player");if(p!=null)player=p.transform;return;}
        nearby=null;
        if(current!=null)
        {
            if(Vector2.Distance(player.position,origin+new Vector3(current.roomSize.x/2f,1,0))<2)
                nearby=interior.GetComponentInChildren<TownDoor>();
        }
        else
        {
            // 100 records: no per-house Update, trigger or interior instance.
            foreach(var h in definition.houses)
                if(Vector2.Distance(player.position,h.entrancePosition)<1.8f)
                { nearby=FindDoor(h.houseID);break; }
        }
        if(nearby!=null && Time.unscaledTime>cooldown && Keyboard.current!=null && Keyboard.current.eKey.wasPressedThisFrame
           && !CalendarUI.IsOpen && !TradingUI.AnyOpen && !(FindFirstObjectByType<InventoryUI>()?.IsOpen??false))
        {if(current==null)Enter(nearby.houseID);else Exit();cooldown=Time.unscaledTime+.4f;}
    }
    TownDoor FindDoor(string id)
    {doors.TryGetValue(id,out var door);return door;}
    void OnGUI(){if(nearby!=null)GUI.Box(new Rect(Screen.width/2-130,Screen.height-85,260,34),current==null?"[E] Vao nha / Enter "+nearby.houseID:"[E] Ra ngoai / Exit");}
    public bool Enter(string id)
    {
        if(current!=null)return false;
        current=definition.houses.Find(h=>h.houseID==id);if(current==null)return false;
        interior=new GameObject("Interior "+id);
        var grid=new GameObject("Grid",typeof(Grid));grid.transform.SetParent(interior.transform);grid.transform.position=origin;
        var map=new GameObject("Floor",typeof(Tilemap),typeof(TilemapRenderer));map.transform.SetParent(grid.transform,false);
        var tile=ScriptableObject.CreateInstance<Tile>();tile.sprite=definition.floor;tile.colliderType=Tile.ColliderType.None;
        floorTile=tile;
        for(int y=0;y<current.roomSize.y;y++)for(int x=0;x<current.roomSize.x;x++)map.GetComponent<Tilemap>().SetTile(new Vector3Int(x,y),tile);
        map.GetComponent<TilemapRenderer>().sortingOrder=-5;
        int w=current.roomSize.x,h=current.roomSize.y;
        Block("North wall",new Vector2(w/2f,h-.35f),new Vector2(w,.7f),definition.wall);
        Block("West wall",new Vector2(.25f,h/2f),new Vector2(.5f,h),definition.wall);
        Block("East wall",new Vector2(w-.25f,h/2f),new Vector2(.5f,h),definition.wall);
        Block("South west",new Vector2(w/4f-.5f,.2f),new Vector2(w/2f-1,.4f),definition.wall);
        Block("South east",new Vector2(3*w/4f+.5f,.2f),new Vector2(w/2f-1,.4f),definition.wall);
        // The doorway is an interaction boundary; walking through it must not strand
        // the player outside the furnished room before E has returned them outdoors.
        var threshold=new GameObject("Exit threshold",typeof(BoxCollider2D));
        threshold.transform.SetParent(interior.transform);threshold.transform.position=origin+new Vector3(w/2f,.1f);
        threshold.GetComponent<BoxCollider2D>().size=new Vector2(2,.4f);
        foreach(var f in current.furnitureConfiguration)Block(f.role,f.position,f.size,f.sprite);
        var door=new GameObject("Exit",typeof(TownDoor));door.transform.SetParent(interior.transform);door.transform.position=origin+new Vector3(w/2f,1);door.GetComponent<TownDoor>().exit=true;
        var bounds=interior.AddComponent<PolygonCollider2D>();bounds.isTrigger=true;
        bounds.points=new[]{(Vector2)origin,(Vector2)origin+new Vector2(w,0),(Vector2)origin+new Vector2(w,h),(Vector2)origin+new Vector2(0,h)};
        SetBounds(bounds,Mathf.Min(4,h/2f-1));Warp(origin+current.interiorSpawnPoint);return true;
    }
    private Tile floorTile;
    void Block(string label,Vector2 p,Vector2 size,Sprite sprite)
    {
        var go=new GameObject(label,typeof(SpriteRenderer),typeof(BoxCollider2D));go.transform.SetParent(interior.transform);go.transform.position=origin+(Vector3)p;
        var r=go.GetComponent<SpriteRenderer>();r.sprite=sprite;r.sortingLayerName="NguoiChoi";r.sortingOrder=5;
        if(sprite!=null)go.transform.localScale=new Vector3(size.x/sprite.bounds.size.x,size.y/sprite.bounds.size.y,1);
        go.GetComponent<BoxCollider2D>().size=sprite!=null?(Vector2)sprite.bounds.size:size;
        var sorting=go.AddComponent<SortingGroup>();sorting.sortingLayerName="NguoiChoi";sorting.sortingOrder=Mathf.RoundToInt(-(p.y-size.y/2)*100);
    }
    public void Exit()
    {
        if(current==null)return;var p=current.exitSpawnPoint;current=null;
        interior.SetActive(false);SetBounds(exteriorBounds,8);Warp(p);Destroy(interior);Destroy(floorTile);
    }
    void SetBounds(PolygonCollider2D bounds,float zoom)
    {
        if(townCamera==null)return;
        var confiner=townCamera.GetComponent<CinemachineConfiner2D>();
        if(confiner!=null){confiner.BoundingShape2D=bounds;confiner.InvalidateBoundingShapeCache();}
        var main=Camera.main;float aspect=main!=null?main.aspect:16f/9;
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

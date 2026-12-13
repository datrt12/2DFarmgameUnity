// ============================================================================
// [CHỨC NĂNG]: FarmCursor — Hệ thống Canh tác Nông nghiệp
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Canh tác Nông nghiệp trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>Renders the exact FarmTarget used by the action, including invalid targets and the locked swing cell.</summary>
[DefaultExecutionOrder(150)]
public class FarmCursor : MonoBehaviour
{
    public FarmInteractionTarget targeting;
    public Tilemap cursorTilemap;
    public TileBase cursorTile;
    private Vector3Int currentCell;
    private bool visible;
    private PlayerFarmActions actions;
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start(){Bind();}
    private void Bind()
    {
        if(targeting==null)targeting=FindFirstObjectByType<FarmInteractionTarget>();
        if(targeting!=null)actions=targeting.GetComponent<PlayerFarmActions>();
    }
    // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
    private void LateUpdate()
    {
        if(targeting==null||!targeting.gameObject.activeInHierarchy){targeting=null;Bind();}
        if(targeting==null||cursorTilemap==null||cursorTile==null||targeting.InputBlocked){Clear();return;}
        bool busy=actions!=null&&actions.IsBusy;
        var target=busy?actions.LockedTarget:targeting.Current;
        if(!target.Visible){Clear();return;}
        RenderTarget(target,busy);
    }
    public void RenderTarget(FarmTarget target,bool locked=false)
    {
        if(visible&&currentCell!=target.Cell)cursorTilemap.SetTile(currentCell,null);
        currentCell=target.Cell;visible=true;
        cursorTilemap.SetTile(currentCell,cursorTile);cursorTilemap.SetTileFlags(currentCell,TileFlags.None);
        Color color=!target.Valid?new Color(1f,.34f,.30f):target.Kind==FarmActionKind.Hoe?new Color(.65f,1f,.56f):target.Kind==FarmActionKind.Plant?new Color(.53f,.85f,1f):target.Kind==FarmActionKind.Fertilize?new Color(0.55f,0.96f,0.45f):new Color(1f,.84f,.30f);
        color.a=locked?1f:.80f+.15f*Mathf.Sin(Time.unscaledTime*4);
        cursorTilemap.SetColor(currentCell,color);
    }
    public void Clear()
    {
        if(visible&&cursorTilemap!=null)cursorTilemap.SetTile(currentCell,null);
        visible=false;
    }
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable()=>Clear();
}

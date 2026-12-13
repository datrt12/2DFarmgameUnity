// ============================================================================
// [CHỨC NĂNG]: ToolResourceNode — Hệ thống Công cụ & Tài nguyên
// [MODULE]:    Assets/Script/Core/Equipment/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Công cụ & Tài nguyên trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using FarmDungeon;

public enum ResourceNodeKind { Tree, Stump, Grass, BuriedSoil, BuriedSand }
[RequireComponent(typeof(SpriteRenderer),typeof(BoxCollider2D))]
public sealed class ToolResourceNode : MonoBehaviour
{
    public string persistentID;
    public ResourceNodeKind kind;
    [Min(1)] public int health=6;
    [Range(0,5)]public int minimumTier;
    public ItemData reward;
    public int amount=2;
    public Sprite exhaustedSprite;
    int remaining;
    SpriteRenderer visual;
    Color baseColor;
    float flash;
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    void Start()
    {
        remaining=health;visual=GetComponent<SpriteRenderer>();baseColor=visual.color;
        RestoreState();
    }
    public void RestoreState(){remaining=health;gameObject.SetActive(!IsExhausted);}
    bool IsExhausted => DungeonPlayer.Instance?.Data?.gatheredNodes?.Contains(persistentID)==true;
    public bool Accepts(ToolDefinition tool) => tool!=null && (int)tool.tier>=minimumTier && (kind switch {
        ResourceNodeKind.Tree or ResourceNodeKind.Stump => tool.kind==EquipmentKind.Axe,
        ResourceNodeKind.Grass => tool.kind==EquipmentKind.Scythe,
        _ => tool.kind==EquipmentKind.Shovel });
    public bool Hit(ToolDefinition tool)
    {
        if(!Accepts(tool)||IsExhausted||remaining<=0)return false;
        remaining-=tool.power;flash=Time.time+.14f;
        FarmActionFeedback.EmitTool(transform.position,tool.kind);
        if(remaining<=0)
        {
            if(reward!=null)DungeonPlayer.Instance?.GetComponent<EquipmentWorldDrops>()?.Spawn(reward,amount,transform.position+Vector3.down*.3f);
            var p=DungeonPlayer.Instance;
            if(p?.Data!=null){if(!p.Data.gatheredNodes.Contains(persistentID))p.Data.gatheredNodes.Add(persistentID);p.MarkDirty();}
            gameObject.SetActive(false);
        }
        return true;
    }
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    void Update()
    {
        if(visual==null)return;
        visual.color=Time.time<flash?new Color(1,.84f,.55f):baseColor;
        visual.transform.localRotation=Time.time<flash?Quaternion.Euler(0,0,Mathf.Sin(Time.time*80)*2):Quaternion.identity;
    }
}

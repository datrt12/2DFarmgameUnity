// ============================================================================
// [CHỨC NĂNG]: EquipmentSupply — Hệ thống Công cụ & Tài nguyên
// [MODULE]:    Assets/Script/Core/Equipment/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Công cụ & Tài nguyên trong dự án FarmGame.
// ============================================================================
using System.Collections;
using UnityEngine;
using FarmDungeon;

/// <summary>One-time workshop supplies use the existing checksummed player save.</summary>
[RequireComponent(typeof(Collectable))]
public sealed class EquipmentSupply : MonoBehaviour
{
    public string persistentID;
    Collectable pickup;
    Collider2D trigger;
    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    void Awake(){pickup=GetComponent<Collectable>();trigger=GetComponent<Collider2D>();if(trigger!=null)trigger.enabled=false;}
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    IEnumerator Start()
    {
        while(DungeonPlayer.Instance==null||!DungeonPlayer.Instance.Ready)yield return null;
        if(RestoreState())yield break;
        pickup.Collected+=Collected;if(trigger!=null)trigger.enabled=true;
    }
    public bool RestoreState()
    {
        var data=DungeonPlayer.Instance?.Data;
        if(data?.gatheredNodes?.Contains(persistentID)!=true)return false;
        gameObject.SetActive(false);Destroy(gameObject);return true;
    }
    void Collected()
    {
        var p=DungeonPlayer.Instance;if(p?.Data==null)return;
        if(!p.Data.gatheredNodes.Contains(persistentID))p.Data.gatheredNodes.Add(persistentID);
        p.MarkDirty();
    }
    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    void OnDestroy(){if(pickup!=null)pickup.Collected-=Collected;}
}

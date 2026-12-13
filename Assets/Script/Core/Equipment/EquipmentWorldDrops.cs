// ============================================================================
// [CHỨC NĂNG]: EquipmentWorldDrops — Hệ thống Công cụ & Tài nguyên
// [MODULE]:    Assets/Script/Core/Equipment/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Công cụ & Tài nguyên trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using FarmDungeon;

[Serializable] public sealed class EquipmentDropRecord
{
    public string item,scene;
    public int amount;
    public Vector3 position;
    public bool collected;
}
/// <summary>Persistent outdoor resource drops share the same player snapshot as inventory and dungeon loot.</summary>
public sealed class EquipmentWorldDrops : MonoBehaviour
{
    DungeonPlayer owner;
    readonly Dictionary<EquipmentDropRecord,Collectable> live=new();
    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    void Awake()=>owner=GetComponent<DungeonPlayer>();
    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    void OnEnable()=>SceneManager.sceneLoaded+=SceneLoaded;
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    void OnDisable()=>SceneManager.sceneLoaded-=SceneLoaded;
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    IEnumerator Start(){while(owner!=null&&!owner.Ready)yield return null;Restore();}
    void SceneLoaded(Scene s,LoadSceneMode m){live.Clear();Restore();}
    public void Spawn(ItemData item,int amount,Vector3 point) => Spawn(item,amount,point,point);
    public void Spawn(ItemData item,int amount,Vector3 origin,Vector3 target)
    {
        if(owner?.Data==null||item==null||amount<=0)return;
        var record=new EquipmentDropRecord{item=item.itemID,amount=amount,scene=SceneManager.GetActiveScene().path,position=target};
        owner.Data.equipmentDrops.Add(record);Create(record,origin);owner.MarkDirty();
    }
    void Create(EquipmentDropRecord record) => Create(record,record.position);
    void Create(EquipmentDropRecord record,Vector3 launchOrigin)
    {
        if(record.collected||record.scene!=SceneManager.GetActiveScene().path||live.ContainsKey(record))return;
        var item=owner.content.FindItem(record.item);if(item==null)return;
        var pickup=Collectable.SpawnDrop(item,record.amount,launchOrigin,record.position);
        if(pickup==null)return;live[record]=pickup;
        pickup.Collected+=()=>{record.collected=true;owner.MarkDirty();};
    }
    void Restore()
    {
        if(owner?.Data==null)return;
        owner.Data.equipmentDrops??=new();owner.Data.gatheredNodes??=new();
        foreach(var record in owner.Data.equipmentDrops)Create(record);
        foreach(var supply in FindObjectsByType<EquipmentSupply>(FindObjectsInactive.Include,FindObjectsSortMode.None))supply.RestoreState();
        foreach(var node in FindObjectsByType<ToolResourceNode>(FindObjectsInactive.Include,FindObjectsSortMode.None))node.RestoreState();
        ForestTree.RestoreAllInScene();
    }
    public void RestoreAfterLoad()
    {
        foreach(var pickup in live.Values)if(pickup!=null){pickup.gameObject.SetActive(false);Destroy(pickup.gameObject);}live.Clear();Restore();
        foreach(var node in FindObjectsByType<ToolResourceNode>(FindObjectsInactive.Include,FindObjectsSortMode.None))node.RestoreState();
        ForestTree.RestoreAllInScene();
    }
}

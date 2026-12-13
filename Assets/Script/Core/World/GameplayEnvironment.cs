// ============================================================================
// [CHỨC NĂNG]: GameplayEnvironment — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

/// <summary>Shared indoor state, including interiors hosted inside an outdoor scene.</summary>
public static class GameplayEnvironment
{
    private static readonly HashSet<int> indoorOwners=new();
    public static bool IsIndoors=>indoorOwners.Count>0;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset(){indoorOwners.Clear();}
    public static void ResetForMenu(){indoorOwners.Clear();}
    public static void SetIndoor(Object owner,bool indoors)
    {
        if(owner==null)return;
        bool previous=IsIndoors;
        if(indoors)indoorOwners.Add(owner.GetInstanceID());else indoorOwners.Remove(owner.GetInstanceID());
        if(previous!=IsIndoors)
            foreach(var spawner in Object.FindObjectsByType<AmbientWildlifeSpawner>(FindObjectsSortMode.None))spawner.RefreshEnvironment();
    }
}

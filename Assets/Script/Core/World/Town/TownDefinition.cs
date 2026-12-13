// ============================================================================
// [CHỨC NĂNG]: TownDefinition — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public class TownFurniture
{
    public string role;
    public Sprite sprite;
    public Vector2 position, size;
}
[Serializable] public class TownHouse
{
    public string houseID, houseType, district, interiorLayoutID;
    public Vector3 exteriorPosition, entrancePosition, interiorSpawnPoint, exitSpawnPoint;
    public int randomSeed;
    public bool locked;
    public Vector2Int roomSize;
    public List<TownFurniture> furnitureConfiguration = new();
}
[CreateAssetMenu(menuName="FarmGame/Town Definition")]
public class TownDefinition : ScriptableObject
{
    public int seed = 630024;
    public Vector2Int mapSize = new(224,224);
    public List<TownHouse> houses = new();
    public Sprite floor, wall;
    public Vector2 townSpawn = new(0,-100), townPortal = new(0,-107);
}



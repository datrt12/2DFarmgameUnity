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
    public Vector2Int mapSize = new(512,512);
    public List<TownHouse> houses = new();
    public Sprite floor, wall;
}

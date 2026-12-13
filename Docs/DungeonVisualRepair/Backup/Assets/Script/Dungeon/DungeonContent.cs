using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace FarmDungeon
{
    public enum EnemyKind { Slime,Bat,Insect,Skeleton,Shadow }
    [Serializable] public class DungeonTiles {public TileBase[] floors;public TileBase wall,wallTop,wallLeft,wallRight;}
    [Serializable] public class EnemyDefinition
    {
        public string name;public EnemyKind kind;public Sprite[] frames,deathFrames;
        public int firstFloor=1;public float healthScale=1,damageScale=1,speedScale=1;
    }
    [CreateAssetMenu(menuName="FarmGame/Dungeon/Content")]
    public sealed class DungeonContent : ScriptableObject
    {
        public DungeonDifficultyConfig difficulty;
        public DungeonTiles[] themes;
        public TileBase redFloor,redWall;
        public Sprite stairs,elevator,rock,ore,entrance,projectile;
        public Sprite[] chestFrames;
        public WeaponData[] weapons;
        public ItemData[] itemCatalog;
        public CropData[] cropCatalog;
        public ItemData ration,stone;
        public EnemyDefinition[] enemies;
        public GameObject enemyPrefab,chestPrefab;
        public AudioClip swing,hit,critical,chestSound;
        public WeaponData Starter=>weapons[0];
        public WeaponData Reward(int floor)=>weapons[floor==25?4:floor==50?9:floor==75?14:19];
        public ItemData FindItem(string id)=>Array.Find(itemCatalog,i=>i!=null&&i.itemID==id);
        public static Vector2Int MoneyRange(int floor)=>floor switch{25=>new(500,1500),50=>new(2000,5000),75=>new(7000,15000),100=>new(20000,50000),_=>Vector2Int.zero};
    }
}

// ============================================================================
// [CHỨC NĂNG]: DungeonDifficultyConfig — Hệ thống Hầm ngục 100 Tầng & Chiến đấu
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hầm ngục 100 Tầng & Chiến đấu trong dự án FarmGame.
// ============================================================================
using System;
using UnityEngine;

namespace FarmDungeon
{
    public enum DungeonDifficulty { EASY,HARD,VERY_HARD,NIGHTMARE }
    [Serializable] public class DifficultyBand
    {
        public int first,last;
        public DungeonDifficulty difficulty;
        public Vector2 health,damage;
        public DifficultyBand(int a,int b,DungeonDifficulty d,Vector2 hp,Vector2 hit)
        {first=a;last=b;difficulty=d;health=hp;damage=hit;}
    }
    public struct FloorBalance
    {
        public DungeonDifficulty difficulty;
        public int health,damage,count,coins;
        public float speed,attackCooldown,detection,eliteChance;
    }
    [CreateAssetMenu(menuName="FarmGame/Dungeon/Difficulty")]
    public sealed class DungeonDifficultyConfig : ScriptableObject
    {
        public DifficultyBand[] bands={
            new(1,20,DungeonDifficulty.EASY,new(15,55),new(2,8)),
            new(21,50,DungeonDifficulty.HARD,new(57,160),new(8,18)),
            new(51,80,DungeonDifficulty.VERY_HARD,new(164,350),new(18,32)),
            new(81,100,DungeonDifficulty.NIGHTMARE,new(357,750),new(33,65))};
        [Range(1,40)] public int maxEnemies=24;
        public FloorBalance Evaluate(int floor)
        {
            if(floor<1||floor>100)throw new ArgumentOutOfRangeException(nameof(floor));
            var b=Array.Find(bands,x=>floor>=x.first&&floor<=x.last);
            if(b==null)throw new InvalidOperationException("Difficulty bands must cover floors 1..100");
            float t=Mathf.InverseLerp(b.first,b.last,floor),depth=(floor-1)/99f;
            return new FloorBalance {difficulty=b.difficulty,health=Mathf.RoundToInt(Mathf.Lerp(b.health.x,b.health.y,t)),damage=Mathf.RoundToInt(Mathf.Lerp(b.damage.x,b.damage.y,t)),
                speed=Mathf.Lerp(1.25f,2.65f,depth),attackCooldown=Mathf.Lerp(1.65f,.95f,depth),detection=Mathf.Lerp(5.5f,9,depth),
                count=Mathf.Min(maxEnemies,6+floor/5),coins=3+floor*2,eliteChance=Mathf.Lerp(.01f,.22f,depth)};
        }
    }
}

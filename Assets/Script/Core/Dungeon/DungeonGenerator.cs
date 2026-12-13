// ============================================================================
// [CHỨC NĂNG]: Sinh Bản đồ Hầm ngục 100 Tầng & Tìm đường BFS
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Tạo ngẫu nhiên 9 phòng, hành lang, mỏ đá, tầng kho báu (25/50/75/100) và bộ tìm đường BFS.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmDungeon
{
    public sealed class DungeonFloorData
    {
        public const int Width=60,Height=48;
        public int floor,seed;
        public bool[,] ground=new bool[Width,Height];
        public readonly HashSet<Vector2Int> rocks=new();
        public readonly List<RectInt> rooms=new();
        public readonly List<Vector2Int> enemySpawns=new();
        public Vector2Int spawn,exit,chest;
        public RectInt treasureRoom;
        public bool HasTreasure=>floor%25==0;
        public int ChestCount=>HasTreasure?1:0;
        public bool Walkable(Vector2Int p)=>p.x>=0&&p.x<Width&&p.y>=0&&p.y<Height&&ground[p.x,p.y]&&!rocks.Contains(p);
        public static Vector3 Center(Vector2Int p)=>new(p.x+.5f,p.y+.5f,0);
        public static Vector2Int Cell(Vector3 p)=>new(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.y));
    }
    public static class DungeonGenerator
    {
        public static readonly Vector2Int[] Directions={Vector2Int.right,Vector2Int.up,Vector2Int.left,Vector2Int.down};
        public static DungeonFloorData Generate(int floor,int seed,int enemies=10)
        {
            if(floor<1||floor>100)throw new ArgumentOutOfRangeException(nameof(floor));
            var d=new DungeonFloorData {floor=floor,seed=seed};
            var rng=new System.Random(unchecked(seed*397^floor*7919));  // Bộ sinh ngẫu nhiên xác định theo Seed và số tầng
            for(int y=0;y<3;y++)for(int x=0;x<3;x++)
            {
                var room=new RectInt(3+x*19+rng.Next(0,3),3+y*15+rng.Next(0,2),rng.Next(11,15),rng.Next(9,12));
                if(x==2&&y==2&&d.HasTreasure)room=new RectInt(42,34,14,11);  // Tầng chia hết cho 25 (25/50/75/100) mở phòng Kho báu đặc biệt
                d.rooms.Add(room);Carve(d,room);
            }
            for(int i=0;i<9;i++)
            {
                if(i%3<2)Connect(d,Mid(d.rooms[i]),Mid(d.rooms[i+1]));
                if(i<6&&i%3==(i/3)%3)Connect(d,Mid(d.rooms[i]),Mid(d.rooms[i+3]));
            }
            d.spawn=Mid(d.rooms[0]);d.exit=Mid(d.rooms[8]);
            d.treasureRoom=d.HasTreasure?d.rooms[8]:default;
            d.chest=new Vector2Int(d.rooms[8].xMin+3+rng.Next(0,6),d.rooms[8].yMin+3);
            var reserved=new HashSet<Vector2Int>{d.spawn,d.exit,d.chest,d.spawn+Vector2Int.left*2,d.spawn+Vector2Int.right*2};
            // Each room retains an unobstructed cross, including every corridor connection.
            foreach(var room in d.rooms)
            {
                var mid=Mid(room);
                for(int k=0;k<7;k++)
                {
                    var p=new Vector2Int(rng.Next(room.xMin+1,room.xMax-1),rng.Next(room.yMin+1,room.yMax-1));
                    if(Mathf.Abs(p.x-mid.x)<2||Mathf.Abs(p.y-mid.y)<2||reserved.Contains(p)||(d.HasTreasure&&room==d.treasureRoom))continue;
                    d.rocks.Add(p);
                }
            }
            for(int i=0;i<enemies;i++)
            {
                for(int trial=0;trial<80;trial++)
                {
                    var r=d.rooms[rng.Next(1,d.HasTreasure?8:9)];
                    var p=new Vector2Int(rng.Next(r.xMin+1,r.xMax-1),rng.Next(r.yMin+1,r.yMax-1));
                    if(d.Walkable(p)&&!reserved.Contains(p)&&!d.enemySpawns.Contains(p)&&(p-d.spawn).sqrMagnitude>36)
                    {d.enemySpawns.Add(p);break;}
                }
            }
            var reachable=Reachable(d,d.spawn);bool disconnected=false;
            for(int y=0;y<DungeonFloorData.Height&&!disconnected;y++)for(int x=0;x<DungeonFloorData.Width;x++)if(d.Walkable(new Vector2Int(x,y))&&!reachable.Contains(new Vector2Int(x,y))){disconnected=true;break;}
            if(disconnected)d.rocks.Clear();  // Nếu đá chặn kín đường thì tự động dọn để đảm bảo 100% đi qua được
            return d;
        }
        static Vector2Int Mid(RectInt r)=>new(r.xMin+r.width/2,r.yMin+r.height/2);
        static void Carve(DungeonFloorData d,RectInt r){foreach(var p in r.allPositionsWithin)d.ground[p.x,p.y]=true;}
        static void Connect(DungeonFloorData d,Vector2Int a,Vector2Int b)
        {
            for(int x=Math.Min(a.x,b.x);x<=Math.Max(a.x,b.x);x++)Carve(d,new RectInt(x,a.y-1,1,3));
            for(int y=Math.Min(a.y,b.y);y<=Math.Max(a.y,b.y);y++)Carve(d,new RectInt(b.x-1,y,3,1));
        }
        public static HashSet<Vector2Int> Reachable(DungeonFloorData d,Vector2Int start)
        {
            var seen=new HashSet<Vector2Int>();var q=new Queue<Vector2Int>();if(!d.Walkable(start))return seen;
            seen.Add(start);q.Enqueue(start);
            while(q.Count>0){var p=q.Dequeue();foreach(var dir in Directions){var n=p+dir;if(d.Walkable(n)&&seen.Add(n))q.Enqueue(n);}}
            return seen;
        }
    }
    /// <summary>Reusable BFS buffers; no per-enemy node allocation. Rebuild only when target/cell changes.</summary>
    public sealed class DungeonNavigation
    {
        readonly int[] parents=new int[DungeonFloorData.Width*DungeonFloorData.Height];
        readonly int[] queue=new int[DungeonFloorData.Width*DungeonFloorData.Height];
        public Vector2Int Next(DungeonFloorData d,Vector2Int from,Vector2Int target)
        {
            if(!d.Walkable(from)||!d.Walkable(target))return from;
            Array.Fill(parents,-2);int start=from.x+from.y*DungeonFloorData.Width,goal=target.x+target.y*DungeonFloorData.Width;
            int head=0,tail=0;queue[tail++]=start;parents[start]=-1;
            while(head<tail&&parents[goal]==-2)
            {
                int i=queue[head++];var p=new Vector2Int(i%DungeonFloorData.Width,i/DungeonFloorData.Width);
                foreach(var dir in DungeonGenerator.Directions)
                {
                    var n=p+dir;if(!d.Walkable(n))continue;int j=n.x+n.y*DungeonFloorData.Width;
                    if(parents[j]!=-2)continue;parents[j]=i;queue[tail++]=j;
                }
            }
            if(parents[goal]==-2||goal==start)return from;
            int at=goal;while(parents[at]!=start&&parents[at]>=0)at=parents[at];
            return new Vector2Int(at%DungeonFloorData.Width,at/DungeonFloorData.Width);
        }
    }
}

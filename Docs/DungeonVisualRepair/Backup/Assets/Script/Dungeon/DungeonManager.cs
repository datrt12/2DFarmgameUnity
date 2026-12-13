using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Unity.Cinemachine;

namespace FarmDungeon
{
    [DefaultExecutionOrder(-200)]
    public sealed class DungeonManager : MonoBehaviour
    {
        public static DungeonManager Instance {get;private set;}
        public DungeonContent content;
        public Tilemap ground,walls;
        public CinemachineCamera dungeonCamera;
        public PolygonCollider2D cameraBounds;
        public DungeonFloorData Data {get;private set;}
        public DungeonNavigation Navigation {get;}=new();
        public bool Transitioning {get;private set;}
        public IReadOnlyList<DungeonEnemy> Enemies=>enemies;
        public TreasureChest Chest {get;private set;}
        public FloorBalance Balance {get;private set;}
        readonly List<DungeonEnemy> enemies=new();readonly List<DungeonProjectile> projectiles=new();
        readonly List<GameObject> rocks=new();
        Transform objects;SpriteRenderer downstairs,upstairs,elevator,supplies;
        DungeonPlayer player;FloorRecord record;float interactionAfter;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics()=>Instance=null;
        void Awake(){Instance=this;}
        IEnumerator Start()
        {
            if(GameObject.FindGameObjectWithTag("Player")==null)
            {
                // Use the existing farm scene to bootstrap the original persistent Player and HUD.
                var host=new GameObject("Dungeon direct-start bootstrap");DontDestroyOnLoad(host);host.AddComponent<DungeonDirectStart>();yield break;
            }
            player=DungeonPlayer.Instance;
            while(player==null||!player.Ready){yield return null;player=DungeonPlayer.Instance;}
            GameplayEnvironment.SetIndoor(this,true);
            SceneTransition.ConsumeSpawn();
            if(content==null)content=player.content;
            objects=new GameObject("Active floor objects").transform;objects.SetParent(transform,false);
            for(int i=0;i<content.difficulty.maxEnemies;i++)
            {var go=Instantiate(content.enemyPrefab,objects);go.name="Pooled enemy "+i;var e=go.GetComponent<DungeonEnemy>();enemies.Add(e);go.SetActive(false);}
            for(int i=0;i<20;i++){var go=new GameObject("Pooled projectile "+i,typeof(SpriteRenderer),typeof(DungeonProjectile));go.transform.SetParent(objects);projectiles.Add(go.GetComponent<DungeonProjectile>());go.SetActive(false);}
            downstairs=Marker("Down staircase",content.stairs);upstairs=Marker("Exit ladder",content.stairs);elevator=Marker("Elevator",content.elevator);supplies=Marker("Supplies",content.ration.icon);
            yield return ChangeFloor(Mathf.Clamp(player.Data.currentFloor,1,Mathf.Max(1,player.Data.deepest)));
        }
        SpriteRenderer Marker(string label,Sprite sprite)
        {var go=new GameObject(label,typeof(SpriteRenderer));go.transform.SetParent(objects);var r=go.GetComponent<SpriteRenderer>();r.sprite=sprite;r.sortingLayerName="NguoiChoi";return r;}
        public IEnumerator ChangeFloor(int floor)
        {
            if(Transitioning||floor<1||floor>100||player==null||player.Stats.Dead)yield break;
            Transitioning=true;player.Combat.CancelAttack();player.HUD.CloseModal();
            yield return player.HUD.FadeTo(1,.18f);
            BuildFloor(floor);
            yield return null;
            yield return player.HUD.FadeTo(0,.22f);Transitioning=false;interactionAfter=Time.unscaledTime+.35f;
        }
        /// <summary>Build one deterministic floor. Travel entry points validate elevator/adjacent-floor permission.</summary>
        public void BuildFloor(int floor)
        {
            foreach(var pickup in objects.GetComponentsInChildren<Collectable>()){pickup.gameObject.SetActive(false);Destroy(pickup.gameObject);}
            Balance=content.difficulty.Evaluate(floor);Data=DungeonGenerator.Generate(floor,player.Data.seed,Balance.count);record=player.Data.Floor(floor);
            foreach(var cell in record.brokenRocks)Data.rocks.Remove(cell);
            player.Data.Reach(floor);
            ground.ClearAllTiles();walls.ClearAllTiles();
            int theme=floor<=20?0:floor<=50?1:floor<=80?2:3;var tiles=content.themes[theme];
            int w=DungeonFloorData.Width,h=DungeonFloorData.Height;var floors=new TileBase[w*h];var wallTiles=new TileBase[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                var p=new Vector2Int(x,y);int index=x+y*w;
                bool red=Data.HasTreasure&&Data.treasureRoom.Contains(p);
                if(Data.ground[x,y])floors[index]=red?content.redFloor:tiles.floors[(x*17+y*31+floor)%tiles.floors.Length];
                else
                {
                    bool nearRed=Data.HasTreasure&&x>=Data.treasureRoom.xMin-1&&x<=Data.treasureRoom.xMax&&y>=Data.treasureRoom.yMin-1&&y<=Data.treasureRoom.yMax;
                    wallTiles[index]=nearRed?content.redWall:tiles.wall;
                    if(!nearRed)
                    {
                        if(y>0&&Data.ground[x,y-1])wallTiles[index]=tiles.wallTop;
                        else if(x<w-1&&Data.ground[x+1,y])wallTiles[index]=tiles.wallLeft;
                        else if(x>0&&Data.ground[x-1,y])wallTiles[index]=tiles.wallRight;
                    }
                }
            }
            var bounds=new BoundsInt(0,0,0,w,h,1);ground.SetTilesBlock(bounds,floors);walls.SetTilesBlock(bounds,wallTiles);
            var collider=walls.GetComponent<TilemapCollider2D>();if(collider!=null)collider.ProcessTilemapChanges();
            int rockIndex=0;
            foreach(var cell in Data.rocks)
            {
                GameObject go;
                if(rockIndex<rocks.Count)go=rocks[rockIndex];else{go=new GameObject("Brittle rock",typeof(SpriteRenderer),typeof(BoxCollider2D),typeof(DungeonRock));go.transform.SetParent(objects);rocks.Add(go);}
                go.SetActive(true);go.transform.position=DungeonFloorData.Center(cell);bool ore=(cell.x*31+cell.y*7+floor)%100<10+floor/3;
                var r=go.GetComponent<SpriteRenderer>();r.sprite=ore?content.ore:content.rock;r.sortingLayerName="NguoiChoi";r.sortingOrder=-cell.y*100;
                go.GetComponent<BoxCollider2D>().size=Vector2.one*.72f;go.GetComponent<DungeonRock>().Configure(this,cell,ore);rockIndex++;
            }
            for(int i=rockIndex;i<rocks.Count;i++)rocks[i].SetActive(false);
            foreach(var p in projectiles)p.gameObject.SetActive(false);
            if(record.drops==null)record.drops=new();
            foreach(var saved in record.drops)if(!saved.collected)SpawnDrop(saved);
            var rng=new System.Random(unchecked(Data.seed^floor*1699));var choices=new List<EnemyDefinition>();foreach(var def in content.enemies)if(def.firstFloor<=floor)choices.Add(def);
            for(int i=0;i<enemies.Count;i++)
            {
                if(i>=Data.enemySpawns.Count){enemies[i].gameObject.SetActive(false);continue;}
                var def=choices[rng.Next(choices.Count)];bool elite=rng.NextDouble()<Balance.eliteChance;
                // Consume deterministic draws even for dead slots, keeping surviving species/elite stable.
                if(record.killed.Contains(i)){enemies[i].gameObject.SetActive(false);continue;}
                enemies[i].Spawn(this,i,def,Balance,elite,DungeonFloorData.Center(Data.enemySpawns[i]));
            }
            if(Chest!=null){Chest.gameObject.SetActive(false);Destroy(Chest.gameObject);Chest=null;}
            if(Data.HasTreasure){var go=Instantiate(content.chestPrefab,objects);go.transform.position=DungeonFloorData.Center(Data.chest);Chest=go.GetComponent<TreasureChest>();Chest.Configure(content,floor);}
            downstairs.transform.position=DungeonFloorData.Center(Data.exit);downstairs.sortingOrder=-Data.exit.y*100;downstairs.color=floor==100?new Color(1,.65f,.3f):Color.white;
            upstairs.transform.position=DungeonFloorData.Center(Data.spawn+Vector2Int.left*2);upstairs.sortingOrder=-Data.spawn.y*100;
            elevator.transform.position=DungeonFloorData.Center(Data.spawn+Vector2Int.right*2);elevator.sortingOrder=-Data.spawn.y*100;
            elevator.gameObject.SetActive(floor==1||floor%5==0);
            supplies.transform.position=DungeonFloorData.Center(Data.spawn+Vector2Int.up*2);supplies.sortingOrder=-(Data.spawn.y+2)*100;supplies.gameObject.SetActive(floor%5==0&&!record.suppliesClaimed);
            ConfigureCamera();Warp(DungeonFloorData.Center(Data.spawn));player.HUD.RefreshFloor();player.SaveNow();
        }
        void ConfigureCamera()
        {
            if(dungeonCamera==null)return;var confiner=dungeonCamera.GetComponent<CinemachineConfiner2D>();
            if(confiner!=null){confiner.BoundingShape2D=cameraBounds;confiner.InvalidateBoundingShapeCache();}
            dungeonCamera.Follow=player.transform;var lens=dungeonCamera.Lens;lens.OrthographicSize=4.8f;dungeonCamera.Lens=lens;
        }
        public void Warp(Vector3 p)
        {
            Vector3 delta=p-player.transform.position;player.transform.position=p;
            var rb=player.GetComponent<Rigidbody2D>();if(rb!=null){rb.position=p;rb.linearVelocity=Vector2.zero;}
            Physics2D.SyncTransforms();if(dungeonCamera!=null){dungeonCamera.OnTargetObjectWarped(player.transform,delta);dungeonCamera.PreviousStateIsValid=false;}
            var brain=player.GetComponentInChildren<CinemachineBrain>();if(brain!=null)brain.ResetState();
        }
        public bool CanOccupy(Vector2 point,bool flying=false)
        {
            if(Data==null)return false;
            const float radius=.26f;
            return Check(point+new Vector2(-radius,-radius),flying)&&Check(point+new Vector2(radius,-radius),flying)&&Check(point+new Vector2(-radius,radius),flying)&&Check(point+new Vector2(radius,radius),flying);
        }
        bool Check(Vector2 p,bool flying)
        {var cell=DungeonFloorData.Cell(p);return flying?cell.x>=0&&cell.y>=0&&cell.x<DungeonFloorData.Width&&cell.y<DungeonFloorData.Height&&Data.ground[cell.x,cell.y]:Data.Walkable(cell);}
        public bool ClearLine(Vector2 from,Vector2 to,bool flying=false)
        {
            float distance=Vector2.Distance(from,to);int steps=Mathf.Max(1,Mathf.CeilToInt(distance*5));
            var target=DungeonFloorData.Cell(to);
            for(int i=1;i<steps;i++){var sample=Vector2.Lerp(from,to,i/(float)steps);bool end=DungeonFloorData.Cell(sample)==target;if(!Check(sample,flying||end))return false;}return true;
        }
        public void EnemyKilled(DungeonEnemy enemy)
        {
            if(record.killed.Contains(enemy.SpawnID))return;record.killed.Add(enemy.SpawnID);
            player.Currency.AddMoney(Balance.coins*(enemy.Elite?3:1));
            // Small recovery keeps long descents viable; carrots use the existing collectible/inventory.
            if((enemy.SpawnID+Data.floor)%3==0){player.Stats.Heal(4);player.Stats.RestoreEnergy(7);}
            if((enemy.SpawnID*11+Data.floor)%7==0)Drop(content.ration,1,enemy.transform.position);
            if(enemy.Elite)
            {
                int index=Mathf.Clamp(Data.floor/5,1,18);
                // Intermediate sword tiers remain below the next milestone reward.
                Drop(content.weapons[index],1,enemy.transform.position);
            }
            player.MarkDirty();player.HUD.RefreshFloor();
        }
        void Drop(ItemData item,int amount,Vector3 p)
        {var saved=new DropRecord{item=item.itemID,amount=amount,position=p};record.drops.Add(saved);SpawnDrop(saved);}
        void SpawnDrop(DropRecord saved)
        {var item=content.FindItem(saved.item);if(item==null)return;var pickup=Collectable.SpawnDrop(item,saved.amount,saved.position,saved.position);if(pickup!=null){pickup.transform.SetParent(objects);pickup.Collected+=()=>{saved.collected=true;player.MarkDirty();};}}
        public void BreakRock(Vector2Int cell,Vector3 p)
        {Data.rocks.Remove(cell);record.brokenRocks.Add(cell);Drop(content.stone,1,p);player.MarkDirty();}
        public void Fire(Vector3 origin,Vector2 direction,int damage,bool elite)
        {
            int needed=elite&&Data.floor>=51?3:1;
            for(int n=0;n<needed;n++)
            {
                var available=projectiles.Find(p=>!p.gameObject.activeSelf);if(available==null)return;
                var dir=(Vector2)(Quaternion.Euler(0,0,(n-(needed-1)/2f)*15)*(Vector3)direction);
                available.Fire(this,origin,dir,damage,content.projectile);
            }
        }
        void Update()
        {
            if(Data==null||player==null||DungeonPlayer.ControlBlocked||Time.unscaledTime<interactionAfter)return;
            string hint=null;int kind=0;
            Vector3 p=player.transform.position;
            if(Chest!=null&&Vector2.Distance(p,Chest.transform.position)<1.6f){hint="[E] MO RUONG / TREASURE";kind=1;}
            else if(Vector2.Distance(p,downstairs.transform.position)<1.4f){hint=Data.floor==100?"[E] HOAN THANH - TRO VE / FINISH":"[E] XUONG TANG "+(Data.floor+1);kind=2;}
            else if(Vector2.Distance(p,upstairs.transform.position)<1.4f){hint="[E] THANG LEN / RETURN OR ASCEND";kind=3;}
            else if(elevator.gameObject.activeSelf&&Vector2.Distance(p,elevator.transform.position)<1.4f){hint="[E] THANG MAY / ELEVATOR";kind=4;}
            else if(supplies.gameObject.activeSelf&&Vector2.Distance(p,supplies.transform.position)<1.4f){hint="[E] TIEP TE / 3 CARROTS";kind=5;}
            if(hint!=null)player.HUD.Hint(hint,this);else player.HUD.ClearHint(this);
            if(kind==0||Keyboard.current==null||!Keyboard.current.eKey.wasPressedThisFrame)return;
            DungeonInteraction.Consume();interactionAfter=Time.unscaledTime+.3f;
            switch(kind)
            {
                case 1:Chest.Interact();break;
                case 2:if(Data.floor==100)Exit();else StartCoroutine(ChangeFloor(Data.floor+1));break;
                case 3:player.HUD.ShowLadder();break;
                case 4:player.HUD.ShowElevator(false);break;
                case 5:
                    if(!player.Inventory.CanAddItem(content.ration,3)){player.HUD.Toast("Inventory full - hay don cho");break;}
                    player.AtomicReward(()=>{player.Inventory.AddItem(content.ration,3);record.suppliesClaimed=true;});record=player.Data.Floor(Data.floor);supplies.gameObject.SetActive(!record.suppliesClaimed);break;
            }
        }
        public bool Elevate(int floor)
        {if(player==null||!player.Data.CanElevate(floor)||Transitioning||player.Stats.Dead)return false;StartCoroutine(ChangeFloor(floor));return true;}
        public void Ascend(){if(Data.floor>1)StartCoroutine(ChangeFloor(Data.floor-1));else Exit();}
        public void Exit()
        {
            if(Transitioning||player.Stats.Dead)return;player.HUD.CloseModal();player.Combat.CancelAttack();player.SaveNow();
            StartCoroutine(Leave());
        }
        IEnumerator Leave()
        {
            Transitioning=true;yield return player.HUD.FadeTo(1,.15f);
            SceneTransition.Request("Assets/Vung1.unity","dungeon-return",player.GetComponent<PlayerMovement>());
            while(SceneTransition.IsTransitioning)yield return null;
            // Coroutine owner is unloaded; the persistent HUD clears fade on sceneLoaded.
        }
        void OnDestroy(){GameplayEnvironment.SetIndoor(this,false);if(player!=null&&player.HUD!=null)player.HUD.ClearHint(this);if(Instance==this)Instance=null;}
    }
}

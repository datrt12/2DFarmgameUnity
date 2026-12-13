// ============================================================================
// [CHỨC NĂNG]: Điều phối Tầng Hầm ngục, Quái & Khai khoáng
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Dựng Tilemap từng tầng, sinh quái vật, xử lý đập đá rơi quặng và mở cầu thang.
// ============================================================================
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using Unity.Cinemachine;

namespace FarmDungeon
{
    [DefaultExecutionOrder(-200)]
    public sealed class DungeonManager : MonoBehaviour
    {
        public static DungeonManager Instance {get;private set;}
        public DungeonContent content;
        public Tilemap ground,walls,floorDecor;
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
        int nextTestEnemyID = 100000;
        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics()=>Instance=null;
        void Awake(){Instance=this;}
        // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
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
            EnsureFloorDecorMap();
            if(floorDecor!=null)floorDecor.ClearAllTiles();
            int theme=floor<=20?0:floor<=50?1:floor<=80?2:3;var tiles=content.themes[theme];
            int w=DungeonFloorData.Width,h=DungeonFloorData.Height;
            var floors=new TileBase[w*h];var wallTiles=new TileBase[w*h];var decorTiles=new TileBase[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                var p=new Vector2Int(x,y);int index=x+y*w;
                bool red=Data.HasTreasure&&Data.treasureRoom.Contains(p);
                if(Data.ground[x,y])
                {
                    int hHash=Mathf.Abs(x*37+y*91+floor*17);
                    floors[index]=red?content.redFloor:tiles.floors[hHash%tiles.floors.Length];
                    if(!red&&!Data.rocks.Contains(p)&&p!=Data.spawn&&p!=Data.exit)
                    {
                        int dRoll=hHash%100;
                        if(dRoll<6&&tiles.decorPebble!=null)decorTiles[index]=tiles.decorPebble;
                        else if(dRoll>=6&&dRoll<11&&tiles.decorCrack!=null)decorTiles[index]=tiles.decorCrack;
                    }
                }
                else
                {
                    bool nearRed=Data.HasTreasure&&x>=Data.treasureRoom.xMin-1&&x<=Data.treasureRoom.xMax&&y>=Data.treasureRoom.yMin-1&&y<=Data.treasureRoom.yMax;
                    wallTiles[index]=nearRed?content.redWall:tiles.wall;
                    if(!nearRed)
                    {
                        bool floorSouth=y>0&&Data.ground[x,y-1];
                        bool floorTwoSouth=y>1&&Data.ground[x,y-2];
                        bool floorEast=x<w-1&&Data.ground[x+1,y];
                        bool floorWest=x>0&&Data.ground[x-1,y];
                        if(floorSouth)
                        {
                            wallTiles[index]=tiles.wallBottom!=null?tiles.wallBottom:tiles.wallTop;
                            int wHash=Mathf.Abs(x*53+y*19+floor*7);
                            if(x%5==0&&tiles.wallTorch!=null)decorTiles[index]=tiles.wallTorch;
                            else if(wHash%11==0&&tiles.wallVine!=null)decorTiles[index]=tiles.wallVine;
                        }
                        else if(floorTwoSouth&&tiles.wallCap!=null)wallTiles[index]=tiles.wallCap;
                        else if(floorEast)wallTiles[index]=tiles.wallLeft;
                        else if(floorWest)wallTiles[index]=tiles.wallRight;
                    }
                }
            }
            var bounds=new BoundsInt(0,0,0,w,h,1);ground.SetTilesBlock(bounds,floors);walls.SetTilesBlock(bounds,wallTiles);
            if(floorDecor!=null)floorDecor.SetTilesBlock(bounds,decorTiles);
            var collider=walls.GetComponent<TilemapCollider2D>();if(collider!=null)collider.ProcessTilemapChanges();
            int rockIndex=0;
            foreach(var cell in Data.rocks)
            {
                GameObject go;
                if(rockIndex<rocks.Count)go=rocks[rockIndex];else{go=new GameObject("Brittle rock",typeof(SpriteRenderer),typeof(BoxCollider2D),typeof(DungeonRock));go.transform.SetParent(objects);rocks.Add(go);}
                go.SetActive(true);go.transform.position=DungeonFloorData.Center(cell);bool ore=(cell.x*31+cell.y*7+floor)%100<18+floor/2;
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
            dungeonCamera.Follow=player.transform;var lens=dungeonCamera.Lens;lens.OrthographicSize=6.4f;dungeonCamera.Lens=lens;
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
            int baseCoins=Balance.coins*(enemy.Elite?3:1);
            player.Currency.AddMoney(baseCoins);
            // Small recovery keeps long descents viable; carrots use the existing collectible/inventory.
            if((enemy.SpawnID+Data.floor)%3==0){player.Stats.Heal(4);player.Stats.RestoreEnergy(7);}
            bool droppedRation=(enemy.SpawnID*11+Data.floor)%7==0;
            if(droppedRation)Drop(content.ration,1,enemy.transform.position);
            if(enemy.Elite)
            {
                int index=Mathf.Clamp(Data.floor/5,1,18);
                // Intermediate sword tiers remain below the next milestone reward.
                var tool=content.equipment!=null?content.equipment.Find(enemy.SpawnID%2==0?EquipmentKind.Sword:EquipmentKind.Dagger,(EquipmentTier)(Data.floor<=20?1:Data.floor<=35?2:Data.floor<=50?3:Data.floor<=94?4:5)).item:content.weapons[index];
                Drop(tool,1,enemy.transform.position);
            }
            var skills=FarmGame.Skills.SkillManager.EnsureInstance();
            skills.RecordMonsterDefeated();
            float floorScale=1f+Mathf.Min(1.5f,(Data.floor-1)*0.02f);
            skills.GrantActionExp(enemy.Elite?FarmGame.Skills.SkillActionSource.CombatKillElite:FarmGame.Skills.SkillActionSource.CombatKillNormal,floorScale);
            // Single non-recursive Combat Drop Bonus roll (capped <= 50% total chance, no extra EXP)
            int bonusDrops=skills.RollBonusYield(FarmGame.Skills.SkillType.Combat,1,out int combatMult);
            if(bonusDrops>0)
            {
                var bonusItem=droppedRation||content.equipment==null?content.ration:content.equipment.OreAt(Data.floor);
                if(bonusItem!=null)Drop(bonusItem,bonusDrops,enemy.transform.position+new Vector3(0.25f,-0.15f,0f));
                player.Currency.AddMoney(Mathf.Max(1,baseCoins/2));
                player.HUD?.Toast(combatMult>=3?"x3 BONUS LOOT!":"BONUS LOOT!");
            }
            player.MarkDirty();player.HUD.RefreshFloor();
        }
        void Drop(ItemData item,int amount,Vector3 p)
        {var saved=new DropRecord{item=item.itemID,amount=amount,position=p};record.drops.Add(saved);SpawnDrop(saved);}
        void SpawnDrop(DropRecord saved)
        {var item=content.FindItem(saved.item);if(item==null)return;var pickup=Collectable.SpawnDrop(item,saved.amount,saved.position,saved.position);if(pickup!=null){pickup.transform.SetParent(objects);pickup.Collected+=()=>{saved.collected=true;player.MarkDirty();};}}
        void EnsureFloorDecorMap()
        {
            if(floorDecor!=null||ground==null)return;
            var parent=ground.transform.parent;if(parent==null)return;
            var existing=parent.Find("FloorDecor");
            if(existing!=null){floorDecor=existing.GetComponent<Tilemap>();return;}
            var go=new GameObject("FloorDecor",typeof(Tilemap),typeof(TilemapRenderer));
            go.transform.SetParent(parent,false);
            floorDecor=go.GetComponent<Tilemap>();
            var r=go.GetComponent<TilemapRenderer>();
            var wallR=walls!=null?walls.GetComponent<TilemapRenderer>():null;
            r.sortingLayerName=wallR!=null?wallR.sortingLayerName:"MatDat";
            r.sortingOrder=(wallR!=null?wallR.sortingOrder:1)+1;
        }
        public void BreakRock(Vector2Int cell,Vector3 p,EquipmentMiningBand testBand=null)
        {
            if(record.brokenRocks.Contains(cell))return;
            Data.rocks.Remove(cell);record.brokenRocks.Add(cell);
            // Always anchor drops to walkable floor center so drops never clip into adjacent wall colliders
            Vector3 safeDropPos=DungeonFloorData.Center(cell);
            var catalog=content.equipment!=null?content.equipment:Resources.Load<ToolUpgradeDatabase>("ToolUpgradeDatabase");
            var band=testBand??catalog?.MiningAt(Data.floor);
            bool isOre=testBand!=null||(catalog!=null&&(cell.x*31+cell.y*7+Data.floor)%100<18+Data.floor/2);
            ItemData oreItem=isOre&&band!=null?band.ore:null;
            int oreBase=band!=null?Mathf.Max(1,band.dropAmount):1;

            var skills=FarmGame.Skills.SkillManager.EnsureInstance();
            int extraStone=0,extraOre=0,mineMult=1;
            if(isOre&&oreItem!=null)
            {
                extraOre=skills.RollBonusYield(FarmGame.Skills.SkillType.Mining,oreBase,out mineMult);
                Drop(content.stone,1,safeDropPos);
                Drop(oreItem,oreBase+extraOre,safeDropPos+new Vector3(0.12f,-0.08f,0f));
                // Evaluate ScriptableObject bonus drop table (Coal, Quartz, Rare Gems)
                if(band!=null&&band.bonusDrops!=null&&band.bonusDrops.Length>0)
                {
                    var dropRng=new System.Random(unchecked(Data.seed^Data.floor*7919^cell.x*313^cell.y*977));
                    for(int i=0;i<band.bonusDrops.Length;i++)
                    {
                        var entry=band.bonusDrops[i];
                        if(entry==null||entry.item==null)continue;
                        if(dropRng.NextDouble()<=entry.chance)
                        {
                            int amt=entry.maxAmount>entry.minAmount?dropRng.Next(entry.minAmount,entry.maxAmount+1):Mathf.Max(1,entry.minAmount);
                            Drop(entry.item,amt,safeDropPos+new Vector3(-0.12f,-0.08f,0f));
                        }
                    }
                }
            }
            else
            {
                extraStone=skills.RollBonusYield(FarmGame.Skills.SkillType.Mining,1,out mineMult);
                Drop(content.stone,1+extraStone,safeDropPos);
                // Small chance for Coal or Quartz from ordinary cave stone
                if(catalog!=null&&catalog.coal!=null)
                {
                    var stoneRng=new System.Random(unchecked(Data.seed^Data.floor*3571^cell.x*197^cell.y*613));
                    if(stoneRng.NextDouble()<0.14)Drop(catalog.coal,1,safeDropPos+new Vector3(0.10f,0.06f,0f));
                }
            }
            if(mineMult>1)player.HUD?.Toast(isOre&&oreItem!=null?$"x{mineMult} {oreItem.itemName}!":$"x{mineMult} {content.stone.itemName}!");
            skills.RecordRockMined(isOre);
            bool isRareOre=isOre&&Data.floor>=41;
            skills.GrantActionExp(isRareOre?FarmGame.Skills.SkillActionSource.MineRareOre:isOre?FarmGame.Skills.SkillActionSource.MineOre:FarmGame.Skills.SkillActionSource.MineRock);
            player.MarkDirty();
        }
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
        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        void Update()
        {
            if(Data==null||player==null||DungeonPlayer.ControlBlocked||Time.unscaledTime<interactionAfter)return;
            string hint=null;int kind=0;
            Vector3 p=player.transform.position;
            if(Chest!=null&&Vector2.Distance(p,Chest.transform.position)<1.6f){hint=FarmGame.MenuSystem.LocalizationManager.Get("dungeon.hint_chest");kind=1;}
            else if(Vector2.Distance(p,downstairs.transform.position)<1.4f){hint=Data.floor==100?FarmGame.MenuSystem.LocalizationManager.Get("dungeon.hint_finish"):FarmGame.MenuSystem.LocalizationManager.Format("dungeon.hint_downstairs",Data.floor+1);kind=2;}
            else if(Vector2.Distance(p,upstairs.transform.position)<1.4f){hint=FarmGame.MenuSystem.LocalizationManager.Get("dungeon.hint_ladder");kind=3;}
            else if(elevator.gameObject.activeSelf&&Vector2.Distance(p,elevator.transform.position)<1.4f){hint=FarmGame.MenuSystem.LocalizationManager.Get("dungeon.hint_elevator");kind=4;}
            else if(supplies.gameObject.activeSelf&&Vector2.Distance(p,supplies.transform.position)<1.4f){hint=FarmGame.MenuSystem.LocalizationManager.Get("dungeon.hint_supplies");kind=5;}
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
                    if(!player.Inventory.CanAddItem(content.ration,3)){player.HUD.Toast(FarmGame.MenuSystem.LocalizationManager.Get("dungeon.toast_bag_full"));break;}
                    player.AtomicReward(()=>{player.Inventory.AddItem(content.ration,3);record.suppliesClaimed=true;});record=player.Data.Floor(Data.floor);supplies.gameObject.SetActive(!record.suppliesClaimed);break;
            }
        }
        public bool Elevate(int floor)
        {if(player==null||!player.Data.CanElevate(floor)||Transitioning||player.Stats.Dead)return false;StartCoroutine(ChangeFloor(floor));return true;}
        /// <summary>F1 travel bypasses progression checks, retaining normal setup and saves.</summary>
        public bool TravelForTesting(int floor)
        {
            if (!ReadyForTesting || floor < 1 || floor > 100) return false;
            StartCoroutine(ChangeFloor(floor));
            return true;
        }

        bool ReadyForTesting => Data != null && objects != null && player != null && player.Ready &&
            !Transitioning && !SceneTransition.IsTransitioning && !player.Stats.Dead && !player.Recovering;

        public int SpawnTestEnemies(EnemyDefinition definition, int count, bool elite)
        {
            if (!ReadyForTesting || definition == null || definition.frames == null || definition.frames.Length == 0 || count < 1 || count > 50) return 0;
            var cells = TestSpawnCells(false);
            int spawned = 0;
            foreach (var cell in cells)
            {
                if (spawned >= count) break;
                DungeonEnemy enemy = enemies.Find(e => !e.gameObject.activeSelf);
                if (enemy == null)
                {
                    if (enemies.Count >= content.difficulty.maxEnemies + 150) break;
                    enemy = Instantiate(content.enemyPrefab, objects).GetComponent<DungeonEnemy>();
                    enemies.Add(enemy);
                }
                while (record.killed.Contains(nextTestEnemyID)) nextTestEnemyID++;
                enemy.Spawn(this, nextTestEnemyID++, definition, Balance, elite, DungeonFloorData.Center(cell));
                spawned++;
            }
            return spawned;
        }

        public int SpawnTestOres(EquipmentMiningBand band, int count)
        {
            if (!ReadyForTesting || band == null || band.ore == null || count < 1 || count > 50) return 0;
            var cells = TestSpawnCells(true);
            int spawned = 0;
            foreach (var cell in cells)
            {
                if (spawned >= count) break;
                GameObject rock = rocks.Find(r => !r.activeSelf);
                if (rock == null)
                {
                    rock = new GameObject("Test mineral", typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(DungeonRock));
                    rock.transform.SetParent(objects, false);
                    rocks.Add(rock);
                }
                Data.rocks.Add(cell);
                record.brokenRocks.Remove(cell);
                rock.transform.position = DungeonFloorData.Center(cell);
                var visual = rock.GetComponent<SpriteRenderer>();
                visual.sprite = content.ore;
                visual.sortingLayerName = "NguoiChoi";
                visual.sortingOrder = -cell.y * 100;
                rock.GetComponent<BoxCollider2D>().size = Vector2.one * .72f;
                rock.GetComponent<DungeonRock>().Configure(this, cell, true, band);
                rock.SetActive(true);
                spawned++;
            }
            Physics2D.SyncTransforms();
            return spawned;
        }

        List<Vector2Int> TestSpawnCells(bool mineral)
        {
            var cells = new List<Vector2Int>();
            var visited = new HashSet<Vector2Int>();
            var queue = new Queue<Vector2Int>();
            var start = DungeonFloorData.Cell(player.transform.position);
            if (!Data.Walkable(start)) return cells;
            queue.Enqueue(start);
            visited.Add(start);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                foreach (var direction in DungeonGenerator.Directions)
                {
                    var next = cell + direction;
                    if (Data.Walkable(next) && visited.Add(next)) queue.Enqueue(next);
                }
                var position = DungeonFloorData.Center(cell);
                if (Vector2.Distance(position, player.transform.position) < 2 ||
                    (cell - Data.spawn).sqrMagnitude <= 9 || (cell - Data.exit).sqrMagnitude <= 4 ||
                    Data.HasTreasure && (cell - Data.chest).sqrMagnitude <= 4) continue;
                bool occupied = false;
                foreach (var enemy in enemies)
                    if (enemy.gameObject.activeSelf && Vector2.Distance(position, enemy.transform.position) < 1) { occupied = true; break; }
                if (occupied) continue;
                // Camera bounds and interaction areas are triggers, not physical obstacles.
                foreach (var collider in Physics2D.OverlapBoxAll(position, Vector2.one * .8f, 0))
                    if (!collider.isTrigger) { occupied = true; break; }
                if (occupied) continue;
                if (mineral)
                {
                    // Preserve each room's central cross and all corridor entrances.
                    bool safe = false;
                    foreach (var room in Data.rooms)
                    {
                        var center = new Vector2Int(room.xMin + room.width / 2, room.yMin + room.height / 2);
                        if (room.Contains(cell) && cell.x > room.xMin && cell.x < room.xMax - 1 &&
                            cell.y > room.yMin && cell.y < room.yMax - 1 &&
                            Mathf.Abs(cell.x - center.x) >= 2 && Mathf.Abs(cell.y - center.y) >= 2) { safe = true; break; }
                    }
                    if (!safe) continue;
                }
                cells.Add(cell);
            }
            cells.Sort((a, b) => ((Vector2)DungeonFloorData.Center(a) - (Vector2)player.transform.position).sqrMagnitude
                .CompareTo(((Vector2)DungeonFloorData.Center(b) - (Vector2)player.transform.position).sqrMagnitude));
            return cells;
        }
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
        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        void OnDestroy(){GameplayEnvironment.SetIndoor(this,false);if(player!=null&&player.HUD!=null)player.HUD.ClearHint(this);if(Instance==this)Instance=null;}
    }
}

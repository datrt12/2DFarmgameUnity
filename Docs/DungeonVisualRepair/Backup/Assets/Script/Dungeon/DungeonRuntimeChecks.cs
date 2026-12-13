using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarmDungeon
{
    /// <summary>Integration checks run by Unity Test Framework against the authored farm and dungeon scenes.</summary>
    public static class DungeonRuntimeChecks
    {
        static readonly List<string> passed=new();
        static void Check(bool condition,string message){if(!condition)throw new Exception("DUNGEON CHECK: "+message);passed.Add(message);}
        static int Count(Inventory inventory,ItemData item)=>inventory.GetItems().Where(s=>s!=null&&s.item==item).Sum(s=>s.quantity);
        static void Quiet(DungeonManager manager){foreach(var enemy in manager.Enemies)enemy.gameObject.SetActive(false);}
        public static IEnumerator Run()
        {
            passed.Clear();Directory.CreateDirectory("Docs/Dungeon");
            DungeonSaveStore.PathOverride=Path.GetFullPath("Temp/DungeonTests/play-"+Guid.NewGuid().ToString("N")+".json");
            if(DungeonPlayer.Instance==null)yield return SceneManager.LoadSceneAsync("Assets/Vung1.unity");
            float deadline=Time.realtimeSinceStartup+30;
            while(DungeonPlayer.Instance==null||!DungeonPlayer.Instance.Ready){if(Time.realtimeSinceStartup>deadline)throw new Exception("Player bootstrap timeout");yield return null;}
            var p=DungeonPlayer.Instance;var inventory=p.Inventory;var stats=p.Stats;var content=p.content;var movement=p.GetComponent<PlayerMovement>();
            // Keep this run independent even if another suite loaded the farm before us.
            if(p.Data.deepest>0)throw new Exception("Run dungeon tests with a fresh isolated save");
            Check(p.GetComponents<PlayerCurrency>().Length==1,"Single existing PlayerCurrency owner");
            Check(Vector2.Distance(p.transform.position,new Vector2(-7,2.5f))<.2f,"Named dungeon return spawn preserves normal new-game farm position");
            Check(Count(inventory,content.Starter)==1&&p.Data.starterGranted,"Starter is granted once to an available slot");
            Check(!p.TryGrantStarter()&&Count(inventory,content.Starter)==1,"Starter cannot duplicate on repeated grant");
            int swordSlot=inventory.GetItems().FindIndex(s=>s!=null&&s.item==content.Starter);if(swordSlot>=6){inventory.MoveSlot(swordSlot,5);swordSlot=5;}p.Hotbar.SelectSlot(swordSlot);
            string originalInventory=JsonUtility.ToJson(inventory);int originalMoney=p.Currency.Money;
            var farm=UnityEngine.Object.FindFirstObjectByType<FarmCropManager>();
            int originalCrops=farm.PlantedCrops.Count();
            var firstCrop=farm.PlantedCrops.First();string originalCropSeed=firstCrop.Value.Data.seedItem.itemID;Vector3Int originalCropCell=firstCrop.Key;
            p.HUD.ShowEntrance();yield return null;Canvas.ForceUpdateCanvases();var enter=p.HUD.GetComponentsInChildren<Button>().First(b=>b.name=="BAT DAU TANG 1");
            Check(EventSystem.current!=null,"Farm entrance has an active UI EventSystem");
            ExecuteEvents.Execute(enter.gameObject,new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left},ExecuteEvents.pointerClickHandler);
            Check(SceneTransition.IsTransitioning,"Real entrance button starts the existing scene transition");
            while(SceneTransition.IsTransitioning||DungeonManager.Instance==null||DungeonManager.Instance.Data==null||DungeonManager.Instance.Transitioning)yield return null;
            var manager=DungeonManager.Instance;Check(manager.Data.floor==1,"Floor 1 builds with connected tilemap");
            Check(EventSystem.current!=null&&EventSystem.current.currentInputModule is UnityEngine.InputSystem.UI.InputSystemUIInputModule,"Dungeon owns an active Input System UI module after farm unloads");
            p.HUD.ShowElevator(false);yield return null;Canvas.ForceUpdateCanvases();var entryFloor=p.HUD.GetComponentsInChildren<Button>().First(b=>b.name=="1");
            var pointer=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,entryFloor.GetComponent<RectTransform>().position),button=PointerEventData.InputButton.Left};
            var uiHits=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,uiHits);
            Check(uiHits.Any(hit=>hit.gameObject==entryFloor.gameObject),"Elevator button is reachable by a real UI raycast; point="+pointer.position+" depth="+entryFloor.GetComponent<Image>().depth+" hits="+string.Join(",",uiHits.Select(h=>h.gameObject.name)));
            ExecuteEvents.Execute(entryFloor.gameObject,pointer,ExecuteEvents.pointerClickHandler);
            while(manager.Transitioning)yield return null;Check(manager.Data.floor==1&&!p.HUD.ModalOpen,"Real elevator button loads the selected floor and closes menu");
            var survivorDefinition=manager.Enemies[1].Definition;bool survivorElite=manager.Enemies[1].Elite;
            p.Data.Floor(1).killed.Add(0);manager.BuildFloor(1);
            Check(manager.Enemies[1].Definition==survivorDefinition&&manager.Enemies[1].Elite==survivorElite,"Defeated spawn IDs do not reroll surviving enemy species or elite flags");
            p.Data.Floor(1).killed.Remove(0);manager.BuildFloor(1);
            Check(JsonUtility.ToJson(inventory)==originalInventory,"Inventory survives farm to dungeon scene travel");
            Check(UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(a=>a.enabled)==1,"Exactly one active AudioListener");
            Check(UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Count(c=>c.enabled&&c.CompareTag("MainCamera"))==1,"Exactly one rendered Main Camera");
            Quiet(manager);movement.enabled=false;
            int expectedHP=stats.Health,expectedEP=stats.Energy;
            Check(stats.TakeDamage(7)&&stats.Health==expectedHP-7,"Player receives exact health damage");
            Check(!stats.TakeDamage(7)&&stats.Health==expectedHP-7,"Invulnerability frames reject immediate damage");
            yield return new WaitForSeconds(.3f);
            Check(p.HUD.HealthText.StartsWith((expectedHP-7).ToString())&&Mathf.Abs(p.HUD.HealthFill-(expectedHP-7)/(float)stats.maxHealth)<.001f,"Event-driven health label and smoothed fill match stats");
            stats.Heal(7);Check(stats.ConsumeEnergy(2)&&stats.Energy==expectedEP-2,"Tool energy consumption updates stats");stats.RestoreEnergy(2);
            yield return new WaitForSeconds(.3f);Check(p.HUD.EnergyText.StartsWith(stats.Energy.ToString())&&Mathf.Abs(p.HUD.EnergyFill-stats.Energy/(float)stats.maxEnergy)<.001f,"Energy UI event and fill match restored stats");
            int rationSlot=inventory.GetItems().FindIndex(s=>s!=null&&s.item==content.ration);var selectedBefore=p.Hotbar.GetSelectedIndex();
            if(rationSlot>=6){inventory.MoveSlot(rationSlot,4);rationSlot=4;}p.Hotbar.SelectSlot(rationSlot);stats.Restore(75,200,100,270);
            int foodBefore=Count(inventory,content.ration);Check(p.TryEat()&&stats.Health==100&&stats.Energy==245&&Count(inventory,content.ration)==foodBefore-1,"Existing carrot heals 25 HP and restores 45 energy exactly once");
            stats.Restore(100,270,100,270);p.Hotbar.SelectSlot(selectedBefore);
            foreach(var dir in new[]{Vector2.down,Vector2.up,Vector2.left,Vector2.right})
            {
                yield return new WaitForSeconds(.6f);manager.Warp(DungeonFloorData.Center(manager.Data.spawn));
                var enemy=manager.Enemies[0];enemy.Spawn(manager,0,content.enemies[0],manager.Balance,false,p.transform.position+(Vector3)(dir*.95f));
                int hp=enemy.Health,energy=stats.Energy;
                Check(p.Combat.TryAttack(dir,1),"Start sword attack "+dir);
                Check(!p.Combat.TryAttack(dir,1),"Attack cooldown rejects spam "+dir);
                yield return new WaitForSeconds(.55f);
                Check(enemy.Health==hp-5,"Directional hit applies exactly one 5 damage hit "+dir);
                Check(stats.Energy==energy,"Normal sword swing consumes zero energy "+dir);
                enemy.gameObject.SetActive(false);
            }
            yield return new WaitForSeconds(.6f);
            var critTarget=manager.Enemies[0];manager.Warp(DungeonFloorData.Center(manager.Data.spawn));critTarget.Spawn(manager,0,content.enemies[0],manager.Balance,false,p.transform.position+Vector3.right*.95f);int critHP=critTarget.Health;
            p.Combat.TryAttack(Vector2.right,0);yield return new WaitForSeconds(.55f);Check(critTarget.Health==critHP-10,"Real critical sword hit applies exactly 10 damage");critTarget.gameObject.SetActive(false);
            yield return new WaitForSeconds(.6f);p.HUD.ShowElevator(false);Check(!p.Combat.TryAttack(Vector2.down),"Modal menu blocks combat");p.HUD.CloseModal();
            var rock=manager.Data.rocks.First();var adjacent=DungeonGenerator.Directions.Select(d=>rock+d).First(manager.Data.Walkable);
            manager.Warp(DungeonFloorData.Center(adjacent));yield return new WaitForSeconds(.6f);
            p.Combat.TryAttack((Vector2)(rock-adjacent),1);yield return new WaitForSeconds(.6f);
            Check(!manager.Data.rocks.Contains(rock)&&p.Data.Floor(1).brokenRocks.Contains(rock),"Sword breaks brittle stone without requiring a pickaxe");
            Check(p.Data.Floor(1).drops.Count>0&&UnityEngine.Object.FindObjectsByType<Collectable>(FindObjectsSortMode.None).Length>0,"Rock resources use existing Collectable with persistent drop records");
            manager.Warp(DungeonFloorData.Center(manager.Data.spawn));
            stats.Restore(100,270,100,270);yield return new WaitForSeconds(.9f);
            var attacker=manager.Enemies[1];attacker.Spawn(manager,1,content.enemies[0],manager.Balance,false,p.transform.position+Vector3.down*.6f);
            yield return new WaitForSeconds(2);Check(attacker.State==EnemyState.Chase||attacker.State==EnemyState.Attack,"Enemy detects and attacks player");Check(stats.Health<100,"Enemy AI can damage player");attacker.gameObject.SetActive(false);
            foreach(var definition in content.enemies)
            {
                stats.Restore(100,270,100,270);manager.Warp(DungeonFloorData.Center(manager.Data.spawn));
                attacker.Spawn(manager,1,definition,manager.Balance,false,p.transform.position+Vector3.right*1.2f);
                yield return new WaitForSeconds(3.5f);
                Check(stats.Health<100,"Real AI attack connects for "+definition.name);
                attacker.gameObject.SetActive(false);
                foreach(var projectile in manager.GetComponentsInChildren<DungeonProjectile>())projectile.gameObject.SetActive(false);
            }
            stats.Restore(100,270,100,270);
            Check(!manager.Elevate(100)&&!p.Data.CanElevate(100),"Unreached elevator floors are rejected");
            var duels=new List<string>{"floor,enemy_hp,weapon_damage,swings,seconds,player_hp_remaining"};
            int[] representatives={1,10,20,25,35,50,65,75,85,100};
            foreach(int floor in representatives)
            {
                string before=JsonUtility.ToJson(inventory);manager.BuildFloor(floor);Quiet(manager);yield return null;yield return null;
                Check(manager.Data.floor==floor&&manager.ground.HasTile(new Vector3Int(manager.Data.spawn.x,manager.Data.spawn.y)),"Authored runtime floor "+floor);
                Check(JsonUtility.ToJson(inventory)==before,"Floor transition retains inventory "+floor);
                Check(DungeonGenerator.Reachable(manager.Data,manager.Data.spawn).Contains(manager.Data.exit),"Runtime exit reachable "+floor);
                Check(stats.Health==100&&stats.Energy==270,"Floor travel preserves vitals "+floor);
                Check(UnityEngine.Object.FindObjectsByType<TreasureChest>(FindObjectsSortMode.None).Length==(floor%25==0?1:0),"Exactly one chest only on milestone floor "+floor);
                if(floor%25==0)
                {
                    Check(manager.Data.treasureRoom.Contains(manager.Data.chest),"Chest inside mandatory red room "+floor);
                    int coins=p.Currency.Money;var sword=content.Reward(floor);int owned=Count(inventory,sword);
                    if(floor==25)
                    {
                        var snapshot=inventory.CaptureTradeSnapshot();for(int i=0;i<inventory.GetItems().Count;i++)inventory.GetItems()[i]=new ItemStack(content.Starter,1);inventory.PublishTradeChange();
                        Check(!p.ClaimChest(floor,out string full)&&full.Contains("Inventory full"),"Full inventory retains unclaimed chest reward");
                        Check(!p.Data.chests.Exists(c=>c.floor==25&&c.claimed)&&p.Currency.Money==coins,"Full inventory grants no partial money or claim flag");
                        inventory.ApplyTradeSnapshot(snapshot);inventory.PublishTradeChange();
                    }
                    manager.Chest.Interact();yield return new WaitForSecondsRealtime(.85f);p.HUD.CloseModal();
                    var range=DungeonContent.MoneyRange(floor);int money=p.Currency.Money-coins;
                    Check(Count(inventory,sword)==owned+1&&money>=range.x&&money<=range.y,"Animated chest grants exactly one sword and bounded money "+floor);
                    Check(manager.Chest.Opened&&manager.Chest.GetComponent<SpriteRenderer>().sprite==content.chestFrames.Last(),"Chest ends in opened animation state "+floor);
                    Check(!p.ClaimChest(floor,out _)&&p.Currency.Money==coins+money&&Count(inventory,sword)==owned+1,"Chest cannot pay twice "+floor);
                    Check(p.SaveNow(),"Persist chest transaction "+floor);var loaded=DungeonSaveStore.Read(out string error);
                    Check(loaded!=null&&loaded.chests.Exists(c=>c.floor==floor&&c.claimed)&&loaded.money==p.Currency.Money,"Reloaded snapshot contains chest and currency "+floor);
                    manager.BuildFloor(floor);Quiet(manager);Check(manager.Chest.Opened,"Revisited chest remains open "+floor);
                    manager.Warp(DungeonFloorData.Center(manager.Data.chest)+Vector3.down*2);
                }
                yield return new WaitForSeconds(.2f);ScreenCapture.CaptureScreenshot(Path.GetFullPath("Docs/Dungeon/floor-"+floor.ToString("000")+".png"));yield return null;
                // Worst-case (non-critical) duel with equipment available before this milestone's reward.
                manager.Warp(DungeonFloorData.Center(manager.Data.spawn));
                int equippedSlot=p.Hotbar.GetSelectedIndex();var previousStack=inventory.GetItems()[equippedSlot];
                var expectedWeapon=content.weapons[floor<=25?0:floor<=50?4:floor<=75?9:14];
                inventory.GetItems()[equippedSlot]=new ItemStack(expectedWeapon,1);inventory.PublishTradeChange();
                var duelist=manager.Enemies[0];duelist.Spawn(manager,0,content.enemies[0],manager.Balance,false,p.transform.position+Vector3.right*.95f);
                int duelHP=duelist.Health,swings=0;float began=Time.time;
                while(duelist.Health>0&&swings<60&&!stats.Dead)
                {
                    var near=duelist.transform.position-Vector3.right*.95f;
                    if(manager.CanOccupy(near))manager.Warp(near);
                    Check(p.Combat.TryAttack((Vector2)(duelist.transform.position-p.transform.position),1),"Expected weapon starts duel swing floor "+floor);
                    swings++;yield return new WaitForSeconds(.18f);
                    if(swings==1&&(floor==1||floor==100))ScreenCapture.CaptureScreenshot(Path.GetFullPath("Docs/Dungeon/combat-"+floor+".png"));
                    yield return new WaitForSeconds(expectedWeapon.attackDuration-.18f+.08f);
                }
                Check(duelist.Health==0&&!stats.Dead,"Expected stage weapon defeats representative enemy on floor "+floor);
                Check(p.Data.Floor(floor).killed.Contains(0),"Enemy death persists and pays loot floor "+floor);
                duels.Add($"{floor},{duelHP},{expectedWeapon.damage},{swings},{(Time.time-began).ToString("F2",System.Globalization.CultureInfo.InvariantCulture)},{stats.Health}");
                inventory.GetItems()[equippedSlot]=previousStack;inventory.PublishTradeChange();stats.Restore(100,270,100,270);
                yield return new WaitForSeconds(.5f);Check(!duelist.gameObject.activeSelf,"Enemy returns to pool after death animation floor "+floor);
            }
            File.WriteAllLines("Docs/Dungeon/duel-results.csv",duels);
            Check(p.Data.CanElevate(100)&&!p.Data.CanElevate(5),"Elevator stores reached milestones, not all preceding floors");
            Check(manager.Elevate(50),"Unlocked elevator starts a faded floor transition");
            Check(!stats.TakeDamage(999),"Lethal hits are rejected during floor transitions");
            while(manager.Transitioning)yield return null;Quiet(manager);Check(manager.Data.floor==50,"Elevator reaches exactly the requested unlocked floor");
            Check(!manager.Elevate(101),"Elevator rejects floors outside 1..100");
            int deepest=p.Data.deepest;
            var protectedInventory=inventory.GetItems().Where(s=>s!=null&&s.item!=null).GroupBy(s=>s.item).ToDictionary(g=>g.Key,g=>g.Sum(s=>s.quantity));
            p.HUD.CloseModal();stats.invulnerabilitySeconds=0;stats.Restore(1,270,100,270);
            var lethal=manager.Enemies[0];lethal.Spawn(manager,0,content.enemies[0],manager.Balance,false,p.transform.position+Vector3.down*.6f);
            deadline=Time.realtimeSinceStartup+8;while(!p.Recovering){if(Time.realtimeSinceStartup>deadline)throw new Exception("Enemy lethal attack timeout");yield return null;}
            Check(p.Recovering&&stats.Dead,"Real enemy lethal hit locks input and starts unconscious screen");
            deadline=Time.realtimeSinceStartup+20;while(p.Recovering||SceneTransition.IsTransitioning||SceneManager.GetActiveScene().path!="Assets/Vung1.unity"){if(Time.realtimeSinceStartup>deadline)throw new Exception("Recovery timeout");yield return null;}
            Check(stats.Health==50&&p.Data.deepest==deepest&&p.Data.CanElevate(100),"Death recovers configured health and retains elevator progress");
            Check(protectedInventory.All(entry=>Count(inventory,entry.Key)>=entry.Value),"Death preserves every inventory item, allowing legitimate farm pickup at return point");
            Check(Vector2.Distance(p.transform.position,new Vector2(-3,1))<.2f,"Death returns to a valid authored farm spawn");
            yield return null;yield return null;yield return null;
            farm=UnityEngine.Object.FindFirstObjectByType<FarmCropManager>();
            Check(farm.PlantedCrops.Count()==originalCrops&&farm.GetCrop(originalCropCell)!=null&&farm.GetCrop(originalCropCell).Data.seedItem.itemID==originalCropSeed,"Farm crops and soil survive the complete dungeon excursion");
            Check(p.SaveNow(),"Save after death remains valid");var finalSave=DungeonSaveStore.Read(out _);Check(finalSave!=null&&finalSave.health==50&&finalSave.deepest==100&&finalSave.chests.Count(c=>c.claimed)==4,"Reload after death preserves all four chests, health and progression");
            string savedSlots=JsonUtility.ToJson(inventory);int savedMoney=p.Currency.Money;
            var oldPath=DungeonSaveStore.PathOverride;string blocked=Path.GetFullPath("Temp/DungeonTests/blocked-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(blocked);DungeonSaveStore.PathOverride=blocked;
            var liveFloor=p.Data.Floor(1);var liveDrop=liveFloor.drops[0];
            Check(!p.AtomicReward(()=>{inventory.AddItem(content.ration,1);p.Currency.AddMoney(999);}),"Failed disk commit rejects reward transaction");
            Check(ReferenceEquals(p.Data.Floor(1),liveFloor)&&ReferenceEquals(p.Data.Floor(1).drops[0],liveDrop),"Reward rollback preserves live floor and pickup records to prevent loot duplication");
            Check(JsonUtility.ToJson(inventory)==savedSlots&&p.Currency.Money==savedMoney,"Failed reward write rolls back inventory and currency together");DungeonSaveStore.PathOverride=oldPath;
            inventory.RemoveItem(content.Starter,1);p.Currency.SetMoney(1);stats.Restore(2,3,100,270);
            Check(p.ReloadSavedGame(),"Load applies persisted snapshot to actual player components");
            Check(JsonUtility.ToJson(inventory)==savedSlots&&p.Currency.Money==savedMoney&&stats.Health==50&&stats.Energy==finalSave.energy,"Load restores inventory, equipped slot, currency and vitals");
            Check(!p.TryGrantStarter()&&Count(inventory,content.Starter)==1,"Reload preserves starter entitlement without duplicate sword");
            movement.enabled=true;ScreenCapture.CaptureScreenshot(Path.GetFullPath("Docs/Dungeon/farm-return.png"));
            string result="PASS: "+passed.Count+" PlayMode integration checks\n"+string.Join("\n",passed);File.WriteAllText("Docs/Dungeon/playmode-results.txt",result);Debug.Log(result.Split('\n')[0]);
            File.WriteAllText("Docs/Dungeon/restart-test-path.txt",DungeonSaveStore.SavePath);
        }
    }
}

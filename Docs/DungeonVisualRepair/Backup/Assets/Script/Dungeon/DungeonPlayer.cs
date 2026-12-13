using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FarmDungeon
{
    [RequireComponent(typeof(Inventory),typeof(PlayerStats),typeof(PlayerCombatController))]
    public sealed class DungeonPlayer : MonoBehaviour
    {
        public static DungeonPlayer Instance {get;private set;}
        public DungeonContent content;
        public DungeonSaveData Data {get;private set;}
        public PlayerStats Stats {get;private set;}
        public Inventory Inventory {get;private set;}
        public PlayerCurrency Currency {get;private set;}
        public HotbarUI Hotbar {get;private set;}
        public DungeonHUD HUD {get;private set;}
        public PlayerCombatController Combat {get;private set;}
        public bool Ready {get;private set;}
        public bool SaveBlocked {get;private set;}
        public bool Recovering {get;private set;}
        [Range(.1f,1)] public float recoveryHealth=.5f;
        public bool deathMoneyPenalty;
        [Range(0,.3f)] public float deathPenaltyFraction=.05f;
        public int maximumDeathPenalty=1000;
        InventoryUI bag;DialogueManager dialogue;TradeProgress trade;PlayerFarmActions farm;
        SpriteRenderer bodySprite;Color bodyColor;Quaternion bodyRotation;
        bool dirty,suppress,farmRestoring;float saveAt,periodic;
        public bool ModalBlocked=>HUD!=null&&HUD.ModalOpen||CalendarUI.IsOpen||TradingUI.AnyOpen||bag!=null&&bag.IsOpen||dialogue!=null&&dialogue.IsDialogueOpen()||InventorySlotUI.IsDragging;
        public static bool ControlBlocked=>Instance!=null&&(Instance.Recovering||Instance.Stats.Dead||Instance.ModalBlocked||SceneTransition.IsTransitioning||DungeonManager.Instance!=null&&DungeonManager.Instance.Transitioning);
        public static bool MovementBlocked=>ControlBlocked||Instance!=null&&Instance.Combat.IsAttacking;
        public static bool DungeonModalOpen=>Instance!=null&&Instance.HUD!=null&&Instance.HUD.ModalOpen;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic(){Instance=null;DungeonSaveStore.PathOverride=null;}
        void Awake()
        {
            if(Instance!=null&&Instance!=this){enabled=false;return;}Instance=this;
            Stats=GetComponent<PlayerStats>();Inventory=GetComponent<Inventory>();Currency=GetComponent<PlayerCurrency>();Combat=GetComponent<PlayerCombatController>();
            farm=GetComponent<PlayerFarmActions>();trade=GetComponent<TradeProgress>();
            if(trade==null)trade=gameObject.AddComponent<TradeProgress>();
            var visual=transform.Find("Visual/Body");bodySprite=visual!=null?visual.GetComponent<SpriteRenderer>():GetComponent<SpriteRenderer>();if(bodySprite!=null){bodyColor=bodySprite.color;bodyRotation=bodySprite.transform.localRotation;}
            if(content==null)content=Resources.Load<DungeonContent>("DungeonContent");
        }
        IEnumerator Start()
        {
            yield return null;BindUI();
            if(content==null||Currency==null){Debug.LogError("Dungeon player content/currency missing");yield break;}
            var saved=DungeonSaveStore.Read(out string error);
            if(saved==null&&error!=null){SaveBlocked=true;Debug.LogError("Dungeon save protected: "+error);}
            Data=saved??new DungeonSaveData{seed=UnityEngine.Random.Range(1,int.MaxValue)};
            if(saved!=null)
            {
                var snapshot=new List<ItemStack>();for(int i=0;i<Mathf.Max(Inventory.GetSlotCount(),MaxSlot(saved)+1);i++)snapshot.Add(null);
                foreach(var s in saved.inventory)
                {
                    var item=content.FindItem(s.id);
                    if(item==null||s.quantity>Mathf.Max(1,item.maxStack)){SaveBlocked=true;Debug.LogError("Cannot resolve saved item: "+s.id);yield break;}
                    snapshot[s.slot]=new ItemStack(item,s.quantity);
                }
                suppress=true;Inventory.ApplyTradeSnapshot(snapshot);Currency.SetMoney(saved.money);
                Stats.Restore(saved.health,saved.energy,saved.maxHealth,saved.maxEnergy);
                if(saved.hasGameTime&&saved.gameTime!=null&&FarmGameTime.Instance!=null)FarmGameTime.Instance.ImportState(saved.gameTime);
                trade?.Restore(saved.trading);Inventory.PublishTradeChange();Hotbar?.SelectSlot(Mathf.Clamp(saved.selectedSlot,0,5));suppress=false;
            }
            Stats.OnHealthChanged+=VitalsChanged;Stats.OnEnergyChanged+=VitalsChanged;Stats.OnPlayerDeath+=Die;
            Inventory.OnInventoryChanged+=Changed;Currency.OnMoneyChanged+=MoneyChanged;
            if(Hotbar!=null)Hotbar.OnSelectedItemChanged+=Selected;
            Ready=true;
            if(Data.hasFarm)StartCoroutine(RestoreFarm());
            if(!Data.starterGranted)TryGrantStarter();
            if(Stats.Dead)Die();
            HUD.RefreshFloor();MarkDirty();
        }
        static int MaxSlot(DungeonSaveData d){int n=0;foreach(var s in d.inventory)n=Mathf.Max(n,s.slot);return n;}
        void OnEnable()=>SceneManager.sceneLoaded+=SceneLoaded;
        void OnDisable()=>SceneManager.sceneLoaded-=SceneLoaded;
        void SceneLoaded(Scene s,LoadSceneMode m){BindUI();Combat?.CancelAttack();if(Ready&&Data.hasFarm&&s.path=="Assets/Vung1.unity")StartCoroutine(RestoreFarm());}
        public void BeforeTravel(){CaptureFarm();SaveNow();}
        void CaptureFarm()
        {
            if(Data==null||farmRestoring||SceneManager.GetActiveScene().path!="Assets/Vung1.unity")return;
            var soil=FindFirstObjectByType<FarmSoilManager>();var crops=FindFirstObjectByType<FarmCropManager>();if(soil==null||crops==null)return;
            var state=new FarmRecord{capturedGrowth=FarmGameTime.Instance!=null?FarmGameTime.Instance.TotalGrowthSeconds:0,tilled=soil.CaptureTilledCells()};
            foreach(var entry in crops.PlantedCrops)if(entry.Value!=null&&entry.Value.Data!=null&&entry.Value.Data.seedItem!=null)state.crops.Add(new CropRecord{cell=entry.Key,seed=entry.Value.Data.seedItem.itemID,age=entry.Value.GrowthAge});
            Data.farm=state;Data.hasFarm=true;
        }
        IEnumerator RestoreFarm()
        {
            if(SceneManager.GetActiveScene().path!="Assets/Vung1.unity")yield break;
            farmRestoring=true;yield return null;yield return null;
            var soil=FindFirstObjectByType<FarmSoilManager>();var crops=FindFirstObjectByType<FarmCropManager>();
            if(soil!=null&&crops!=null&&Data.hasFarm&&Data.farm!=null)
            {
                var state=Data.farm;double now=FarmGameTime.Instance!=null?FarmGameTime.Instance.TotalGrowthSeconds:state.capturedGrowth;
                crops.ClearForRestore();soil.RestoreTilledCells(state.tilled);
                foreach(var record in state.crops)
                {
                    var crop=content.cropCatalog!=null?Array.Find(content.cropCatalog,c=>c!=null&&c.seedItem!=null&&c.seedItem.itemID==record.seed):null;
                    if(crop!=null&&crops.TryPlant(record.cell,crop))crops.GetCrop(record.cell).RestoreGrowth(record.age+Math.Max(0,now-state.capturedGrowth));
                }
            }
            farmRestoring=false;
        }
        void BindUI()
        {
            bag=FindFirstObjectByType<InventoryUI>();dialogue=FindFirstObjectByType<DialogueManager>();Hotbar=FindFirstObjectByType<HotbarUI>();
            if(HUD==null){var go=new GameObject("Dungeon and vitals HUD");go.transform.SetParent(transform,false);HUD=go.AddComponent<DungeonHUD>();HUD.Bind(this);}
        }
        void Update()
        {
            if(!Ready)return;
            if(bodySprite!=null&&!Recovering)bodySprite.color=Stats.Invulnerable&&((int)(Time.time*18)%2==0)?new Color(1,.5f,.5f,.55f):bodyColor;
            if(dirty&&Time.unscaledTime>=saveAt&&!suppress)SaveNow();
            if(Time.unscaledTime>=periodic){periodic=Time.unscaledTime+20;MarkDirty();}
            if(!Data.starterGranted&&!suppress)TryGrantStarter();
            if(Keyboard.current!=null&&Keyboard.current.rKey.wasPressedThisFrame&&!ControlBlocked&&!Combat.IsAttacking)TryEat();
        }
        public bool TryEat()
        {
            if(Hotbar==null||Hotbar.GetSelectedItem()!=content.ration||Stats.Dead||(Stats.Health==Stats.maxHealth&&Stats.Energy==Stats.maxEnergy))return false;
            if(!Inventory.RemoveItemFromSlot(Hotbar.GetSelectedIndex(),1))return false;
            Stats.Heal(25);Stats.RestoreEnergy(45);HUD.Toast("+25 HP   +45 ENERGY");return true;
        }
        public bool ReloadSavedGame()
        {
            if(!Ready||Recovering||SceneTransition.IsTransitioning||Combat.IsAttacking)return false;
            var saved=DungeonSaveStore.Read(out _);if(saved==null)return false;
            var next=new List<ItemStack>();for(int i=0;i<Mathf.Max(Inventory.GetSlotCount(),MaxSlot(saved)+1);i++)next.Add(null);
            foreach(var slot in saved.inventory)
            {var item=content.FindItem(slot.id);if(item==null||slot.quantity>Mathf.Max(1,item.maxStack))return false;next[slot.slot]=new ItemStack(item,slot.quantity);}
            suppress=true;
            try
            {
                Data=saved;Inventory.ApplyTradeSnapshot(next);Currency.SetMoney(saved.money);Stats.Restore(saved.health,saved.energy,saved.maxHealth,saved.maxEnergy);trade.Restore(saved.trading);
                if(saved.hasGameTime&&saved.gameTime!=null&&FarmGameTime.Instance!=null)FarmGameTime.Instance.ImportState(saved.gameTime);
                Inventory.PublishTradeChange();Hotbar?.SelectSlot(Mathf.Clamp(saved.selectedSlot,0,5));
                if(DungeonManager.Instance!=null)DungeonManager.Instance.BuildFloor(saved.currentFloor);else if(saved.hasFarm)StartCoroutine(RestoreFarm());
                dirty=false;return true;
            }
            finally{suppress=false;}
        }
        public bool TryGrantStarter()
        {
            if(Data.starterGranted||!Inventory.CanAddItem(content.Starter,1))return false;
            return AtomicReward(()=>{Inventory.AddItem(content.Starter,1);Data.starterGranted=true;});
        }
        public bool ClaimChest(int floor,out string message)
        {
            message="";var range=DungeonContent.MoneyRange(floor);if(range.x==0)return false;
            var r=Data.chests.Find(x=>x.floor==floor);
            if(r!=null&&r.claimed){message="Da nhan phan thuong / Already claimed";return false;}
            var sword=content.Reward(floor);
            if(!Inventory.CanAddItem(sword,1)){message="Tui do day / Inventory full - hay don 1 o roi nhan lai";return false;}
            int money=r!=null?r.money:new System.Random(unchecked(Data.seed^floor*48271)).Next(range.x,range.y+1);
            if((long)Currency.Money+money>int.MaxValue){message="Currency limit";return false;}
            bool ok=AtomicReward(()=>
            {
                if(!Inventory.AddItem(sword,1))throw new InvalidOperationException("Reward slot changed");
                Currency.AddMoney(money);
                if(r==null){r=new ChestRecord{floor=floor,money=money};Data.chests.Add(r);}r.claimed=true;
            });
            message=ok?$"+{money:N0} xu\n{sword.itemName}\n{ sword.damage} damage / {sword.criticalChance:P0} crit":"Khong luu duoc - thu lai / Save failed; reward retained";
            return ok;
        }
        public bool AtomicReward(Action apply)
        {
            if(SaveBlocked)return false;
            var previous=JsonUtility.ToJson(Data);var liveFloors=Data.floors;var slots=Inventory.CaptureTradeSnapshot();int money=Currency.Money;
            suppress=true;
            try
            {
                apply();
                if(!SaveNow())throw new IOExceptionForReward();
                return true;
            }
            catch(Exception e)
            {
                Data=JsonUtility.FromJson<DungeonSaveData>(previous);
                // Keep floor/drop object identity: active pickups and the manager hold these records.
                // Rewards only mutate suppliesClaimed within floor progress. Replacing every record
                // would detach pickup callbacks and could resurrect collected loot after a failed save.
                foreach(var floor in liveFloors){var old=Data.floors.Find(f=>f.floor==floor.floor);if(old!=null)floor.suppliesClaimed=old.suppliesClaimed;}
                Data.floors=liveFloors;
                Inventory.ApplyTradeSnapshot(slots);Currency.SetMoney(money);Inventory.PublishTradeChange();
                if(!(e is IOExceptionForReward))Debug.LogException(e);return false;
            }
            finally{suppress=false;}
        }
        sealed class IOExceptionForReward:Exception{}
        public void MarkDirty(){if(suppress)return;dirty=true;saveAt=Time.unscaledTime+.35f;}
        void Changed()=>MarkDirty();void MoneyChanged(int n)=>MarkDirty();void VitalsChanged(int a,int b)=>MarkDirty();void Selected(ItemData i){HUD?.RefreshWeapon(i);MarkDirty();}
        public bool SaveNow()
        {
            if(Data==null||SaveBlocked)return false;
            Data.inventory.Clear();var slots=Inventory.GetItems();
            for(int i=0;i<slots.Count;i++)if(slots[i]!=null&&slots[i].item!=null&&slots[i].quantity>0)Data.inventory.Add(new SavedSlot{slot=i,id=slots[i].item.itemID,quantity=slots[i].quantity});
            Data.money=Currency.Money;Data.health=Stats.Health;Data.energy=Stats.Energy;Data.maxHealth=Stats.maxHealth;Data.maxEnergy=Stats.maxEnergy;
            Data.selectedSlot=Hotbar!=null?Hotbar.GetSelectedIndex():0;Data.trading=trade!=null?trade.Capture():new();
            CaptureFarm();Data.hasGameTime=FarmGameTime.Instance!=null;Data.gameTime=Data.hasGameTime?FarmGameTime.Instance.ExportState():null;
            bool ok=DungeonSaveStore.Write(Data,out string error);
            if(!ok){HUD?.Toast("Save failed: "+error);saveAt=Time.unscaledTime+5;}else dirty=false;
            return ok;
        }
        void Die(){if(Recovering)return;StartCoroutine(Recovery());}
        IEnumerator Recovery()
        {
            Recovering=true;Combat.CancelAttack();farm?.CancelAction();
            var rb=GetComponent<Rigidbody2D>();if(rb!=null)rb.linearVelocity=Vector2.zero;
            var animator=GetComponent<Animator>();if(animator!=null)animator.SetBool("isWalking",false);
            HUD.ShowDeath(true);
            float elapsed=0;
            while(elapsed<1.2f){elapsed+=Time.unscaledDeltaTime;if(bodySprite!=null)bodySprite.transform.localRotation=bodyRotation*Quaternion.Euler(0,0,Mathf.Lerp(0,80,elapsed/1.2f));yield return null;}
            if(deathMoneyPenalty)Currency.SpendMoney(Mathf.Min(maximumDeathPenalty,Mathf.FloorToInt(Currency.Money*deathPenaltyFraction)));
            Stats.Recover(recoveryHealth);SaveNow();
            if(DungeonManager.Instance!=null)
            {
                while(SceneTransition.IsTransitioning)yield return null;
                SceneTransition.Request("Assets/Vung1.unity","dungeon-return",GetComponent<PlayerMovement>());
                while(SceneTransition.IsTransitioning)yield return null;
            }
            if(bodySprite!=null){bodySprite.transform.localRotation=bodyRotation;bodySprite.color=bodyColor;}
            HUD.ShowDeath(false);Recovering=false;
        }
        void OnApplicationPause(bool paused){if(paused&&Ready)SaveNow();}
        void OnApplicationQuit(){if(Ready)SaveNow();}
        void OnDestroy()
        {
            if(Instance!=this)return;Instance=null;
            if(Stats!=null){Stats.OnHealthChanged-=VitalsChanged;Stats.OnEnergyChanged-=VitalsChanged;Stats.OnPlayerDeath-=Die;}
            if(Inventory!=null)Inventory.OnInventoryChanged-=Changed;if(Currency!=null)Currency.OnMoneyChanged-=MoneyChanged;
            if(Hotbar!=null)Hotbar.OnSelectedItemChanged-=Selected;
        }
    }
}

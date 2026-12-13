// ============================================================================
// [CHỨC NĂNG]: DungeonPlayer — Hệ thống Hầm ngục 100 Tầng & Chiến đấu
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hầm ngục 100 Tầng & Chiến đấu trong dự án FarmGame.
// ============================================================================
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
        public bool IsRestoringFarm => farmRestoring;
        [Range(.1f,1)] public float recoveryHealth=.5f;
        public bool deathMoneyPenalty;
        [Range(0,.3f)] public float deathPenaltyFraction=.05f;
        public int maximumDeathPenalty=1000;
        InventoryUI bag;DialogueManager dialogue;TradeProgress trade;PlayerFarmActions farm;
        SpriteRenderer bodySprite;Color bodyColor;Quaternion bodyRotation;
        bool dirty,suppress,farmRestoring;float saveAt,periodic;
        public ToolActionController Tools {get;private set;}
        public FarmGame.Fishing.PlayerFishingController Fishing {get;private set;}
        public event Action<ItemData, int, int> OnFoodConsumed;
        public bool ModalBlocked=>PlayerHUDController.ModalOpen||HUD!=null&&HUD.ModalOpen||CalendarUI.IsOpen||TradingUI.AnyOpen||FarmGame.NPCShop.NPCShopState.AnyOpen||FarmGame.Crafting.CraftingStationState.AnyOpen||bag!=null&&bag.IsOpen||dialogue!=null&&dialogue.IsDialogueOpen()||InventorySlotUI.IsDragging;
        public static bool ControlBlocked=>GameTestMenu.BlocksInput||FarmGame.MenuSystem.PauseMenuController.IsPaused||FarmGame.MenuSystem.GameMenuController.IsMenuOpen||FarmGame.MenuSystem.SkillNotificationOverlay.IsSpecializationModalOpen||FarmGame.Farmhouse.DayAdvanceController.IsAdvancing||FarmGame.Farmhouse.FarmhouseInteractionUI.IsModalOpen||FarmGame.MenuSystem.UIStateManager.IsLoadingScene||FarmGame.Tutorial.TutorialIntroManager.IsTutorialModalOpen||Instance!=null&&(DungeonEntrance.IsOpening||Instance.Recovering||Instance.Stats.Dead||Instance.ModalBlocked||SceneTransition.IsTransitioning||DungeonManager.Instance!=null&&DungeonManager.Instance.Transitioning);
        public static bool MovementBlocked=>ControlBlocked||FarmGame.Fishing.PlayerFishingController.IsFishingActive||Instance!=null&&(Instance.Combat.IsAttacking || Instance.Tools!=null&&Instance.Tools.Busy);
        public static bool DungeonModalOpen=>Instance!=null&&Instance.HUD!=null&&Instance.HUD.ModalOpen;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic(){Instance=null;DungeonSaveStore.PathOverride=null;}
        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        void Awake()
        {
            if(Instance!=null&&Instance!=this){enabled=false;return;}Instance=this;
            Stats=GetComponent<PlayerStats>();Inventory=GetComponent<Inventory>();Currency=GetComponent<PlayerCurrency>();Combat=GetComponent<PlayerCombatController>();
            if(GetComponent<EquipmentWorldDrops>()==null)gameObject.AddComponent<EquipmentWorldDrops>();
            Tools=GetComponent<ToolActionController>();if(Tools==null)Tools=gameObject.AddComponent<ToolActionController>();
            Fishing=GetComponent<FarmGame.Fishing.PlayerFishingController>();if(Fishing==null)Fishing=gameObject.AddComponent<FarmGame.Fishing.PlayerFishingController>();
            farm=GetComponent<PlayerFarmActions>();trade=GetComponent<TradeProgress>();
            if(trade==null)trade=gameObject.AddComponent<TradeProgress>();
            var visual=transform.Find("Visual/Body");bodySprite=visual!=null?visual.GetComponent<SpriteRenderer>():GetComponent<SpriteRenderer>();if(bodySprite!=null){bodyColor=bodySprite.color;bodyRotation=bodySprite.transform.localRotation;}
            if(content==null)content=Resources.Load<DungeonContent>("DungeonContent");
        }
        // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
        IEnumerator Start()
        {
            yield return null;BindUI();
            if(content==null||Currency==null){Debug.LogError("Dungeon player content/currency missing");yield break;}
            var saveMgr=FarmGame.MenuSystem.SaveGameManager.EnsureInstance();
            if(string.IsNullOrEmpty(saveMgr.ActiveSlotId)&&string.IsNullOrEmpty(DungeonSaveStore.PathOverride))
            {
                saveMgr.EnsureLegacyImportedNonDestructive();
                string legacySlotFile=FarmGame.MenuSystem.SaveGameManager.GetSlotSaveFile(FarmGame.MenuSystem.SaveGameManager.LegacySlotId);
                if(System.IO.File.Exists(legacySlotFile))DungeonSaveStore.PathOverride=legacySlotFile;
            }
            var saved=DungeonSaveStore.Read(out string error);
            if(saved==null&&error!=null){SaveBlocked=true;Debug.LogError("Dungeon save protected: "+error);}
            Data=saved??new DungeonSaveData{seed=UnityEngine.Random.Range(1,int.MaxValue)};
            Data.gatheredNodes??=new();Data.equipmentDrops??=new();
            var skillMgr=FarmGame.Skills.SkillManager.EnsureInstance();
            if(saved!=null&&saved.hasSkills&&saved.skills!=null)skillMgr.ImportSaveData(saved.skills);
            else skillMgr.ResetAllToZero(notify:true);
            var upgradeMgr=FarmGame.NPCShop.ToolUpgradeManager.EnsureInstance();
            if(saved!=null&&saved.hasToolUpgrades&&saved.toolUpgrades!=null)upgradeMgr.ImportSaveData(saved.toolUpgrades);
            else upgradeMgr.ResetState();
            var animalMgr=FarmGame.Animals.FarmAnimalManager.EnsureInstance();
            var craftMgr=FarmGame.Crafting.CraftingStationManager.EnsureInstance();
            if(saved!=null&&saved.hasCraftingStations&&saved.craftingStations!=null)craftMgr.ImportSaveData(saved.craftingStations);
            else craftMgr.ResetState();
            PrepareFarmingState();
            if(saved!=null)
            {
                var snapshot=new List<ItemStack>();for(int i=0;i<Mathf.Max(Inventory.GetSlotCount(),MaxSlot(saved)+1);i++)snapshot.Add(null);
                foreach(var s in saved.inventory)
                {
                    var item=content.FindItem(s.id);
                    if(item==null){SaveBlocked=true;Debug.LogError("Cannot resolve saved item: "+s.id);yield break;}
                    int clampedQty=Mathf.Clamp(s.quantity,1,Mathf.Max(1,item.maxStack));
                    snapshot[s.slot]=new ItemStack(item,clampedQty);
                }
                suppress=true;Inventory.ApplyTradeSnapshot(snapshot);Currency.SetMoney(saved.money);
                Stats.Restore(saved.health,saved.energy,saved.maxHealth,saved.maxEnergy);
                animalMgr.SetClockEventsSuspended(true);
                try
                {
                    if(saved.hasGameTime&&saved.gameTime!=null&&FarmGameTime.Instance!=null)FarmGameTime.Instance.ImportState(saved.gameTime);
                }
                finally{animalMgr.SetClockEventsSuspended(false);}
                if(saved.hasFarmAnimals&&saved.farmAnimals!=null)animalMgr.ImportSaveData(saved.farmAnimals);
                else animalMgr.ImportSaveData(null);
                upgradeMgr.EvaluateCompletion(notifyPlayer:false);
                trade?.Restore(saved.trading);Inventory.PublishTradeChange();Hotbar?.SelectSlot(Mathf.Clamp(saved.selectedSlot,0,6));suppress=false;
            }
            else
            {
                animalMgr.ImportSaveData(null);
            }
            if(FarmGameTime.Instance!=null)FarmGameTime.Instance.Resume();
            // Apply customized Farmer appearance if present on save or pending New Game
            var applier=GetComponent<FarmGame.MenuSystem.CharacterAppearanceApplier>();
            if(applier==null)applier=gameObject.AddComponent<FarmGame.MenuSystem.CharacterAppearanceApplier>();
            var pendingApp=FarmGame.MenuSystem.SaveGameManager.PendingNewGameAppearance;
            if(pendingApp!=null&&pendingApp.useCustomAppearance)
            {
                Data.hasAppearance=true;Data.appearance=pendingApp.Clone();
                applier.ApplyAppearance(Data.appearance);
            }
            else if(Data.hasAppearance&&Data.appearance!=null&&Data.appearance.useCustomAppearance)
            {
                applier.ApplyAppearance(Data.appearance);
            }
            Stats.OnHealthChanged+=VitalsChanged;Stats.OnEnergyChanged+=VitalsChanged;Stats.OnPlayerDeath+=Die;
            Inventory.OnInventoryChanged+=Changed;Currency.OnMoneyChanged+=MoneyChanged;
            if(Hotbar!=null)Hotbar.OnSelectedItemChanged+=Selected;
            Ready=true;
            StartCoroutine(RestoreFarm());
            GrantWateringCan();
            if(!Data.starterGranted)TryGrantStarter();
            if(!Data.basicStarterKitGranted)EnsureBasicStarterKit();
            if(Stats.Dead)Die();
            HUD.RefreshFloor();
            StartCoroutine(ApplyPendingLoadDestination());
            MarkDirty();
        }
        IEnumerator ApplyPendingLoadDestination()
        {
            string targetScene=FarmGame.MenuSystem.SaveGameManager.PendingTargetScenePath;
            bool restorePos=FarmGame.MenuSystem.SaveGameManager.PendingRestoreTransform;
            Vector3 savedPos=FarmGame.MenuSystem.SaveGameManager.PendingRestorePosition;
            Vector2 savedFacing=FarmGame.MenuSystem.SaveGameManager.PendingRestoreFacing;
            FarmGame.MenuSystem.SaveGameManager.ClearPendingLaunchState();
            if(string.IsNullOrEmpty(targetScene)&&!restorePos)yield break;
            yield return null;
            var movement=GetComponent<PlayerMovement>();
            string currentPath=SceneManager.GetActiveScene().path;
            if(!string.IsNullOrEmpty(targetScene)&&!string.Equals(targetScene,currentPath,StringComparison.OrdinalIgnoreCase)&&Application.CanStreamedLevelBeLoaded(targetScene))
            {
                bool isTutorial = targetScene.IndexOf("TutorialIntro",StringComparison.OrdinalIgnoreCase)>=0;
                string spawnId=isTutorial?"tutorial-entry":targetScene.IndexOf("Vung2",StringComparison.OrdinalIgnoreCase)>=0?"town-entry":targetScene.IndexOf("Dungeon",StringComparison.OrdinalIgnoreCase)>=0?"dungeon-entry":"";
                if(SceneTransition.Request(targetScene,spawnId,movement,skipSave:isTutorial))
                {
                    while(SceneTransition.IsTransitioning)yield return null;
                    yield return null;
                }
            }
            bool isTutorialScene=string.Equals(SceneManager.GetActiveScene().name,"TutorialIntro",StringComparison.OrdinalIgnoreCase);
            if(restorePos&&!isTutorialScene&&SceneManager.GetActiveScene().path!=DungeonEntrance.ScenePath)
            {
                Vector3 delta=savedPos-transform.position;
                transform.position=savedPos;
                var rb=GetComponent<Rigidbody2D>();if(rb!=null){rb.position=savedPos;rb.linearVelocity=Vector2.zero;}
                Physics2D.SyncTransforms();
                if(movement!=null&&savedFacing.sqrMagnitude>0.01f)movement.Face(savedFacing);
                foreach(var cam in FindObjectsByType<Unity.Cinemachine.CinemachineCamera>(FindObjectsSortMode.None))
                {cam.Follow=transform;cam.OnTargetObjectWarped(transform,delta);cam.PreviousStateIsValid=false;}
                var brain=GetComponentInChildren<Unity.Cinemachine.CinemachineBrain>();if(brain!=null)brain.ResetState();
            }
        }
        static int MaxSlot(DungeonSaveData d){int n=0;foreach(var s in d.inventory)n=Mathf.Max(n,s.slot);return n;}
        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        void OnEnable()=>SceneManager.sceneLoaded+=SceneLoaded;
        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        void OnDisable()=>SceneManager.sceneLoaded-=SceneLoaded;
        void SceneLoaded(Scene s,LoadSceneMode m){BindUI();Combat?.CancelAttack();if(Ready)StartCoroutine(RestoreFarm());}
        public void BeforeTravel(){CaptureFarm();SaveNow();}
        void CaptureFarm()
        {
            if(Data==null||farmRestoring)return;
            if(string.Equals(SceneManager.GetActiveScene().name,"TutorialIntro",StringComparison.OrdinalIgnoreCase))return;
            var soil=FindFirstObjectByType<FarmSoilManager>();var crops=FindFirstObjectByType<FarmCropManager>();if(soil==null||crops==null)return;
            var state=new FarmRecord{sceneID=SceneManager.GetActiveScene().path,gameMinuteGrowth=true,capturedMinute=FarmGameTime.Instance!=null?FarmGameTime.Instance.AbsoluteGameMinutes:0,capturedGrowth=FarmGameTime.Instance!=null?FarmGameTime.Instance.TotalGrowthSeconds:0,tilled=soil.CaptureTilledCells(),soil=soil.CaptureSoil()};
            foreach(var entry in crops.PlantedCrops)if(entry.Value!=null&&entry.Value.Data!=null&&entry.Value.Data.seedItem!=null)state.crops.Add(new CropRecord{cell=entry.Key,seed=entry.Value.Data.seedItem.itemID,age=entry.Value.GrowthAge,stage=entry.Value.CurrentStage,plantedAt=entry.Value.PlantedAt});
            Data.farms??=new();Data.farms.RemoveAll(x=>x.sceneID==state.sceneID);Data.farms.Add(state);
            if(state.sceneID=="Assets/Vung1.unity"){Data.farm=state;Data.hasFarm=true;}
        }
        IEnumerator RestoreFarm()
        {
            farmRestoring=true;yield return null;yield return null;
            var soil=FindFirstObjectByType<FarmSoilManager>();var crops=FindFirstObjectByType<FarmCropManager>();
            var state=Data.farms?.Find(x=>x.sceneID==SceneManager.GetActiveScene().path);
            if(soil!=null&&crops!=null&&state!=null)
            {
                var clock=FarmGameTime.Instance;var weather=clock!=null?clock.GetComponent<FarmWeather>():null;
                double now=clock!=null?clock.AbsoluteGameMinutes:state.capturedMinute;
                var savedSoil=state.soil??new();
                if(!state.gameMinuteGrowth){savedSoil=new();foreach(var p in state.tilled)savedSoil.Add(new SoilCellRecord{cell=p,state=SoilState.TilledDry});}
                var restored=new List<SoilCellRecord>();
                foreach(var s in savedSoil)
                {
                    bool wet=s.state==SoilState.TilledWet;
                    if(state.gameMinuteGrowth&&Math.Floor(now/1440)>Math.Floor(state.capturedMinute/1440))wet=soil.IsOutdoors(s.cell)&&weather!=null&&weather.RainOnDay((long)Math.Floor(now/1440));
                    restored.Add(new SoilCellRecord{cell=s.cell,state=wet?SoilState.TilledWet:SoilState.TilledDry,fertilizer=s.fertilizer});
                }
                crops.ClearForRestore();soil.RestoreSoil(restored);
                foreach(var record in state.crops)
                {
                    var crop=content.cropCatalog!=null?Array.Find(content.cropCatalog,c=>c!=null&&c.seedItem!=null&&c.seedItem.itemID==record.seed):null;
                    if(crop!=null&&crops.RestorePlant(record.cell,crop))
                    {
                        double age=record.age;
                        if(state.gameMinuteGrowth)
                        {
                            bool inGreenhouse=soil.IsGreenhouse(record.cell);
                            var s=savedSoil.Find(x=>x.cell==record.cell);
                            bool wet=s!=null&&s.state==SoilState.TilledWet;
                            double fertMult=FarmSoilManager.GetFertilizerGrowthMultiplier(s!=null?s.fertilizer:FertilizerType.None);
                            double t=state.capturedMinute;
                            double skillGrowthMult=FarmGame.Skills.SkillManager.Instance!=null?FarmGame.Skills.SkillManager.Instance.GetCropGrowthSpeedMultiplier():1.0;
                            while(t<now)
                            {
                                double end=Math.Min(now,(Math.Floor(t/1440)+1)*1440);
                                long dayIndex=(long)Math.Floor(t/1440);
                                bool canGrowDay=inGreenhouse;
                                if(!canGrowDay)
                                {
                                    var dayDt=new DateTime(dayIndex*TimeSpan.TicksPerDay);
                                    var daySeason=new GameDate(dayDt.Year,dayDt.Month,dayDt.Day).Season;
                                    canGrowDay=daySeason!=SeasonType.Winter&&crop.CanGrowInSeason(daySeason);
                                }
                                if(canGrowDay&&(!crop.requireWaterToGrow||wet))
                                    age+=(end-t)*(wet?soil.WetMultiplier:1)*fertMult*skillGrowthMult;
                                t=end;
                                wet=soil.IsOutdoors(record.cell)&&weather!=null&&weather.RainOnDay((long)Math.Floor(t/1440));
                            }
                        }
                        else age=(age+Math.Max(0,(clock!=null?clock.TotalGrowthSeconds:state.capturedGrowth)-state.capturedGrowth))*crop.stageDuration/Math.Max(.01,crop.legacyStageSeconds);
                        var plant=crops.GetCrop(record.cell);plant.RestoreGrowth(age);plant.RestorePlantingTime(record.plantedAt);
                    }
                }
            }
            farmRestoring=false;
        }
        void PrepareFarmingState()
        {
            Data.farms??=new();
            if(Data.hasFarm&&Data.farm!=null&&!Data.farms.Exists(x=>x.sceneID=="Assets/Vung1.unity")){Data.farm.sceneID="Assets/Vung1.unity";Data.farms.Add(Data.farm);}
            var can=GetComponent<WateringCanController>();if(can!=null&&Data.hasCanState)can.Restore(Data.waterCapacity,Data.currentWater);
            var weather=FarmGameTime.Instance!=null?FarmGameTime.Instance.GetComponent<FarmWeather>():null;
            if(weather!=null)weather.overrides=Data.weather??new();
        }
        void GrantWateringCan()
        {
            if(Data.wateringCanGranted)return;
            var item=GetComponent<WateringCanController>()?.settings?.wateringCan;if(item==null)return;
            if(Inventory.GetItems().Exists(x=>x!=null&&x.item==item)||Inventory.AddItem(item,1)){Data.wateringCanGranted=true;MarkDirty();}
        }
        void BindUI()
        {
            bag=FindFirstObjectByType<InventoryUI>();dialogue=FindFirstObjectByType<DialogueManager>();Hotbar=FindFirstObjectByType<HotbarUI>();
            if(HUD==null){var go=new GameObject("Dungeon and vitals HUD");go.transform.SetParent(transform,false);HUD=go.AddComponent<DungeonHUD>();HUD.Bind(this);}
        }
        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        void Update()
        {
            if(!Ready)return;
            if(bodySprite!=null&&!Recovering)bodySprite.color=Stats.Invulnerable&&((int)(Time.time*18)%2==0)?new Color(1,.5f,.5f,.55f):bodyColor;
            if(dirty&&Time.unscaledTime>=saveAt&&!suppress)SaveNow();
            if(Time.unscaledTime>=periodic){periodic=Time.unscaledTime+20;MarkDirty();}
            if(!Data.starterGranted&&!suppress)TryGrantStarter();
            if(!Data.wateringCanGranted&&!suppress)GrantWateringCan();
            if(!Data.basicStarterKitGranted&&!suppress)EnsureBasicStarterKit();
            if(Keyboard.current!=null&&Keyboard.current.rKey.wasPressedThisFrame&&!ControlBlocked&&!Combat.IsAttacking)TryEat();
        }
        public bool TryEat()
        {
            if(Hotbar==null||Stats==null||Stats.Dead)return false;
            var selected=Hotbar.GetSelectedItem();
            if(selected==null)return false;
            bool isRation=content!=null&&selected==content.ration;
            if(!selected.IsEdible&&!isRation)return false;

            int healAmt=selected.IsEdible?Mathf.Max(0,selected.RestoreHealth):25;
            int energyAmt=selected.IsEdible?Mathf.Max(0,selected.RestoreEnergy):45;
            bool needsHeal=healAmt>0&&Stats.Health<Stats.maxHealth;
            bool needsEnergy=energyAmt>0&&Stats.Energy<Stats.maxEnergy;
            if(!needsHeal&&!needsEnergy)return false;

            if(!Inventory.RemoveItemFromSlot(Hotbar.GetSelectedIndex(),1))return false;
            if(healAmt>0)Stats.Heal(healAmt);
            if(energyAmt>0)Stats.RestoreEnergy(energyAmt);
            FarmGame.MenuSystem.UIAudioController.PlayConfirm();
            if(isRation&&!selected.IsEdible)
                HUD?.Toast(FarmGame.MenuSystem.LocalizationManager.Get("dungeon.toast_eat_carrot"));
            else
                HUD?.Toast($"Đã ăn {selected.itemName}: +{healAmt} Máu  •  +{energyAmt} Thể Lực");
            OnFoodConsumed?.Invoke(selected, healAmt, energyAmt);
            return true;
        }
        public bool ReloadSavedGame()
        {
            if(!Ready||Recovering||FarmGame.Farmhouse.DayAdvanceController.IsAdvancing||SceneTransition.IsTransitioning||Combat.IsAttacking)return false;
            var saved=DungeonSaveStore.Read(out _);if(saved==null)return false;
            var next=new List<ItemStack>();for(int i=0;i<Mathf.Max(Inventory.GetSlotCount(),MaxSlot(saved)+1);i++)next.Add(null);
            foreach(var slot in saved.inventory)
            {
                var item=content.FindItem(slot.id);
                if(item==null)return false;
                int clampedQty=Mathf.Clamp(slot.quantity,1,Mathf.Max(1,item.maxStack));
                next[slot.slot]=new ItemStack(item,clampedQty);
            }
            suppress=true;
            try
            {
                farm?.CancelAction();Tools?.Cancel();Data=saved;Data.gatheredNodes??=new();Data.equipmentDrops??=new();
                var skillMgr=FarmGame.Skills.SkillManager.EnsureInstance();
                if(saved.hasSkills&&saved.skills!=null)skillMgr.ImportSaveData(saved.skills);
                else skillMgr.ResetAllToZero(notify:true);
                var upgradeMgr=FarmGame.NPCShop.ToolUpgradeManager.EnsureInstance();
                if(saved.hasToolUpgrades&&saved.toolUpgrades!=null)upgradeMgr.ImportSaveData(saved.toolUpgrades);
                else upgradeMgr.ResetState();
                var animalMgr=FarmGame.Animals.FarmAnimalManager.EnsureInstance();
                var craftMgr=FarmGame.Crafting.CraftingStationManager.EnsureInstance();
                if(saved.hasCraftingStations&&saved.craftingStations!=null)craftMgr.ImportSaveData(saved.craftingStations);
                else craftMgr.ResetState();
                PrepareFarmingState();GetComponent<EquipmentWorldDrops>()?.RestoreAfterLoad();PlayerExperience.NotifyLoaded();Inventory.ApplyTradeSnapshot(next);Currency.SetMoney(saved.money);Stats.Restore(saved.health,saved.energy,saved.maxHealth,saved.maxEnergy);trade.Restore(saved.trading);
                animalMgr.SetClockEventsSuspended(true);
                try
                {
                    if(saved.hasGameTime&&saved.gameTime!=null&&FarmGameTime.Instance!=null)FarmGameTime.Instance.ImportState(saved.gameTime);
                }
                finally{animalMgr.SetClockEventsSuspended(false);}
                if(saved.hasFarmAnimals&&saved.farmAnimals!=null)animalMgr.ImportSaveData(saved.farmAnimals);
                else animalMgr.ImportSaveData(null);
                upgradeMgr.EvaluateCompletion(notifyPlayer:false);
                Inventory.PublishTradeChange();Hotbar?.SelectSlot(Mathf.Clamp(saved.selectedSlot,0,6));
                if(DungeonManager.Instance!=null)DungeonManager.Instance.BuildFloor(saved.currentFloor);
                else
                {
                    FarmGame.Farmhouse.FarmhouseController.Instance?.RestoreFromPlayerSave(this);
                    StartCoroutine(RestoreFarm());
                }
                dirty=false;return true;
            }
            finally{suppress=false;}
        }
        public bool TryGrantStarter()
        {
            if(Data.starterGranted||!Inventory.CanAddItem(content.Starter,1))return false;
            return AtomicReward(()=>
            {
                Inventory.AddItem(content.Starter,1);
                Data.starterGranted=true;
            });
        }
        public void EnsureBasicStarterKit()
        {
            if(Data==null||Data.basicStarterKitGranted||Inventory==null||content==null)return;
            var db=content.equipment;
            var waterCan=GetComponent<WateringCanController>()?.settings?.wateringCan;
            var desired=new (ToolType type,ItemData item)[]
            {
                (ToolType.Hoe, db?.Find(EquipmentKind.Hoe,EquipmentTier.Wood)?.item ?? content.FindItem("hue")),
                (ToolType.Pickaxe, db?.Find(EquipmentKind.Pickaxe,EquipmentTier.Wood)?.item),
                (ToolType.Shovel, db?.Find(EquipmentKind.Shovel,EquipmentTier.Wood)?.item),
                (ToolType.WateringCan, waterCan),
                (ToolType.FishingRod, db?.fishingRod ?? content.FindItem("fishing_rod_basic")),
                (ToolType.Axe, db?.Find(EquipmentKind.Axe,EquipmentTier.Wood)?.item),
            };
            bool changed=false;
            var current=Inventory.GetItems();
            foreach(var entry in desired)
            {
                if(entry.item==null)continue;
                bool alreadyHas=current.Exists(x=>x!=null&&x.item!=null&&(x.item==entry.item||(entry.type!=ToolType.None&&x.item.toolType==entry.type)));
                if(alreadyHas)continue;
                if(Inventory.CanAddItem(entry.item,1)&&Inventory.AddItem(entry.item,1))
                {
                    changed=true;
                    current=Inventory.GetItems();
                }
            }
            Data.basicStarterKitGranted=true;
            if(changed)MarkDirty();
        }
        public bool ClaimChest(int floor,out string message)
        {
            message="";var range=DungeonContent.MoneyRange(floor);if(range.x==0)return false;
            var r=Data.chests.Find(x=>x.floor==floor);
            if(r!=null&&r.claimed){message=FarmGame.MenuSystem.LocalizationManager.Get("dungeon.toast_chest_claimed");return false;}
            var sword=content.Reward(floor);
            if(!Inventory.CanAddItem(sword,1)){message=FarmGame.MenuSystem.LocalizationManager.Get("dungeon.toast_bag_full");return false;}
            int money=r!=null?r.money:new System.Random(unchecked(Data.seed^floor*48271)).Next(range.x,range.y+1);
            if((long)Currency.Money+money>int.MaxValue){message="Đạt giới hạn tiền";return false;}
            bool ok=AtomicReward(()=>
            {
                if(!Inventory.AddItem(sword,1))throw new InvalidOperationException("Reward slot changed");
                Currency.AddMoney(money);
                if(content.equipment!=null&&!Inventory.AddItem(content.equipment.OreAt(floor),10))throw new InvalidOperationException("Reward materials need a free slot");
                if(r==null){r=new ChestRecord{floor=floor,money=money};Data.chests.Add(r);}r.claimed=true;
            });
            bool en=FarmGame.MenuSystem.LocalizationManager.CurrentLanguage==FarmGame.MenuSystem.GameLanguage.English;
            message=ok
                ?(en?$"+{money:N0}g\n{sword.itemName}\n{sword.EffectiveDamage} DMG  •  {sword.criticalChance:P0} CRIT":$"+{money:N0} G\n{GameText.Format(sword.itemName)}\n{sword.EffectiveDamage} Sát thương  •  {sword.criticalChance:P0} Chí mạng")
                :(en?"Save failed — please try again; reward retained.":"Không lưu được — thử lại; phần thưởng được giữ lại.");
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
        public void MarkDirty(){if(suppress)return;dirty=true;saveAt=Time.unscaledTime+.35f;FarmGame.MenuSystem.SaveGameManager.Instance?.MarkGameplayDirty();}
        void Changed()=>MarkDirty();void MoneyChanged(int n)=>MarkDirty();void VitalsChanged(int a,int b)=>MarkDirty();void Selected(ItemData i){HUD?.RefreshWeapon(i);MarkDirty();}
        public bool SaveNow()=>SaveNow(false);
        public bool SaveNow(bool showToast)
        {
            if(Data==null||SaveBlocked)return false;
            // Never persist an invalid HP=0 / mid-death state while Dungeon Death Recovery is still transitioning!
            if(Stats!=null&&Stats.Dead&&FarmGame.Farmhouse.DayAdvanceController.IsAdvancing)return false;
            Data.inventory.Clear();var slots=Inventory.GetItems();
            for(int i=0;i<slots.Count;i++)if(slots[i]!=null&&slots[i].item!=null&&slots[i].quantity>0)Data.inventory.Add(new SavedSlot{slot=i,id=slots[i].item.itemID,quantity=slots[i].quantity});
            Data.money=Currency.Money;Data.health=Stats.Health;Data.energy=Stats.Energy;Data.maxHealth=Stats.maxHealth;Data.maxEnergy=Stats.maxEnergy;
            Data.selectedSlot=Hotbar!=null?Hotbar.GetSelectedIndex():0;Data.trading=trade!=null?trade.Capture():new();
            CaptureFarm();Data.hasGameTime=FarmGameTime.Instance!=null;Data.gameTime=Data.hasGameTime?FarmGameTime.Instance.ExportState():null;
            var can=GetComponent<WateringCanController>();if(can!=null){Data.hasCanState=true;Data.waterCapacity=can.Capacity;Data.currentWater=can.CurrentWater;}
            var weather=FarmGameTime.Instance!=null?FarmGameTime.Instance.GetComponent<FarmWeather>():null;if(weather!=null)Data.weather=weather.overrides;
            var skillMgr=FarmGame.Skills.SkillManager.Instance;
            if(skillMgr!=null){Data.hasSkills=true;Data.skills=skillMgr.ExportSaveData();}
            var house=FarmGame.Farmhouse.FarmhouseController.Instance;
            if(house!=null){Data.hasFarmhouse=true;Data.farmhouse=house.ExportSaveData();}
            var upgradeMgr=FarmGame.NPCShop.ToolUpgradeManager.Instance;
            if(upgradeMgr!=null){Data.hasToolUpgrades=true;Data.toolUpgrades=upgradeMgr.ExportSaveData();}
            var animalMgr=FarmGame.Animals.FarmAnimalManager.Instance;
            if(animalMgr!=null){Data.hasFarmAnimals=true;Data.farmAnimals=animalMgr.ExportSaveData();}
            var craftMgr=FarmGame.Crafting.CraftingStationManager.Instance;
            if(craftMgr!=null){Data.hasCraftingStations=true;Data.craftingStations=craftMgr.ExportSaveData();}
            var saveMgr=FarmGame.MenuSystem.SaveGameManager.EnsureInstance();
            saveMgr.EnrichSaveDataBeforeWrite(Data,transform,GetComponent<PlayerMovement>());
            bool ok=DungeonSaveStore.Write(Data,out string error);
            saveMgr.OnSaveWriteCompleted(Data,ok,showToast);
            if(!ok){HUD?.Toast(FarmGame.MenuSystem.LocalizationManager.Get("common.save_failed"));Debug.LogWarning("Save failed: "+error);saveAt=Time.unscaledTime+5;}else dirty=false;
            return ok;
        }
        public void ResetBodyVisualAfterRecovery()
        {
            if(bodySprite!=null){bodySprite.transform.localRotation=bodyRotation;bodySprite.color=bodyColor;}
            HUD?.ShowDeath(false);
            Recovering=false;
        }
        void Die()
        {
            if(Recovering||FarmGame.Farmhouse.DayAdvanceController.IsAdvancing)return;
            // Dungeon Death Recovery ONLY applies when defeated inside the Dungeon!
            if(FarmGame.Farmhouse.DayAdvanceController.IsPlayerInDungeon())
            {
                FarmGame.Farmhouse.DayAdvanceController.EnsureInstance().TriggerDayAdvance(FarmGame.Farmhouse.DayAdvanceReason.DungeonDefeat);
                return;
            }
            StartCoroutine(Recovery());
        }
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
        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        void OnDestroy()
        {
            if(Instance!=this)return;Instance=null;
            if(Stats!=null){Stats.OnHealthChanged-=VitalsChanged;Stats.OnEnergyChanged-=VitalsChanged;Stats.OnPlayerDeath-=Die;}
            if(Inventory!=null)Inventory.OnInventoryChanged-=Changed;if(Currency!=null)Currency.OnMoneyChanged-=MoneyChanged;
            if(Hotbar!=null)Hotbar.OnSelectedItemChanged-=Selected;
        }
    }
}

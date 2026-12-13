// ============================================================================
// [CHỨC NĂNG]: Lưu trữ Nguyên tử SHA-256 (DungeonSaveStore)
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Định nghĩa cấu trúc DungeonSaveData và ghi/đọc JSON nguyên tử kèm mã kiểm tra SHA-256 và file .bak.
// ============================================================================
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Collections.Generic;
using UnityEngine;

namespace FarmDungeon
{
    [Serializable] public sealed class SavedSlot {public int slot,quantity;public string id;}
    [Serializable] public sealed class ForestTreeRecord {public string id;public int stage,hp,daysInStage,lastProcessedDaySerial;}
    [Serializable] public sealed class ChestRecord {public int floor,money;public bool claimed;}
    [Serializable] public sealed class DropRecord {public string item;public int amount;public Vector3 position;public bool collected;}
    [Serializable] public sealed class CropRecord {public Vector3Int cell;public string seed;public double age,plantedAt;public int stage;}
    [Serializable] public sealed class FarmRecord
    {public string sceneID;public bool gameMinuteGrowth;public double capturedMinute,capturedGrowth;public List<SoilCellRecord> soil=new();public List<Vector3Int> tilled=new();public List<CropRecord> crops=new();}
    [Serializable] public sealed class FloorRecord
    {
        public int floor;
        public List<int> killed=new();
        public List<Vector2Int> brokenRocks=new();
        public List<DropRecord> drops=new();
        public bool suppliesClaimed;
    }
    [Serializable] public sealed class DungeonSaveData
    {
        public System.Collections.Generic.List<string> gatheredNodes=new();
        public System.Collections.Generic.List<EquipmentDropRecord> equipmentDrops=new();
        public int experience;
        public int version=1,seed,deepest,currentFloor=1,selectedSlot,money,health=100,energy=270,maxHealth=100,maxEnergy=270;
        public bool starterGranted,hasGameTime,hasFarm;
        public GameTimeState gameTime;
        public FarmRecord farm;
        public List<FarmRecord> farms=new();
        public bool wateringCanGranted,hasCanState,basicStarterKitGranted;
        public int waterCapacity,currentWater;
        public List<FarmWeather.DayWeather> weather=new();
        public List<int> elevator=new();
        public List<SavedSlot> inventory=new();
        public List<ChestRecord> chests=new();
        public List<FloorRecord> floors=new();
        public List<TradeUsageRecord> trading=new();
        // Multi-slot & Character Creation extensions (backward-compatible with version=1 saves)
        public string slotId;
        public string playerName;
        public string farmName;
        public string favoriteThing;
        public bool hasAppearance;
        public FarmGame.MenuSystem.CharacterAppearanceData appearance;
        public bool hasPlayerTransform;
        public string playerScenePath;
        public Vector3 playerPosition;
        public Vector2 playerFacing;
        public double totalPlayTimeSeconds;
        public long createdUtcTicks;
        public long lastSavedUtcTicks;
        // Skill Progression & Statistics extensions (backward-compatible with version=1 saves)
        public bool hasSkills;
        public FarmGame.Skills.SkillSystemSaveData skills;
        // Player Farmhouse & Chest Storage extensions (backward-compatible with version=1 saves)
        public bool hasFarmhouse;
        public FarmGame.Farmhouse.FarmhouseSaveData farmhouse;
        // Blacksmith Tool Upgrade & Trash Can extensions (backward-compatible with version=1 saves)
        public bool hasToolUpgrades;
        public FarmGame.NPCShop.ToolUpgradeSaveData toolUpgrades;
        // Forest Tree chopping, stump & regrowth extensions (backward-compatible with version=1 saves)
        public bool hasForestTrees;
        public List<ForestTreeRecord> forestTrees=new();
        // Farm Animal husbandry extensions (backward-compatible with version=1 saves)
        public bool hasFarmAnimals;
        public FarmGame.Animals.FarmAnimalsSaveData farmAnimals;
        // Smelting Furnace & Cooking Station extensions (backward-compatible with version=1 saves)
        public bool hasCraftingStations;
        public FarmGame.Crafting.CraftingStationsSaveData craftingStations;
        // Tutorial Intro completion flag (defaults true on legacy saves lacking this field)
        public bool tutorialCompleted;
        public FloorRecord Floor(int floor)
        {var r=floors.Find(x=>x.floor==floor);if(r==null){r=new FloorRecord{floor=floor};floors.Add(r);}return r;}
        public void Reach(int floor)
        {if(floor<1||floor>100)throw new ArgumentOutOfRangeException(nameof(floor));deepest=Mathf.Max(deepest,floor);currentFloor=floor;if(floor%5==0&&!elevator.Contains(floor))elevator.Add(floor);}
        public bool CanElevate(int floor)=>floor==1||(floor>=5&&floor<=100&&floor%5==0&&elevator.Contains(floor));
    }
    /// <summary>All rewards, currency and slots live in one checksummed snapshot, replaced atomically.</summary>
    public static class DungeonSaveStore
    {
        [Serializable] sealed class Envelope {public string payload,checksum;}
        public static string PathOverride;
        public static string SavePath=>PathOverride??Path.Combine(Application.persistentDataPath,"farm-dungeon-v1.json");
        static string Hash(string s){using var sha=SHA256.Create();return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));}
        public static bool Write(DungeonSaveData data,out string error)
        {
            error=null;string path=SavePath,tmp=path+".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string payload=JsonUtility.ToJson(data);
                byte[] bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Envelope{payload=payload,checksum=Hash(payload)}));
                using(var stream=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
                if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
                return true;
            }
            catch(Exception e){error=e.Message;return false;}
        }
        public static DungeonSaveData Read(out string error)
        {
            error=null;var p=SavePath;
            if(!File.Exists(p)&&!File.Exists(p+".bak"))return null;
            foreach(var file in new[]{p,p+".bak"})
            {
                try
                {
                    if(!File.Exists(file))continue;
                    var envelope=JsonUtility.FromJson<Envelope>(File.ReadAllText(file));
                    if(envelope==null||string.IsNullOrEmpty(envelope.payload)||Hash(envelope.payload)!=envelope.checksum)throw new InvalidDataException("Save checksum mismatch");
                    var data=JsonUtility.FromJson<DungeonSaveData>(envelope.payload);
                    if(data!=null&&data.version>1){error="Save version "+data.version+" is newer than this game; original files are protected";return null;}
                    // JsonUtility expands null inline classes to empty objects. Explicit presence flags
                    // distinguish an absent farm/clock from an intentionally empty saved farm.
                    if(!envelope.payload.Contains("\"hasGameTime\""))data.hasGameTime=data.gameTime!=null&&data.gameTime.date.IsValid;
                    if(!envelope.payload.Contains("\"hasFarm\""))data.hasFarm=data.farm!=null&&(data.farm.crops?.Count>0||data.farm.tilled?.Count>0);
                    if(!envelope.payload.Contains("\"hasSkills\""))data.hasSkills=data.skills!=null&&data.skills.entries!=null&&data.skills.entries.Count>0;
                    if(!envelope.payload.Contains("\"hasFarmhouse\""))data.hasFarmhouse=data.farmhouse!=null&&(data.farmhouse.playerInsideFarmhouse||(data.farmhouse.chests!=null&&data.farmhouse.chests.Count>0));
                    if(!envelope.payload.Contains("\"hasToolUpgrades\""))data.hasToolUpgrades=data.toolUpgrades!=null&&(data.toolUpgrades.trashCanTier>0||data.toolUpgrades.hasActiveJob);
                    if(!envelope.payload.Contains("\"hasForestTrees\""))data.hasForestTrees=data.forestTrees!=null&&data.forestTrees.Count>0;
                    if(!envelope.payload.Contains("\"hasFarmAnimals\""))data.hasFarmAnimals=data.farmAnimals!=null&&data.farmAnimals.starterSeeded;
                    if(!envelope.payload.Contains("\"hasCraftingStations\""))data.hasCraftingStations=data.craftingStations!=null&&data.craftingStations.activeJobs!=null&&data.craftingStations.activeJobs.Count>0;
                    if(!envelope.payload.Contains("\"tutorialCompleted\""))data.tutorialCompleted=true;
                    Validate(data);if(!data.hasGameTime)data.gameTime=null;if(!data.hasFarm)data.farm=null;if(!data.hasSkills)data.skills=null;if(!data.hasFarmhouse)data.farmhouse=null;if(!data.hasToolUpgrades)data.toolUpgrades=null;if(!data.hasForestTrees)data.forestTrees=new();if(!data.hasFarmAnimals)data.farmAnimals=null;if(!data.hasCraftingStations)data.craftingStations=null;return data;
                }
                catch(Exception e){error=e.Message;}
            }
            return null;
        }
        public static void Validate(DungeonSaveData d)
        {
            if(d==null||d.experience<0||d.experience>100000000||d.version!=1||d.deepest<0||d.deepest>100||d.currentFloor<1||d.currentFloor>100||d.money<0||d.maxHealth<1||d.maxEnergy<1||d.health<0||d.health>d.maxHealth||d.energy<0||d.energy>d.maxEnergy||d.inventory==null||d.chests==null||d.elevator==null||d.floors==null)throw new InvalidDataException("Unsupported or invalid save");
            var slots=new HashSet<int>();
            foreach(var s in d.inventory)if(s==null||s.slot<0||s.slot>=200||s.quantity<1||string.IsNullOrEmpty(s.id)||!slots.Add(s.slot))throw new InvalidDataException("Invalid saved inventory");
            var opened=new HashSet<int>();
            foreach(var c in d.chests){var range=DungeonContent.MoneyRange(c.floor);if(range.x==0||c.money<range.x||c.money>range.y||!opened.Add(c.floor))throw new InvalidDataException("Invalid chest record");}
            var stops=new HashSet<int>();foreach(int f in d.elevator)if(f<5||f>100||f>d.deepest||f%5!=0||!stops.Add(f))throw new InvalidDataException("Invalid elevator progress");
            var floors=new HashSet<int>();foreach(var f in d.floors)if(f.floor<1||f.floor>100||!floors.Add(f.floor)||f.killed==null||f.brokenRocks==null)throw new InvalidDataException("Invalid floor state");
            if(d.hasGameTime)
            {
                var t=d.gameTime;
                if(t==null||!t.date.IsValid||t.hour<0||t.hour>23||t.minute<0||t.minute>59||double.IsNaN(t.minuteFraction)||t.minuteFraction<0||t.minuteFraction>=1||double.IsNaN(t.totalGrowthSeconds)||double.IsInfinity(t.totalGrowthSeconds)||t.totalGrowthSeconds<0||float.IsNaN(t.realSecondsPerGameMinute)||float.IsInfinity(t.realSecondsPerGameMinute)||t.realSecondsPerGameMinute<.01f)throw new InvalidDataException("Invalid saved clock");
            }
            if(d.hasFarm&&(d.farm==null||d.farm.tilled==null||d.farm.crops==null||double.IsNaN(d.farm.capturedGrowth)||double.IsInfinity(d.farm.capturedGrowth)||d.farm.capturedGrowth<0))throw new InvalidDataException("Invalid farm state");
            if(d.hasCanState&&(d.waterCapacity<1||d.waterCapacity>100000||d.currentWater<0||d.currentWater>d.waterCapacity))throw new InvalidDataException("Invalid watering can");
            var maps=new HashSet<string>();
            if(d.farms!=null)foreach(var map in d.farms)
            {
                if(map==null||string.IsNullOrEmpty(map.sceneID)||!maps.Add(map.sceneID)||map.crops==null||double.IsNaN(map.capturedMinute)||double.IsInfinity(map.capturedMinute)||map.capturedMinute<0)throw new InvalidDataException("Invalid saved map");
                var occupied=new HashSet<Vector3Int>();foreach(var crop in map.crops)if(crop==null||!occupied.Add(crop.cell)||string.IsNullOrEmpty(crop.seed)||double.IsNaN(crop.age)||double.IsInfinity(crop.age)||crop.age<0)throw new InvalidDataException("Invalid saved crop");
                occupied.Clear();if(map.soil!=null)foreach(var soil in map.soil)if(soil==null||!occupied.Add(soil.cell)||soil.state<SoilState.TilledDry||soil.state>SoilState.TilledWet||soil.fertilizer<FertilizerType.None||soil.fertilizer>FertilizerType.SpeedGro)throw new InvalidDataException("Invalid saved soil");
            }
            if(d.hasSkills&&d.skills!=null&&d.skills.entries!=null)
            {
                foreach(var sk in d.skills.entries)
                    if(sk==null||sk.level<0||sk.level>FarmGame.Skills.SkillSystemConfig.MaxLevel||sk.currentExp<0||sk.totalExp<0)
                        throw new InvalidDataException("Invalid saved skill state");
            }
            if(d.hasToolUpgrades&&d.toolUpgrades!=null)
            {
                if(d.toolUpgrades.trashCanTier<0||d.toolUpgrades.trashCanTier>4)
                    throw new InvalidDataException("Invalid saved trash can tier");
                if(d.toolUpgrades.hasActiveJob&&d.toolUpgrades.activeJob!=null&&d.toolUpgrades.activeJob.completionDaySerial<d.toolUpgrades.activeJob.submittedDaySerial)
                    throw new InvalidDataException("Invalid saved tool upgrade dates");
            }
            if(d.hasForestTrees&&d.forestTrees!=null)
            {
                var treeIds=new HashSet<string>();
                foreach(var t in d.forestTrees)
                    if(t==null||string.IsNullOrEmpty(t.id)||!treeIds.Add(t.id)||t.stage<0||t.stage>(int)ForestTreeStage.Stump||t.hp<0||t.daysInStage<0)
                        throw new InvalidDataException("Invalid saved forest tree state");
            }
            if(d.hasFarmAnimals&&d.farmAnimals!=null)
            {
                if(d.farmAnimals.troughHayCount<0||d.farmAnimals.maxCapacity<0)
                    throw new InvalidDataException("Invalid saved animal pasture state");
                var animalUids=new HashSet<string>();
                if(d.farmAnimals.animals!=null)foreach(var a in d.farmAnimals.animals)
                    if(a==null||string.IsNullOrEmpty(a.uid)||!animalUids.Add(a.uid)||a.species<0||a.species>(int)FarmGame.Animals.AnimalSpeciesId.Pig||a.ageDays<0||a.friendship<0||a.friendship>FarmGame.Animals.AnimalDatabase.MaxFriendship)
                        throw new InvalidDataException("Invalid saved farm animal record");
            }
            if(d.hasCraftingStations&&d.craftingStations!=null&&d.craftingStations.activeJobs!=null)
            {
                var stationIds=new HashSet<string>();
                foreach(var j in d.craftingStations.activeJobs)
                    if(j==null||string.IsNullOrEmpty(j.stationId)||!stationIds.Add(j.stationId)||string.IsNullOrEmpty(j.outputItemId)||j.outputAmount<1||j.durationGameMinutes<0||double.IsNaN(j.startGameMinute)||double.IsNaN(j.durationGameMinutes))
                        throw new InvalidDataException("Invalid saved crafting station job");
            }
        }
    }
}

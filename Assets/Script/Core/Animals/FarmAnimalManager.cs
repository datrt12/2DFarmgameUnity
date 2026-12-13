// ============================================================================
// [CHỨC NĂNG]: Quản lý Đàn Vật nuôi & Chuồng trại
// [MODULE]:    Assets/Script/Core/Animals/
// [MÔ TẢ]:     Mua/bán vật nuôi, đồng bộ thực thể, tiêu thụ cỏ từ máng và sinh Trứng/Sữa/Len mỗi ngày.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmDungeon;
using FarmGame.Audio;
using FarmGame.Skills;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmGame.Animals
{
    /// <summary>
    /// Centralized Animal Husbandry Manager:
    /// - Persists inside DungeonSaveData (no separate save file)
    /// - Spawns live FarmAnimalEntity actors inside Vung1's fenced pasture (Zone 4: x 25.2..40.0, y 1.85..5.0)
    /// - Handles daily auto-feeding from Feed Trough, growth (Baby -> Adult), product generation (Ground drops & Direct Milk/Wool),
    ///   and atomic Buy / Sell animal transactions for NPC Sigma.
    /// </summary>
    [DefaultExecutionOrder(-220)]
    public sealed class FarmAnimalManager : MonoBehaviour
    {
        public const string FarmScenePath = "Assets/Vung1.unity";
        public static readonly Rect DefaultPastureBounds = new(25.2f, 1.85f, 14.8f, 3.15f);

        public static FarmAnimalManager Instance { get; private set; }
        public static event Action OnAnimalsChanged;

        public AnimalDatabase Database { get; private set; }
        public FarmAnimalsSaveData State { get; private set; } = new();

        private readonly Dictionary<string, FarmAnimalEntity> liveEntities = new(StringComparer.Ordinal);
        private Transform runtimeRoot;
        private FarmGameTime subscribedClock;
        private bool clockEventsSuspended;

        public int AnimalCount => State?.animals != null ? State.animals.Count : 0;
        public int MaxCapacity => State != null && State.maxCapacity > 0 ? State.maxCapacity : (Database != null ? Database.defaultPastureCapacity : 12);
        public IReadOnlyList<FarmAnimalRecord> Animals => State?.animals ?? (IReadOnlyList<FarmAnimalRecord>)Array.Empty<FarmAnimalRecord>();
        public int HungryCount
        {
            get
            {
                if (State?.animals == null) return 0;
                int n = 0;
                for (int i = 0; i < State.animals.Count; i++)
                    if (State.animals[i] != null && !State.animals[i].fedToday) n++;
                return n;
            }
        }

        public void SetClockEventsSuspended(bool suspended) => clockEventsSuspended = suspended;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            OnAnimalsChanged = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap() => EnsureInstance();

        public static FarmAnimalManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("FarmAnimalManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<FarmAnimalManager>();
            return Instance;
        }

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }
            Instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            Database = AnimalDatabase.LoadDefault();
            State = new FarmAnimalsSaveData { maxCapacity = Database != null ? Database.defaultPastureCapacity : 12, troughHayCount = 8 };
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            ConnectClock();
        }

        // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
        private void Start()
        {
            ConnectClock();
            if (IsInFarmScene() && State.starterSeeded)
                SyncSceneEntities();
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (subscribedClock != null)
            {
                subscribedClock.DayChanged -= HandleDayChanged;
                subscribedClock = null;
            }
        }

        private void ConnectClock()
        {
            var clock = FarmGameTime.Instance;
            if (clock == null || subscribedClock == clock) return;
            if (subscribedClock != null)
                subscribedClock.DayChanged -= HandleDayChanged;
            subscribedClock = clock;
            subscribedClock.DayChanged += HandleDayChanged;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ConnectClock();
            ClearLiveEntities();
            if (string.Equals(scene.path, FarmScenePath, StringComparison.OrdinalIgnoreCase) && State != null && State.starterSeeded)
                SyncSceneEntities();
        }

        private static bool IsInFarmScene()
        {
            if (!Application.isPlaying) return false;
            var s = SceneManager.GetActiveScene();
            return s.IsValid() && string.Equals(s.path, FarmScenePath, StringComparison.OrdinalIgnoreCase);
        }

        public static int GetCurrentDaySerial()
        {
            var clock = FarmGameTime.Instance;
            return clock != null && clock.Date.IsValid ? ForestTree.ComputeDaySerial(clock.Date) : 0;
        }

        // =====================================================================
        // SAVE / LOAD & STARTER PASTURE SEEDING
        // =====================================================================

        public void ImportSaveData(FarmAnimalsSaveData saved)
        {
            ConnectClock();
            if (Database == null) Database = AnimalDatabase.LoadDefault();
            ClearLiveEntities();

            if (saved != null && saved.starterSeeded)
            {
                State = saved.Clone();
                State.animals ??= new List<FarmAnimalRecord>();
                if (State.maxCapacity <= 0)
                    State.maxCapacity = Database != null ? Database.defaultPastureCapacity : 12;

                int today = GetCurrentDaySerial();
                if (today > 0 && State.lastProcessedDaySerial > 0 && today > State.lastProcessedDaySerial)
                    AdvanceDays(today - State.lastProcessedDaySerial, today);
                else if (today > 0 && State.lastProcessedDaySerial <= 0)
                    State.lastProcessedDaySerial = today;
            }
            else
            {
                SeedStarterPasture();
            }

            if (IsInFarmScene())
                SyncSceneEntities();
            OnAnimalsChanged?.Invoke();
        }

        public FarmAnimalsSaveData ExportSaveData()
        {
            SyncPositionsFromEntities();
            return State != null ? State.Clone() : new FarmAnimalsSaveData();
        }

        public void SeedStarterPasture()
        {
            if (Database == null) Database = AnimalDatabase.LoadDefault();
            State = new FarmAnimalsSaveData
            {
                starterSeeded = true,
                troughHayCount = 8,
                maxCapacity = Database != null ? Database.defaultPastureCapacity : 12,
                lastProcessedDaySerial = GetCurrentDaySerial(),
                animals = new List<FarmAnimalRecord>()
            };

            // Matches the 6 cozy animals previously placed as static props in Vung1's Zone 4 pasture!
            AddStarterAnimal(AnimalSpeciesId.BrownCow, "Bò Nâu", 27.2f, 3.6f, readyProduct: true);
            AddStarterAnimal(AnimalSpeciesId.WhiteCow, "Bò Sữa", 30.4f, 4.4f, readyProduct: true);
            AddStarterAnimal(AnimalSpeciesId.Sheep, "Cừu Bông", 28.5f, 2.5f, readyProduct: true);
            AddStarterAnimal(AnimalSpeciesId.WhiteChicken, "Gà Trắng", 35.8f, 4.1f, readyProduct: false);
            AddStarterAnimal(AnimalSpeciesId.BrownChicken, "Gà Nâu", 37.6f, 3.3f, readyProduct: false);
            AddStarterAnimal(AnimalSpeciesId.Duck, "Vịt Xanh", 39.0f, 4.4f, readyProduct: false);
        }

        private void AddStarterAnimal(AnimalSpeciesId species, string nickname, float x, float y, bool readyProduct)
        {
            var cfg = Database != null ? Database.GetSpecies(species) : null;
            int matureAge = cfg != null ? cfg.maturityDays : 3;
            State.animals.Add(new FarmAnimalRecord
            {
                uid = $"starter_{species.ToString().ToLowerInvariant()}_{State.animals.Count}",
                species = (int)species,
                nickname = nickname,
                ageDays = matureAge,
                friendship = 240, // 1 heart starter friendship
                fedToday = true,
                pettedToday = false,
                daysSinceProduce = 0,
                hasReadyProduct = readyProduct,
                isSheared = false,
                posX = x,
                posY = y
            });
        }

        // =====================================================================
        // ATOMIC BUY & SELL ANIMALS (FOR NPC SIGMA)
        // =====================================================================

        public bool CanBuyAnimal(AnimalSpeciesId species, PlayerCurrency wallet, out int price, out string reason)
        {
            price = 0;
            if (Database == null) Database = AnimalDatabase.LoadDefault();
            var cfg = Database != null ? Database.GetSpecies(species) : null;
            if (cfg == null)
            {
                reason = "Loài vật nuôi không hợp lệ.";
                return false;
            }
            price = cfg.buyPrice;
            if (AnimalCount >= MaxCapacity)
            {
                reason = $"Bãi chăn thả đã đầy ({AnimalCount}/{MaxCapacity})! Hãy bán bớt vật nuôi trước.";
                return false;
            }
            if (wallet == null || !wallet.HasEnoughMoney(price))
            {
                reason = $"Bạn cần {price:N0} G để mua {cfg.displayName}.";
                return false;
            }
            reason = "";
            return true;
        }

        public bool BuyAnimal(AnimalSpeciesId species, PlayerCurrency wallet, out string message, out FarmAnimalRecord created)
        {
            created = null;
            if (!CanBuyAnimal(species, wallet, out int price, out string reason))
            {
                message = reason;
                return false;
            }

            var cfg = Database.GetSpecies(species);
            if (!wallet.SpendMoney(price))
            {
                message = "Không đủ vàng để thanh toán.";
                return false;
            }

            int countOfSpecies = 1;
            for (int i = 0; i < State.animals.Count; i++)
                if (State.animals[i] != null && State.animals[i].SpeciesId == species)
                    countOfSpecies++;

            float spawnX = UnityEngine.Random.Range(DefaultPastureBounds.xMin + 1.0f, DefaultPastureBounds.xMax - 1.0f);
            float spawnY = UnityEngine.Random.Range(DefaultPastureBounds.yMin + 0.5f, DefaultPastureBounds.yMax - 0.5f);

            created = new FarmAnimalRecord
            {
                uid = $"animal_{Guid.NewGuid():N}".Substring(0, 18),
                species = (int)species,
                nickname = $"{cfg.displayName} #{countOfSpecies}",
                ageDays = 0, // Purchased as baby -> grows up only after maturityDays of daily feeding!
                friendship = 100,
                fedToday = false,
                pettedToday = false,
                daysSinceProduce = 0,
                hasReadyProduct = false,
                isSheared = false,
                posX = spawnX,
                posY = spawnY
            };

            bool ateFromTrough = TryFeedRecordFromTrough(created);

            State.starterSeeded = true;
            State.animals.Add(created);
            if (IsInFarmScene())
                SpawnEntityForRecord(created);

            DungeonPlayer.Instance?.MarkDirty();
            OnAnimalsChanged?.Invoke();
            GameplaySFXManager.PlayCoinBuy();
            message = ateFromTrough
                ? $"Đã mua {created.nickname} (-{price:N0} G)! Con non đã ăn Cỏ khô từ máng và sẽ trưởng thành sau {cfg.maturityDays} ngày được cho ăn."
                : $"Đã mua {created.nickname} (-{price:N0} G)! Hãy cho ăn Cỏ khô mỗi ngày (trực tiếp hoặc qua Máng cỏ) để vật nuôi lớn lên và tạo nông sản.";
            return true;
        }

        public int GetSellPrice(FarmAnimalRecord record)
        {
            if (record == null) return 0;
            if (Database == null) Database = AnimalDatabase.LoadDefault();
            var cfg = Database != null ? Database.GetSpecies(record.SpeciesId) : null;
            if (cfg == null) return 0;
            bool isAdult = record.ageDays >= cfg.maturityDays;
            return Database.ComputeSellPrice(cfg, isAdult, record.friendship);
        }

        public bool SellAnimal(string animalUid, PlayerCurrency wallet, out string message, out int earnedGold)
        {
            earnedGold = 0;
            if (string.IsNullOrEmpty(animalUid) || wallet == null || State?.animals == null)
            {
                message = "Dữ liệu vật nuôi không hợp lệ.";
                return false;
            }

            int idx = State.animals.FindIndex(a => a != null && string.Equals(a.uid, animalUid, StringComparison.Ordinal));
            if (idx < 0)
            {
                message = "Không tìm thấy vật nuôi này trong trang trại.";
                return false;
            }

            var rec = State.animals[idx];
            int price = GetSellPrice(rec);
            if (price <= 0)
            {
                message = "Không thể định giá vật nuôi này.";
                return false;
            }

            State.animals.RemoveAt(idx);
            if (liveEntities.TryGetValue(rec.uid, out var entity))
            {
                liveEntities.Remove(rec.uid);
                if (entity != null) Destroy(entity.gameObject);
            }

            wallet.AddMoney(price);
            earnedGold = price;
            SkillManager.Instance?.RecordFarmEarnings(price);
            DungeonPlayer.Instance?.MarkDirty();
            OnAnimalsChanged?.Invoke();
            GameplaySFXManager.PlayCoinSell();

            message = $"Đã bán {rec.nickname} (+{price:N0} G).";
            return true;
        }

        public bool SpawnAnimalForTesting(AnimalSpeciesId species, out string message)
        {
            if (Database == null) Database = AnimalDatabase.LoadDefault();
            var cfg = Database != null ? Database.GetSpecies(species) : null;
            if (cfg == null)
            {
                message = "Loài vật nuôi không hợp lệ.";
                return false;
            }
            if (AnimalCount >= MaxCapacity)
            {
                State.maxCapacity = Mathf.Max(MaxCapacity, AnimalCount + 6);
            }

            int countOfSpecies = 1;
            for (int i = 0; i < State.animals.Count; i++)
                if (State.animals[i] != null && State.animals[i].SpeciesId == species)
                    countOfSpecies++;

            float spawnX = UnityEngine.Random.Range(DefaultPastureBounds.xMin + 1.0f, DefaultPastureBounds.xMax - 1.0f);
            float spawnY = UnityEngine.Random.Range(DefaultPastureBounds.yMin + 0.5f, DefaultPastureBounds.yMax - 0.5f);

            var rec = new FarmAnimalRecord
            {
                uid = $"test_animal_{Guid.NewGuid():N}".Substring(0, 20),
                species = (int)species,
                nickname = $"{cfg.displayName} #{countOfSpecies}",
                ageDays = cfg.maturityDays,
                friendship = 240,
                fedToday = true,
                pettedToday = false,
                daysSinceProduce = 0,
                hasReadyProduct = true,
                isSheared = false,
                posX = spawnX,
                posY = spawnY
            };

            State.starterSeeded = true;
            State.animals.Add(rec);
            if (IsInFarmScene())
                SpawnEntityForRecord(rec);

            DungeonPlayer.Instance?.MarkDirty();
            OnAnimalsChanged?.Invoke();
            message = $"Đã thêm {rec.nickname} (trưởng thành, sẵn sàng thu hoạch) vào bãi chăn thả!";
            return true;
        }

        public void ApplyTestPastureBoost(bool fillTrough, bool growAllAdults, bool readyProducts, bool maxFriendship)
        {
            if (Database == null) Database = AnimalDatabase.LoadDefault();
            if (State == null) State = new FarmAnimalsSaveData();
            State.starterSeeded = true;
            if (fillTrough)
                State.troughHayCount = FarmFeedTrough.MaxTroughHay;

            if (State.animals != null)
            {
                for (int i = 0; i < State.animals.Count; i++)
                {
                    var a = State.animals[i];
                    if (a == null) continue;
                    var cfg = Database != null ? Database.GetSpecies(a.SpeciesId) : null;
                    if (growAllAdults && cfg != null)
                        a.ageDays = Mathf.Max(a.ageDays, cfg.maturityDays);
                    if (readyProducts)
                    {
                        a.fedToday = true;
                        a.hasReadyProduct = true;
                        a.isSheared = false;
                    }
                    if (maxFriendship)
                        a.friendship = AnimalDatabase.MaxFriendship;
                }
            }
            if (IsInFarmScene())
                SyncSceneEntities();
            DungeonPlayer.Instance?.MarkDirty();
            OnAnimalsChanged?.Invoke();
        }

        // =====================================================================
        // FEEDING, PETTING & HARVESTING
        // =====================================================================

        public bool HasHayInInventory(DungeonPlayer player, out int slotIndex)
        {
            slotIndex = -1;
            if (player == null || player.Inventory == null) return false;
            if (Database == null) Database = AnimalDatabase.LoadDefault();
            if (Database == null || Database.hayItem == null) return false;

            var items = player.Inventory.GetItems();
            int sel = player.Hotbar != null ? player.Hotbar.GetSelectedIndex() : -1;
            if (sel >= 0 && sel < items.Count && items[sel] != null && items[sel].item == Database.hayItem && items[sel].quantity > 0)
            {
                slotIndex = sel;
                return true;
            }
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && items[i].item == Database.hayItem && items[i].quantity > 0)
                {
                    slotIndex = i;
                    return true;
                }
            }
            return false;
        }

        public bool DepositHayFromPlayer(DungeonPlayer player, out int deposited) =>
            DepositHayFromPlayer(player, out deposited, out _);

        public bool DepositHayFromPlayer(DungeonPlayer player, out int deposited, out int autoFedCount)
        {
            deposited = 0;
            autoFedCount = 0;
            if (!HasHayInInventory(player, out int slotIdx)) return false;

            var items = player.Inventory.GetItems();
            int space = Mathf.Max(0, FarmFeedTrough.MaxTroughHay - State.troughHayCount);
            if (space <= 0) return false;

            int toMove = Mathf.Min(space, items[slotIdx].quantity);
            if (toMove <= 0 || !player.Inventory.RemoveItemFromSlot(slotIdx, toMove))
                return false;

            State.troughHayCount += toMove;
            deposited = toMove;
            autoFedCount = FeedHungryAnimalsFromTrough(spawnEmote: true);
            PlayAudioAtPlayer(player, Database.feedSound, 2);
            player.MarkDirty();
            OnAnimalsChanged?.Invoke();
            return true;
        }

        private bool TryFeedRecordFromTrough(FarmAnimalRecord rec)
        {
            if (rec == null || rec.fedToday || State == null || State.troughHayCount <= 0) return false;
            State.troughHayCount--;
            rec.fedToday = true;
            return true;
        }

        public int FeedHungryAnimalsFromTrough(bool spawnEmote = false)
        {
            if (State?.animals == null || State.troughHayCount <= 0) return 0;
            int fed = 0;
            for (int i = 0; i < State.animals.Count && State.troughHayCount > 0; i++)
            {
                var rec = State.animals[i];
                if (rec == null || rec.fedToday) continue;
                State.troughHayCount--;
                rec.fedToday = true;
                fed++;
                if (liveEntities.TryGetValue(rec.uid, out var entity) && entity != null)
                {
                    entity.RefreshVisualState();
                    if (spawnEmote && Database != null && Database.heartEmoteSprite != null)
                        entity.SpawnEmotePop(Database.heartEmoteSprite);
                }
            }
            return fed;
        }

        public bool InteractWithAnimal(
            FarmAnimalRecord rec,
            DungeonPlayer player,
            out string feedback,
            out bool harvested,
            out ItemData harvestedItem)
        {
            feedback = "";
            harvested = false;
            harvestedItem = null;
            if (rec == null || player == null) return false;
            if (Database == null) Database = AnimalDatabase.LoadDefault();
            var cfg = Database != null ? Database.GetSpecies(rec.SpeciesId) : null;
            if (cfg == null) return false;

            bool isAdult = rec.ageDays >= cfg.maturityDays;

            // 1. Hand-feed with Hay if player is holding Hay and animal hasn't eaten today
            var selected = player.Hotbar != null ? player.Hotbar.GetSelectedItem() : null;
            if (!rec.fedToday && selected != null && Database.hayItem != null && selected.itemID == Database.hayItem.itemID)
            {
                int slotIdx = player.Hotbar.GetSelectedIndex();
                if (player.Inventory != null && player.Inventory.RemoveItemFromSlot(slotIdx, 1))
                {
                    rec.fedToday = true;
                    rec.friendship = Mathf.Min(AnimalDatabase.MaxFriendship, rec.friendship + 40);
                    PlayAudioAtPlayer(player, Database.feedSound, 2);
                    feedback = $"Đã cho {rec.nickname} ăn Cỏ khô! (+Thân mật)";
                    player.MarkDirty();
                    OnAnimalsChanged?.Invoke();
                    return true;
                }
            }

            // 2. Direct Harvest (Cow Milk / Goat Milk / Sheep Wool)
            if (isAdult && rec.hasReadyProduct && cfg.harvestMode == AnimalHarvestMode.DirectInteract)
            {
                ItemData product = RollProductForAnimal(cfg, rec.friendship);  // Sinh sản phẩm Trứng / Sữa / Len dựa trên điểm thân thiện
                if (product != null)
                {
                    bool added = player.Inventory != null && player.Inventory.AddItem(product, 1);
                    if (!added)
                    {
                        var drops = player.GetComponent<EquipmentWorldDrops>();
                        if (drops != null)
                            drops.Spawn(product, 1, new Vector3(rec.posX, rec.posY, 0f), player.transform.position);
                    }

                    rec.hasReadyProduct = false;
                    rec.daysSinceProduce = 0;
                    if (cfg.HasShearedVisual) rec.isSheared = true;
                    rec.friendship = Mathf.Min(AnimalDatabase.MaxFriendship, rec.friendship + 25);

                    var skills = SkillManager.EnsureInstance();
                    skills?.GrantActionExp(SkillActionSource.FarmHarvest);
                    skills?.RecordCropHarvested(1);

                    PlayAudioAtPlayer(player, Database.harvestSound, 1);
                    harvested = true;
                    harvestedItem = product;
                    feedback = $"Đã thu hoạch {product.itemName} từ {rec.nickname}!";
                    player.MarkDirty();
                    OnAnimalsChanged?.Invoke();
                    return true;
                }
            }

            // 3. Pet animal once per day
            if (!rec.pettedToday)
            {
                rec.pettedToday = true;
                rec.friendship = Mathf.Min(AnimalDatabase.MaxFriendship, rec.friendship + 35);
                SkillManager.EnsureInstance()?.GrantActionExp(SkillActionSource.FarmWater, 1f, $"pet_{rec.uid}");
                PlayAudioAtPlayer(player, Database.petSound, 0);
                int heartsNow = AnimalDatabase.FriendshipToHearts(rec.friendship);
                feedback = rec.fedToday
                    ? $"{rec.nickname} rất vui! (Tim: {heartsNow}/5)"
                    : $"{rec.nickname} rất vui nhưng đang đói — hãy cho ăn Cỏ khô để lớn lên và tạo nông sản! (Tim: {heartsNow}/5)";
                player.MarkDirty();
                OnAnimalsChanged?.Invoke();
                return true;
            }

            // 4. Fallback feed from any inventory Hay slot if animal is still hungry after petting
            if (!rec.fedToday && HasHayInInventory(player, out int invHaySlot))
            {
                if (player.Inventory != null && player.Inventory.RemoveItemFromSlot(invHaySlot, 1))
                {
                    rec.fedToday = true;
                    rec.friendship = Mathf.Min(AnimalDatabase.MaxFriendship, rec.friendship + 40);
                    PlayAudioAtPlayer(player, Database.feedSound, 2);
                    feedback = $"Đã cho {rec.nickname} ăn Cỏ khô! (+Thân mật)";
                    player.MarkDirty();
                    OnAnimalsChanged?.Invoke();
                    return true;
                }
            }

            feedback = rec.fedToday
                ? $"{rec.nickname} đã ăn no hôm nay (Tim: {AnimalDatabase.FriendshipToHearts(rec.friendship)}/5)."
                : $"{rec.nickname} đang đói — hãy đổ Cỏ khô vào Máng cỏ hoặc cầm Cỏ khô nhấn [E] để cho ăn!";
            return false;
        }

        public ItemData RollProductForAnimal(AnimalSpeciesConfig cfg, int friendship, float? deterministicRoll = null)  // Sinh sản phẩm Trứng / Sữa / Len dựa trên điểm thân thiện
        {
            if (cfg == null) return null;
            if (cfg.deluxeProduct != null && friendship >= 400) // >= 2 hearts unlocks deluxe/rare products!
            {
                float heartFactor = Mathf.Clamp01((friendship - 400f) / 600f);
                float deluxeChance = Mathf.Lerp(0.15f, cfg.maxDeluxeChance, heartFactor);
                float roll = deterministicRoll ?? UnityEngine.Random.value;
                if (roll < deluxeChance)
                    return cfg.deluxeProduct;
            }
            return cfg.baseProduct;
        }

        // =====================================================================
        // DAILY ADVANCEMENT (AUTO-FEED, GROWTH, GROUND DROPS, DIRECT READY)
        // =====================================================================

        private void HandleDayChanged()
        {
            if (clockEventsSuspended || State == null || !State.starterSeeded) return;
            int today = GetCurrentDaySerial();
            if (today > 0)
            {
                if (State.lastProcessedDaySerial <= 0)
                {
                    State.lastProcessedDaySerial = today - 1;
                }
                else if (today <= State.lastProcessedDaySerial)
                {
                    // Guard against same-day or earlier clock restores during save loading
                    return;
                }

                int elapsed = today - State.lastProcessedDaySerial;
                AdvanceDays(elapsed, today);
            }
            else
            {
                AdvanceDays(1, today);
            }
        }

        public void AdvanceDays(int daysElapsed, int newDaySerial = -1)
        {
            if (daysElapsed <= 0 || State?.animals == null) return;
            if (Database == null) Database = AnimalDatabase.LoadDefault();

            for (int d = 0; d < daysElapsed; d++)
            {
                for (int i = 0; i < State.animals.Count; i++)
                {
                    var rec = State.animals[i];
                    if (rec == null) continue;
                    var cfg = Database != null ? Database.GetSpecies(rec.SpeciesId) : null;
                    if (cfg == null) continue;

                    // Auto-feed from trough if animal hasn't eaten yet today (supports stocked trough & multi-day skips)
                    if (!rec.fedToday && State.troughHayCount > 0)
                    {
                        State.troughHayCount--;
                        rec.fedToday = true;
                    }

                    if (rec.fedToday)
                    {
                        bool wasAdult = rec.ageDays >= cfg.maturityDays;
                        rec.ageDays++;
                        rec.friendship = Mathf.Min(AnimalDatabase.MaxFriendship, rec.friendship + 15);
                        bool isAdult = rec.ageDays >= cfg.maturityDays;

                        if (isAdult)
                        {
                            if (!wasAdult)
                                rec.daysSinceProduce = Mathf.Max(1, cfg.produceIntervalDays);
                            else
                                rec.daysSinceProduce++;

                            if (rec.daysSinceProduce >= Mathf.Max(1, cfg.produceIntervalDays))
                            {
                                rec.isSheared = false; // Wool regrows on produce day!
                                if (cfg.harvestMode == AnimalHarvestMode.DirectInteract)
                                {
                                    rec.hasReadyProduct = true;
                                }
                                else
                                {
                                    rec.daysSinceProduce = 0;
                                    SpawnGroundDropProduct(rec, cfg);
                                }
                            }
                        }
                    }
                    else
                    {
                        // Unfed animals do not grow and do not produce farm products
                        rec.friendship = Mathf.Max(0, rec.friendship - 20);
                    }

                    // Reset daily flags for the new morning
                    rec.fedToday = false;
                    rec.pettedToday = false;
                }
            }

            // New morning breakfast: hungry animals automatically eat from any remaining Hay in the Feed Trough
            FeedHungryAnimalsFromTrough(spawnEmote: false);

            if (newDaySerial > 0) State.lastProcessedDaySerial = newDaySerial;
            else if (State.lastProcessedDaySerial > 0) State.lastProcessedDaySerial += daysElapsed;
            else State.lastProcessedDaySerial = GetCurrentDaySerial();

            foreach (var kv in liveEntities)
                if (kv.Value != null) kv.Value.RefreshVisualState();

            DungeonPlayer.Instance?.MarkDirty();
            OnAnimalsChanged?.Invoke();
        }

        private void SpawnGroundDropProduct(FarmAnimalRecord rec, AnimalSpeciesConfig cfg)
        {
            var product = RollProductForAnimal(cfg, rec.friendship);  // Sinh sản phẩm Trứng / Sữa / Len dựa trên điểm thân thiện
            if (product == null) return;

            Vector3 animalPos = new Vector3(
                Mathf.Clamp(rec.posX, DefaultPastureBounds.xMin, DefaultPastureBounds.xMax),
                Mathf.Clamp(rec.posY, DefaultPastureBounds.yMin, DefaultPastureBounds.yMax),
                0f);
            Vector2 offset = UnityEngine.Random.insideUnitCircle * 0.55f;
            Vector3 dropPos = new Vector3(
                Mathf.Clamp(animalPos.x + offset.x, DefaultPastureBounds.xMin, DefaultPastureBounds.xMax),
                Mathf.Clamp(animalPos.y + offset.y, DefaultPastureBounds.yMin, DefaultPastureBounds.yMax),
                0f);

            var dp = DungeonPlayer.Instance;
            if (dp != null && dp.Data != null)
            {
                if (IsInFarmScene())
                {
                    var drops = dp.GetComponent<EquipmentWorldDrops>();
                    if (drops != null)
                    {
                        drops.Spawn(product, 1, animalPos, dropPos);
                        return;
                    }
                }
                else
                {
                    // Player slept/advanced day while away from Vung1 -> queue persistent drop on Vung1 pasture!
                    dp.Data.equipmentDrops ??= new List<EquipmentDropRecord>();
                    dp.Data.equipmentDrops.Add(new EquipmentDropRecord
                    {
                        item = product.itemID,
                        amount = 1,
                        scene = FarmScenePath,
                        position = dropPos,
                        collected = false
                    });
                    dp.MarkDirty();
                    return;
                }
            }

            if (Application.isPlaying && IsInFarmScene())
                Collectable.SpawnDrop(product, 1, animalPos, dropPos);
        }

        // =====================================================================
        // LIVE ENTITY MANAGEMENT IN VUNG1
        // =====================================================================

        public void SyncSceneEntities()
        {
            if (!IsInFarmScene() || State?.animals == null) return;
            if (Database == null) Database = AnimalDatabase.LoadDefault();
            if (Database == null) return;

            EnsureRuntimeRoot();

            var validUids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < State.animals.Count; i++)
            {
                var rec = State.animals[i];
                if (rec == null || string.IsNullOrEmpty(rec.uid)) continue;
                validUids.Add(rec.uid);
                if (!liveEntities.ContainsKey(rec.uid) || liveEntities[rec.uid] == null)
                    SpawnEntityForRecord(rec);
                else
                    liveEntities[rec.uid].RefreshVisualState();
            }

            var stale = new List<string>();
            foreach (var kv in liveEntities)
                if (!validUids.Contains(kv.Key)) stale.Add(kv.Key);
            foreach (var id in stale)
            {
                if (liveEntities[id] != null) Destroy(liveEntities[id].gameObject);
                liveEntities.Remove(id);
            }
        }

        private void SpawnEntityForRecord(FarmAnimalRecord rec)
        {
            if (rec == null || Database == null) return;
            var cfg = Database.GetSpecies(rec.SpeciesId);
            if (cfg == null) return;

            EnsureRuntimeRoot();
            var go = new GameObject($"FarmAnimal_{rec.SpeciesId}_{rec.uid}");
            go.transform.SetParent(runtimeRoot, false);
            var entity = go.AddComponent<FarmAnimalEntity>();
            entity.Bind(this, Database, rec, cfg, DefaultPastureBounds);
            liveEntities[rec.uid] = entity;
        }

        private void EnsureRuntimeRoot()
        {
            if (runtimeRoot != null) return;
            var existing = GameObject.Find("FarmAnimalsRuntime");
            runtimeRoot = existing != null ? existing.transform : new GameObject("FarmAnimalsRuntime").transform;
        }

        private void ClearLiveEntities()
        {
            foreach (var kv in liveEntities)
            {
                if (kv.Value == null) continue;
                if (Application.isPlaying) Destroy(kv.Value.gameObject);
                else DestroyImmediate(kv.Value.gameObject);
            }
            liveEntities.Clear();
            runtimeRoot = null;
        }

        private void SyncPositionsFromEntities()
        {
            foreach (var kv in liveEntities)
            {
                if (kv.Value != null && kv.Value.Record != null)
                {
                    var p = kv.Value.transform.position;
                    kv.Value.Record.posX = p.x;
                    kv.Value.Record.posY = p.y;
                }
            }
        }

        public bool IsClosestInteractableAnimal(FarmAnimalEntity candidate, Vector3 playerPos)
        {
            if (candidate == null) return false;
            float bestDistSq = (candidate.transform.position - playerPos).sqrMagnitude;
            foreach (var kv in liveEntities)
            {
                var other = kv.Value;
                if (other == null || other == candidate) continue;
                float dSq = (other.transform.position - playerPos).sqrMagnitude;
                if (dSq < bestDistSq - 0.0001f) return false;
            }
            return true;
        }

        public FarmAnimalEntity GetLiveEntity(string uid) =>
            !string.IsNullOrEmpty(uid) && liveEntities.TryGetValue(uid, out var e) ? e : null;

        private static void PlayAudioAtPlayer(DungeonPlayer player, AudioClip clip, int fallbackKind = -1)
        {
            if (clip != null)
            {
                GameplaySFXManager.PlayClip(clip, 0.58f, 0.94f, 1.06f, "animal_sfx", 0.08f);
                return;
            }
            if (fallbackKind == 0) GameplaySFXManager.PlayAnimalPet();
            else if (fallbackKind == 1) GameplaySFXManager.PlayAnimalHarvest();
            else if (fallbackKind == 2) GameplaySFXManager.PlayAnimalFeed();
        }
    }
}

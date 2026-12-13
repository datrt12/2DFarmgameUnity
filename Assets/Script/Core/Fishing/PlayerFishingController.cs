// ============================================================================
// [CHỨC NĂNG]: Điều khiển Cần Câu & Dò Mặt Nước
// [MODULE]:    Assets/Script/Core/Fishing/
// [MÔ TẢ]:     Quản lý sạc lực quăng phao, kiểm tra mặt nước, chờ cá cắn và trao cá + EXP khi thắng.
// ============================================================================
using System;
using FarmDungeon;
using FarmGame.Audio;
using FarmGame.Skills;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FarmGame.Fishing
{
    public enum FishingState
    {
        Idle = 0,
        Charging = 1,
        Casting = 2,
        WaitingForBite = 3,
        Biting = 4,
        Minigame = 5,
        ReelingResult = 6
    }

    /// <summary>
    /// End-to-end Player Fishing Controller:
    /// - Activates when holding ToolType.FishingRod near any WaterSourceDetector
    /// - Hold LMB / Space / E to charge cast power -> release to cast bobber into water
    /// - Waits for fish bite (season / weather / hour / skill-aware) -> shows Stardew "HIT!" banner
    /// - Runs FishingMinigameUI -> awards Fish/Seafood, Fishing Skill EXP, Statistics, and optional Treasure Chest
    /// </summary>
    [DefaultExecutionOrder(190)]
    [DisallowMultipleComponent]
    public sealed class PlayerFishingController : MonoBehaviour
    {
        public static bool IsFishingActive { get; private set; }
        public static PlayerFishingController ActiveInstance { get; private set; }

        public FishingDatabase database;

        public FishingState State { get; private set; } = FishingState.Idle;
        public FishEntry CurrentCatch { get; private set; }
        public Vector3 CurrentWaterTarget { get; private set; }
        public float CastPowerNormalized { get; private set; }

        public event Action<FishEntry, int, bool> OnFishCaught;

        private DungeonPlayer player;
        private PlayerMovement movement;
        private FarmInteractionTarget targeting;
        private Animator animator;
        private FishingMinigameUI ui;
        private FishingBobberVisual bobber;
        private WaterSourceDetector[] waterSources = Array.Empty<WaterSourceDetector>();

        private float chargeElapsed;
        private Vector2 castDirection = Vector2.down;
        private float stateTimer;
        private float biteWaitRemaining;
        private bool currentCatchHasTreasure;
        private float resultCooldown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsFishingActive = false;
            ActiveInstance = null;
        }

        public bool IsRodSelected
        {
            get
            {
                var selected = player != null && player.Hotbar != null ? player.Hotbar.GetSelectedItem() : null;
                return selected != null && selected.toolType == ToolType.FishingRod;
            }
        }

        public FishingMinigameUI MinigameUI => ui;

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            player = GetComponent<DungeonPlayer>();
            movement = GetComponent<PlayerMovement>();
            targeting = GetComponent<FarmInteractionTarget>();
            animator = GetComponent<Animator>();
            if (database == null) database = FishingDatabase.LoadDefault();
            ui = GetComponent<FishingMinigameUI>();
            if (ui == null) ui = gameObject.AddComponent<FishingMinigameUI>();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            ActiveInstance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            BindWaterSources();
        }

        // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
        private void Start()
        {
            if (database == null) database = FishingDatabase.LoadDefault();
            ui.Initialize(database);
            BindWaterSources();
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            CancelFishing();
            if (ActiveInstance == this) ActiveInstance = null;
        }

        private void HandleSceneLoaded(Scene s, LoadSceneMode mode)
        {
            CancelFishing();
            BindWaterSources();
        }

        public void BindWaterSources()
        {
            waterSources = FindObjectsByType<WaterSourceDetector>(FindObjectsSortMode.None);
        }

        private FishingDatabase ResolveDatabase()
        {
            if (database == null) database = FishingDatabase.LoadDefault();
            return database;
        }

        public bool TryFindWaterPoint(Vector2 direction, float castPower01, out Vector3 waterPos)
        {
            waterPos = Vector3.zero;
            if (waterSources == null || waterSources.Length == 0)
                BindWaterSources();
            if (waterSources == null || waterSources.Length == 0)
                return false;

            var db = ResolveDatabase();
            float minDist = db != null ? db.minCastDistance : 1.4f;
            float maxDist = db != null ? db.maxCastDistance : 5.4f;
            float desiredDist = Mathf.Lerp(minDist, maxDist, Mathf.Clamp01(castPower01));

            Vector2 dir = direction.sqrMagnitude > 0.001f ? direction.normalized : (movement != null ? movement.Facing : Vector2.down);
            Vector3 origin = transform.position;

            // 1. Check right around desired cast distance along aim ray
            for (float offset = 0f; offset <= 2.2f; offset += 0.35f)
            {
                float d1 = Mathf.Clamp(desiredDist + offset, minDist * 0.7f, maxDist + 0.6f);
                Vector3 p1 = origin + (Vector3)(dir * d1);
                if (IsWaterAt(p1)) { waterPos = SnapToWaterCenter(p1); return true; }

                if (offset > 0f)
                {
                    float d2 = Mathf.Clamp(desiredDist - offset, minDist * 0.6f, maxDist);
                    Vector3 p2 = origin + (Vector3)(dir * d2);
                    if (IsWaterAt(p2)) { waterPos = SnapToWaterCenter(p2); return true; }
                }
            }

            // 2. Slight fan angles (±22°) so angled bank casting feels forgiving
            float[] angles = { 18f, -18f, 32f, -32f };
            for (int a = 0; a < angles.Length; a++)
            {
                Vector2 rotDir = Quaternion.Euler(0f, 0f, angles[a]) * dir;
                for (float d = minDist; d <= maxDist; d += 0.55f)
                {
                    Vector3 p = origin + (Vector3)(rotDir * d);
                    if (IsWaterAt(p)) { waterPos = SnapToWaterCenter(p); return true; }
                }
            }

            return false;
        }

        public bool IsWaterAt(Vector3 worldPos)
        {
            if (waterSources == null) return false;
            for (int i = 0; i < waterSources.Length; i++)
            {
                if (waterSources[i] != null && waterSources[i].Contains(worldPos))
                    return true;
            }
            return false;
        }

        private Vector3 SnapToWaterCenter(Vector3 worldPos)
        {
            if (waterSources == null) return worldPos;
            for (int i = 0; i < waterSources.Length; i++)
            {
                var src = waterSources[i];
                if (src != null && src.waterMap != null && src.Contains(worldPos))
                    return src.waterMap.GetCellCenterWorld(src.waterMap.WorldToCell(worldPos));
            }
            return worldPos;
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (player == null || !player.Ready) return;

            if (State != FishingState.Idle)
            {
                if (DungeonPlayer.ControlBlocked || !IsRodSelected)
                {
                    CancelFishing();
                    return;
                }

                // Right-click or Escape cancels cleanly during Waiting/Charging/Minigame
                bool escPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
                bool cancelPressed = (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) || escPressed;
                if (cancelPressed && State != FishingState.ReelingResult)
                {
                    if (escPressed)
                        FarmGame.MenuSystem.UIStateManager.ConsumeEscapeThisFrame();
                    CancelFishing();
                    return;
                }
            }

            switch (State)
            {
                case FishingState.Idle:
                    UpdateIdle();
                    break;
                case FishingState.Charging:
                    UpdateCharging();
                    break;
                case FishingState.Casting:
                    UpdateCasting();
                    break;
                case FishingState.WaitingForBite:
                    UpdateWaitingForBite();
                    break;
                case FishingState.Biting:
                    UpdateBiting();
                    break;
                case FishingState.Minigame:
                    // Handled by FishingMinigameUI
                    break;
                case FishingState.ReelingResult:
                    resultCooldown -= Time.deltaTime;
                    if (resultCooldown <= 0f)
                        ReturnToIdle();
                    break;
            }
        }

        private void UpdateIdle()
        {
            if (!IsRodSelected || DungeonPlayer.MovementBlocked) return;
            if (targeting != null && targeting.InputBlocked) return;

            bool lmbPressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool keyPressed = Keyboard.current != null && (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame);
            if (!lmbPressed && !keyPressed) return;

            // Compute cast direction from mouse click (if LMB) or facing direction (if E/Space)
            Vector2 dir = movement != null ? movement.Facing : Vector2.down;
            if (lmbPressed && Camera.main != null && Mouse.current != null)
            {
                var ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
                if (new Plane(Vector3.forward, Vector3.zero).Raycast(ray, out float dist))
                {
                    Vector2 delta = (Vector2)(ray.GetPoint(dist) - transform.position);
                    if (delta.sqrMagnitude > 0.05f) dir = delta.normalized;
                }
            }

            // Quick pre-check: is there water anywhere along this direction?
            if (!TryFindWaterPoint(dir, 0.5f, out _))
            {
                var db = ResolveDatabase();
                ui?.ShowResultPlaque(db != null ? db.bobberSprite : null,
                    "Không có mặt nước ở hướng này",
                    "Hãy đứng gần ao hoặc bờ sông rồi quăng cần xuống nước!", 2.2f);
                return;
            }

            BeginCharging(dir);
        }

        public bool BeginCharging(Vector2 direction)
        {
            if (State != FishingState.Idle) return false;
            var db = ResolveDatabase();
            if (db == null) return false;

            if (player != null && player.Stats != null && player.Stats.Energy < db.castStaminaCost)
            {
                ui?.ShowResultPlaque(db.bobberSprite, "Không đủ thể lực!", "Hãy nghỉ ngơi hoặc ăn thức ăn để hồi thể lực.", 2.2f);
                return false;
            }

            castDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.down;
            movement?.Face(castDirection);
            StopPlayerBody();

            chargeElapsed = 0f;
            CastPowerNormalized = 0.15f;
            SetState(FishingState.Charging);
            ui?.ShowChargeBar(CastPowerNormalized);
            return true;
        }

        private void UpdateCharging()
        {
            chargeElapsed += Time.deltaTime;
            // Ping-pong power meter (0.15 -> 1.0 -> 0.15)
            float cycle = Mathf.PingPong(chargeElapsed * 1.15f, 1f);
            CastPowerNormalized = Mathf.Lerp(0.15f, 1f, cycle);
            ui?.ShowChargeBar(CastPowerNormalized);

            bool stillHolding = (Mouse.current != null && Mouse.current.leftButton.isPressed) ||
                                (Keyboard.current != null && (Keyboard.current.eKey.isPressed || Keyboard.current.spaceKey.isPressed));
            if (!stillHolding)
            {
                ui?.HideChargeBar();
                ReleaseCast(castDirection, CastPowerNormalized);
            }
        }

        public bool ReleaseCast(Vector2 direction, float power01)
        {
            var db = ResolveDatabase();
            if (db == null) { ReturnToIdle(); return false; }

            ui?.HideChargeBar();
            CastPowerNormalized = Mathf.Clamp01(power01);
            if (!TryFindWaterPoint(direction, CastPowerNormalized, out Vector3 waterPos))
            {
                ui?.ShowResultPlaque(db.bobberSprite, "Cần câu rơi hụt bờ!", "Hãy quay mặt ra mặt nước trước khi thả cần.", 2.0f);
                ReturnToIdle();
                return false;
            }

            if (player != null && player.Stats != null && !player.Stats.ConsumeEnergy(db.castStaminaCost))
            {
                ReturnToIdle();
                return false;
            }

            CurrentWaterTarget = waterPos;
            castDirection = (waterPos - transform.position).normalized;
            movement?.Face(castDirection);
            StopPlayerBody();

            // Pick what will bite based on current season, hour, weather, and Fishing skill!
            SeasonType season = FarmGameTime.Instance != null ? FarmGameTime.Instance.Season : SeasonType.Spring;
            int hour = FarmGameTime.Instance != null ? FarmGameTime.Instance.HourOfDay : 10;
            var weather = FindFirstObjectByType<FarmWeather>();
            bool isRaining = weather != null && weather.IsRaining;

            var skills = SkillManager.EnsureInstance();
            float rareBonus = skills != null ? skills.GetFishingRareChanceBonus() : 0f;
            float speedMult = skills != null ? skills.GetFishingSpeedMultiplier() : 1f;

            CurrentCatch = db.PickCatch(season, hour, isRaining, rareBonus, CastPowerNormalized);
            float treasureChance = Mathf.Clamp01(db.baseTreasureChance + rareBonus * 0.35f);
            currentCatchHasTreasure = CurrentCatch != null && !CurrentCatch.skipMinigame && UnityEngine.Random.value <= treasureChance;

            float rawWait = UnityEngine.Random.Range(db.minBiteWaitSeconds, db.maxBiteWaitSeconds);
            biteWaitRemaining = Mathf.Max(0.6f, rawWait / Mathf.Max(0.5f, speedMult));
            if (string.Equals(SceneManager.GetActiveScene().name, "TutorialIntro", StringComparison.OrdinalIgnoreCase))
                biteWaitRemaining = Mathf.Min(biteWaitRemaining, 1.3f);

            DestroyBobber();
            Vector3 rodTip = new Vector3(castDirection.x * 0.45f, 0.75f + castDirection.y * 0.2f, 0f);
            bobber = FishingBobberVisual.Spawn(transform, rodTip, waterPos, db);

            PlaySound(db.castClip, 0.58f, 0);
            SetState(FishingState.Casting);
            return true;
        }

        private void UpdateCasting()
        {
            if (bobber == null || bobber.IsInWater)
            {
                var db = ResolveDatabase();
                PlaySound(db != null ? db.splashClip : null, 0.62f, 1);
                SetState(FishingState.WaitingForBite);
            }
        }

        private void UpdateWaitingForBite()
        {
            biteWaitRemaining -= Time.deltaTime;
            if (biteWaitRemaining <= 0f)
                TriggerBite();
        }

        /// <summary>Triggers the fish bite ("HIT!") immediately. Public for automated PlayMode testing.</summary>
        public void TriggerBite()
        {
            if (State != FishingState.WaitingForBite && State != FishingState.Casting) return;
            var db = ResolveDatabase();
            stateTimer = db != null ? db.biteReactionWindow : 1.45f;
            if (bobber != null) bobber.SetBiting(true);
            PlaySound(db != null ? db.biteClip : null, 0.72f, 2);
            SetState(FishingState.Biting);
        }

        private void UpdateBiting()
        {
            stateTimer -= Time.deltaTime;
            bool hooked = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
                          (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame));

            if (hooked)
            {
                HookFish();
                return;
            }

            if (stateTimer <= 0f)
            {
                var db = ResolveDatabase();
                PlaySound(db != null ? db.escapeClip : null, 0.58f, 4);
                ui?.ShowResultPlaque(db != null ? db.bobberSprite : null,
                    "Cá đã tuột mất!",
                    "Nhấn chuột trái / Space ngay khi thấy chữ HIT!", 2.2f);
                ReturnToIdle();
            }
        }

        /// <summary>Hooks the biting fish and opens the Stardew minigame (or instant-catches algae/seaweed).</summary>
        public void HookFish()
        {
            if (State != FishingState.Biting) return;
            var db = ResolveDatabase();
            if (CurrentCatch == null || db == null)
            {
                ReturnToIdle();
                return;
            }

            if (CurrentCatch.skipMinigame)
            {
                CompleteCatch(new FishingMinigameResult(true, false, false));
                return;
            }

            if (bobber != null) bobber.SetMinigameTension(true);
            var skills = SkillManager.EnsureInstance();
            int level = skills != null ? skills.GetLevel(SkillType.Fishing) : 0;
            float speedMult = skills != null ? skills.GetFishingSpeedMultiplier() : 1f;

            SetState(FishingState.Minigame);
            ui.StartMinigame(db, CurrentCatch, level, speedMult, currentCatchHasTreasure, HandleMinigameFinished);
        }

        private void HandleMinigameFinished(FishingMinigameResult result)
        {
            if (State != FishingState.Minigame) return;
            if (result.Caught)
                CompleteCatch(result);
            else
            {
                var db = ResolveDatabase();
                PlaySound(db != null ? db.escapeClip : null, 0.58f, 4);
                string keysHint =
                    $"{FarmGame.MenuSystem.KeybindingUtils.FormatKeyLabel(FarmGame.MenuSystem.SettingsManager.GetManiaKey(0))} " +
                    $"{FarmGame.MenuSystem.KeybindingUtils.FormatKeyLabel(FarmGame.MenuSystem.SettingsManager.GetManiaKey(1))} " +
                    $"{FarmGame.MenuSystem.KeybindingUtils.FormatKeyLabel(FarmGame.MenuSystem.SettingsManager.GetManiaKey(2))} " +
                    $"{FarmGame.MenuSystem.KeybindingUtils.FormatKeyLabel(FarmGame.MenuSystem.SettingsManager.GetManiaKey(3))}";
                ui?.ShowResultPlaque(db != null ? db.fishIcon : null,
                    "Cá đã thoát mất!",
                    $"Bấm phím [{keysHint}] đúng nhịp nốt rơi để kéo cá lên!", 2.4f);
                ReturnToIdle();
            }
        }

        private void CompleteCatch(FishingMinigameResult result)
        {
            var db = ResolveDatabase();
            var fish = CurrentCatch;
            Vector3 fromWater = bobber != null ? bobber.BobberWorldPosition : CurrentWaterTarget;
            DestroyBobber();

            if (fish == null || fish.item == null)
            {
                ReturnToIdle();
                return;
            }

            FishingBobberVisual.SpawnCaughtFishArc(fish.item.icon, fromWater, transform.position);
            PlaySound(db != null ? db.catchSuccessClip : null, 0.74f, 3);

            // Grant caught item (add to Inventory or drop safely if bag is full)
            bool addedToBag = player != null && player.Inventory != null && player.Inventory.AddItem(fish.item, 1);
            if (!addedToBag)
            {
                var drops = player != null ? player.GetComponent<EquipmentWorldDrops>() : null;
                if (drops != null)
                    drops.Spawn(fish.item, 1, transform.position + Vector3.up * 0.3f, transform.position + Vector3.down * 0.4f);
            }

            // Grant Fishing EXP & update Statistics
            var skills = SkillManager.EnsureInstance();
            var expSource = fish.IsRareOrLegendary ? SkillActionSource.FishCatchRare : SkillActionSource.FishCatchNormal;
            if (skills != null)
            {
                float expMult = result.Perfect ? 1.25f : 1f;
                skills.GrantActionExp(expSource, expMult);
                skills.RecordFishCaught();
            }

            // Bonus Treasure Chest reward
            int bonusGold = 0;
            if (result.TreasureCaptured && db != null && player != null && player.Currency != null)
            {
                bonusGold = UnityEngine.Random.Range(db.treasureGoldMin, db.treasureGoldMax + 1);
                player.Currency.AddMoney(bonusGold);
            }

            int sizeCm = fish.RollSizeCm();
            string perfectTag = result.Perfect ? "  [Hoàn hảo!]" : "";
            string title = $"Câu được: {fish.displayName}{perfectTag}";
            string detail = fish.skipMinigame
                ? $"{fish.GetRarityLabel()}  -  Đã cất vào túi đồ"
                : $"Kích thước: {sizeCm} cm  -  {fish.GetRarityLabel()}" +
                  (bonusGold > 0 ? $"  -  Rương +{bonusGold}g!" : "");

            ui?.ShowResultPlaque(fish.item.icon, title, detail, 3.6f);
            player?.MarkDirty();
            OnFishCaught?.Invoke(fish, sizeCm, result.TreasureCaptured);

            resultCooldown = 0.65f;
            SetState(FishingState.ReelingResult);
        }

        public void CancelFishing()
        {
            ui?.HideChargeBar();
            ui?.HideMinigame();
            DestroyBobber();
            CurrentCatch = null;
            currentCatchHasTreasure = false;
            SetState(FishingState.Idle);
        }

        private void ReturnToIdle()
        {
            ui?.HideChargeBar();
            ui?.HideMinigame();
            DestroyBobber();
            CurrentCatch = null;
            currentCatchHasTreasure = false;
            SetState(FishingState.Idle);
        }

        private void SetState(FishingState next)
        {
            State = next;
            IsFishingActive = next != FishingState.Idle;
        }

        private void StopPlayerBody()
        {
            var rb = GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            if (animator != null) animator.SetBool("isWalking", false);
        }

        private void DestroyBobber()
        {
            if (bobber != null)
            {
                Destroy(bobber.gameObject);
                bobber = null;
            }
        }

        private void PlaySound(AudioClip clip, float volume, int fallbackKind = -1)
        {
            if (clip != null)
            {
                GameplaySFXManager.PlayClip(clip, volume, 0.95f, 1.05f);
                return;
            }
            switch (fallbackKind)
            {
                case 0: GameplaySFXManager.PlayFishCast(); break;
                case 1: GameplaySFXManager.PlayFishSplash(); break;
                case 2: GameplaySFXManager.PlayFishBite(); break;
                case 3: GameplaySFXManager.PlayFishCatch(); break;
                case 4: GameplaySFXManager.PlayFishEscape(); break;
            }
        }
    }
}

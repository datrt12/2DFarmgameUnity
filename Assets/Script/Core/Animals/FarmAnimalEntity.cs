// ============================================================================
// [CHỨC NĂNG]: Thực thể & AI Di chuyển Vật nuôi
// [MODULE]:    Assets/Script/Core/Animals/
// [MÔ TẢ]:     Điều khiển AI đi dạo/nghỉ trên đồng cỏ, bong bóng thông báo và tương tác vuốt ve/thu hoạch.
// ============================================================================
using FarmDungeon;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarmGame.Animals
{
    /// <summary>
    /// Live wandering farm animal actor inside the fenced pasture in Vung1.unity.
    /// Drives 4-direction Stardew walk/eat/sleep animations, baby/adult/sheared sprite states,
    /// floating product-ready bubbles (Milk / Wool), emote pops, and [E] player interaction.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SortingGroup))]
    public sealed class FarmAnimalEntity : MonoBehaviour
    {
        public string AnimalUid { get; private set; }
        public FarmAnimalRecord Record { get; private set; }
        public AnimalSpeciesConfig Config { get; private set; }

        private FarmAnimalManager manager;
        private AnimalDatabase database;
        private Rect pastureBounds;

        private SpriteRenderer bodySr;
        private SpriteRenderer shadowSr;
        private GameObject readyBubbleRoot;
        private SpriteRenderer readyIconSr;
        private GameObject hungryBubbleRoot;
        private SpriteRenderer hungryIconSr;

        private enum MoveState { Idle, Walking, Eating, Sleeping }
        private MoveState moveState = MoveState.Idle;
        private float stateTimer;
        private Vector2 facing = Vector2.down;
        private Vector3 walkTarget;
        private float animTimer;
        private int animFrame;
        private float interactCooldown;

        public bool IsAdult => Record != null && Config != null && Record.ageDays >= Config.maturityDays;
        public bool IsShowingReadyBubble => readyBubbleRoot != null && readyBubbleRoot.activeSelf;
        public bool IsShowingHungryBubble => hungryBubbleRoot != null && hungryBubbleRoot.activeSelf;

        public void Bind(FarmAnimalManager mgr, AnimalDatabase db, FarmAnimalRecord record, AnimalSpeciesConfig cfg, Rect bounds)
        {
            manager = mgr;
            database = db;
            Record = record;
            Config = cfg;
            AnimalUid = record.uid;
            pastureBounds = bounds;

            BuildVisualHierarchy();
            transform.position = ClampToPasture(new Vector3(record.posX, record.posY, 0f));
            stateTimer = UnityEngine.Random.Range(0.6f, 2.5f);
            moveState = MoveState.Idle;
            RefreshVisualState();
        }

        private void BuildVisualHierarchy()
        {
            var sg = GetComponent<SortingGroup>();
            if (sg != null) sg.sortingLayerName = "NguoiChoi";
            if (GetComponent<WorldDepthSorting>() == null)
                gameObject.AddComponent<WorldDepthSorting>();

            // Shadow
            var shTr = transform.Find("Shadow");
            GameObject shGo = shTr != null ? shTr.gameObject : new GameObject("Shadow");
            shGo.transform.SetParent(transform, false);
            shGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            bool large = Config != null && Config.isLargeAnimal;
            shGo.transform.localScale = large ? new Vector3(1.05f, 0.50f, 1f) : new Vector3(0.54f, 0.30f, 1f);
            shadowSr = shGo.GetComponent<SpriteRenderer>();
            if (shadowSr == null) shadowSr = shGo.AddComponent<SpriteRenderer>();
            if (database != null && database.shadowSprite != null) shadowSr.sprite = database.shadowSprite;
            shadowSr.color = new Color(0.08f, 0.14f, 0.06f, 0.25f);
            shadowSr.sortingLayerName = "NguoiChoi";
            shadowSr.sortingOrder = -2;

            // Body SpriteRenderer (balanced Stardew proportions against the 16-PPU 1.69-unit tall Player)
            var bodyTr = transform.Find("Body");
            GameObject bodyGo = bodyTr != null ? bodyTr.gameObject : new GameObject("Body");
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localPosition = Vector3.zero;
            bodyGo.transform.localScale = large ? Vector3.one * 0.92f : Vector3.one * 0.82f;
            bodySr = bodyGo.GetComponent<SpriteRenderer>();
            if (bodySr == null) bodySr = bodyGo.AddComponent<SpriteRenderer>();
            bodySr.sortingLayerName = "NguoiChoi";
            bodySr.sortingOrder = 0;

            // Floating Product Ready Bubble (for Milk / Goat Milk / Wool)
            var bubTr = transform.Find("ReadyBubble");
            readyBubbleRoot = bubTr != null ? bubTr.gameObject : new GameObject("ReadyBubble");
            readyBubbleRoot.transform.SetParent(transform, false);
            readyBubbleRoot.transform.localPosition = new Vector3(0f, large ? 1.42f : 0.90f, 0f);
            var bgSr = readyBubbleRoot.GetComponent<SpriteRenderer>();
            if (bgSr == null) bgSr = readyBubbleRoot.AddComponent<SpriteRenderer>();
            bgSr.sprite = GetBubbleCircleSprite();
            bgSr.color = new Color(1f, 0.98f, 0.90f, 0.94f);
            bgSr.sortingLayerName = "NguoiChoi";
            bgSr.sortingOrder = 10;
            readyBubbleRoot.transform.localScale = Vector3.one * 0.68f;

            var iconTr = readyBubbleRoot.transform.Find("ProductIcon");
            GameObject iconGo = iconTr != null ? iconTr.gameObject : new GameObject("ProductIcon");
            iconGo.transform.SetParent(readyBubbleRoot.transform, false);
            iconGo.transform.localPosition = Vector3.zero;
            iconGo.transform.localScale = Vector3.one * 0.85f;
            readyIconSr = iconGo.GetComponent<SpriteRenderer>();
            if (readyIconSr == null) readyIconSr = iconGo.AddComponent<SpriteRenderer>();
            readyIconSr.sortingLayerName = "NguoiChoi";
            readyIconSr.sortingOrder = 11;

            readyBubbleRoot.SetActive(false);

            // Floating Hungry Bubble (Hay icon shown when animal hasn't been fed today)
            var hBubTr = transform.Find("HungryBubble");
            hungryBubbleRoot = hBubTr != null ? hBubTr.gameObject : new GameObject("HungryBubble");
            hungryBubbleRoot.transform.SetParent(transform, false);
            hungryBubbleRoot.transform.localPosition = new Vector3(0f, large ? 1.42f : 0.90f, 0f);
            var hBgSr = hungryBubbleRoot.GetComponent<SpriteRenderer>();
            if (hBgSr == null) hBgSr = hungryBubbleRoot.AddComponent<SpriteRenderer>();
            hBgSr.sprite = GetBubbleCircleSprite();
            hBgSr.color = new Color(1f, 0.87f, 0.76f, 0.92f);
            hBgSr.sortingLayerName = "NguoiChoi";
            hBgSr.sortingOrder = 10;
            hungryBubbleRoot.transform.localScale = Vector3.one * 0.62f;

            var hIconTr = hungryBubbleRoot.transform.Find("HungryIcon");
            GameObject hIconGo = hIconTr != null ? hIconTr.gameObject : new GameObject("HungryIcon");
            hIconGo.transform.SetParent(hungryBubbleRoot.transform, false);
            hIconGo.transform.localPosition = Vector3.zero;
            hIconGo.transform.localScale = Vector3.one * 0.82f;
            hungryIconSr = hIconGo.GetComponent<SpriteRenderer>();
            if (hungryIconSr == null) hungryIconSr = hIconGo.AddComponent<SpriteRenderer>();
            hungryIconSr.sortingLayerName = "NguoiChoi";
            hungryIconSr.sortingOrder = 11;
            if (database != null)
                hungryIconSr.sprite = database.hungryEmoteSprite != null
                    ? database.hungryEmoteSprite
                    : (database.hayItem != null ? database.hayItem.icon : null);

            hungryBubbleRoot.SetActive(false);
        }

        public void RefreshVisualState()
        {
            if (Record == null || Config == null) return;

            bool isAdult = IsAdult;
            bool large = Config.isLargeAnimal;
            bool hasDedicatedBabySprites = Config.babySprites != null && Config.babySprites.walkDown != null &&
                                           Config.babySprites.walkDown.Length > 0 && Config.babySprites.walkDown[0] != null;

            if (bodySr != null)
            {
                float baseScale = large ? 0.92f : 0.82f;
                // Species without a separate baby sheet (e.g. Duck) still visibly grow from baby to adult scale
                float ageScaleMult = (!isAdult && !hasDedicatedBabySprites) ? 0.68f : 1.0f;
                bodySr.transform.localScale = Vector3.one * (baseScale * ageScaleMult);
            }

            if (shadowSr != null)
            {
                Vector3 baseShadow = large ? new Vector3(1.05f, 0.50f, 1f) : new Vector3(0.54f, 0.30f, 1f);
                float shadowMult = isAdult ? 1.0f : 0.72f;
                shadowSr.transform.localScale = new Vector3(baseShadow.x * shadowMult, baseShadow.y * shadowMult, 1f);
            }

            bool showReady = Record.hasReadyProduct && Config.harvestMode == AnimalHarvestMode.DirectInteract && isAdult;
            if (readyBubbleRoot != null)
            {
                readyBubbleRoot.SetActive(showReady);
                if (showReady && readyIconSr != null && Config.baseProduct != null)
                    readyIconSr.sprite = Config.baseProduct.icon;
            }

            bool showHungry = !Record.fedToday && !showReady;
            if (hungryBubbleRoot != null)
            {
                if (showHungry && hungryIconSr != null && hungryIconSr.sprite == null && database != null)
                    hungryIconSr.sprite = database.hungryEmoteSprite != null
                        ? database.hungryEmoteSprite
                        : (database.hayItem != null ? database.hayItem.icon : null);
                hungryBubbleRoot.SetActive(showHungry && hungryIconSr != null && hungryIconSr.sprite != null);
            }

            ApplyCurrentAnimationFrame();
        }

        public void SpawnEmotePop(Sprite sprite)
        {
            if (sprite == null) return;
            var go = new GameObject("AnimalEmotePop");
            bool large = Config != null && Config.isLargeAnimal;
            go.transform.position = transform.position + new Vector3(0f, large ? 1.45f : 0.95f, 0f);
            go.transform.localScale = Vector3.one * 0.65f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = "NguoiChoi";
            sr.sortingOrder = 31900;
            go.AddComponent<AnimalEmoteFloatAnim>();
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (Record == null || Config == null) return;

            UpdateMovementAI();
            UpdateReadyBubbleBob();
            UpdatePlayerInteraction();
        }

        private void UpdateMovementAI()
        {
            bool isNight = FarmGameTime.Instance != null && FarmGameTime.Instance.IsNight;
            if (isNight)
            {
                moveState = MoveState.Sleeping;
                animTimer += Time.deltaTime;
                if (animTimer >= 0.75f)
                {
                    animTimer = 0f;
                    animFrame = (animFrame + 1) % 2;
                    ApplyCurrentAnimationFrame();
                }
                return;
            }

            if (moveState == MoveState.Sleeping)
            {
                moveState = MoveState.Idle;
                stateTimer = 1.0f;
            }

            stateTimer -= Time.deltaTime;

            if (moveState == MoveState.Walking)
            {
                Vector3 toTarget = walkTarget - transform.position;
                toTarget.z = 0f;
                float speed = Config.isLargeAnimal ? 0.92f : 1.18f;
                if (toTarget.sqrMagnitude <= 0.04f || stateTimer <= 0f)
                {
                    moveState = UnityEngine.Random.value < 0.42f ? MoveState.Eating : MoveState.Idle;
                    stateTimer = UnityEngine.Random.Range(1.8f, 3.8f);
                    animFrame = 0;
                    ApplyCurrentAnimationFrame();
                }
                else
                {
                    Vector2 dir = toTarget.normalized;
                    facing = dir;
                    Vector3 nextPos = ClampToPasture(transform.position + (Vector3)(dir * speed * Time.deltaTime));
                    transform.position = nextPos;
                    Record.posX = nextPos.x;
                    Record.posY = nextPos.y;

                    animTimer += Time.deltaTime;
                    if (animTimer >= 0.22f)
                    {
                        animTimer = 0f;
                        animFrame = (animFrame + 1) % 4;
                        ApplyCurrentAnimationFrame();
                    }
                }
            }
            else if (moveState == MoveState.Eating)
            {
                animTimer += Time.deltaTime;
                if (animTimer >= 0.45f)
                {
                    animTimer = 0f;
                    animFrame = (animFrame + 1) % 2;
                    ApplyCurrentAnimationFrame();
                }

                if (stateTimer <= 0f)
                {
                    moveState = MoveState.Idle;
                    stateTimer = UnityEngine.Random.Range(1.0f, 2.4f);
                    animFrame = 0;
                    ApplyCurrentAnimationFrame();
                }
            }
            else // Idle
            {
                if (stateTimer <= 0f)
                {
                    if (UnityEngine.Random.value < 0.72f)
                    {
                        float rx = UnityEngine.Random.Range(pastureBounds.xMin, pastureBounds.xMax);
                        float ry = UnityEngine.Random.Range(pastureBounds.yMin, pastureBounds.yMax);
                        walkTarget = new Vector3(rx, ry, 0f);
                        moveState = MoveState.Walking;
                        stateTimer = UnityEngine.Random.Range(2.5f, 5.5f);
                        animTimer = 0f;
                        animFrame = 0;
                    }
                    else
                    {
                        moveState = MoveState.Eating;
                        stateTimer = UnityEngine.Random.Range(1.6f, 3.2f);
                        animTimer = 0f;
                        animFrame = 0;
                        ApplyCurrentAnimationFrame();
                    }
                }
            }
        }

        private void ApplyCurrentAnimationFrame()
        {
            if (bodySr == null || Config == null || Record == null) return;
            var set = Config.GetActiveSpriteSet(IsAdult, Record.isSheared);
            if (set == null) return;

            Sprite sp;
            bool flipX = false;
            switch (moveState)
            {
                case MoveState.Walking:
                    sp = set.GetWalkFrame(facing, animFrame, out flipX);
                    break;
                case MoveState.Sleeping:
                    sp = set.GetSleepFrame(animFrame);
                    break;
                case MoveState.Eating:
                    sp = set.GetEatFrame(animFrame);
                    break;
                default:
                    sp = set.GetWalkFrame(facing, 0, out flipX);
                    break;
            }

            if (sp != null) bodySr.sprite = sp;
            bodySr.flipX = flipX;
        }

        private void UpdateReadyBubbleBob()
        {
            bool large = Config != null && Config.isLargeAnimal;
            float baseY = large ? 1.55f : 1.05f;
            float bob = Mathf.Sin(Time.time * 4.5f) * 0.08f;
            if (readyBubbleRoot != null && readyBubbleRoot.activeSelf)
                readyBubbleRoot.transform.localPosition = new Vector3(0f, baseY + bob, 0f);
            if (hungryBubbleRoot != null && hungryBubbleRoot.activeSelf)
                hungryBubbleRoot.transform.localPosition = new Vector3(0f, baseY + bob, 0f);
        }

        private void UpdatePlayerInteraction()
        {
            var dp = DungeonPlayer.Instance;
            if (dp == null || !dp.Ready || manager == null) return;

            bool blocked = DungeonPlayer.ControlBlocked || FarmGame.NPCShop.NPCShopState.AnyOpen ||
                           TradingUI.AnyOpen || CalendarUI.IsOpen || FarmGame.Fishing.PlayerFishingController.IsFishingActive;
            if (blocked)
            {
                dp.HUD?.ClearHint(this);
                return;
            }

            float dist = Vector2.Distance(dp.transform.position, transform.position);
            if (dist > 1.75f || !manager.IsClosestInteractableAnimal(this, dp.transform.position))
            {
                dp.HUD?.ClearHint(this);
                return;
            }

            string actionHint = BuildHintText(dp);
            dp.HUD?.Hint(actionHint, this);

            if (Time.unscaledTime >= interactCooldown &&
                Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame &&
                !DungeonInteraction.Consumed)
            {
                DungeonInteraction.Consume();
                interactCooldown = Time.unscaledTime + 0.30f;

                if (manager.InteractWithAnimal(Record, dp, out string msg, out bool harvested, out ItemData item))
                {
                    RefreshVisualState();
                    if (harvested && item != null && item.icon != null)
                        SpawnEmotePop(item.icon);
                    else if (database != null && database.heartEmoteSprite != null)
                        SpawnEmotePop(database.heartEmoteSprite);

                    if (!string.IsNullOrEmpty(msg))
                        dp.HUD?.Hint(msg, this);
                }
            }
        }

        private string BuildHintText(DungeonPlayer dp)
        {
            int hearts = AnimalDatabase.FriendshipToHearts(Record.friendship);
            string ageLabel = IsAdult ? "Trưởng thành" : $"Con non ({Record.ageDays}/{Config.maturityDays} ngày)";
            string feedStatus = Record.fedToday ? "Đã ăn" : "Đói";
            var selected = dp.Hotbar != null ? dp.Hotbar.GetSelectedItem() : null;
            bool holdingHay = selected != null && database != null && database.hayItem != null && selected.itemID == database.hayItem.itemID;

            string verb;
            if (holdingHay && !Record.fedToday)
                verb = "[E] Cho ăn Cỏ khô";
            else if (Record.hasReadyProduct && IsAdult && Config.harvestMode == AnimalHarvestMode.DirectInteract)
                verb = $"[E] {Config.harvestActionVerb}";
            else if (!Record.pettedToday)
                verb = Record.fedToday ? "[E] Vuốt ve" : "[E] Vuốt ve (cần Cỏ khô)";
            else if (!Record.fedToday && manager != null && manager.HasHayInInventory(dp, out _))
                verb = "[E] Cho ăn Cỏ khô";
            else
                verb = Record.fedToday ? "Đã ăn no" : "Cầm Cỏ khô [E] cho ăn hoặc đổ vào Máng cỏ";

            return $"{Record.nickname} ({Config.displayName} - {ageLabel} - {feedStatus} - Tim: {hearts}/5) - {verb}";
        }

        private Vector3 ClampToPasture(Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, pastureBounds.xMin, pastureBounds.xMax);
            pos.y = Mathf.Clamp(pos.y, pastureBounds.yMin, pastureBounds.yMax);
            pos.z = 0f;
            return pos;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            if (DungeonPlayer.Instance != null)
                DungeonPlayer.Instance.HUD?.ClearHint(this);
        }

        private static Sprite cachedBubbleSprite;

        private static Sprite GetBubbleCircleSprite()
        {
            if (cachedBubbleSprite != null) return cachedBubbleSprite;
            const int s = 24;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    if (d <= 9.5f) tex.SetPixel(x, y, Color.white);
                    else if (d <= 11.0f) tex.SetPixel(x, y, new Color(0.32f, 0.20f, 0.10f, 1f));
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            cachedBubbleSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 16f);
            return cachedBubbleSprite;
        }
    }

    internal sealed class AnimalEmoteFloatAnim : MonoBehaviour
    {
        private SpriteRenderer sr;
        private float elapsed;

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake() => sr = GetComponent<SpriteRenderer>();

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            elapsed += Time.deltaTime;
            transform.position += Vector3.up * (Time.deltaTime * 0.75f);
            if (sr != null)
            {
                var c = sr.color;
                c.a = Mathf.Clamp01(1f - elapsed / 1.05f);
                sr.color = c;
            }
            if (elapsed >= 1.05f) Destroy(gameObject);
        }
    }
}

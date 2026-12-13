// ============================================================================
// [CHỨC NĂNG]: Quái vật Luyện tập trong Màn Hướng dẫn
// [MODULE]:    Assets/Script/Core/Tutorial/
// [MÔ TẢ]:     Slime hướng dẫn có thanh máu, AI giới hạn trong khu vực chiến đấu và không gây tử vong.
// ============================================================================
using System;
using FarmDungeon;
using UnityEngine;

namespace FarmGame.Tutorial
{
    [RequireComponent(typeof(SpriteRenderer), typeof(CircleCollider2D), typeof(Rigidbody2D))]
    public sealed class TutorialCombatEnemy : MonoBehaviour, IDungeonDamageable
    {
        [Header("Tutorial Combat Settings")]
        public int maxHealth = 24;
        public int attackDamage = 20;
        public float moveSpeed = 1.65f;
        public float arenaRadius = 4.2f;
        public float attackCooldown = 2.0f;

        public int Health { get; private set; }
        public bool IsDefeated { get; private set; }
        public bool CombatActive { get; private set; }

        public event Action<TutorialCombatEnemy> OnDefeated;
        public event Action<TutorialCombatEnemy, int> OnPlayerHit;

        private SpriteRenderer render;
        private CircleCollider2D hurtbox;
        private Rigidbody2D body;
        private EnemyDefinition slimeDef;

        private Vector3 arenaCenter;
        private Vector2 facing = Vector2.down;
        private Vector2 velocity;
        private float animClock;
        private float flashUntil;
        private float hitStunUntil;
        private float nextAttackAt;
        private float windupUntil;
        private bool windingUp;
        private bool dying;
        private float deathUntil;
        private int lastAttackId = -1;

        private SpriteRenderer hpBgRenderer;
        private SpriteRenderer hpFillRenderer;
        private Texture2D barTex;
        private Sprite barSprite;
        private readonly Color baseColor = new(0.62f, 0.96f, 0.62f, 1f);

        private void Awake()
        {
            render = GetComponent<SpriteRenderer>();
            hurtbox = GetComponent<CircleCollider2D>();
            body = GetComponent<Rigidbody2D>();

            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            hurtbox.isTrigger = true;
            hurtbox.radius = 0.44f;

            render.sortingLayerName = "NguoiChoi";
            render.color = baseColor;
            arenaCenter = transform.position;
            Health = maxHealth;
            BuildHealthBar();
        }

        private void Start()
        {
            var content = DungeonPlayer.Instance != null ? DungeonPlayer.Instance.content : Resources.Load<DungeonContent>("DungeonContent");
            if (content != null && content.enemies != null && content.enemies.Length > 0)
            {
                slimeDef = content.enemies[0];
                if (slimeDef != null && slimeDef.frames != null && slimeDef.frames.Length > 0)
                    render.sprite = slimeDef.frames[0];
            }
            if (arenaCenter == Vector3.zero) arenaCenter = transform.position;
            UpdateHealthBar();
        }

        public void SetArenaCenter(Vector3 center)
        {
            arenaCenter = center;
            transform.position = center;
            if (body != null) body.position = center;
        }

        public void ActivateCombat()
        {
            if (IsDefeated || dying) return;
            CombatActive = true;
            nextAttackAt = Time.time + 0.9f;
        }

        public void ResetForTutorial()
        {
            IsDefeated = false;
            dying = false;
            CombatActive = false;
            Health = maxHealth;
            lastAttackId = -1;
            windingUp = false;
            velocity = Vector2.zero;
            transform.position = arenaCenter;
            transform.localScale = Vector3.one;
            if (body != null) body.position = arenaCenter;
            if (hurtbox != null) hurtbox.enabled = true;
            if (render != null)
            {
                render.enabled = true;
                render.color = baseColor;
            }
            gameObject.SetActive(true);
            UpdateHealthBar();
        }

        private void BuildHealthBar()
        {
            barTex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                    barTex.SetPixel(x, y, Color.white);
            barTex.Apply();
            barSprite = Sprite.Create(barTex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);

            var bgGo = new GameObject("HPBarBG");
            bgGo.transform.SetParent(transform, false);
            bgGo.transform.localPosition = new Vector3(0f, 0.78f, 0f);
            bgGo.transform.localScale = new Vector3(0.92f, 0.14f, 1f);
            hpBgRenderer = bgGo.AddComponent<SpriteRenderer>();
            hpBgRenderer.sprite = barSprite;
            hpBgRenderer.color = new Color(0.12f, 0.08f, 0.06f, 0.85f);
            hpBgRenderer.sortingLayerName = "NguoiChoi";
            hpBgRenderer.sortingOrder = 29900;

            var fillGo = new GameObject("HPBarFill");
            fillGo.transform.SetParent(bgGo.transform, false);
            fillGo.transform.localPosition = new Vector3(0f, 0f, 0f);
            fillGo.transform.localScale = new Vector3(0.92f, 0.68f, 1f);
            hpFillRenderer = fillGo.AddComponent<SpriteRenderer>();
            hpFillRenderer.sprite = barSprite;
            hpFillRenderer.color = new Color(0.86f, 0.24f, 0.20f, 1f);
            hpFillRenderer.sortingLayerName = "NguoiChoi";
            hpFillRenderer.sortingOrder = 29901;
        }

        private void UpdateHealthBar()
        {
            if (hpFillRenderer == null) return;
            float ratio = maxHealth > 0 ? Mathf.Clamp01((float)Health / maxHealth) : 0f;
            hpFillRenderer.transform.localScale = new Vector3(0.92f * ratio, 0.68f, 1f);
            hpFillRenderer.transform.localPosition = new Vector3(-(1f - ratio) * 0.46f, 0f, 0f);
            if (hpBgRenderer != null) hpBgRenderer.enabled = !dying && !IsDefeated;
            hpFillRenderer.enabled = !dying && !IsDefeated && ratio > 0f;
        }

        private void Update()
        {
            animClock += Time.deltaTime;
            if (dying)
            {
                float t = Mathf.Clamp01(1f - (deathUntil - Time.time) / 0.42f);
                render.color = new Color(baseColor.r, baseColor.g, baseColor.b, 1f - t);
                transform.localScale = Vector3.one * (1f - t * 0.45f);
                if (Time.time >= deathUntil)
                {
                    gameObject.SetActive(false);
                }
                return;
            }

            render.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100);
            Animate();

            if (DungeonPlayer.ControlBlocked || DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready)
            {
                velocity = Vector2.zero;
                return;
            }

            if (Time.time < hitStunUntil)
            {
                render.color = ((int)(Time.time * 28f) % 2 == 0) ? Color.white : new Color(1f, 0.45f, 0.4f);
                return;
            }

            var player = DungeonPlayer.Instance;
            float distToPlayer = Vector2.Distance(transform.position, player.transform.position);
            float distFromHome = Vector2.Distance(transform.position, arenaCenter);

            if (!CombatActive)
            {
                if (distToPlayer <= 3.6f) CombatActive = true;
                else
                {
                    float idleBob = Mathf.Sin(animClock * 1.5f) * 0.35f;
                    Vector3 targetPos = arenaCenter + new Vector3(idleBob, 0f, 0f);
                    Vector2 delta = targetPos - transform.position;
                    velocity = delta.magnitude > 0.08f ? delta.normalized * (moveSpeed * 0.4f) : Vector2.zero;
                    render.color = Time.time < flashUntil ? Color.white : baseColor;
                    return;
                }
            }

            if (windingUp)
            {
                velocity = Vector2.zero;
                render.color = Color.Lerp(baseColor, new Color(1f, 0.32f, 0.18f), 0.65f);
                if (Time.time >= windupUntil)
                {
                    windingUp = false;
                    render.color = baseColor;
                    nextAttackAt = Time.time + attackCooldown;
                    if (distToPlayer <= 1.55f)
                        DeliverSafeTutorialAttack(player);
                }
                return;
            }

            render.color = Time.time < flashUntil ? Color.white : baseColor;

            if (distToPlayer <= 1.2f && Time.time >= nextAttackAt)
            {
                windingUp = true;
                windupUntil = Time.time + 0.45f;
                velocity = Vector2.zero;
                return;
            }

            if (distToPlayer <= 5.2f && distFromHome <= arenaRadius)
            {
                Vector2 dir = (Vector2)(player.transform.position - transform.position);
                if (dir.magnitude > 0.85f)
                {
                    velocity = dir.normalized * moveSpeed;
                    facing = velocity.normalized;
                }
                else
                {
                    velocity = Vector2.zero;
                }
            }
            else
            {
                Vector2 back = (Vector2)(arenaCenter - transform.position);
                velocity = back.magnitude > 0.2f ? back.normalized * moveSpeed : Vector2.zero;
                if (velocity.sqrMagnitude > 0.01f) facing = velocity.normalized;
            }
        }

        private void FixedUpdate()
        {
            if (dying || DungeonPlayer.ControlBlocked) return;
            Vector2 next = body.position + velocity * Time.fixedDeltaTime;
            if (Vector2.Distance(next, arenaCenter) <= arenaRadius)
                body.MovePosition(next);
            else if (Vector2.Distance(next, arenaCenter) < Vector2.Distance(body.position, arenaCenter))
                body.MovePosition(next);

            if (Time.time < hitStunUntil)
                velocity = Vector2.Lerp(velocity, Vector2.zero, 0.18f);
        }

        private void DeliverSafeTutorialAttack(DungeonPlayer player)
        {
            if (player?.Stats == null) return;
            int safeDamage = Mathf.Min(attackDamage, Mathf.Max(0, player.Stats.Health - 20));
            if (safeDamage <= 0) safeDamage = 0;
            if (safeDamage > 0 && player.Stats.TakeDamage(safeDamage))
            {
                Vector2 kb = ((Vector2)player.transform.position - (Vector2)transform.position).normalized * 2.5f;
                player.GetComponent<PlayerMovement>()?.ApplyKnockback(kb);
                CombatEffects.Show(player.transform.position, safeDamage, false);
                OnPlayerHit?.Invoke(this, safeDamage);
            }
        }

        private void Animate()
        {
            if (slimeDef == null || slimeDef.frames == null || slimeDef.frames.Length == 0) return;
            int row = Mathf.Abs(facing.x) > Mathf.Abs(facing.y) ? (facing.x > 0 ? 1 : 3) : (facing.y > 0 ? 2 : 0);
            int count = Mathf.Max(1, slimeDef.framesPerDirection);
            float rate = velocity.sqrMagnitude > 0.01f ? 8f : 4f;
            int frame = (int)(animClock * rate) % count + row * count;
            var spr = slimeDef.frames[frame % slimeDef.frames.Length];
            if (spr != null) render.sprite = spr;
        }

        public bool ReceiveHit(DamageHit hit)
        {
            if (dying || IsDefeated || Health <= 0 || hit.amount <= 0 || lastAttackId == hit.attackID)
                return false;

            lastAttackId = hit.attackID;
            CombatActive = true;
            windingUp = false;
            Health = Mathf.Max(0, Health - hit.amount);
            flashUntil = Time.time + 0.12f;
            hitStunUntil = Time.time + 0.22f;
            velocity = hit.knockback;
            UpdateHealthBar();

            if (Health <= 0)
            {
                IsDefeated = true;
                dying = true;
                deathUntil = Time.time + 0.42f;
                if (hurtbox != null) hurtbox.enabled = false;
                velocity = Vector2.zero;
                UpdateHealthBar();
                OnDefeated?.Invoke(this);
            }
            return true;
        }

        private void OnDestroy()
        {
            if (barSprite != null) Destroy(barSprite);
            if (barTex != null) Destroy(barTex);
        }
    }
}

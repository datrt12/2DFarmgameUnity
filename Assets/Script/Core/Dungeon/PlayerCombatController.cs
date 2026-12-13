// ============================================================================
// [CHỨC NĂNG]: Điều khiển Chiến đấu Kiếm & Sát thương
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Xử lý chém theo hướng chuột/nhìn, tính chí mạng và hiệu ứng đánh trúng quái.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace FarmDungeon
{
    public readonly struct DamageHit
    {
        public readonly int amount, attackID;
        public readonly bool critical;
        public readonly Vector2 knockback;
        public readonly Vector3 source;
        public DamageHit(int amount, bool critical, Vector2 knockback, Vector3 source, int attackID)
        {
            this.amount = amount;
            this.critical = critical;
            this.knockback = knockback;
            this.source = source;
            this.attackID = attackID;
        }
    }

    public interface IDungeonDamageable { bool ReceiveHit(DamageHit hit); }

    public sealed class SwingHitRegistry
    {
        readonly HashSet<int> hit = new();
        public void Begin() => hit.Clear();
        public bool TryHit(int id) => hit.Add(id);
    }

    /// <summary>
    /// Dedicated combat controller for Weapons (Swords, Daggers).
    /// Drives the 4-direction Attack Animator state, synchronizes hitbox frames via Animation Events
    /// and window checks, enforces strict cooldowns, and ONLY damages Enemies (never rocks/crops/trees).
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class PlayerCombatController : MonoBehaviour
    {
        public bool IsAttacking { get; private set; }
        public float Progress => IsAttacking && weapon != null ? Mathf.Clamp01((Time.time - started) / weapon.EffectiveDuration) : 0f;
        public int AttackID { get; private set; }
        public WeaponData Equipped => owner != null && owner.Hotbar != null ? owner.Hotbar.GetSelectedItem() as WeaponData : null;
        public Vector2 AttackDirection { get; private set; }

        DungeonPlayer owner;
        PlayerMovement movement;
        PlayerFarmActions farming;
        PlayerHeldItem held;
        Animator animator;
        Transform pivot;
        SpriteRenderer blade;
        LineRenderer arc;
        Material arcMaterial;
        AudioSource audioSource;

        readonly Collider2D[] hits = new Collider2D[64];
        readonly SwingHitRegistry registry = new();
        WeaponData weapon;
        float started, nextAttack;
        int damage, combo;
        bool critical, buffered;
        float oldAnimatorSpeed = 1f;

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        void Awake()
        {
            owner = GetComponent<DungeonPlayer>();
            movement = GetComponent<PlayerMovement>();
            farming = GetComponent<PlayerFarmActions>();
            held = GetComponent<PlayerHeldItem>();
            animator = GetComponent<Animator>();

            pivot = new GameObject("Sword swing pivot").transform;
            pivot.SetParent(transform, false);
            blade = new GameObject("Equipped sword").AddComponent<SpriteRenderer>();
            blade.transform.SetParent(pivot, false);
            blade.transform.localPosition = Vector3.zero;
            blade.transform.localScale = Vector3.one;
            blade.transform.localRotation = Quaternion.identity;
            blade.sortingLayerName = "NguoiChoi";
            blade.enabled = false;

            arc = new GameObject("Pixel slash arc").AddComponent<LineRenderer>();
            arc.transform.SetParent(transform, false);
            arc.useWorldSpace = false;
            arc.positionCount = 14;
            arc.startWidth = .065f;
            arc.endWidth = .018f;
            arc.numCapVertices = 0;
            arc.numCornerVertices = 0;
            arcMaterial = new Material(Shader.Find("Sprites/Default"));
            arc.sharedMaterial = arcMaterial;
            arc.sortingLayerName = "NguoiChoi";
            arc.sortingOrder = 20;
            arc.enabled = false;

            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0;
            audioSource.volume = .26f;
            audioSource.outputAudioMixerGroup = FarmGame.MenuSystem.SettingsManager.EnsureInstance()?.FindMixerGroup("SFX");
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        void Update()
        {
            if (owner == null) owner = GetComponent<DungeonPlayer>();
            if (IsAttacking)
            {
                if (DungeonPlayer.ControlBlocked) { CancelAttack(); return; }
                float t = Progress;
                if (weapon.equipment?.kind == EquipmentKind.Dagger && combo < 3 && t > .35f &&
                    ((Mouse.current?.leftButton.wasPressedThisFrame ?? false) || (Keyboard.current?.spaceKey.wasPressedThisFrame ?? false)))
                    QueueCombo();

                if (t >= 1f)
                {
                    bool chain = buffered;
                    var chainDirection = AttackDirection;
                    CancelAttack();
                    if (chain)
                    {
                        nextAttack = Time.time;
                        TryAttack(chainDirection);
                    }
                    return;
                }

                if (t >= .26f && t <= .64f) ApplyHits();
                return;
            }

            bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool key = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
            if (!click && !key) return;
            if (click && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            Vector2 direction = movement != null ? movement.Facing : Vector2.down;
            if (click && Camera.main != null)
            {
                var screen = Mouse.current.position.ReadValue();
                var p = Camera.main.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -Camera.main.transform.position.z));
                direction = p - transform.position;
            }
            TryAttack(direction);
        }

        public bool TryAttack(Vector2 direction, float? testRoll = null)
        {
            var selected = Equipped;
            if (owner?.Tools?.Busy == true || selected == null || owner == null || !owner.Ready ||
                IsAttacking || Time.time < nextAttack || DungeonPlayer.ControlBlocked ||
                (farming != null && farming.IsBusy) || Time.timeScale <= 0)
                return false;

            // Ensure only weapons (Sword / Dagger) can attack
            if (selected.toolType != ToolType.Sword && selected.toolType != ToolType.Dagger &&
                selected.equipment != null && selected.equipment.kind != EquipmentKind.Sword && selected.equipment.kind != EquipmentKind.Dagger)
                return false;

            if (selected.equipment != null && !owner.Stats.ConsumeEnergy(selected.equipment.stamina))
                return false;

            combo = Time.time > nextAttack + .4f ? 1 : combo + 1;
            buffered = false;
            weapon = selected;
            IsAttacking = true;
            started = Time.time;
            float cooldownGap = weapon.equipment?.kind == EquipmentKind.Dagger ? 0.05f : 0.09f;
            nextAttack = started + weapon.EffectiveDuration + cooldownGap;
            AttackID++;

            registry.Begin();
            movement?.Face(direction);
            AttackDirection = movement != null ? movement.Facing : (direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.down);

            damage = weapon.RollDamage(testRoll ?? Random.value, out critical);
            if (FarmGame.Skills.SkillManager.Instance != null)
                damage = Mathf.Max(1, Mathf.RoundToInt(damage * FarmGame.Skills.SkillManager.Instance.GetCombatDamageMultiplier()));

            if (animator != null)
            {
                animator.SetBool("isWalking", false);
                animator.SetFloat("InputX", 0f);
                animator.SetFloat("InputY", 0f);
                oldAnimatorSpeed = animator.speed;
                animator.speed = Mathf.Clamp(0.45f / Mathf.Max(0.15f, weapon.EffectiveDuration), 0.7f, 2.2f);
                animator.ResetTrigger("Attack");
                if (HasTriggerParameter("Attack"))
                    animator.SetTrigger("Attack");
            }

            held?.SetCombatActive(true);
            blade.sprite = weapon.icon;
            blade.enabled = blade.sprite != null;
            blade.sortingOrder = AttackDirection.y > 0 ? -2 : 8;

            if (owner.content != null && owner.content.swing != null)
                audioSource.PlayOneShot(owner.content.swing);

            var rb = GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return true;
        }

        /// <summary>Animation Event hook on Attack_Down/Up/Left/Right clips for exact frame sync.</summary>
        public void ApplyWeaponHit()
        {
            if (IsAttacking) ApplyHits();
        }

        // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
        void LateUpdate()
        {
            if (!IsAttacking || weapon == null) return;
            float t = Progress;
            bool isDagger = weapon.toolType == ToolType.Dagger || weapon.equipment?.kind == EquipmentKind.Dagger;
            float baseAngle = Mathf.Atan2(AttackDirection.y, AttackDirection.x) * Mathf.Rad2Deg;

            // Torso-height anchor matched to the 16-PPU Stardew Farmer (feet at y=0, torso center y=0.84)
            Vector3 shoulderOrigin = AttackDirection.y > 0.5f
                ? new Vector3(0f, 1.12f, 0f)
                : AttackDirection.y < -0.5f
                    ? new Vector3(0f, 0.66f, 0f)
                    : new Vector3(AttackDirection.x * 0.24f, 0.82f, 0f);

            // Smooth sweeping swing arc synced to the 5-frame WeaponSlash arm animation
            float swingSign = (AttackDirection.x < -0.5f) ? 1f : -1f;
            float phase;
            if (t < 0.22f)
            {
                float u = t / 0.22f;
                phase = Mathf.Lerp(-72f, -92f, u * u) * swingSign;
            }
            else if (t < 0.72f)
            {
                float u = (t - 0.22f) / 0.50f;
                float ease = 1f - (1f - u) * (1f - u) * (1f - u);
                phase = Mathf.Lerp(-92f, 82f, ease) * swingSign;
            }
            else
            {
                float u = (t - 0.72f) / 0.28f;
                phase = Mathf.Lerp(82f, 64f, u) * swingSign;
            }

            float bladeWorldAngle = baseAngle + phase;
            if (isDagger)
            {
                float comboOffset = combo == 2 ? 12f : combo == 3 ? -12f : 0f;
                bladeWorldAngle = baseAngle + comboOffset;
                float thrust = Mathf.Sin(t * Mathf.PI) * 0.48f;
                pivot.localPosition = shoulderOrigin + (Vector3)AttackDirection * (0.14f + thrust);
            }
            else
            {
                float rad = bladeWorldAngle * Mathf.Deg2Rad;
                Vector3 handOrbit = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * 0.28f;
                pivot.localPosition = shoulderOrigin + handOrbit;
            }

            // Weapon sprite handle is at pivot (0.22,0.22) and blade points at +45deg -> subtract 45deg to align!
            blade.flipX = false;
            blade.transform.localPosition = Vector3.zero;
            blade.transform.localRotation = Quaternion.identity;
            pivot.localRotation = Quaternion.Euler(0f, 0f, bladeWorldAngle - 45f);
            pivot.localScale = Vector3.one;
            blade.sortingOrder = AttackDirection.y > 0.5f ? -2 : 8;

            if (blade.sprite != null)
            {
                float extent = Mathf.Max(.01f, Mathf.Max(blade.sprite.bounds.size.x, blade.sprite.bounds.size.y));
                float desiredSize = isDagger ? 0.76f : 1.12f;
                blade.transform.localScale = Vector3.one * (desiredSize / extent);
            }

            // Crisp tapered pixel slash arc around the blade's real sweep radius!
            arc.enabled = !isDagger && t >= .22f && t <= .72f;
            if (arc.enabled)
            {
                float endRad = bladeWorldAngle * Mathf.Deg2Rad;
                float trailSpan = 1.25f * swingSign;
                for (int i = 0; i < arc.positionCount; i++)
                {
                    float frac = i / (float)(arc.positionCount - 1);
                    float a = endRad - Mathf.Lerp(trailSpan, 0f, frac);
                    arc.SetPosition(i, shoulderOrigin + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.92f);
                }
                arc.sortingOrder = AttackDirection.y > 0.5f ? -1 : 12;
                arc.startColor = new Color(1f, .92f, .60f, 0f);
                arc.endColor = critical ? new Color(1f, .62f, .15f, .92f) : new Color(.95f, .98f, 1f, .88f);
            }
        }

        void ApplyHits()
        {
            if (weapon == null) return;
            Vector2 origin = transform.position;
            int count = Physics2D.OverlapCircle(origin, weapon.EffectiveRange, new ContactFilter2D { useTriggers = true }, hits);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit == null || hit.transform.IsChildOf(transform)) continue;

                // STRICT RULE: Weapons ONLY damage DungeonEnemy or TutorialCombatEnemy (never rocks, trees, or crops!)
                var dEnemy = hit.GetComponentInParent<DungeonEnemy>();
                var tEnemy = dEnemy == null ? hit.GetComponentInParent<FarmGame.Tutorial.TutorialCombatEnemy>() : null;
                IDungeonDamageable target = (IDungeonDamageable)dEnemy ?? tEnemy;
                Transform targetTransform = dEnemy != null ? dEnemy.transform : tEnemy != null ? tEnemy.transform : null;
                if (target == null || targetTransform == null) continue;

                Vector2 delta = (Vector2)targetTransform.position - origin;
                if (delta.magnitude > weapon.EffectiveRange + .15f ||
                    Vector2.Dot(delta.normalized, AttackDirection) < (weapon.equipment?.kind == EquipmentKind.Dagger ? .68f : .15f))
                    continue;
                if (DungeonManager.Instance != null && !DungeonManager.Instance.ClearLine(origin, targetTransform.position))
                    continue;
                if (!registry.TryHit(targetTransform.GetInstanceID()))
                    continue;

                var packet = new DamageHit(damage, critical, delta.normalized * weapon.knockback, origin, AttackID);
                if (!target.ReceiveHit(packet)) continue;

                CombatEffects.Show(targetTransform.position, damage, critical);
                var clip = critical ? owner.content.critical : owner.content.hit;
                if (clip != null) audioSource.PlayOneShot(clip);
            }
        }

        bool HasTriggerParameter(string name)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return false;
            var ps = animator.parameters;
            for (int i = 0; i < ps.Length; i++)
                if (ps[i].name == name && ps[i].type == AnimatorControllerParameterType.Trigger) return true;
            return false;
        }

        public bool QueueCombo()
        {
            if (!IsAttacking || weapon == null || weapon.equipment?.kind != EquipmentKind.Dagger || combo >= 3)
                return false;
            buffered = true;
            return true;
        }

        public void CancelAttack()
        {
            bool wasAttacking = IsAttacking;
            IsAttacking = false;
            if (wasAttacking && animator != null)
            {
                animator.speed = oldAnimatorSpeed;
                if (HasTriggerParameter("Attack")) animator.ResetTrigger("Attack");
            }
            if (blade != null) blade.enabled = false;
            if (arc != null) arc.enabled = false;
            held?.SetCombatActive(false);
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        void OnDisable() => CancelAttack();
        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        void OnDestroy() { if (arcMaterial != null) Destroy(arcMaterial); }
    }
}

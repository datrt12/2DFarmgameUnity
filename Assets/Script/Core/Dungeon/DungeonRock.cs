// ============================================================================
// [CHỨC NĂNG]: DungeonRock — Hệ thống Hầm ngục 100 Tầng & Chiến đấu
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hầm ngục 100 Tầng & Chiến đấu trong dự án FarmGame.
// ============================================================================
using FarmGame.Audio;
using UnityEngine;

namespace FarmDungeon
{
    /// <summary>
    /// Mineable rock, ore vein, or crystal node inside the Dungeon.
    /// Strictly mineable ONLY with a Pickaxe of sufficient tier — Weapons cannot break rocks.
    /// Guarantees single hit per swing and zero duplicate drops.
    /// </summary>
    public sealed class DungeonRock : MonoBehaviour, IDungeonDamageable
    {
        public Vector2Int Cell { get; private set; }
        public bool IsOre => mineral;
        public int Health => health;
        public int MaxHealth => maxHealth;
        public int Hardness => hardness;
        public EquipmentTier RequiredPickaxe => requiredPickaxe;
        public event System.Action<DungeonRock> OnBroken;

        DungeonManager manager;
        int health, maxHealth, hardness, lastAttack = -1;
        bool mineral, broken;
        EquipmentTier requiredPickaxe;
        EquipmentMiningBand activeBand;
        SpriteRenderer visual;
        Sprite intactSprite, damagedSprite;
        float flashUntil;
        Color baseColor = Color.white;
        Vector3 basePosition;

        public void Configure(DungeonManager manager, Vector2Int cell, bool ore, EquipmentMiningBand testBand = null)
        {
            this.manager = manager;
            Cell = cell;
            mineral = ore;
            broken = false;
            lastAttack = -1;
            flashUntil = 0f;
            basePosition = transform.position;
            visual = GetComponent<SpriteRenderer>();

            int floor = manager != null && manager.Data != null ? manager.Data.floor : 1;
            var db = DungeonPlayer.Instance != null ? DungeonPlayer.Instance.content?.equipment : null;
            activeBand = testBand ?? db?.MiningAt(floor);

            if (ore && activeBand != null)
            {
                maxHealth = Mathf.Max(4, activeBand.health);
                hardness = Mathf.Max(1, activeBand.hardness);
                requiredPickaxe = activeBand.minimumPickaxe;
                intactSprite = activeBand.nodeSprite != null ? activeBand.nodeSprite : visual?.sprite;
                damagedSprite = activeBand.damagedSprite != null ? activeBand.damagedSprite : intactSprite;
                baseColor = activeBand.nodeSprite != null ? Color.white : activeBand.tint;
            }
            else
            {
                // Ordinary cave stone: scales gently with depth, always mineable with Wood Pickaxe
                maxHealth = 4 + (floor - 1) / 25 * 2;
                hardness = 1;
                requiredPickaxe = EquipmentTier.Wood;
                if (db != null && db.stoneNodeSprites != null && db.stoneNodeSprites.Length > 0)
                    intactSprite = db.stoneNodeSprites[Mathf.Abs(cell.x * 17 + cell.y * 31) % db.stoneNodeSprites.Length];
                else
                    intactSprite = visual?.sprite;
                damagedSprite = intactSprite;
                baseColor = Color.white;
            }

            health = maxHealth;
            if (visual != null)
            {
                if (intactSprite != null) visual.sprite = intactSprite;
                visual.color = baseColor;
            }
        }

        public void ConfigureStandalone(int hp, int rockHardness, EquipmentTier required, Sprite intact, Sprite damaged, Color tint, bool isOre = true)
        {
            manager = null;
            Cell = Vector2Int.zero;
            mineral = isOre;
            broken = false;
            lastAttack = -1;
            flashUntil = 0f;
            basePosition = transform.position;
            visual = GetComponent<SpriteRenderer>();
            maxHealth = Mathf.Max(1, hp);
            health = maxHealth;
            hardness = Mathf.Max(1, rockHardness);
            requiredPickaxe = required;
            intactSprite = intact != null ? intact : visual?.sprite;
            damagedSprite = damaged != null ? damaged : intactSprite;
            baseColor = tint;
            if (visual != null)
            {
                if (intactSprite != null) visual.sprite = intactSprite;
                visual.color = baseColor;
            }
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        void Update()
        {
            if (visual == null) return;
            bool flashing = Time.time < flashUntil;
            visual.color = flashing ? new Color(1f, 0.72f, 0.45f, 1f) : baseColor;
            transform.position = flashing
                ? basePosition + new Vector3(Mathf.Sin(Time.time * 95f) * 0.04f, 0f, 0f)
                : basePosition;
        }

        public bool TryMine(ToolDefinition tool, int actionID)
        {
            if (broken || health <= 0 || tool == null || tool.kind != EquipmentKind.Pickaxe)
                return false;

            int pickaxeAttackId = unchecked(actionID + 1000000000);
            if (lastAttack == pickaxeAttackId) return false;

            if ((int)tool.tier < (int)requiredPickaxe)
            {
                flashUntil = Time.time + 0.10f;
                FarmActionFeedback.EmitTool(transform.position, EquipmentKind.Pickaxe);
                DungeonPlayer.Instance?.HUD?.Toast($"Cần Cúp cấp {requiredPickaxe} để đào!");
                return false;
            }

            lastAttack = pickaxeAttackId;
            int effectiveDamage = Mathf.Max(1, tool.power - Mathf.Max(0, hardness - 1));
            health -= effectiveDamage;
            flashUntil = Time.time + 0.14f;
            FarmActionFeedback.EmitTool(transform.position, EquipmentKind.Pickaxe);

            if (visual != null && damagedSprite != null && health <= maxHealth / 2)
                visual.sprite = damagedSprite;

            if (health <= 0)
            {
                broken = true;
                transform.position = basePosition;
                GameplaySFXManager.PlayRockBreak();
                manager?.BreakRock(Cell, DungeonFloorData.Center(Cell), mineral ? activeBand : null);
                OnBroken?.Invoke(this);
                gameObject.SetActive(false);
            }
            return true;
        }

        /// <summary>Weapons cannot break rocks; only Pickaxe via TryMine() is permitted.</summary>
        public bool ReceiveHit(DamageHit hit) => false;
    }
}

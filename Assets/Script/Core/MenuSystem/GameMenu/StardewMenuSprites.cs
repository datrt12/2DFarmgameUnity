// ============================================================================
// [CHỨC NĂNG]: StardewMenuSprites — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using FarmGame.Skills;
using UnityEngine;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Pixel-perfect Stardew Valley UI sprite catalog extracted directly from
    /// Assets/Titemap/Stardew valley/Maps/MenuTiles..png, LooseSprites/Cursors..png,
    /// LooseSprites/daybg..png, LooseSprites/hoverBox..png, LooseSprites/map..png,
    /// and TileSheets/BuffsIcons..png.
    /// Loaded from Resources/MenuSystem/StardewMenuSprites.
    /// </summary>
    [CreateAssetMenu(fileName = "StardewMenuSprites", menuName = "FarmGame/Menu System/Stardew Menu Sprites")]
    public sealed class StardewMenuSprites : ScriptableObject
    {
        private static StardewMenuSprites cached;

        [Header("Window & Frames (9-Slice)")]
        public Sprite menuWindow9Slice;
        public Sprite menuDividerH;
        public Sprite menuInset9Slice;
        public Sprite woodFrame9Slice;
        public Sprite tooltipBox9Slice;
        public Sprite portraitFrame9Slice;

        [Header("Inventory Slots & Controls")]
        public Sprite itemSlotNormal;
        public Sprite itemSlotSelected;
        public Sprite itemSlotLocked;
        public Sprite trashCan;
        public Sprite closeButton;
        public Sprite okButton;
        public Sprite cancelButton;

        [Header("Character Portrait & Equipment Placeholders")]
        public Sprite portraitBackground;
        public Sprite equipHatIcon;
        public Sprite equipBootsIcon;
        public Sprite equipRingIcon;

        [Header("Top Navigation Tab Sprites (16x16 from Cursors..png)")]
        public Sprite tabInventory;
        public Sprite tabSkillsBlank;
        public Sprite tabSocial;
        public Sprite tabMap;
        public Sprite tabCrafting;
        public Sprite tabCollections;
        public Sprite tabSettings;
        public Sprite tabExit;

        [Header("Skill Icons (10x10 from Cursors..png)")]
        public Sprite skillFarming;
        public Sprite skillMining;
        public Sprite skillForaging;
        public Sprite skillFishing;
        public Sprite skillCombat;

        [Header("Skill Progress Pips (from Cursors..png)")]
        public Sprite pipSmallEmpty;
        public Sprite pipSmallFilled;
        public Sprite pipBigEmpty;
        public Sprite pipBigFilled;

        [Header("Level Up & Badges")]
        public Sprite levelUpBanner;
        public Sprite goldStar;
        public Sprite smallGoldStar;
        public Sprite worldMapSprite;

        [Header("Buff & Specialization Icons (16x16 from BuffsIcons..png)")]
        public Sprite buffFarming;
        public Sprite buffMining;
        public Sprite buffFishing;
        public Sprite buffCombat;
        public Sprite buffGreenThumb;
        public Sprite buffBountifulHarvest;
        public Sprite buffMasterCultivator;
        public Sprite buffGoldenHarvest;
        public Sprite buffExcavator;
        public Sprite buffProspector;
        public Sprite buffMasterMiner;
        public Sprite buffGeologist;
        public Sprite buffWarrior;
        public Sprite buffHunter;
        public Sprite buffBerserker;
        public Sprite buffTreasureHunter;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => cached = null;

        public static StardewMenuSprites Load()
        {
            if (cached == null)
                cached = Resources.Load<StardewMenuSprites>("MenuSystem/StardewMenuSprites");
            return cached;
        }

        public Sprite GetTabSprite(int tabIndex) => tabIndex switch
        {
            0 => tabInventory,
            1 => tabSkillsBlank,
            2 => tabSocial,
            3 => tabMap,
            4 => tabCrafting,
            5 => tabCollections,
            6 => tabSettings,
            7 => tabExit,
            _ => tabInventory
        };

        public Sprite GetSkillIcon(SkillType skill) => skill switch
        {
            SkillType.Farming => skillFarming,
            SkillType.Mining => skillMining,
            SkillType.Fishing => skillFishing,
            SkillType.Combat => skillCombat,
            _ => skillFarming
        };

        public Sprite GetSkillBadge(SkillType skill) => skill switch
        {
            SkillType.Farming => buffFarming,
            SkillType.Mining => buffMining,
            SkillType.Fishing => buffFishing,
            SkillType.Combat => buffCombat,
            _ => buffFarming
        };

        public Sprite GetSpecializationIcon(SpecializationId id) => id switch
        {
            SpecializationId.GreenThumb => buffGreenThumb,
            SpecializationId.BountifulHarvest => buffBountifulHarvest,
            SpecializationId.MasterCultivator => buffMasterCultivator,
            SpecializationId.GoldenHarvest => buffGoldenHarvest,
            SpecializationId.Excavator => buffExcavator,
            SpecializationId.Prospector => buffProspector,
            SpecializationId.MasterMiner => buffMasterMiner,
            SpecializationId.Geologist => buffGeologist,
            SpecializationId.Warrior => buffWarrior,
            SpecializationId.Hunter => buffHunter,
            SpecializationId.Berserker => buffBerserker,
            SpecializationId.TreasureHunter => buffTreasureHunter,
            SpecializationId.Fisher => buffFishing,
            SpecializationId.Angler => buffExcavator,
            SpecializationId.MasterAngler => buffGoldenHarvest,
            SpecializationId.SeaLegend => buffBountifulHarvest,
            _ => goldStar
        };
    }
}

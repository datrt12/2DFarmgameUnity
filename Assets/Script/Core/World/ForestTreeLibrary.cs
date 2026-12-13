// ============================================================================
// [CHỨC NĂNG]: ForestTreeLibrary — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using System;
using UnityEngine;

public enum ForestTreeSpecies
{
    Oak = 0,
    Maple = 1,
    Pine = 2
}

public enum ForestTreeStage
{
    Cleared = 0,
    Seed = 1,
    Sprout = 2,
    Sapling = 3,
    YoungTree = 4,
    Mature = 5,
    Stump = 6
}

[Serializable]
public sealed class ForestTreeSpeciesSprites
{
    public ForestTreeSpecies species;
    public string displayName;

    [Header("4-Season Sprites (0=Spring, 1=Summer, 2=Autumn, 3=Winter)")]
    public Sprite[] canopy = new Sprite[4];
    public Sprite[] stump = new Sprite[4];
    public Sprite[] seed = new Sprite[4];
    public Sprite[] sprout = new Sprite[4];
    public Sprite[] sapling = new Sprite[4];
    public Sprite[] youngTree = new Sprite[4];
    public Sprite[] leafA = new Sprite[4];
    public Sprite[] leafB = new Sprite[4];

    [Header("Species Seed Drop")]
    public ItemData seedItem;

    public Sprite GetCanopy(int season) => Pick(canopy, season);
    public Sprite GetStump(int season) => Pick(stump, season);
    public Sprite GetSeed(int season) => Pick(seed, season);
    public Sprite GetSprout(int season) => Pick(sprout, season);
    public Sprite GetSapling(int season) => Pick(sapling, season);
    public Sprite GetYoungTree(int season) => Pick(youngTree, season);
    public Sprite GetLeaf(int season, bool alternate)
    {
        var primary = Pick(alternate ? leafB : leafA, season);
        return primary != null ? primary : Pick(leafA, season);
    }

    private static Sprite Pick(Sprite[] arr, int season)
    {
        if (arr == null || arr.Length == 0) return null;
        int idx = Mathf.Clamp(season, 0, arr.Length - 1);
        if (arr[idx] != null) return arr[idx];
        for (int i = 0; i < arr.Length; i++)
            if (arr[i] != null) return arr[i];
        return null;
    }
}

/// <summary>
/// Central Stardew-style forest tree visual & gameplay configuration library.
/// Stores all 4-season sprites (canopy, stump, seed, sprout, sapling, young tree, leaves)
/// extracted from Assets/Titemap/Stardew valley along with regrowth timing and drop tables.
/// </summary>
[CreateAssetMenu(fileName = "ForestTreeLibrary", menuName = "FarmGame/World/Forest Tree Library")]
public sealed class ForestTreeLibrary : ScriptableObject
{
    public const string ResourcePath = "ForestTreeLibrary";

    [Header("Species Visuals")]
    public ForestTreeSpeciesSprites[] species = new ForestTreeSpeciesSprites[3];

    [Header("Shared Visuals & Audio")]
    public Sprite shadowSprite;
    public AudioClip chopSound;
    public AudioClip fallImpactSound;

    [Header("Shared Drops")]
    public ItemData woodItem;
    public ItemData sapItem;

    [Header("Mature Tree Drop Ranges")]
    [Min(1)] public int matureWoodMin = 6;
    [Min(1)] public int matureWoodMax = 10;
    [Min(0)] public int matureSapMin = 2;
    [Min(0)] public int matureSapMax = 4;
    [Range(0f, 1f)] public float matureSeedChance = 0.85f;
    [Min(1)] public int matureSeedMin = 1;
    [Min(1)] public int matureSeedMax = 2;

    [Header("Stump Drop Ranges")]
    [Min(1)] public int stumpWoodMin = 3;
    [Min(1)] public int stumpWoodMax = 5;
    [Min(0)] public int stumpSapMin = 1;
    [Min(0)] public int stumpSapMax = 2;

    [Header("Young Tree Drop Ranges")]
    [Min(1)] public int youngWoodMin = 1;
    [Min(1)] public int youngWoodMax = 2;
    [Min(0)] public int youngSapMin = 0;
    [Min(0)] public int youngSapMax = 1;

    [Header("Regrowth Timing (Game Days)")]
    [Min(1)] public int clearedToSeedDays = 1;
    [Min(1)] public int daysPerGrowthStage = 1;
    [Min(1)] public int stumpToYoungDays = 3;
    public bool growInWinter = true;

    private static ForestTreeLibrary cachedDefault;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache() => cachedDefault = null;

    public static ForestTreeLibrary LoadDefault()
    {
        if (cachedDefault == null)
            cachedDefault = Resources.Load<ForestTreeLibrary>(ResourcePath);
        return cachedDefault;
    }

    public ForestTreeSpeciesSprites GetSpecies(ForestTreeSpecies kind)
    {
        if (species == null || species.Length == 0) return null;
        for (int i = 0; i < species.Length; i++)
            if (species[i] != null && species[i].species == kind)
                return species[i];
        int idx = Mathf.Clamp((int)kind, 0, species.Length - 1);
        return species[idx];
    }
}

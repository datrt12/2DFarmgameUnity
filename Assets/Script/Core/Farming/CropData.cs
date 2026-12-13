// ============================================================================
// [CHỨC NĂNG]: CropData — Hệ thống Canh tác Nông nghiệp
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Canh tác Nông nghiệp trong dự án FarmGame.
// ============================================================================
using UnityEngine;

[CreateAssetMenu(
    fileName = "Crop",
    menuName = "FarmGame/Crop"
)]
public class CropData : ScriptableObject
{
    [Header("Crop Info")]
    public string cropID;
    public string cropName;
    public string englishName;

    [Header("Seed")]
    public ItemData seedItem;

    [Header("Growth Stages")]
    [Tooltip("0 = seed, intermediate = growth, last = mature")]
    public Sprite[] growthSprites = new Sprite[6];

    [Header("Growth Settings")]
    [Tooltip("Game minutes per stage; independent of real-time clock speed.")]
    [Min(0.1f)]
    public float stageDuration = 1440f;
    [HideInInspector] public float legacyStageSeconds = 10f;
    [Tooltip("When true, crops only grow while their soil tile is watered.")]
    public bool requireWaterToGrow = true;

    [Header("Regrowth (Multi-Harvest)")]
    public bool regrowsAfterHarvest = false;
    [Tooltip("Game minutes needed to regrow after harvest (e.g., 4320 = 3 days, 5760 = 4 days).")]
    [Min(60f)]
    public float regrowDurationMinutes = 4320f;
    [Tooltip("Optional sprite shown immediately after harvesting a regrowing crop.")]
    public Sprite regrowSprite;

    [Header("Seasons & Zones")]
    public bool growInSpring = true;
    public bool growInSummer = true;
    public bool growInAutumn = true;
    public bool growInWinter = false;
    public bool allowInGreenhouse = true;

    public bool CanGrowInSeason(SeasonType season) => season switch
    {
        SeasonType.Spring => growInSpring,
        SeasonType.Summer => growInSummer,
        SeasonType.Autumn => growInAutumn,
        SeasonType.Winter => growInWinter,
        _ => false
    };

    public string GetAllowedSeasonsLabel()
    {
        var list = new System.Collections.Generic.List<string>(4);
        if (growInSpring) list.Add("Xuân");
        if (growInSummer) list.Add("Hè");
        if (growInAutumn) list.Add("Thu");
        if (growInWinter) list.Add("Đông");
        return list.Count > 0 ? string.Join(", ", list) : "Nhà kính";
    }

    [Header("Harvest")]
    public ItemData harvestItem;

    [Min(1)]
    public int harvestAmount = 1;

    [Min(0f)]
    public float matureDropDelay = 0f;
}

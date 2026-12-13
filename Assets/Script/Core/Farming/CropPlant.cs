// ============================================================================
// [CHỨC NĂNG]: Vòng đời Sinh trưởng & Thu hoạch Cây
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Tăng tuổi cây mỗi ngày (nhân hệ số đất ẩm), đổi sprite theo giai đoạn và thu hoạch rơi nông sản.
// ============================================================================
using System;
using FarmGame.Audio;
using UnityEngine;

public class CropPlant : MonoBehaviour
{
    CropData cropData;
    FarmCropManager cropManager;
    Vector3Int cell;
    SpriteRenderer visual;
    FarmGameTime clock;
    bool harvested;
    bool regrowing;
    double growthAge;

    public double GrowthAge => growthAge;
    public CropData Data => cropData;
    public Vector3Int Cell => cell;
    public bool IsMature => cropData != null && growthAge >= TotalRequired;
    public bool IsRegrowing => regrowing && !IsMature;
    public int StageCount => cropData?.growthSprites?.Length ?? 0;
    public int CurrentStage => cropData == null ? 0 : Math.Min(Math.Max(0, StageCount - 1), (int)(growthAge / Math.Max(.01, cropData.stageDuration)));
    public double TotalRequired => cropData == null ? 0 : Math.Max(0, StageCount - 1) * Math.Max(.01, cropData.stageDuration) + Math.Max(0, cropData.matureDropDelay);
    public bool IsWet => cropManager != null && cropManager.Soil != null && cropManager.Soil.IsWet(cell);
    public bool IsInGreenhouse => cropManager != null && cropManager.Soil != null && cropManager.Soil.IsGreenhouse(cell);
    public bool NeedsWater => cropData != null && cropData.requireWaterToGrow && !IsWet;
    public FertilizerType ActiveFertilizer => cropManager != null && cropManager.Soil != null ? cropManager.Soil.GetFertilizer(cell) : FertilizerType.None;

    public float GrowthMultiplier
    {
        get
        {
            if (cropData == null) return 0f;
            if (cropData.requireWaterToGrow && !IsWet) return 0f;
            float wetMult = IsWet && cropManager?.Soil != null ? cropManager.Soil.WetMultiplier : 1f;
            float fertMult = cropManager?.Soil != null ? cropManager.Soil.GetFertilizerGrowthMultiplier(cell) : 1f;
            float skillMult = FarmGame.Skills.SkillManager.Instance != null
                ? FarmGame.Skills.SkillManager.Instance.GetCropGrowthSpeedMultiplier()
                : 1f;
            return wetMult * fertMult * skillMult;
        }
    }

    public double NextStageMinutes
    {
        get
        {
            if (IsMature) return 0;
            float mult = GrowthMultiplier;
            if (mult <= 0.0001f) return double.PositiveInfinity;
            double nextTarget = regrowing
                ? TotalRequired
                : (CurrentStage >= StageCount - 1 ? TotalRequired : (CurrentStage + 1) * cropData.stageDuration);
            return Math.Max(0, nextTarget - growthAge) / mult;
        }
    }

    public double HarvestMinutes
    {
        get
        {
            if (IsMature) return 0;
            float mult = GrowthMultiplier;
            if (mult <= 0.0001f) return double.PositiveInfinity;
            return Math.Max(0, TotalRequired - growthAge) / mult;
        }
    }

    public float Progress => TotalRequired <= 0 ? 1f : (float)Math.Min(1.0, growthAge / TotalRequired);
    public double PlantedAt { get; private set; }

    public void Initialize(CropData data, FarmCropManager manager, Vector3Int plantedCell)
    {
        cropData = data;
        cropManager = manager;
        cell = plantedCell;
        visual = GetComponent<SpriteRenderer>();
        if (GetComponent<WorldDepthSorting>() == null) gameObject.AddComponent<WorldDepthSorting>();
        clock = FarmGameTime.Instance;
        PlantedAt = clock != null ? clock.AbsoluteGameMinutes : 0;
        if (clock != null) clock.GameMinutesAdvanced += Advance;
        regrowing = false;
        harvested = false;
        RestoreGrowth(0);
    }

    void Advance(double minutes)
    {
        if (IsMature || minutes <= 0) return;
        if (cropManager != null && !cropManager.CanCropGrow(cell, cropData)) return;
        float mult = GrowthMultiplier;
        if (mult <= 0.0001f) return;
        RestoreGrowth(growthAge + minutes * mult);
    }

    public void RestoreGrowth(double age)
    {
        growthAge = Math.Max(0, Math.Min(TotalRequired, age));
        if (IsMature) regrowing = false;
        UpdateSprite();
    }

    public void RestorePlantingTime(double minute) => PlantedAt = minute;

    void UpdateSprite()
    {
        if (visual == null || cropData == null) return;
        if (regrowing && !IsMature && cropData.regrowSprite != null)
        {
            visual.sprite = cropData.regrowSprite;
            return;
        }
        if (cropData.growthSprites != null && StageCount > 0)
            visual.sprite = cropData.growthSprites[CurrentStage];
    }

    public bool TryHarvest(Inventory inventory)
    {
        if (!IsMature || harvested || inventory == null || cropData.harvestItem == null || !inventory.CanAddItem(cropData.harvestItem, cropData.harvestAmount))
            return false;

        harvested = true;
        if (!inventory.AddItem(cropData.harvestItem, cropData.harvestAmount))  // Kiểm tra túi đồ còn chỗ trống trước khi thu hoạch
        {
            harvested = false;
            return false;
        }
        GameplaySFXManager.PlayCropHarvest();

        var skills = FarmGame.Skills.SkillManager.EnsureInstance();
        int extra = skills.RollBonusYield(FarmGame.Skills.SkillType.Farming, cropData.harvestAmount, out int mult);
        if (extra > 0)
        {
            if (!inventory.AddItem(cropData.harvestItem, extra))  // Kiểm tra túi đồ còn chỗ trống trước khi thu hoạch
                Collectable.SpawnDrop(cropData.harvestItem, extra, transform.position, transform.position + Vector3.down * 0.35f);
            FarmDungeon.DungeonPlayer.Instance?.HUD?.Toast($"x{mult} {cropData.harvestItem.itemName}!");
        }

        skills.RecordCropHarvested(cropData.harvestAmount + extra);
        skills.GrantActionExp(FarmGame.Skills.SkillActionSource.FarmHarvest);

        FertilizerType fert = ActiveFertilizer;
        if (fert == FertilizerType.BasicFertilizer && UnityEngine.Random.value < FarmSoilManager.GetFertilizerBonusYieldChance(fert))
        {
            if (!inventory.AddItem(cropData.harvestItem, 1))
                Collectable.SpawnDrop(cropData.harvestItem, 1, transform.position, transform.position + Vector3.down * 0.35f);
            FarmDungeon.DungeonPlayer.Instance?.HUD?.Toast($"Phân bón cơ bản: +1 {cropData.harvestItem.itemName}!");
        }

        // Multi-harvest Stardew crops stay planted and regrow after harvest!
        if (cropData.regrowsAfterHarvest)
        {
            harvested = false;
            regrowing = true;
            double resetAge = Math.Max(0, TotalRequired - Math.Max(60.0, cropData.regrowDurationMinutes));
            RestoreGrowth(resetAge);
            FarmDungeon.DungeonPlayer.Instance?.MarkDirty();
            return true;
        }

        cropManager.RemoveCrop(cell);
        gameObject.SetActive(false);
        Destroy(gameObject);
        FarmDungeon.DungeonPlayer.Instance?.MarkDirty();
        return true;
    }

    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    void OnDestroy()
    {
        if (clock != null) clock.GameMinutesAdvanced -= Advance;
    }
}

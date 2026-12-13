// ============================================================================
// [CHỨC NĂNG]: Quản lý Cây trồng & Héo theo mùa
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Kiểm tra điều kiện gieo hạt, quản lý Dictionary cây theo ô lưới và làm héo cây ngoài trời sai mùa.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public enum PlantFailReason
{
    None = 0,
    InvalidData = 1,
    NotFarmable = 2,
    NotTilled = 3,
    Occupied = 4,
    WinterOutdoorBlocked = 5,
    WrongSeason = 6
}

public class FarmCropManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Tilemap farmableTilemap;
    [SerializeField] private FarmSoilManager farmSoilManager;

    [Header("Crop")]
    [SerializeField] private GameObject cropPrefab;

    private readonly Dictionary<Vector3Int, CropPlant> plantedCrops =
        new Dictionary<Vector3Int, CropPlant>();

    private FarmGameTime clock;

    public IEnumerable<KeyValuePair<Vector3Int, CropPlant>> PlantedCrops => plantedCrops;
    public FarmSoilManager Soil => farmSoilManager;

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start()
    {
        clock = FarmGameTime.Instance;
        if (clock != null)
        {
            clock.SeasonChanged += OnSeasonChanged;
            if (clock.Season == SeasonType.Winter)
                HandleOutdoorSeasonalWither(clock.Season);
        }
    }

    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    private void OnDestroy()
    {
        if (clock != null)
            clock.SeasonChanged -= OnSeasonChanged;
    }

    private void OnSeasonChanged(SeasonType newSeason)
    {
        HandleOutdoorSeasonalWither(newSeason);
    }

    /// <summary>
    /// Removes outdoor crops that cannot survive the new season (including ALL outdoor crops in Winter).
    /// Greenhouse crops are strictly protected and continue growing year-round.
    /// </summary>
    public int HandleOutdoorSeasonalWither(SeasonType season)
    {
        if (farmSoilManager == null || plantedCrops.Count == 0) return 0;

        var toRemove = new List<Vector3Int>();
        foreach (var entry in plantedCrops)
        {
            var cell = entry.Key;
            var plant = entry.Value;
            if (plant == null)
            {
                toRemove.Add(cell);
                continue;
            }

            if (farmSoilManager.IsGreenhouse(cell))  // Miễn nhiễm héo mùa cho toàn bộ cây bên trong Nhà kính
                continue;

            bool blockedByWinter = season == SeasonType.Winter;  // Mùa Đông chặn toàn bộ cây trồng ngoài trời
            bool outOfSeason = plant.Data != null && !plant.Data.CanGrowInSeason(season);  // Kiểm tra cây có hợp mùa mới không
            if (blockedByWinter || outOfSeason)
                toRemove.Add(cell);
        }

        for (int i = 0; i < toRemove.Count; i++)
        {
            var cell = toRemove[i];
            if (plantedCrops.TryGetValue(cell, out var plant))
            {
                plantedCrops.Remove(cell);
                if (plant != null)
                {
                    plant.gameObject.SetActive(false);
                    Destroy(plant.gameObject);
                }
                farmSoilManager.OnCropRemoved(cell);  // Giải phóng ô đất sau khi cây bị xóa
            }
        }

        if (toRemove.Count > 0)
            FarmDungeon.DungeonPlayer.Instance?.MarkDirty();

        return toRemove.Count;
    }

    public void ClearForRestore()
    {
        foreach (var crop in plantedCrops.Values)
        {
            if (crop != null)
            {
                crop.gameObject.SetActive(false);
                Destroy(crop.gameObject);
            }
        }
        plantedCrops.Clear();
    }

    /// <summary>
    /// Single authoritative planting validation gate used by UI, cursor, player input, and gameplay scripts.
    /// Guarantees Winter outdoor planting is impossible to bypass while allowing year-round Greenhouse farming.
    /// </summary>
    public bool CanPlantAt(Vector3Int cell, CropData cropData, out PlantFailReason reason)
    {
        reason = PlantFailReason.None;

        if (cropData == null || cropPrefab == null || farmableTilemap == null || farmSoilManager == null)
        {
            reason = PlantFailReason.InvalidData;
            return false;
        }

        if (!farmableTilemap.HasTile(cell))
        {
            reason = PlantFailReason.NotFarmable;
            return false;
        }

        if (plantedCrops.ContainsKey(cell))
        {
            reason = PlantFailReason.Occupied;
            return false;
        }

        bool isGreenhouse = farmSoilManager.IsGreenhouse(cell);
        if (isGreenhouse)
        {
            if (!cropData.allowInGreenhouse)
            {
                reason = PlantFailReason.WrongSeason;
                return false;
            }
        }
        else
        {
            SeasonType season = FarmGameTime.Instance != null ? FarmGameTime.Instance.Season : SeasonType.Spring;
            if (season == SeasonType.Winter)
            {
                reason = PlantFailReason.WinterOutdoorBlocked;
                return false;
            }
            if (!cropData.CanGrowInSeason(season))
            {
                reason = PlantFailReason.WrongSeason;
                return false;
            }
        }

        if (!farmSoilManager.IsTilled(cell))
        {
            reason = PlantFailReason.NotTilled;
            return false;
        }

        return true;
    }

    public bool CanPlantAt(Vector3Int cell, CropData cropData) => CanPlantAt(cell, cropData, out _);

    public bool CanCropGrow(Vector3Int cell, CropData cropData)
    {
        if (cropData == null) return false;
        if (farmSoilManager != null && farmSoilManager.IsGreenhouse(cell))
            return true;

        SeasonType season = FarmGameTime.Instance != null ? FarmGameTime.Instance.Season : SeasonType.Spring;
        if (season == SeasonType.Winter) return false;
        return cropData.CanGrowInSeason(season);
    }

    public bool TryPlant(Vector3Int cell, CropData cropData) => Plant(cell, cropData, false);

    public bool RestorePlant(Vector3Int cell, CropData cropData) => Plant(cell, cropData, true);

    private bool Plant(Vector3Int cell, CropData cropData, bool restoring)
    {
        if (!restoring)
        {
            if (!CanPlantAt(cell, cropData, out _))
                return false;
        }
        else
        {
            if (cropData == null || cropPrefab == null || farmableTilemap == null || farmSoilManager == null)
                return false;
            if (!farmableTilemap.HasTile(cell) || !farmSoilManager.IsTilled(cell) || plantedCrops.ContainsKey(cell))
                return false;
            // Even on restore, outdoor crops cannot survive Winter.
            if (!farmSoilManager.IsGreenhouse(cell) && !CanCropGrow(cell, cropData))
                return false;
        }

        Vector3 plantPosition = farmableTilemap.GetCellCenterWorld(cell);
        plantPosition.z = 0f;

        GameObject cropObject = Instantiate(cropPrefab, plantPosition, Quaternion.identity);
        CropPlant cropPlant = cropObject.GetComponent<CropPlant>();
        if (cropPlant == null)
        {
            Debug.LogError("Crop Prefab không có CropPlant!");
            Destroy(cropObject);
            return false;
        }

        plantedCrops.Add(cell, cropPlant);
        farmSoilManager.CancelRevertTimer(cell);
        cropPlant.Initialize(cropData, this, cell);
        return true;
    }

    public bool HasCrop(Vector3Int cell) => plantedCrops.ContainsKey(cell);

    public CropPlant GetCrop(Vector3Int cell)
    {
        plantedCrops.TryGetValue(cell, out var crop);
        return crop;
    }

    public void RemoveCrop(Vector3Int cell)
    {
        plantedCrops.Remove(cell);
        if (farmSoilManager != null) farmSoilManager.OnCropRemoved(cell);  // Giải phóng ô đất sau khi cây bị xóa
    }
}

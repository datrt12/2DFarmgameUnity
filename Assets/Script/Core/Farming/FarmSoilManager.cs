// ============================================================================
// [CHỨC NĂNG]: Quản lý Trạng thái Đất Canh tác
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Lưu trạng thái Untilled/TilledDry/TilledWet trên Tilemap, xử lý mưa tưới tự động và đóng băng mùa Đông.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public enum SoilState { Untilled, TilledDry, TilledWet }
[Serializable] public sealed class SoilCellRecord { public Vector3Int cell; public SoilState state; public FertilizerType fertilizer; }

public class FarmSoilManager : MonoBehaviour
{
    [SerializeField] Tilemap farmableTilemap, soilStateTilemap;
    [SerializeField] TileBase tilledSoilTile;
    [SerializeField, Min(0)] float maxHoeDistance = 1.5f;
    public FarmingSettings settings;
    public Tilemap[] blockedTilemaps;
    public Collider2D[] coveredAreas;
    public FarmZoneArea[] farmZones;
    public bool outdoors = true;

    public float MaxHoeDistance => maxHoeDistance;
    public Tilemap FarmableTilemap => farmableTilemap;
    public Tilemap SoilStateTilemap => soilStateTilemap;
    public float WetMultiplier => settings != null ? settings.wetGrowthMultiplier : 1.1f;
    public SeasonType CurrentSeason => FarmGameTime.Instance != null ? FarmGameTime.Instance.Season : SeasonType.Spring;
    public bool IsWinter => CurrentSeason == SeasonType.Winter;

    public event Action<Vector3Int> SoilChanged;

    readonly Dictionary<Vector3Int, SoilState> cells = new();
    readonly Dictionary<Vector3Int, FertilizerType> fertilizers = new();
    readonly Dictionary<Vector3Int, SpriteRenderer> fertilizerVisuals = new();
    readonly List<Collider2D> obstacles = new(16);
    static readonly Vector3Int[] Neighbors =
    {
        Vector3Int.up, Vector3Int.right, Vector3Int.down, Vector3Int.left,
        new(1, 1), new(1, -1), new(-1, -1), new(-1, 1)
    };

    FarmGameTime clock;
    FarmWeather weather;
    Sprite basicFertSprite, speedGroSprite;
    Texture2D basicFertTex, speedGroTex;

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    void Awake()
    {
        EnsureFarmZonesBound();
    }

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    void Start()
    {
        EnsureFarmZonesBound();
        clock = FarmGameTime.Instance;
        weather = clock != null ? clock.GetComponent<FarmWeather>() : null;
        if (clock != null)
        {
            clock.DayChanged += NewDay;
            clock.SeasonChanged += OnSeasonChanged;
        }
        if (weather != null) weather.WeatherChanged += Rain;
        Rain();
        RefreshAll();
    }

    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    void OnDestroy()
    {
        if (clock != null)
        {
            clock.DayChanged -= NewDay;
            clock.SeasonChanged -= OnSeasonChanged;
        }
        if (weather != null) weather.WeatherChanged -= Rain;
        if (basicFertSprite != null) Destroy(basicFertSprite);
        if (speedGroSprite != null) Destroy(speedGroSprite);
        if (basicFertTex != null) Destroy(basicFertTex);
        if (speedGroTex != null) Destroy(speedGroTex);
    }

    public void EnsureFarmZonesBound()
    {
        if (farmZones != null && farmZones.Length > 0)
        {
            bool anyValid = false;
            for (int i = 0; i < farmZones.Length; i++)
                if (farmZones[i] != null) { anyValid = true; break; }
            if (anyValid) return;
        }
        farmZones = FindObjectsByType<FarmZoneArea>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    public FarmZoneType GetZoneType(Vector3Int cell)
    {
        if (farmableTilemap == null) return outdoors ? FarmZoneType.Outdoor : FarmZoneType.Greenhouse;
        EnsureFarmZonesBound();
        Vector3 worldPos = farmableTilemap.GetCellCenterWorld(cell);
        if (farmZones != null)
        {
            for (int i = 0; i < farmZones.Length; i++)
            {
                var zone = farmZones[i];
                if (zone != null && zone.ContainsWorldPoint(worldPos))
                    return zone.ZoneType;
            }
        }
        return outdoors ? FarmZoneType.Outdoor : FarmZoneType.Greenhouse;
    }

    public bool IsGreenhouse(Vector3Int cell) => GetZoneType(cell) == FarmZoneType.Greenhouse;  // Kiểm tra ô đất có thuộc vùng Nhà kính không

    public SoilState GetState(Vector3Int cell) => cells.TryGetValue(cell, out var state) ? state : SoilState.Untilled;
    public bool IsTilled(Vector3Int cell) => GetState(cell) != SoilState.Untilled;
    public bool IsWet(Vector3Int cell) => GetState(cell) == SoilState.TilledWet && !IsFrozenWinterOutdoor(cell);

    public bool IsOutdoors(Vector3Int cell)
    {
        if (!outdoors || farmableTilemap == null) return false;
        if (IsGreenhouse(cell)) return false;
        var position = farmableTilemap.GetCellCenterWorld(cell);
        if (coveredAreas != null)
        {
            for (int i = 0; i < coveredAreas.Length; i++)
                if (coveredAreas[i] != null && coveredAreas[i].OverlapPoint(position))
                    return false;
        }
        return true;
    }

    public bool IsFrozenWinterOutdoor(Vector3Int cell) => IsWinter && IsOutdoors(cell);  // Đất ngoài trời đóng băng hoàn toàn vào mùa Đông

    public bool CanHoe(Vector3Int cell)
    {
        if (farmableTilemap == null || soilStateTilemap == null || !farmableTilemap.HasTile(cell) || IsTilled(cell))
            return false;
        if (IsFrozenWinterOutdoor(cell))
            return false;

        var p = farmableTilemap.GetCellCenterWorld(cell);
        if (blockedTilemaps != null)
        {
            for (int i = 0; i < blockedTilemaps.Length; i++)
            {
                var map = blockedTilemaps[i];
                if (map != null && map.HasTile(map.WorldToCell(p)))
                    return false;
            }
        }

        obstacles.Clear();
        Physics2D.OverlapBox(p, Vector2.one * .7f, 0, ContactFilter2D.noFilter, obstacles);
        for (int i = 0; i < obstacles.Count; i++)
        {
            var hit = obstacles[i];
            if (hit != null && !hit.isTrigger && hit.GetComponentInParent<PlayerMovement>() == null)
                return false;
        }
        return true;
    }

    public bool CanWater(Vector3Int cell)
    {
        if (IsFrozenWinterOutdoor(cell)) return false;
        return GetState(cell) == SoilState.TilledDry;
    }

    public bool TryHoe(Vector3Int cell)
    {
        if (!CanHoe(cell)) return false;
        Set(cell, SoilState.TilledDry);
        if (weather != null && weather.IsRaining && IsOutdoors(cell) && !IsWinter)
            Set(cell, SoilState.TilledWet);
        return true;
    }

    public bool TryWater(Vector3Int cell)
    {
        if (!CanWater(cell)) return false;
        Set(cell, SoilState.TilledWet);
        return true;
    }

    public static float GetFertilizerGrowthMultiplier(FertilizerType type) => type switch
    {
        FertilizerType.BasicFertilizer => 1.25f,
        FertilizerType.SpeedGro => 1.50f,
        _ => 1f
    };

    public static float GetFertilizerBonusYieldChance(FertilizerType type) =>
        type == FertilizerType.BasicFertilizer ? 0.35f : 0f;

    public static string GetFertilizerDisplayName(FertilizerType type) => type switch
    {
        FertilizerType.BasicFertilizer => "Phân bón cơ bản (+25% tốc độ)",
        FertilizerType.SpeedGro => "Thuốc kích tăng trưởng (+50% tốc độ)",
        _ => ""
    };

    public FertilizerType GetFertilizer(Vector3Int cell) =>
        fertilizers.TryGetValue(cell, out var fert) ? fert : FertilizerType.None;

    public bool IsFertilized(Vector3Int cell) => GetFertilizer(cell) != FertilizerType.None;

    public float GetFertilizerGrowthMultiplier(Vector3Int cell) =>
        GetFertilizerGrowthMultiplier(GetFertilizer(cell));

    /// <summary>Allows fertilizing any tilled soil (dry or wet, before planting or after planting &amp; watering).</summary>
    public bool CanFertilize(Vector3Int cell)
    {
        if (farmableTilemap == null || soilStateTilemap == null) return false;
        if (!IsTilled(cell) || IsFrozenWinterOutdoor(cell) || IsFertilized(cell)) return false;
        return true;
    }

    public bool TryFertilize(Vector3Int cell, FertilizerType type)
    {
        if (type == FertilizerType.None || !CanFertilize(cell)) return false;
        fertilizers[cell] = type;
        RefreshFertilizerVisual(cell);
        SoilChanged?.Invoke(cell);
        FarmDungeon.DungeonPlayer.Instance?.MarkDirty();
        return true;
    }

    public void ClearFertilizer(Vector3Int cell)
    {
        fertilizers.Remove(cell);
        if (fertilizerVisuals.TryGetValue(cell, out var sr))
        {
            fertilizerVisuals.Remove(cell);
            if (sr != null) Destroy(sr.gameObject);
        }
    }

    void RefreshFertilizerVisual(Vector3Int cell)
    {
        var type = GetFertilizer(cell);
        if (type == FertilizerType.None || !IsTilled(cell) || farmableTilemap == null)
        {
            if (fertilizerVisuals.TryGetValue(cell, out var existing))
            {
                fertilizerVisuals.Remove(cell);
                if (existing != null) Destroy(existing.gameObject);
            }
            return;
        }

        if (!fertilizerVisuals.TryGetValue(cell, out var sr) || sr == null)
        {
            var go = new GameObject($"FertilizerOverlay_{cell.x}_{cell.y}");
            go.transform.SetParent(transform, false);
            go.transform.position = farmableTilemap.GetCellCenterWorld(cell);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "MatDat";
            sr.sortingOrder = 4;
            fertilizerVisuals[cell] = sr;
        }

        sr.sprite = GetFertilizerSprite(type);
        sr.enabled = sr.sprite != null;
    }

    Sprite GetFertilizerSprite(FertilizerType type)
    {
        if (type == FertilizerType.BasicFertilizer)
        {
            if (basicFertSprite == null)
                (basicFertTex, basicFertSprite) = CreateSpeckleSprite(new Color(0.55f, 0.80f, 0.30f, 0.92f), new Color(0.85f, 0.78f, 0.35f, 0.88f), 17);
            return basicFertSprite;
        }
        if (type == FertilizerType.SpeedGro)
        {
            if (speedGroSprite == null)
                (speedGroTex, speedGroSprite) = CreateSpeckleSprite(new Color(0.95f, 0.42f, 0.38f, 0.92f), new Color(0.98f, 0.78f, 0.35f, 0.88f), 31);
            return speedGroSprite;
        }
        return null;
    }

    static (Texture2D tex, Sprite spr) CreateSpeckleSprite(Color primary, Color accent, int seed)
    {
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var clear = new Color(0f, 0f, 0f, 0f);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                tex.SetPixel(x, y, clear);

        var coords = new (int x, int y, bool useAccent)[]
        {
            (3, 3, false), (4, 3, false), (11, 4, true), (12, 4, false),
            (6, 7, true), (7, 8, false), (10, 10, false), (11, 10, true),
            (4, 12, true), (5, 11, false), (13, 12, false), (2, 8, false),
            (8, 2, true), (9, 13, false)
        };
        for (int i = 0; i < coords.Length; i++)
        {
            int px = (coords[i].x + (seed % 3)) % 14 + 1;
            int py = (coords[i].y + (seed % 2)) % 14 + 1;
            tex.SetPixel(px, py, coords[i].useAccent ? accent : primary);
        }
        tex.Apply();
        var spr = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
        return (tex, spr);
    }

    void Set(Vector3Int cell, SoilState state)
    {
        cells[cell] = state;
        RefreshAround(cell);
        SoilChanged?.Invoke(cell);
        FarmDungeon.DungeonPlayer.Instance?.MarkDirty();
    }

    void NewDay()
    {
        foreach (var cell in new List<Vector3Int>(cells.Keys))
        {
            if (cells[cell] == SoilState.TilledWet)
                cells[cell] = SoilState.TilledDry;
        }
        Rain();
        RefreshAll();
        foreach (var cell in cells.Keys) SoilChanged?.Invoke(cell);
        FarmDungeon.DungeonPlayer.Instance?.MarkDirty();
    }

    void OnSeasonChanged(SeasonType newSeason)
    {
        if (newSeason == SeasonType.Winter)
        {
            // Outdoor soil freezes under snow and loses wet status; Greenhouse soil stays intact.
            foreach (var cell in new List<Vector3Int>(cells.Keys))
            {
                if (IsOutdoors(cell) && cells[cell] == SoilState.TilledWet)
                    cells[cell] = SoilState.TilledDry;
            }
        }
        RefreshAll();
    }

    void Rain()
    {
        if (weather == null || !weather.IsRaining || IsWinter) return;
        foreach (var cell in new List<Vector3Int>(cells.Keys))
            if (IsOutdoors(cell) && !IsFrozenWinterOutdoor(cell) && !IsWet(cell))
                Set(cell, SoilState.TilledWet);
    }

    public void RefreshAll()
    {
        if (soilStateTilemap == null) return;
        foreach (var cell in cells.Keys)
            Refresh(cell);
    }

    void RefreshAround(Vector3Int cell)
    {
        for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
                Refresh(cell + new Vector3Int(x, y, 0));
    }

    void Refresh(Vector3Int cell)
    {
        if (soilStateTilemap == null) return;
        if (!IsTilled(cell))
        {
            soilStateTilemap.SetTile(cell, null);
            return;
        }

        bool frozenSnow = IsFrozenWinterOutdoor(cell);
        bool wet = !frozenSnow && GetState(cell) == SoilState.TilledWet;

        TileBase[] tiles = null;
        if (settings != null)
        {
            if (frozenSnow && settings.snowTiles != null && settings.snowTiles.Length > 0)
                tiles = settings.snowTiles;
            else if (wet && settings.wetTiles != null && settings.wetTiles.Length > 0)
                tiles = settings.wetTiles;
            else if (settings.dryTiles != null && settings.dryTiles.Length > 0)
                tiles = settings.dryTiles;
        }

        TileBase chosen = tilledSoilTile;
        if (tiles != null)
        {
            if (tiles.Length == 16)
            {
                int cardinal = 0;
                for (int i = 0; i < 4; i++)
                    if (IsTilled(cell + Neighbors[i])) cardinal |= 1 << i;
                chosen = tiles[cardinal] ?? tilledSoilTile;
            }
            else if (tiles.Length == 256)
            {
                int mask = 0;
                for (int i = 0; i < 8; i++)
                    if (IsTilled(cell + Neighbors[i])) mask |= 1 << i;
                chosen = tiles[mask] ?? tilledSoilTile;
            }
            else if (tiles.Length > 0)
            {
                chosen = tiles[0] ?? tilledSoilTile;
            }
        }

        soilStateTilemap.SetTile(cell, chosen);
    }

    public List<SoilCellRecord> CaptureSoil()
    {
        var list = new List<SoilCellRecord>(cells.Count);
        foreach (var pair in cells)
            list.Add(new SoilCellRecord { cell = pair.Key, state = pair.Value, fertilizer = GetFertilizer(pair.Key) });
        return list;
    }

    public List<Vector3Int> CaptureTilledCells() => new List<Vector3Int>(cells.Keys);

    public void RestoreSoil(List<SoilCellRecord> saved)
    {
        EnsureFarmZonesBound();
        cells.Clear();
        fertilizers.Clear();
        foreach (var kv in fertilizerVisuals)
            if (kv.Value != null) Destroy(kv.Value.gameObject);
        fertilizerVisuals.Clear();
        if (soilStateTilemap == null) return;
        soilStateTilemap.ClearAllTiles();
        if (saved != null)
        {
            foreach (var record in saved)
            {
                if (record != null && record.state != SoilState.Untilled && farmableTilemap != null && farmableTilemap.HasTile(record.cell))
                {
                    var state = record.state;
                    if (IsFrozenWinterOutdoor(record.cell) && state == SoilState.TilledWet)
                        state = SoilState.TilledDry;
                    cells[record.cell] = state;
                    if (record.fertilizer != FertilizerType.None && !IsFrozenWinterOutdoor(record.cell))
                    {
                        fertilizers[record.cell] = record.fertilizer;
                        RefreshFertilizerVisual(record.cell);
                    }
                }
            }
        }
        RefreshAll();
    }

    public void RestoreTilledCells(List<Vector3Int> saved)
    {
        var list = new List<SoilCellRecord>();
        if (saved != null)
            foreach (var p in saved)
                list.Add(new SoilCellRecord { cell = p, state = SoilState.TilledDry });
        RestoreSoil(list);
    }

    public void OnCropRemoved(Vector3Int cell) => ClearFertilizer(cell);
    public void CancelRevertTimer(Vector3Int cell) { }
}

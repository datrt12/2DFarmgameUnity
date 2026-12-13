// ============================================================================
// [CHỨC NĂNG]: Đồng bộ Hình ảnh 4 Mùa Vung1
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Chuyển đổi bộ sprite/tilemap môi trường theo mùa Xuân–Hè–Thu–Đông.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Event-driven four-season visual controller for the Farm scene (Vung1).
/// Zero Update() polling and zero per-frame allocations; updates only on scene start or SeasonChanged.
/// Greenhouse tiles use distinct TileBase assets and are never swapped to Winter snow.
/// </summary>
[DisallowMultipleComponent]
public sealed class FarmSeasonController : MonoBehaviour
{
    public FarmSeasonLibrary library;

    [Header("Scene Tilemaps")]
    public Tilemap backgroundMap;
    public Tilemap outdoorGroundMap;
    public Tilemap pathMap;
    public Tilemap detailMap;
    public Tilemap waterMap;

    [Header("Linked Systems")]
    public FarmSoilManager soilManager;

    [Header("Seasonal Props & Vegetation")]
    public List<FarmSeasonSpriteBinding> bindings = new();

    [SerializeField] private int appliedSeasonIndex = 0;

    private FarmGameTime clock;

    public SeasonType AppliedSeason => (SeasonType)Mathf.Clamp(appliedSeasonIndex, 0, 3);

    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    private void OnEnable() => ConnectAndSync();
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start() => ConnectAndSync();

    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable()
    {
        if (clock != null)
        {
            clock.SeasonChanged -= ApplySeason;
            clock = null;
        }
    }

    private void ConnectAndSync()
    {
        if (clock == null && FarmGameTime.Instance != null)
        {
            clock = FarmGameTime.Instance;
            clock.SeasonChanged += ApplySeason;
        }

        if (library != null)
        {
            var season = clock != null ? clock.Season : AppliedSeason;
            ApplySeason(season);
        }
    }

    public void ApplySeason(SeasonType season)
    {
        if (library == null) return;
        int targetIndex = Mathf.Clamp((int)season, 0, 3);

        SwapTilemapGroup(backgroundMap, library.backgroundSwaps, targetIndex);
        SwapTilemapGroup(outdoorGroundMap, library.outdoorGroundSwaps, targetIndex);
        SwapTilemapGroup(detailMap, library.detailSwaps, targetIndex);

        if (pathMap != null && library.pathColors != null && targetIndex < library.pathColors.Length)
            pathMap.color = library.pathColors[targetIndex];

        if (waterMap != null && library.waterColors != null && targetIndex < library.waterColors.Length)
            waterMap.color = library.waterColors[targetIndex];

        int count = bindings.Count;
        for (int i = 0; i < count; i++)
        {
            var b = bindings[i];
            if (b == null || b.renderer == null) continue;
            if (b.styleIndex < 0 || b.styleIndex >= library.spriteStyles.Count) continue;
            var sprites = library.spriteStyles[b.styleIndex].sprites;
            if (sprites != null && targetIndex < sprites.Length && sprites[targetIndex] != null)
                b.renderer.sprite = sprites[targetIndex];
        }

        appliedSeasonIndex = targetIndex;

        ForestTree.ApplySeasonToAll(season);

        if (soilManager != null)
            soilManager.RefreshAll();
    }

    private void SwapTilemapGroup(Tilemap map, List<FarmSeasonTileSwap> swaps, int targetIndex)
    {
        if (map == null || swaps == null || swaps.Count == 0) return;

        for (int i = 0; i < swaps.Count; i++)
        {
            var swap = swaps[i];
            if (swap == null || swap.tiles == null || swap.tiles.Length <= targetIndex) continue;
            var next = swap.tiles[targetIndex];
            if (next == null) continue;

            // Swap from the currently applied season tile (and any stale season tile) to the target tile.
            for (int prevIdx = 0; prevIdx < swap.tiles.Length; prevIdx++)
            {
                if (prevIdx == targetIndex) continue;
                var prev = swap.tiles[prevIdx];
                if (prev != null && prev != next)
                    map.SwapTile(prev, next);
            }
        }
    }
}

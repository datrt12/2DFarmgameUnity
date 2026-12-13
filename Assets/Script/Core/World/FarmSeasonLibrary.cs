// ============================================================================
// [CHỨC NĂNG]: FarmSeasonLibrary — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[Serializable]
public sealed class FarmSeasonSpriteStyle
{
    public string key;
    public Sprite[] sprites = new Sprite[4]; // 0=Spring, 1=Summer, 2=Autumn, 3=Winter
}

[Serializable]
public sealed class FarmSeasonTileSwap
{
    public string key;
    public TileBase[] tiles = new TileBase[4]; // 0=Spring, 1=Summer, 2=Autumn, 3=Winter
}

[Serializable]
public sealed class FarmSeasonSpriteBinding
{
    public SpriteRenderer renderer;
    public int styleIndex;
}

/// <summary>
/// Data-driven seasonal visual library for Vung1 farm environment.
/// Holds all four-season TileBase swaps and vegetation/prop Sprite variants.
/// </summary>
[CreateAssetMenu(fileName = "FarmSeasonLibrary", menuName = "FarmGame/Farm Season Library")]
public sealed class FarmSeasonLibrary : ScriptableObject
{
    [Header("Sprite Styles (0=Spring, 1=Summer, 2=Autumn, 3=Winter)")]
    public List<FarmSeasonSpriteStyle> spriteStyles = new();

    [Header("Tilemap Swaps (Outdoor Only)")]
    public List<FarmSeasonTileSwap> backgroundSwaps = new();
    public List<FarmSeasonTileSwap> outdoorGroundSwaps = new();
    public List<FarmSeasonTileSwap> detailSwaps = new();

    [Header("Seasonal Tints")]
    public Color[] pathColors =
    {
        new Color(1.00f, 0.98f, 0.94f, 1f), // Spring
        new Color(1.00f, 0.97f, 0.90f, 1f), // Summer
        new Color(0.95f, 0.84f, 0.72f, 1f), // Autumn
        new Color(0.84f, 0.90f, 0.96f, 1f)  // Winter
    };

    public Color[] waterColors =
    {
        new Color(0.82f, 0.95f, 1.00f, 1f), // Spring
        new Color(0.76f, 0.94f, 1.00f, 1f), // Summer
        new Color(0.76f, 0.88f, 0.94f, 1f), // Autumn
        new Color(0.85f, 0.93f, 1.00f, 1f)  // Winter
    };

    public int FindStyleIndex(string key)
    {
        for (int i = 0; i < spriteStyles.Count; i++)
            if (spriteStyles[i] != null && spriteStyles[i].key == key)
                return i;
        return -1;
    }
}

// ============================================================================
// [CHỨC NĂNG]: FarmingSettings — Hệ thống Canh tác Nông nghiệp
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Canh tác Nông nghiệp trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using UnityEngine.Tilemaps;
[CreateAssetMenu(menuName="FarmGame/Farming Settings")]
public sealed class FarmingSettings : ScriptableObject
{
    [Min(1)] public int waterCapacity=20;
    [Min(1)] public float wetGrowthMultiplier=1.1f;
    public ItemData wateringCan;
    public Sprite[] canLevels;
    public Sprite pouringCanSprite;
    public TileBase[] dryTiles,wetTiles,snowTiles;
    public Sprite bubble,tail;
    public TMPro.TMP_SpriteAsset noticeIcons;
    public AudioClip wateringSound,refillSound;
    [Range(0,1)] public float dailyRainChance=.2f;
    public int weatherSeed=271828;
}

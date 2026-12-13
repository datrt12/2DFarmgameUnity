// ============================================================================
// [CHỨC NĂNG]: TownSeasonLibrary — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[Serializable] public class TownSeasonStyle
{
    public string key;
    public Sprite[] sprites = new Sprite[4];
}
[Serializable] public class TownSeasonBinding
{
    public SpriteRenderer target;
    public int style;
    public Vector2 region;
    public Vector3 feet;
}
[CreateAssetMenu(menuName="FarmGame/Town Season Library")]
public class TownSeasonLibrary : ScriptableObject
{
    public List<TownSeasonStyle> styles = new();
    public TileBase[] ground = new TileBase[4];
    public Color[] groundColors = {Color.white,Color.white,new Color(1,.86f,.62f),Color.white};
    public Color[] roadColors = {Color.white,Color.white,new Color(.96f,.86f,.75f),new Color(.8f,.85f,.88f)};
}

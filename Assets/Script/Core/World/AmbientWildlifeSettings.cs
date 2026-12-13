// ============================================================================
// [CHỨC NĂNG]: AmbientWildlifeSettings — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using System;
using UnityEngine;

public enum AmbientWildlifeMotion { Ground, Bird, Butterfly }

[CreateAssetMenu(menuName = "FarmGame/Ambient Wildlife", fileName = "AmbientWildlife")]
public sealed class AmbientWildlifeSettings : ScriptableObject
{
    public string[] outdoorScenes = { "Vung1", "Vung2" };
    [Min(1)] public int maxAnimals = 8;
    public Vector2 encounterInterval = new Vector2(6, 13);
    public Vector2 lifetime = new Vector2(22, 38);
    public AmbientWildlifeSpecies[] species;
}

[Serializable]
public sealed class AmbientWildlifeSpecies
{
    public string animalName;
    public AmbientWildlifeMotion motion;
    [Min(1)] public int weight = 1;
    [Min(1)] public int maxAlive = 3;
    public Vector2 speed = new Vector2(1, 2);
    public float framesPerSecond = 9;
    // Source sheet was imported at 100 PPU; the world uses 16 pixels per unit.
    public float scale = 3.125f;
    public Sprite[] movingFrames;
    public Sprite[] idleFrames;
    [Tooltip("The bird sheet faces left; other animals may face right.")]
    public bool framesFaceLeft;
    [Header("Bird landing and feeding")]
    public bool canLand;
    [Range(0, 1)] public float landingChance = .85f;
    public Sprite[] landingFrames;
    public Sprite[] foragingFrames;
    public Vector2 forageDuration = new Vector2(4, 7);
    [Min(.2f)] public float landingDuration = 1.25f;
    [Min(.2f)] public float takeoffDuration = 1.1f;
    [Min(.5f)] public float flightHeight = 1.5f;
}

// ============================================================================
// [CHỨC NĂNG]: FarmDayNightPalette — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using UnityEngine;

/// <summary>RGB light multipliers, not translucent paint. Black pixels always stay black.</summary>
public static class FarmDayNightPalette
{
    private static readonly float[] Hours = { 0, 4, 5, 6, 7, 8, 15, 17, 18, 19, 20, 22, 24 };
    private static readonly Color[] Light = {
        new Color(.43f, .49f, .72f), new Color(.43f, .49f, .72f),
        new Color(.58f, .60f, .79f), new Color(.88f, .80f, .82f),
        new Color(1f, .95f, .90f), Color.white, Color.white,
        new Color(1f, .91f, .80f), new Color(.95f, .78f, .72f),
        new Color(.73f, .66f, .78f), new Color(.54f, .56f, .77f),
        new Color(.43f, .49f, .72f), new Color(.43f, .49f, .72f)
    };

    public static Color Evaluate(float hour)
    {
        if (float.IsNaN(hour) || float.IsInfinity(hour)) return Color.white;
        hour = Mathf.Repeat(hour, 24);
        for (int i = 1; i < Hours.Length; i++)
            if (hour <= Hours[i])
                return Color.Lerp(Light[i - 1], Light[i], Mathf.SmoothStep(0, 1,
                    Mathf.InverseLerp(Hours[i - 1], Hours[i], hour)));
        return Light[0];
    }

    public static float WindowStrength(float hour)
    {
        hour = Mathf.Repeat(hour, 24);
        return hour < 12 ? 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(5, 7, hour))
            : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(17, 20, hour));
    }
}

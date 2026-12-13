// ============================================================================
// [CHỨC NĂNG]: PlayerExperience — Giao diện HUD Thông tin Người chơi
// [MODULE]:    Assets/Script/Core/HUD/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Giao diện HUD Thông tin Người chơi trong dự án FarmGame.
// ============================================================================
using System;
using UnityEngine;
using FarmDungeon;

/// <summary>Progress stored in the existing atomic player snapshot. No separate save file.</summary>
public static class PlayerExperience
{
    public static event Action Changed;
    public static int Total => DungeonPlayer.Instance?.Data?.experience ?? 0;
    public static int Level => Mathf.FloorToInt(Mathf.Sqrt(Total / 100f)) + 1;
    public static int Floor(int level) => (level - 1) * (level - 1) * 100;
    public static int Current => Total - Floor(Level);
    public static int Required => Floor(Level + 1) - Floor(Level);
    public static void NotifyLoaded() => Changed?.Invoke();
    public static void Add(int amount)
    {
        var p = DungeonPlayer.Instance;
        if (amount <= 0 || p == null || !p.Ready || p.Data == null) return;
        p.Data.experience = (int)Math.Min(100000000L, (long)p.Data.experience + amount);
        p.MarkDirty(); Changed?.Invoke();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Changed = null;
}


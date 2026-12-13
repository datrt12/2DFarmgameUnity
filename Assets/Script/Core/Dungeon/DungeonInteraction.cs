// ============================================================================
// [CHỨC NĂNG]: DungeonInteraction — Hệ thống Hầm ngục 100 Tầng & Chiến đấu
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hầm ngục 100 Tầng & Chiến đấu trong dự án FarmGame.
// ============================================================================
using UnityEngine;

namespace FarmDungeon
{
    public static class DungeonInteraction
    {
        static int consumed=-1;
        public static bool Consumed=>consumed==Time.frameCount;
        public static void Consume()=>consumed=Time.frameCount;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void Reset()=>consumed=-1;
    }
}

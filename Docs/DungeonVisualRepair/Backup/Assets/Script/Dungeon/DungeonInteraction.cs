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

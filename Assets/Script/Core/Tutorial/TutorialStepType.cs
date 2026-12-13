// ============================================================================
// [CHỨC NĂNG]: Định nghĩa các bước Hướng dẫn Tân thủ
// [MODULE]:    Assets/Script/Core/Tutorial/
// [MÔ TẢ]:     Liệt kê 8 mục hướng dẫn theo thứ tự và hằng số đường dẫn Scene hướng dẫn.
// ============================================================================
namespace FarmGame.Tutorial
{
    public enum TutorialStepType
    {
        Movement = 0,
        Items = 1,
        TreeChopping = 2,
        Farming = 3,
        Fishing = 4,
        MapAndInventory = 5,
        MiningOre = 6,
        CombatAndRecovery = 7
    }

    public static class TutorialConstants
    {
        public const string TutorialScenePath = "Assets/Scenes/TutorialIntro.unity";
        public const string TutorialSceneName = "TutorialIntro";
        public const string TutorialSpawnID = "tutorial-entry";
        public const string FarmScenePath = "Assets/Vung1.unity";
        public const string FarmStartSpawnID = "farm-start";
        public static readonly UnityEngine.Vector3 DefaultFarmStartPosition = new UnityEngine.Vector3(-6.35f, 2.8f, 0f);
        public const int TotalSteps = 8;
    }
}

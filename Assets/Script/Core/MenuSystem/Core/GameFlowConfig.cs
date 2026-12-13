// ============================================================================
// [CHỨC NĂNG]: GameFlowConfig — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using UnityEngine.Audio;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Central ScriptableObject holding editable game title, scene paths, Cozy Harvest UI kit sprites,
    /// cursor textures, AudioMixer, and UI sound effects. Loaded from Resources/MenuSystem/GameFlowConfig.
    /// </summary>
    [CreateAssetMenu(fileName = "GameFlowConfig", menuName = "FarmGame/Menu System/Game Flow Config")]
    public sealed class GameFlowConfig : ScriptableObject
    {
        private static GameFlowConfig cached;

        [Header("Game Identity")]
        public string gameTitleVi = "NÔNG TRẠI VUI VẺ";
        public string gameTitleEn = "HARVEST VALLEY";
        public string versionLabel = "v1.0";

        [Header("Scene Paths")]
        public string mainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        public string mainMenuSceneName = "MainMenu";
        public string tutorialScenePath = "Assets/Scenes/TutorialIntro.unity";
        public string firstGameplayScenePath = "Assets/Vung1.unity";

        [Header("Cozy Harvest UI Kit Sprites")]
        public Sprite panel;
        public Sprite inset;
        public Sprite tooltip;
        public Sprite focusFrame;
        public Sprite separatorH;
        public Sprite separatorV;
        public Sprite buttonNormal;
        public Sprite buttonHover;
        public Sprite buttonPressed;
        public Sprite buttonDisabled;
        public Sprite accentButtonNormal;
        public Sprite accentButtonHover;
        public Sprite accentButtonPressed;
        public Sprite dangerButtonNormal;
        public Sprite dangerButtonHover;
        public Sprite dangerButtonPressed;
        public Sprite closeNormal;
        public Sprite closeHover;
        public Sprite closePressed;
        public Sprite tabSelected;
        public Sprite tabUnselected;
        public Sprite tabHover;
        public Sprite tabDisabled;
        public Sprite checkboxOn;
        public Sprite checkboxOff;
        public Sprite toggleOn;
        public Sprite toggleOff;
        public Sprite radioOn;
        public Sprite radioOff;
        public Sprite sliderGrabberNormal;
        public Sprite sliderGrabberHover;
        public Sprite barFill;
        public Sprite scrollThumbNormal;
        public Sprite scrollThumbHover;
        public Sprite scrollThumbPressed;
        public Sprite slot;
        public Sprite slotHover;
        public Sprite slotSelected;
        public Sprite arrowLeft;
        public Sprite arrowRight;
        public Sprite arrowUp;
        public Sprite arrowDown;

        [Header("Decorative & HUD Icons")]
        public Sprite coinIcon;
        public Sprite wheatIcon;
        public Sprite leafIcon;
        public Sprite hoeIcon;
        public Sprite clockIcon;
        public Sprite parchmentPanel;
        public Sprite walnutFrame;

        [Header("Main Menu Redesign Assets")]
        public Sprite logoWoodPlaque;
        public Sprite logoScrollRibbon;
        public Sprite menuWoodFrame;
        public Sprite logoStarIcon;
        public Sprite logoSmallStarIcon;
        public Sprite logoSunflowerIcon;
        public Sprite logoPumpkinIcon;
        public Sprite logoOakLeafIcon;
        public Sprite logoMapleLeafIcon;
        public Sprite logoStartIcon;
        public Sprite logoLoadIcon;
        public Sprite logoExitIcon;

        [Header("Cozy Harvest Cursors")]
        public Texture2D cursorNormal;
        public Texture2D cursorHover;
        public Texture2D cursorPressed;

        [Header("Audio")]
        public AudioMixer audioMixer;
        public AudioClip menuBgm;
        public AudioClip sfxHover;
        public AudioClip sfxClick;
        public AudioClip sfxOpen;
        public AudioClip sfxClose;
        public AudioClip sfxConfirm;
        public AudioClip sfxCancel;
        public AudioClip sfxSave;
        public AudioClip sfxError;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => cached = null;

        public static GameFlowConfig Load()
        {
            if (cached == null) cached = Resources.Load<GameFlowConfig>("MenuSystem/GameFlowConfig");
            return cached;
        }

        public string GetLocalizedTitle()
        {
            return LocalizationManager.CurrentLanguage == GameLanguage.English
                ? (string.IsNullOrEmpty(gameTitleEn) ? LocalizationManager.Get("game.title") : gameTitleEn)
                : (string.IsNullOrEmpty(gameTitleVi) ? LocalizationManager.Get("game.title") : gameTitleVi);
        }
    }
}

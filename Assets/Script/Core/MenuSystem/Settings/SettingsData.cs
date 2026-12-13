// ============================================================================
// [CHỨC NĂNG]: SettingsData — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using System;
using UnityEngine;

namespace FarmGame.MenuSystem
{
    [Serializable]
    public sealed class SettingsData
    {
        public int version = 1;

        // Audio (0..1 linear)
        public float masterVolume = 0.85f;
        public float musicVolume = 0.70f;
        public float sfxVolume = 0.85f;
        public float ambientVolume = 0.75f;
        public float uiVolume = 0.80f;
        public bool muteAll = false;

        // Display
        public int fullScreenMode = (int)FullScreenMode.FullScreenWindow;
        public int resolutionWidth = 1920;
        public int resolutionHeight = 1080;
        public uint refreshRateNumerator = 60;
        public uint refreshRateDenominator = 1;
        public bool vSync = true;
        public int fpsLimit = 60; // -1 = Unlimited

        // Language
        public string languageCode = "vi";

        // Gameplay
        public bool showTooltips = true;
        public bool showFps = false;
        public float uiScale = 1.0f;

        // Keybindings (UnityEngine.InputSystem.Key enum names)
        public string maniaKey0 = "D";
        public string maniaKey1 = "F";
        public string maniaKey2 = "J";
        public string maniaKey3 = "K";
        public string skillsMenuKey = "K";

        public SettingsData Clone()
        {
            return (SettingsData)MemberwiseClone();
        }

        public static SettingsData CreateDefault()
        {
            var current = Screen.currentResolution;
            uint num = current.refreshRateRatio.numerator > 0 ? current.refreshRateRatio.numerator : 60u;
            uint den = current.refreshRateRatio.denominator > 0 ? current.refreshRateRatio.denominator : 1u;
            return new SettingsData
            {
                version = 1,
                masterVolume = 0.85f,
                musicVolume = 0.70f,
                sfxVolume = 0.85f,
                ambientVolume = 0.75f,
                uiVolume = 0.80f,
                muteAll = false,
                fullScreenMode = (int)FullScreenMode.FullScreenWindow,
                resolutionWidth = current.width > 0 ? current.width : 1920,
                resolutionHeight = current.height > 0 ? current.height : 1080,
                refreshRateNumerator = num,
                refreshRateDenominator = den,
                vSync = true,
                fpsLimit = 60,
                languageCode = "vi",
                showTooltips = true,
                showFps = false,
                uiScale = 1.0f,
                maniaKey0 = "D",
                maniaKey1 = "F",
                maniaKey2 = "J",
                maniaKey3 = "K",
                skillsMenuKey = "K"
            };
        }

        public void Clamp()
        {
            masterVolume = Mathf.Clamp01(masterVolume);
            musicVolume = Mathf.Clamp01(musicVolume);
            sfxVolume = Mathf.Clamp01(sfxVolume);
            ambientVolume = Mathf.Clamp01(ambientVolume);
            uiVolume = Mathf.Clamp01(uiVolume);
            if (resolutionWidth < 640) resolutionWidth = 1280;
            if (resolutionHeight < 480) resolutionHeight = 720;
            if (refreshRateDenominator == 0) refreshRateDenominator = 1;
            if (refreshRateNumerator == 0) refreshRateNumerator = 60;
            uiScale = Mathf.Clamp(uiScale, 0.85f, 1.15f);
            if (languageCode != "en" && languageCode != "vi") languageCode = "vi";
            if (fullScreenMode != (int)FullScreenMode.ExclusiveFullScreen &&
                fullScreenMode != (int)FullScreenMode.Windowed &&
                fullScreenMode != (int)FullScreenMode.FullScreenWindow)
            {
                fullScreenMode = (int)FullScreenMode.FullScreenWindow;
            }

            maniaKey0 = KeybindingUtils.SerializeKey(KeybindingUtils.ParseKey(maniaKey0, KeybindingUtils.DefaultManiaKeys[0]), KeybindingUtils.DefaultManiaKeys[0]);
            maniaKey1 = KeybindingUtils.SerializeKey(KeybindingUtils.ParseKey(maniaKey1, KeybindingUtils.DefaultManiaKeys[1]), KeybindingUtils.DefaultManiaKeys[1]);
            maniaKey2 = KeybindingUtils.SerializeKey(KeybindingUtils.ParseKey(maniaKey2, KeybindingUtils.DefaultManiaKeys[2]), KeybindingUtils.DefaultManiaKeys[2]);
            maniaKey3 = KeybindingUtils.SerializeKey(KeybindingUtils.ParseKey(maniaKey3, KeybindingUtils.DefaultManiaKeys[3]), KeybindingUtils.DefaultManiaKeys[3]);
            skillsMenuKey = KeybindingUtils.SerializeKey(KeybindingUtils.ParseKey(skillsMenuKey, KeybindingUtils.DefaultSkillsMenuKey), KeybindingUtils.DefaultSkillsMenuKey);
        }

        public string GetManiaKeyName(int lane) => lane switch
        {
            0 => maniaKey0,
            1 => maniaKey1,
            2 => maniaKey2,
            3 => maniaKey3,
            _ => maniaKey0
        };

        public void SetManiaKeyName(int lane, string keyName)
        {
            switch (lane)
            {
                case 0: maniaKey0 = keyName; break;
                case 1: maniaKey1 = keyName; break;
                case 2: maniaKey2 = keyName; break;
                case 3: maniaKey3 = keyName; break;
            }
        }

        /// <summary>Assigns a mania lane key and swaps if another mania lane already uses that key.</summary>
        public void RebindManiaLane(int lane, UnityEngine.InputSystem.Key newKey)
        {
            if (lane < 0 || lane > 3) return;
            string nextName = KeybindingUtils.SerializeKey(newKey, KeybindingUtils.DefaultManiaKeys[lane]);
            string prevName = GetManiaKeyName(lane);
            for (int i = 0; i < 4; i++)
            {
                if (i != lane && string.Equals(GetManiaKeyName(i), nextName, StringComparison.OrdinalIgnoreCase))
                {
                    SetManiaKeyName(i, prevName);
                    break;
                }
            }
            SetManiaKeyName(lane, nextName);
        }

        public void ResetKeybindingsToDefault()
        {
            maniaKey0 = "D";
            maniaKey1 = "F";
            maniaKey2 = "J";
            maniaKey3 = "K";
            skillsMenuKey = "K";
        }
    }
}

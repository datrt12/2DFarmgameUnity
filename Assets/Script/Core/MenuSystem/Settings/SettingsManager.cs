// ============================================================================
// [CHỨC NĂNG]: Quản lý Cài đặt Hệ thống
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Lưu/tải và áp dụng âm lượng AudioMixer, độ phân giải màn hình, chế độ cửa sổ và phím bấm.
// ============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

namespace FarmGame.MenuSystem
{
    public readonly struct DisplaySnapshot
    {
        public readonly int Width;
        public readonly int Height;
        public readonly FullScreenMode Mode;
        public readonly RefreshRate RefreshRate;
        public readonly bool VSync;
        public readonly int FpsLimit;

        public DisplaySnapshot(int w, int h, FullScreenMode mode, RefreshRate rr, bool vsync, int fps)
        {
            Width = w;
            Height = h;
            Mode = mode;
            RefreshRate = rr;
            VSync = vsync;
            FpsLimit = fps;
        }
    }

    /// <summary>
    /// Persistent independent settings manager (AudioMixer, Display Mode/Resolution/Refresh/VSync/FPS,
    /// Language, and connected Gameplay toggles). Stored in Application.persistentDataPath/settings.json.
    /// </summary>
    [DefaultExecutionOrder(-1500)]
    public sealed class SettingsManager : MonoBehaviour
    {
        public static SettingsManager Instance { get; private set; }

        public const string ParamMaster = "MasterVolume";
        public const string ParamMusic = "MusicVolume";
        public const string ParamSFX = "SFXVolume";
        public const string ParamAmbient = "AmbientVolume";
        public const string ParamUI = "UIVolume";

        public SettingsData Current { get; private set; }
        public AudioMixer Mixer { get; private set; }

        public static bool TooltipsEnabled => Instance == null || Instance.Current == null || Instance.Current.showTooltips;
        public static float MenuUiScale => Instance != null && Instance.Current != null ? Instance.Current.uiScale : 1f;

        public static UnityEngine.InputSystem.Key GetManiaKey(int lane)
        {
            int idx = Mathf.Clamp(lane, 0, 3);
            var fallback = KeybindingUtils.DefaultManiaKeys[idx];
            if (Instance == null || Instance.Current == null) return fallback;
            return KeybindingUtils.ParseKey(Instance.Current.GetManiaKeyName(idx), fallback);
        }

        public static UnityEngine.InputSystem.Key GetSkillsMenuKey()
        {
            if (Instance == null || Instance.Current == null) return KeybindingUtils.DefaultSkillsMenuKey;
            return KeybindingUtils.ParseKey(Instance.Current.skillsMenuKey, KeybindingUtils.DefaultSkillsMenuKey);
        }

        public static event Action<SettingsData> OnSettingsApplied;

        private Canvas fpsCanvas;
        private TMP_Text fpsText;
        private float fpsTimer;
        private int fpsFrames;

        public static string SettingsFilePath => Path.Combine(Application.persistentDataPath, "settings.json");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            OnSettingsApplied = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            EnsureInstance();
        }

        public static SettingsManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("SettingsManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<SettingsManager>();
            return Instance;
        }

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadMixer();
            LoadFromDisk();
            ApplyAll(applyDisplay: !Application.isEditor);
        }

        // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
        private void Start()
        {
            // AudioMixer.SetFloat is guaranteed to stick after Awake in Unity 6.
            ApplyAudio();  // Áp dụng mức âm lượng Master/BGM/SFX lên AudioMixer
            RouteSceneAudioSources();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
        {
            ApplyAudio();  // Áp dụng mức âm lượng Master/BGM/SFX lên AudioMixer
            RouteSceneAudioSources();
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (Current == null || !Current.showFps)
            {
                if (fpsCanvas != null && fpsCanvas.gameObject.activeSelf)
                    fpsCanvas.gameObject.SetActive(false);
                return;
            }

            EnsureFpsOverlay();
            if (!fpsCanvas.gameObject.activeSelf) fpsCanvas.gameObject.SetActive(true);
            fpsFrames++;
            fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer >= 0.35f)
            {
                int fps = Mathf.RoundToInt(fpsFrames / fpsTimer);
                if (fpsText != null) fpsText.text = $"{fps} FPS";
                fpsFrames = 0;
                fpsTimer = 0f;
            }
        }

        private void LoadMixer()
        {
            var config = GameFlowConfig.Load();
            if (config != null && config.audioMixer != null)
                Mixer = config.audioMixer;
            if (Mixer == null)
                Mixer = Resources.Load<AudioMixer>("MenuSystem/GameAudioMixer");
        }

        public AudioMixerGroup FindMixerGroup(string groupName)
        {
            if (Mixer == null) LoadMixer();
            if (Mixer == null) return null;
            var groups = Mixer.FindMatchingGroups(groupName);
            return groups != null && groups.Length > 0 ? groups[0] : null;
        }

        public void RouteSceneAudioSources()
        {
            if (Mixer == null) LoadMixer();
            if (Mixer == null) return;
            var musicGroup = FindMixerGroup("Music");
            var sfxGroup = FindMixerGroup("SFX");
            var sources = FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var src in sources)
            {
                if (src == null || src.outputAudioMixerGroup != null) continue;
                string n = src.gameObject.name.ToLowerInvariant();
                if (n.Contains("bgm") || n.Contains("music") || src.loop)
                    src.outputAudioMixerGroup = musicGroup;
                else
                    src.outputAudioMixerGroup = sfxGroup;
            }
        }

        public void LoadFromDisk()
        {
            Current = SettingsData.CreateDefault();
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    string json = File.ReadAllText(SettingsFilePath, Encoding.UTF8);
                    var loaded = JsonUtility.FromJson<SettingsData>(json);
                    if (loaded != null)
                    {
                        loaded.Clamp();
                        Current = loaded;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SettingsManager] Failed to load settings, using defaults: {e.Message}");
            }
        }

        public bool SaveToDisk()
        {
            if (Current == null) return false;
            Current.Clamp();
            try
            {
                string path = SettingsFilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp = path + ".tmp";
                string json = JsonUtility.ToJson(Current, true);
                File.WriteAllText(tmp, json, Encoding.UTF8);
                if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
                else File.Move(tmp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SettingsManager] Failed to save settings: {e.Message}");
                return false;
            }
        }

        public void ApplyAll(bool applyDisplay = true)
        {
            if (Current == null) Current = SettingsData.CreateDefault();
            Current.Clamp();
            ApplyAudio();  // Áp dụng mức âm lượng Master/BGM/SFX lên AudioMixer
            ApplyLanguage();  // Đồng bộ ngôn ngữ sang LocalizationManager
            if (applyDisplay) ApplyDisplayFromCurrent();
            ApplyGameplay();
            OnSettingsApplied?.Invoke(Current);
        }

        public void ApplyAudio()
        {
            if (Current == null) return;
            if (Mixer == null) LoadMixer();

            float effectiveMaster = Current.muteAll ? 0f : Current.masterVolume;
            AudioListener.volume = effectiveMaster;

            if (Mixer != null)
            {
                SetMixerVolume(ParamMaster, effectiveMaster);
                SetMixerVolume(ParamMusic, Current.muteAll ? 0f : Current.musicVolume);
                SetMixerVolume(ParamSFX, Current.muteAll ? 0f : Current.sfxVolume);
                SetMixerVolume(ParamAmbient, Current.muteAll ? 0f : Current.ambientVolume);
                SetMixerVolume(ParamUI, Current.muteAll ? 0f : Current.uiVolume);
            }
        }

        private void SetMixerVolume(string param, float linear01)
        {
            if (Mixer == null) return;
            float db = linear01 <= 0.0001f ? -80f : Mathf.Log10(Mathf.Clamp(linear01, 0.0001f, 1f)) * 20f;
            Mixer.SetFloat(param, db);
        }

        public void ApplyLanguage()
        {
            if (Current == null) return;
            LocalizationManager.SetLanguageByCode(Current.languageCode, notify: true);
        }

        public void ApplyGameplay()
        {
            if (Current == null) return;
            if (fpsCanvas != null) fpsCanvas.gameObject.SetActive(Current.showFps);
            OnSettingsApplied?.Invoke(Current);
        }

        public DisplaySnapshot CaptureCurrentDisplaySnapshot()
        {
            var cur = Screen.currentResolution;
            return new DisplaySnapshot(
                Screen.width > 0 ? Screen.width : Current.resolutionWidth,
                Screen.height > 0 ? Screen.height : Current.resolutionHeight,
                Screen.fullScreenMode,
                cur.refreshRateRatio.denominator > 0 ? cur.refreshRateRatio : new RefreshRate { numerator = Current.refreshRateNumerator, denominator = Current.refreshRateDenominator },
                QualitySettings.vSyncCount > 0,
                Application.targetFrameRate
            );
        }

        public void ApplyDisplayFromCurrent()
        {
            if (Current == null) return;
            var mode = SanitizeFullScreenMode((FullScreenMode)Current.fullScreenMode);
            Current.fullScreenMode = (int)mode;

            var rr = new RefreshRate
            {
                numerator = Current.refreshRateNumerator > 0 ? Current.refreshRateNumerator : 60u,
                denominator = Current.refreshRateDenominator > 0 ? Current.refreshRateDenominator : 1u
            };

            if (!Application.isEditor)
            {
                Screen.SetResolution(Current.resolutionWidth, Current.resolutionHeight, mode, rr);
            }
            ApplyFramePacing(Current.vSync, Current.fpsLimit);
        }

        public void ApplyDisplaySnapshot(DisplaySnapshot snap)
        {
            Current.resolutionWidth = snap.Width;
            Current.resolutionHeight = snap.Height;
            Current.fullScreenMode = (int)SanitizeFullScreenMode(snap.Mode);
            Current.refreshRateNumerator = snap.RefreshRate.numerator > 0 ? snap.RefreshRate.numerator : 60u;
            Current.refreshRateDenominator = snap.RefreshRate.denominator > 0 ? snap.RefreshRate.denominator : 1u;
            Current.vSync = snap.VSync;
            Current.fpsLimit = snap.FpsLimit;
            ApplyDisplayFromCurrent();
        }

        public static void ApplyFramePacing(bool vSync, int fpsLimit)
        {
            QualitySettings.vSyncCount = vSync ? 1 : 0;
            // In Unity, targetFrameRate is ignored when vSyncCount > 0.
            Application.targetFrameRate = vSync ? -1 : fpsLimit;
        }

        public static FullScreenMode SanitizeFullScreenMode(FullScreenMode requested)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return requested switch
            {
                FullScreenMode.ExclusiveFullScreen => FullScreenMode.ExclusiveFullScreen,
                FullScreenMode.Windowed => FullScreenMode.Windowed,
                _ => FullScreenMode.FullScreenWindow
            };
#else
            return requested == FullScreenMode.Windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
#endif
        }

        public static List<Vector2Int> GetSupportedResolutions()
        {
            var result = new List<Vector2Int>();
            var seen = new HashSet<long>();
            foreach (var r in Screen.resolutions)
            {
                if (r.width < 1024 || r.height < 600) continue;
                long key = ((long)r.width << 32) | (uint)r.height;
                if (seen.Add(key)) result.Add(new Vector2Int(r.width, r.height));
            }
            if (result.Count == 0)
            {
                result.Add(new Vector2Int(1280, 720));
                result.Add(new Vector2Int(1366, 768));
                result.Add(new Vector2Int(1600, 900));
                result.Add(new Vector2Int(1920, 1080));
            }
            result.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return result;
        }

        public static List<RefreshRate> GetSupportedRefreshRates(int width, int height)
        {
            var list = new List<RefreshRate>();
            var seenHz = new HashSet<int>();
            foreach (var r in Screen.resolutions)
            {
                if (r.width != width || r.height != height) continue;
                int hz = Mathf.RoundToInt((float)r.refreshRateRatio.value);
                if (hz > 0 && seenHz.Add(hz)) list.Add(r.refreshRateRatio);
            }
            if (list.Count == 0)
            {
                list.Add(new RefreshRate { numerator = 60, denominator = 1 });
            }
            list.Sort((a, b) => a.value.CompareTo(b.value));
            return list;
        }

        public void ResetToDefaults()
        {
            Current = SettingsData.CreateDefault();
            ApplyAll(applyDisplay: true);
            SaveToDisk();
        }

        private void EnsureFpsOverlay()
        {
            if (fpsCanvas != null) return;
            var go = new GameObject("FPS Overlay Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            fpsCanvas = go.GetComponent<Canvas>();
            fpsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            fpsCanvas.sortingOrder = 31500;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var badge = new GameObject("FPS Badge", typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(go.transform, false);
            var rt = badge.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-12f, -12f);
            rt.sizeDelta = new Vector2(118f, 34f);
            var bg = badge.GetComponent<Image>();
            bg.color = new Color(0.08f, 0.06f, 0.05f, 0.72f);
            bg.raycastTarget = false;

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(badge.transform, false);
            var trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            fpsText = txtGo.GetComponent<TextMeshProUGUI>();
            fpsText.font = GameText.Font;
            fpsText.fontSize = 22f;
            fpsText.alignment = TextAlignmentOptions.Center;
            fpsText.color = new Color(0.95f, 0.92f, 0.65f, 1f);
            fpsText.raycastTarget = false;
            fpsText.text = "60 FPS";
        }
    }
}

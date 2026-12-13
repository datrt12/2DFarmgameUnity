// ============================================================================
// [CHỨC NĂNG]: UIAudioController — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using UnityEngine;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Centralized UI Audio player routed through GameAudioMixer's UI group,
    /// with hover-debounce so UI SFX never spam or clip.
    /// </summary>
    public sealed class UIAudioController : MonoBehaviour
    {
        public static UIAudioController Instance { get; private set; }

        private AudioSource source;
        private GameFlowConfig config;
        private float lastHoverTime = -10f;
        private float lastClickTime = -10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public static UIAudioController EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("UIAudioController");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            Instance = go.AddComponent<UIAudioController>();
            return Instance;
        }

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }
            Instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            config = GameFlowConfig.Load();
            BindMixerGroup();
        }

        private void BindMixerGroup()
        {
            var sm = SettingsManager.EnsureInstance();
            var uiGroup = sm.FindMixerGroup("UI");
            if (uiGroup != null) source.outputAudioMixerGroup = uiGroup;
        }

        public static void PlayHover()
        {
            if (!Application.isPlaying) return;
            var inst = EnsureInstance();
            if (Time.unscaledTime - inst.lastHoverTime < 0.06f) return;
            inst.lastHoverTime = Time.unscaledTime;
            inst.Play(inst.config != null ? inst.config.sfxHover : null, 0.35f, 1.04f);
        }

        public static void PlayClick()
        {
            if (!Application.isPlaying) return;
            var inst = EnsureInstance();
            if (Time.unscaledTime - inst.lastClickTime < 0.04f) return;
            inst.lastClickTime = Time.unscaledTime;
            inst.Play(inst.config != null ? inst.config.sfxClick : null, 0.55f, 1f);
        }

        public static void PlayOpen() { if (Application.isPlaying) EnsureInstance().Play(EnsureInstance().config?.sfxOpen, 0.55f, 1f); }
        public static void PlayClose() { if (Application.isPlaying) EnsureInstance().Play(EnsureInstance().config?.sfxClose, 0.50f, 1f); }
        public static void PlayConfirm() { if (Application.isPlaying) EnsureInstance().Play(EnsureInstance().config?.sfxConfirm, 0.60f, 1f); }
        public static void PlayCancel() { if (Application.isPlaying) EnsureInstance().Play(EnsureInstance().config?.sfxCancel, 0.50f, 1f); }
        public static void PlaySave() { if (Application.isPlaying) EnsureInstance().Play(EnsureInstance().config?.sfxSave, 0.65f, 1f); }
        public static void PlayError() { if (Application.isPlaying) EnsureInstance().Play(EnsureInstance().config?.sfxError, 0.60f, 1f); }

        private void Play(AudioClip clip, float volume, float pitch)
        {
            if (clip == null || source == null) return;
            if (source.outputAudioMixerGroup == null) BindMixerGroup();
            source.pitch = pitch;
            source.PlayOneShot(clip, volume);
        }
    }
}

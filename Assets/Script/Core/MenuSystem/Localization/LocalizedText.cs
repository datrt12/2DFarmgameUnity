// ============================================================================
// [CHỨC NĂNG]: LocalizedText — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using TMPro;
using UnityEngine;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Automatically updates a TMP_Text label whenever LocalizationManager.OnLanguageChanged fires.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LocalizedText : MonoBehaviour
    {
        [SerializeField] private string localizationKey;
        [SerializeField] private TMP_Text targetText;
        private object[] formatArgs;

        public string Key
        {
            get => localizationKey;
            set
            {
                localizationKey = value;
                Refresh();
            }
        }

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            if (targetText == null) targetText = GetComponent<TMP_Text>();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
            Refresh();
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        }

        public void SetKey(string key, params object[] args)
        {
            localizationKey = key;
            formatArgs = args;
            Refresh();
        }

        private void HandleLanguageChanged(GameLanguage _) => Refresh();

        public void Refresh()
        {
            if (targetText == null) targetText = GetComponent<TMP_Text>();
            if (targetText == null || string.IsNullOrEmpty(localizationKey)) return;
            targetText.text = formatArgs != null && formatArgs.Length > 0
                ? LocalizationManager.Format(localizationKey, formatArgs)
                : LocalizationManager.Get(localizationKey);
        }
    }
}

// ============================================================================
// [CHỨC NĂNG]: HUD Hiển thị Tiền tệ (G)
// [MODULE]:    Assets/Script/Core/HUD/
// [MÔ TẢ]:     Lắng nghe PlayerCurrency.OnMoneyChanged để cập nhật số dư vàng theo định dạng chuẩn.
// ============================================================================
using System.Globalization;
using TMPro;
using UnityEngine;

namespace FarmGame.HUD.Stardew
{
    /// <summary>
    /// Event-driven Stardew Valley Gold/Currency HUD bound directly to the existing PlayerCurrency.
    /// Right-aligned pixel digits with thousand separators inside the G gold bar.
    /// </summary>
    public sealed class CurrencyHUD : MonoBehaviour
    {
        [SerializeField] private TMP_Text goldText;
        private PlayerCurrency currency;

        public string CurrentMoneyText => goldText != null ? goldText.text : string.Empty;

        public void ConfigureReferences(TMP_Text label)
        {
            goldText = label;
        }

        public void Bind(PlayerCurrency target)
        {
            if (target == currency && currency != null)
            {
                HandleMoneyChanged(currency.Money);
                return;
            }
            Unbind();
            currency = target;
            if (currency == null) return;
            currency.OnMoneyChanged += HandleMoneyChanged;
            HandleMoneyChanged(currency.Money);
        }

        public void Unbind()
        {
            if (currency != null)
            {
                currency.OnMoneyChanged -= HandleMoneyChanged;
                currency = null;
            }
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy() => Unbind();

        private void HandleMoneyChanged(int amount)
        {
            if (goldText == null) return;
            goldText.text = amount.ToString("N0", CultureInfo.InvariantCulture);
        }
    }
}

// ============================================================================
// [CHỨC NĂNG]: CharacterAppearanceData — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using System;
using UnityEngine;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Serializable character identity & visual customization model using Stable IDs
    /// and hex colors (zero Sprite/Texture/GameObject references in JSON).
    /// </summary>
    [Serializable]
    public sealed class CharacterAppearanceData
    {
        public bool useCustomAppearance = true;

        public string playerName = "Nông Dân";
        public string farmName = "Thung Lũng Xanh";
        public string favoriteThing = "Cà rốt";

        public string bodyId = "male";
        public string skinColorId = "skin_01";
        public string hairStyleId = "hair_00";
        public string hairColorHex = "#5A3825";
        public string shirtId = "shirt_00";
        public string shirtTintHex = "#FFFFFF";
        public string pantsColorHex = "#2E4F8F";
        public string shoeColorId = "shoe_02";
        public string eyeColorHex = "#3A5F9E";
        public string accessoryId = "none";
        public string hatId = "none";

        public CharacterAppearanceData Clone()
        {
            return (CharacterAppearanceData)MemberwiseClone();
        }

        public static CharacterAppearanceData CreateDefault()
        {
            return new CharacterAppearanceData();
        }

        public void Sanitize()
        {
            playerName = CleanName(playerName, 18);
            farmName = CleanName(farmName, 24);
            favoriteThing = CleanName(favoriteThing, 24);
            if (string.IsNullOrEmpty(bodyId)) bodyId = "male";
            if (string.IsNullOrEmpty(skinColorId)) skinColorId = "skin_01";
            if (string.IsNullOrEmpty(hairStyleId)) hairStyleId = "hair_00";
            if (string.IsNullOrEmpty(shirtId)) shirtId = "shirt_00";
            if (string.IsNullOrEmpty(shoeColorId)) shoeColorId = "shoe_02";
            if (string.IsNullOrEmpty(accessoryId)) accessoryId = "none";
            if (string.IsNullOrEmpty(hatId)) hatId = "none";
            hairColorHex = SanitizeHex(hairColorHex, "#5A3825");
            shirtTintHex = SanitizeHex(shirtTintHex, "#FFFFFF");
            pantsColorHex = SanitizeHex(pantsColorHex, "#2E4F8F");
            eyeColorHex = SanitizeHex(eyeColorHex, "#3A5F9E");
        }

        public string ComputeCacheKey()
        {
            return $"{bodyId}|{skinColorId}|{hairStyleId}|{hairColorHex}|{shirtId}|{shirtTintHex}|{pantsColorHex}|{shoeColorId}|{eyeColorHex}|{accessoryId}|{hatId}";
        }

        public static string CleanName(string raw, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string trimmed = raw.Trim();
            while (trimmed.Contains("  ")) trimmed = trimmed.Replace("  ", " ");
            if (trimmed.Length > maxLen) trimmed = trimmed.Substring(0, maxLen).Trim();
            return trimmed;
        }

        public static string SanitizeHex(string hex, string fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out _))
                return hex;
            return fallback;
        }

        public static Color ParseColor(string hex, Color fallback)
        {
            return !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;
        }
    }
}

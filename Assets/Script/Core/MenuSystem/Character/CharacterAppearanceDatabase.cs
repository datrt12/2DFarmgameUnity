// ============================================================================
// [CHỨC NĂNG]: CharacterAppearanceDatabase — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.MenuSystem
{
    [Serializable]
    public sealed class AppearanceOption
    {
        public string id;
        public string labelVi;
        public string labelEn;
        public int sheetIndex;
        public bool tintWithHair;

        public string DisplayLabel => LocalizationManager.CurrentLanguage == GameLanguage.English ? labelEn : labelVi;
    }

    [Serializable]
    public sealed class ColorSwatchOption
    {
        public string id;
        public string hex;
        public int paletteRow; // Used for skinColors / shoeColors texture rows
    }

    /// <summary>
    /// Authoritative catalog of Assets/Titemap/Farmer sprite sheets and Stable ID options
    /// for Character Creation, Save Slot previews, and Gameplay Player rendering.
    /// Loaded from Resources/MenuSystem/CharacterAppearanceDatabase.
    /// </summary>
    [CreateAssetMenu(fileName = "CharacterAppearanceDatabase", menuName = "FarmGame/Menu System/Character Appearance Database")]
    public sealed class CharacterAppearanceDatabase : ScriptableObject
    {
        private static CharacterAppearanceDatabase cached;

        [Header("Assets/Titemap/Farmer Source Textures (Read/Write Enabled)")]
        public Texture2D maleBaseSheet;
        public Texture2D femaleBaseSheet;
        public Texture2D hairstylesSheet;
        public Texture2D shirtsSheet;
        public Texture2D hatsSheet;
        public Texture2D accessoriesSheet;
        public Texture2D skinColorsTexture;
        public Texture2D shoeColorsTexture;

        [Header("Stable ID Catalogs")]
        public List<AppearanceOption> bodies = new();
        public List<ColorSwatchOption> skinTones = new();
        public List<AppearanceOption> hairstyles = new();
        public List<ColorSwatchOption> hairColors = new();
        public List<ColorSwatchOption> eyeColors = new();
        public List<AppearanceOption> shirts = new();
        public List<ColorSwatchOption> shirtTints = new();
        public List<ColorSwatchOption> pantsColors = new();
        public List<ColorSwatchOption> shoeColors = new();
        public List<AppearanceOption> accessories = new();
        public List<AppearanceOption> hats = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => cached = null;

        public static CharacterAppearanceDatabase Load()
        {
            if (cached == null) cached = Resources.Load<CharacterAppearanceDatabase>("MenuSystem/CharacterAppearanceDatabase");
            return cached;
        }

        public bool IsReady =>
            maleBaseSheet != null && femaleBaseSheet != null &&
            hairstylesSheet != null && shirtsSheet != null &&
            skinColorsTexture != null && shoeColorsTexture != null;

        public int FindOptionIndex(List<AppearanceOption> list, string id)
        {
            if (list == null || list.Count == 0) return 0;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i].id, id, StringComparison.Ordinal)) return i;
            return 0;
        }

        public int FindSwatchIndexById(List<ColorSwatchOption> list, string id)
        {
            if (list == null || list.Count == 0) return 0;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i].id, id, StringComparison.Ordinal)) return i;
            return 0;
        }

        public int FindSwatchIndexByHex(List<ColorSwatchOption> list, string hex)
        {
            if (list == null || list.Count == 0) return 0;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i].hex, hex, StringComparison.OrdinalIgnoreCase)) return i;
            return 0;
        }

        public CharacterAppearanceData CreateRandomAppearance(CharacterAppearanceData preserveNames = null)
        {
            var data = preserveNames != null ? preserveNames.Clone() : CharacterAppearanceData.CreateDefault();
            data.useCustomAppearance = true;
            if (bodies.Count > 0) data.bodyId = bodies[UnityEngine.Random.Range(0, bodies.Count)].id;
            if (skinTones.Count > 0) data.skinColorId = skinTones[UnityEngine.Random.Range(0, Mathf.Min(12, skinTones.Count))].id;
            if (hairstyles.Count > 0) data.hairStyleId = hairstyles[UnityEngine.Random.Range(0, hairstyles.Count)].id;
            if (hairColors.Count > 0) data.hairColorHex = hairColors[UnityEngine.Random.Range(0, hairColors.Count)].hex;
            if (eyeColors.Count > 0) data.eyeColorHex = eyeColors[UnityEngine.Random.Range(0, eyeColors.Count)].hex;
            if (shirts.Count > 0) data.shirtId = shirts[UnityEngine.Random.Range(0, shirts.Count)].id;
            data.shirtTintHex = "#FFFFFF";
            if (pantsColors.Count > 0) data.pantsColorHex = pantsColors[UnityEngine.Random.Range(0, pantsColors.Count)].hex;
            if (shoeColors.Count > 0) data.shoeColorId = shoeColors[UnityEngine.Random.Range(0, shoeColors.Count)].id;
            if (accessories.Count > 0) data.accessoryId = UnityEngine.Random.value < 0.7f ? "none" : accessories[UnityEngine.Random.Range(0, accessories.Count)].id;
            if (hats.Count > 0) data.hatId = UnityEngine.Random.value < 0.55f ? "none" : hats[UnityEngine.Random.Range(0, hats.Count)].id;
            return data;
        }

        public void PopulateDefaultCatalogs()
        {
            bodies.Clear();
            bodies.Add(new AppearanceOption { id = "male", labelVi = "Dáng Nam", labelEn = "Masculine", sheetIndex = 0 });
            bodies.Add(new AppearanceOption { id = "female", labelVi = "Dáng Nữ", labelEn = "Feminine", sheetIndex = 1 });

            skinTones.Clear();
            int skinRows = skinColorsTexture != null ? skinColorsTexture.height : 24;
            for (int r = 0; r < skinRows; r++)
            {
                string hex = "#F0A082";
                if (skinColorsTexture != null && skinColorsTexture.isReadable)
                {
                    Color c = skinColorsTexture.GetPixel(2, skinColorsTexture.height - 1 - r);
                    hex = "#" + ColorUtility.ToHtmlStringRGB(c);
                }
                skinTones.Add(new ColorSwatchOption { id = $"skin_{r:00}", hex = hex, paletteRow = r });
            }

            hairstyles.Clear();
            for (int i = 0; i < 32; i++)
            {
                hairstyles.Add(new AppearanceOption
                {
                    id = $"hair_{i:00}",
                    labelVi = $"Kiểu Tóc #{i + 1}",
                    labelEn = $"Hair #{i + 1}",
                    sheetIndex = i
                });
            }

            hairColors.Clear();
            string[] hCols = {
                "#2B1B14", "#4A2C1D", "#6B3E26", "#8F5632", "#C48A47", "#E6C26B",
                "#A83324", "#D4583B", "#D97C9B", "#8F4A9E", "#4A66B0", "#3A8F7D",
                "#4B8B3B", "#C8C8D0", "#F0ECE4", "#181822"
            };
            for (int i = 0; i < hCols.Length; i++)
                hairColors.Add(new ColorSwatchOption { id = $"hcol_{i:00}", hex = hCols[i] });

            eyeColors.Clear();
            string[] eCols = {
                "#2C221E", "#5A3825", "#3A5F9E", "#2F8A6B", "#4B8B3B", "#8B4AA8",
                "#A83B3B", "#C48A2F", "#5BA8C4", "#D46A92", "#525866", "#1D1E26"
            };
            for (int i = 0; i < eCols.Length; i++)
                eyeColors.Add(new ColorSwatchOption { id = $"ecol_{i:00}", hex = eCols[i] });

            shirts.Clear();
            for (int i = 0; i < 48; i++)
            {
                shirts.Add(new AppearanceOption
                {
                    id = $"shirt_{i:00}",
                    labelVi = $"Áo #{i + 1}",
                    labelEn = $"Shirt #{i + 1}",
                    sheetIndex = i
                });
            }

            shirtTints.Clear();
            string[] stCols = {
                "#FFFFFF", "#FFE8C8", "#F4C2C2", "#C6E2B5", "#BFE0F5", "#E0C8F5",
                "#F7E396", "#E8B094", "#A8C8B8", "#D0D4DE", "#F2A6B8", "#B8D0E8"
            };
            for (int i = 0; i < stCols.Length; i++)
                shirtTints.Add(new ColorSwatchOption { id = $"stint_{i:00}", hex = stCols[i] });

            pantsColors.Clear();
            string[] pCols = {
                "#2E4F8F", "#253459", "#3B698C", "#4A3A2C", "#6E5239", "#384A32",
                "#596B47", "#3A3A44", "#22222A", "#8A3B3B", "#7A4B6E", "#A6895B",
                "#7E8B99", "#C2B296", "#4F2E2E", "#1F4F4A"
            };
            for (int i = 0; i < pCols.Length; i++)
                pantsColors.Add(new ColorSwatchOption { id = $"pcol_{i:00}", hex = pCols[i] });

            shoeColors.Clear();
            int shoeRows = shoeColorsTexture != null ? shoeColorsTexture.height : 13;
            for (int r = 0; r < shoeRows; r++)
            {
                string hex = "#8E4200";
                if (shoeColorsTexture != null && shoeColorsTexture.isReadable)
                {
                    Color c = shoeColorsTexture.GetPixel(2, shoeColorsTexture.height - 1 - r);
                    hex = "#" + ColorUtility.ToHtmlStringRGB(c);
                }
                shoeColors.Add(new ColorSwatchOption { id = $"shoe_{r:00}", hex = hex, paletteRow = r });
            }

            accessories.Clear();
            accessories.Add(new AppearanceOption { id = "none", labelVi = "Không Có", labelEn = "None", sheetIndex = -1 });
            for (int i = 0; i < 19; i++)
            {
                accessories.Add(new AppearanceOption
                {
                    id = $"acc_{i:00}",
                    labelVi = i < 6 ? $"Râu #{i + 1}" : $"Phụ Kiện #{i - 5}",
                    labelEn = i < 6 ? $"Beard #{i + 1}" : $"Accessory #{i - 5}",
                    sheetIndex = i,
                    tintWithHair = i < 6
                });
            }

            hats.Clear();
            hats.Add(new AppearanceOption { id = "none", labelVi = "Không Có", labelEn = "None", sheetIndex = -1 });
            string[] hatNamesVi = {
                "Mũ Cao Bồi", "Mũ Quả Dưa", "Mũ Chóp Cao", "Mũ Sombrero", "Mũ Rơm", "Mũ Cảnh Sát",
                "Mũ Vải Xanh", "Mũ Mận", "Mặt Nạ Xương", "Mặt Nạ Goblin", "Mũ Gà Con", "Tai Nghe",
                "Nơ Hồng Nhỏ", "Kẹp Tóc", "Nơ Đỏ", "Mũ Lưỡi Trai Đỏ", "Mũ Lưỡi Trai Xanh", "Mũ Thủy Thủ",
                "Mũ Cam", "Mũ Nỉ Nâu", "Mũ Xanh Dương", "Nơ Xanh Lá", "Nơ Chấm Bi", "Mũ Thợ Săn",
                "Bịt Mắt", "Mũ Noel", "Vương Miện", "Mũ Bảo Hộ", "Mũ Mưa Vàng", "Hoa Cúc",
                "Ruy Băng", "Tai Chuột", "Tai Mèo", "Mũ Cao Bồi Hồng", "Mũ Cao Bồi Xám", "Mũ Cỏ"
            };
            string[] hatNamesEn = {
                "Cowboy Hat", "Bowler Hat", "Top Hat", "Sombrero", "Straw Hat", "Officer Cap",
                "Blue Bonnet", "Plum Chapeau", "Skeleton Mask", "Goblin Mask", "Chicken Mask", "Earmuffs",
                "Delicate Bow", "Tropiclip", "Butterfly Bow", "Hunter Cap", "Trucker Hat", "Sailor Cap",
                "Good Ol' Cap", "Fedora", "Cool Cap", "Lucky Bow", "Polka Bow", "Gnome Cap",
                "Eye Patch", "Santa Hat", "Tiara", "Hard Hat", "Sou'wester", "Daisy",
                "Watermelon Band", "Mouse Ears", "Cat Ears", "Cowgal Hat", "Cowpoke Hat", "Archer Cap"
            };
            for (int i = 0; i < 36; i++)
            {
                hats.Add(new AppearanceOption
                {
                    id = $"hat_{i:00}",
                    labelVi = i < hatNamesVi.Length ? hatNamesVi[i] : $"Mũ #{i + 1}",
                    labelEn = i < hatNamesEn.Length ? hatNamesEn[i] : $"Hat #{i + 1}",
                    sheetIndex = i
                });
            }
        }
    }
}

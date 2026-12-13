// ============================================================================
// [CHỨC NĂNG]: CraftingStationDatabase — Hệ thống Chế tạo (Lò nung & Bếp nấu)
// [MODULE]:    Assets/Script/Core/Crafting/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Chế tạo (Lò nung & Bếp nấu) trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.Crafting
{
    public enum CraftingStationKind
    {
        SmeltingFurnace = 0,
        CookingOven = 1
    }

    public enum CookingRecipeCategory
    {
        All = 0,
        Crops = 1,
        Ranching = 2,
        Seafood = 3,
        DungeonFeast = 4
    }

    [Serializable]
    public sealed class CraftingIngredient
    {
        public ItemData item;
        [Min(1)] public int amount = 1;
    }

    [Serializable]
    public sealed class CraftingRecipeEntry
    {
        public string recipeId;
        public CraftingStationKind stationKind;
        public CookingRecipeCategory cookingCategory = CookingRecipeCategory.Crops;
        public string displayName;
        [TextArea] public string description;
        public List<CraftingIngredient> ingredients = new();
        public ItemData outputItem;
        [Min(1)] public int outputAmount = 1;
        [Min(0)] public int processGameMinutes = 0;

        public bool IsValid =>
            !string.IsNullOrWhiteSpace(recipeId) &&
            outputItem != null &&
            outputAmount > 0 &&
            ingredients != null &&
            ingredients.Count > 0;
    }

    /// <summary>
    /// Central ScriptableObject catalog for the Smelting Furnace (Craftables._9)
    /// and Cooking Oven (Craftables._17), stored in Assets/Resources/CraftingStationDatabase.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "FarmGame/Crafting/Station Database", fileName = "CraftingStationDatabase")]
    public sealed class CraftingStationDatabase : ScriptableObject
    {
        [Header("Station Sprites (from Craftables..png)")]
        public Sprite furnaceIdleSprite;
        public Sprite furnaceLitSprite;
        public Sprite cookingOvenSprite;
        public Sprite glowSprite;

        [Header("Smelting Furnace Recipes")]
        public List<CraftingRecipeEntry> smeltingRecipes = new();

        [Header("Cooking Oven Recipes")]
        public List<CraftingRecipeEntry> cookingRecipes = new();

        public static CraftingStationDatabase LoadDefault() =>
            Resources.Load<CraftingStationDatabase>("CraftingStationDatabase");

        public IReadOnlyList<CraftingRecipeEntry> GetRecipes(CraftingStationKind kind) =>
            kind == CraftingStationKind.SmeltingFurnace ? smeltingRecipes : cookingRecipes;

        public CraftingRecipeEntry FindRecipe(string recipeId)
        {
            if (string.IsNullOrWhiteSpace(recipeId)) return null;
            if (smeltingRecipes != null)
            {
                for (int i = 0; i < smeltingRecipes.Count; i++)
                {
                    if (smeltingRecipes[i] != null && smeltingRecipes[i].recipeId == recipeId)
                        return smeltingRecipes[i];
                }
            }
            if (cookingRecipes != null)
            {
                for (int i = 0; i < cookingRecipes.Count; i++)
                {
                    if (cookingRecipes[i] != null && cookingRecipes[i].recipeId == recipeId)
                        return cookingRecipes[i];
                }
            }
            return null;
        }
    }
}

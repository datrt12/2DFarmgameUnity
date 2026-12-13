// ============================================================================
// [CHỨC NĂNG]: CraftingStationSaveData — Hệ thống Chế tạo (Lò nung & Bếp nấu)
// [MODULE]:    Assets/Script/Core/Crafting/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Chế tạo (Lò nung & Bếp nấu) trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.Crafting
{
    /// <summary>
    /// Lightweight modal state flag so DungeonPlayer and world interactables
    /// block movement/input cleanly while the Furnace or Cooking UI is open.
    /// </summary>
    public static class CraftingStationState
    {
        public static bool AnyOpen { get; internal set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => AnyOpen = false;
    }

    [Serializable]
    public sealed class RefundIngredientRecord
    {
        public string itemId;
        public int amount;
    }

    [Serializable]
    public sealed class FurnaceJobRecord
    {
        public string stationId;
        public string recipeId;
        public string outputItemId;
        public int outputAmount;
        public int batchCount;
        public double startGameMinute;
        public double durationGameMinutes;
        public List<RefundIngredientRecord> consumedIngredients = new();

        public double EndGameMinute => startGameMinute + Math.Max(0.0, durationGameMinutes);

        public float GetProgress(double nowGameMinute)
        {
            if (durationGameMinutes <= 0.0001) return 1f;
            double elapsed = Math.Max(0.0, nowGameMinute - startGameMinute);
            return Mathf.Clamp01((float)(elapsed / durationGameMinutes));
        }

        public double GetRemainingMinutes(double nowGameMinute)
        {
            double rem = EndGameMinute - nowGameMinute;
            return rem > 0.0 ? rem : 0.0;
        }

        public bool IsCompleted(double nowGameMinute) => nowGameMinute >= EndGameMinute - 0.0001;

        public FurnaceJobRecord Clone()
        {
            var copy = new FurnaceJobRecord
            {
                stationId = stationId,
                recipeId = recipeId,
                outputItemId = outputItemId,
                outputAmount = outputAmount,
                batchCount = batchCount,
                startGameMinute = startGameMinute,
                durationGameMinutes = durationGameMinutes,
                consumedIngredients = new List<RefundIngredientRecord>()
            };
            if (consumedIngredients != null)
            {
                for (int i = 0; i < consumedIngredients.Count; i++)
                {
                    var ing = consumedIngredients[i];
                    if (ing != null && !string.IsNullOrEmpty(ing.itemId) && ing.amount > 0)
                        copy.consumedIngredients.Add(new RefundIngredientRecord { itemId = ing.itemId, amount = ing.amount });
                }
            }
            return copy;
        }
    }

    [Serializable]
    public sealed class CraftingStationsSaveData
    {
        public List<FurnaceJobRecord> activeJobs = new();
    }
}

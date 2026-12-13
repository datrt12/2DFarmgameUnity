// ============================================================================
// [CHỨC NĂNG]: FarmhouseSaveData — Hệ thống Nhà Nông trại & Nghỉ ngơi
// [MODULE]:    Assets/Script/Core/Farmhouse/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Nhà Nông trại & Nghỉ ngơi trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmDungeon;

namespace FarmGame.Farmhouse
{
    [Serializable]
    public sealed class FarmhouseChestSaveEntry
    {
        public string chestId;
        public List<SavedSlot> slots = new();
    }

    [Serializable]
    public sealed class FarmhouseSaveData
    {
        public bool playerInsideFarmhouse;
        public List<FarmhouseChestSaveEntry> chests = new();
    }
}

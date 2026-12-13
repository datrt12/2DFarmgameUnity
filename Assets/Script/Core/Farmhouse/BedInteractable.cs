// ============================================================================
// [CHỨC NĂNG]: BedInteractable — Hệ thống Nhà Nông trại & Nghỉ ngơi
// [MODULE]:    Assets/Script/Core/Farmhouse/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Nhà Nông trại & Nghỉ ngơi trong dự án FarmGame.
// ============================================================================
using FarmDungeon;

namespace FarmGame.Farmhouse
{
    /// <summary>
    /// Interactive Bed inside the Bedroom. Opens Sleep Confirmation UI and delegates to DayAdvanceController.
    /// </summary>
    public sealed class BedInteractable : FarmhouseInteractableBase
    {
        private void Reset()
        {
            interactRadius = 2.15f;
            promptLocalizationKey = "house.bed_prompt";
            requiresInside = true;
            requiresOutside = false;
        }

        public override void Interact(DungeonPlayer player)
        {
            if (DayAdvanceController.IsAdvancing) return;
            FarmhouseInteractionUI.EnsureInstance().ShowSleepConfirmation(
                onSleepConfirmed: () =>
                {
                    DayAdvanceController.EnsureInstance().TriggerDayAdvance(DayAdvanceReason.Sleep);
                });
        }
    }
}

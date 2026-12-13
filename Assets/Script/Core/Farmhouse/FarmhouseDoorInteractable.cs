// ============================================================================
// [CHỨC NĂNG]: FarmhouseDoorInteractable — Hệ thống Nhà Nông trại & Nghỉ ngơi
// [MODULE]:    Assets/Script/Core/Farmhouse/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Nhà Nông trại & Nghỉ ngơi trong dự án FarmGame.
// ============================================================================
using FarmDungeon;

namespace FarmGame.Farmhouse
{
    /// <summary>
    /// Front door (exterior -> interior) or Exit door (interior -> front porch).
    /// </summary>
    public sealed class FarmhouseDoorInteractable : FarmhouseInteractableBase
    {
        public bool isExitDoor;

        private void Reset()
        {
            interactRadius = 1.8f;
            promptLocalizationKey = isExitDoor ? "house.exit_prompt" : "house.enter_prompt";
            requiresInside = isExitDoor;
            requiresOutside = !isExitDoor;
        }

        public override void Interact(DungeonPlayer player)
        {
            var house = FarmhouseController.Instance;
            if (house == null || house.IsTransitioningDoor) return;
            if (isExitDoor) house.ExitHouse();
            else house.EnterHouse();
        }
    }
}

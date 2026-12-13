// ============================================================================
// [CHỨC NĂNG]: KitchenInteractable — Hệ thống Nhà Nông trại & Nghỉ ngơi
// [MODULE]:    Assets/Script/Core/Farmhouse/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Nhà Nông trại & Nghỉ ngơi trong dự án FarmGame.
// ============================================================================
using FarmDungeon;
using FarmGame.Crafting;
using FarmGame.MenuSystem;

namespace FarmGame.Farmhouse
{
    /// <summary>
    /// Kitchen appliance interactable inside the Farmhouse Kitchen room.
    /// Opens the Cooking Oven UI so the player can cook dishes right at home too.
    /// </summary>
    public sealed class KitchenInteractable : FarmhouseInteractableBase
    {
        private void Reset()
        {
            interactRadius = 1.9f;
            promptLocalizationKey = "house.kitchen_prompt";
            requiresInside = true;
            requiresOutside = false;
        }

        public override void Interact(DungeonPlayer player)
        {
            var ui = CraftingStationUIController.EnsureInstance();
            if (!ui.Open("farmhouse_kitchen", CraftingStationKind.CookingOven, this))
            {
                UIAudioController.PlayClick();
                player?.HUD?.Toast(LocalizationManager.Get("house.kitchen_coming_soon"));
            }
        }
    }
}

// ============================================================================
// [CHỨC NĂNG]: FarmhouseInteractable — Hệ thống Nhà Nông trại & Nghỉ ngơi
// [MODULE]:    Assets/Script/Core/Farmhouse/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Nhà Nông trại & Nghỉ ngơi trong dự án FarmGame.
// ============================================================================
using FarmDungeon;
using FarmGame.MenuSystem;
using UnityEngine;

namespace FarmGame.Farmhouse
{
    public abstract class FarmhouseInteractableBase : MonoBehaviour
    {
        [Min(0.5f)] public float interactRadius = 1.85f;
        public string promptLocalizationKey;
        public bool requiresInside;
        public bool requiresOutside;

        public virtual Vector3 PromptAnchorPosition => transform.position;
        public virtual string GetPromptText() => LocalizationManager.Get(promptLocalizationKey);

        public virtual bool CanInteract(DungeonPlayer player, bool isPlayerInside)
        {
            if (player == null || !player.Ready) return false;
            if (requiresInside && !isPlayerInside) return false;
            if (requiresOutside && isPlayerInside) return false;
            return Vector2.Distance(player.transform.position, transform.position) <= interactRadius;
        }

        public abstract void Interact(DungeonPlayer player);
    }
}

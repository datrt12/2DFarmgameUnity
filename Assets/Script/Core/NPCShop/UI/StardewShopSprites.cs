// ============================================================================
// [CHỨC NĂNG]: StardewShopSprites — Cửa hàng NPC & Thợ rèn Nâng cấp
// [MODULE]:    Assets/Script/Core/NPCShop/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Cửa hàng NPC & Thợ rèn Nâng cấp trong dự án FarmGame.
// ============================================================================
using UnityEngine;

namespace FarmGame.NPCShop
{
    /// <summary>
    /// Pixel-art Cozy Farm / Stardew Valley UI sprite catalog for Sigma (Merchant)
    /// and Cô gái bán than! (Blacksmith) interfaces.
    /// Loaded from Resources/NPCShop/StardewShopSprites.
    /// </summary>
    [CreateAssetMenu(fileName = "StardewShopSprites", menuName = "FarmGame/NPC Shop/Stardew Shop Sprites")]
    public sealed class StardewShopSprites : ScriptableObject
    {
        private static StardewShopSprites cached;

        [Header("NPC Portraits")]
        public Sprite merchantPortrait;   // Assets/Sigma.jpg
        public Sprite blacksmithPortrait; // Assets/NPC.png

        [Header("Currency & Controls (Pixel Art)")]
        public Sprite goldCoinIcon;
        public Sprite scrollArrowUp;
        public Sprite scrollArrowDown;
        public Sprite scrollThumb;
        public Sprite scrollTrack;
        public Sprite closeButton;
        public Sprite goldStar;
        public Sprite interactBubble;

        [Header("Legacy Stardew Frames (Fallback)")]
        public Sprite windowFrame9Slice;
        public Sprite portraitFrame9Slice;
        public Sprite dialogueBox9Slice;
        public Sprite rowBox9Slice;
        public Sprite goldPlaque9Slice;
        public Sprite itemSlotNormal;
        public Sprite itemSlotSelected;

        [Header("Cozy Rustic Farm Frames (Redesigned 9-Slice, Point Filter)")]
        public Sprite cozyWindowFrame9Slice;
        public Sprite cozySubPanel9Slice;
        public Sprite cozyPortraitFrame9Slice;
        public Sprite cozyCurrencyPill9Slice;
        public Sprite cozyTooltip9Slice;
        public Sprite cozySlotNormal;
        public Sprite cozySlotSelected;

        [Header("Unified Cozy Pixel Buttons — Primary (Confirm / Buy / Sell / Upgrade)")]
        public Sprite btnPrimaryNormal;
        public Sprite btnPrimaryHover;
        public Sprite btnPrimaryPressed;
        public Sprite btnPrimaryDisabled;

        [Header("Unified Cozy Pixel Buttons — Secondary (Cancel)")]
        public Sprite btnSecondaryNormal;
        public Sprite btnSecondaryHover;
        public Sprite btnSecondaryPressed;
        public Sprite btnSecondaryDisabled;

        [Header("Unified Cozy Pixel Buttons — Quantity / Neutral")]
        public Sprite btnQtyNormal;
        public Sprite btnQtyHover;
        public Sprite btnQtyPressed;
        public Sprite btnQtyDisabled;

        [Header("Unified Cozy Pixel Buttons — Top Mode Tabs")]
        public Sprite btnTabActive;
        public Sprite btnTabInactive;
        public Sprite btnTabHover;

        [Header("Unified Cozy Pixel Buttons — Category Pills")]
        public Sprite btnCatActive;
        public Sprite btnCatInactive;
        public Sprite btnCatHover;

        [Header("Unified Cozy Pixel Buttons — Close [X]")]
        public Sprite btnCloseNormal;
        public Sprite btnCloseHover;
        public Sprite btnClosePressed;

        [Header("Trash Can Tier Icons (Basic..Iridium)")]
        public Sprite[] trashCanIcons = new Sprite[5];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => cached = null;

        public static StardewShopSprites Load()
        {
            if (cached == null)
                cached = Resources.Load<StardewShopSprites>("NPCShop/StardewShopSprites");
            return cached;
        }
    }
}

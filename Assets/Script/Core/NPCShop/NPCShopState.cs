// ============================================================================
// [CHỨC NĂNG]: NPCShopState — Cửa hàng NPC & Thợ rèn Nâng cấp
// [MODULE]:    Assets/Script/Core/NPCShop/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Cửa hàng NPC & Thợ rèn Nâng cấp trong dự án FarmGame.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.NPCShop
{
    /// <summary>
    /// Shared lightweight modal state & Stardew Valley directional tool area patterns
    /// used by Hoe, Watering Can, Player input blocking, and NPC Shop UIs.
    /// </summary>
    public static class NPCShopState
    {
        public static bool AnyOpen { get; internal set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => AnyOpen = false;
    }

    public static class ToolAreaPattern
    {
        /// <summary>
        /// Returns the exact Stardew Valley tile pattern for a charged Hoe or Watering Can:
        /// Basic: 1 tile
        /// Copper: 1x3 forward line (3 tiles)
        /// Steel: 1x5 forward line (5 tiles)
        /// Gold: 3x3 square (9 tiles, extending forward)
        /// Iridium: 6x3 rectangle (18 tiles, 3 wide x 6 forward)
        /// </summary>
        public static List<Vector3Int> GetChargedCells(Vector3Int origin, Vector2 facing, ToolUpgradeTier tier, bool charged)
        {
            var cells = new List<Vector3Int>(18);
            if (!charged || tier == ToolUpgradeTier.Basic)
            {
                cells.Add(origin);
                return cells;
            }

            Vector3Int fwd = ResolveCardinal(facing);
            Vector3Int right = new Vector3Int(-fwd.y, fwd.x, 0);

            switch (tier)
            {
                case ToolUpgradeTier.Copper:
                    for (int f = 0; f < 3; f++)
                        cells.Add(origin + fwd * f);
                    break;

                case ToolUpgradeTier.Steel:
                    for (int f = 0; f < 5; f++)
                        cells.Add(origin + fwd * f);
                    break;

                case ToolUpgradeTier.Gold:
                    for (int f = 0; f < 3; f++)
                        for (int s = -1; s <= 1; s++)
                            cells.Add(origin + fwd * f + right * s);
                    break;

                case ToolUpgradeTier.Iridium:
                    for (int f = 0; f < 6; f++)
                        for (int s = -1; s <= 1; s++)
                            cells.Add(origin + fwd * f + right * s);
                    break;

                default:
                    cells.Add(origin);
                    break;
            }
            return cells;
        }

        public static Vector3Int ResolveCardinal(Vector2 dir)
        {
            if (dir.sqrMagnitude < 0.0001f) return Vector3Int.down;
            if (Mathf.Abs(dir.x) >= Mathf.Abs(dir.y))
                return dir.x >= 0f ? Vector3Int.right : Vector3Int.left;
            return dir.y >= 0f ? Vector3Int.up : Vector3Int.down;
        }
    }
}

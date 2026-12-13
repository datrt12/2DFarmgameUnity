// ============================================================================
// [CHỨC NĂNG]: Bộ ghép Sprite Nhân vật 8 lớp
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Trộn các lớp texture (thân, tóc, mắt, áo, quần, phụ kiện, mũ) theo bảng màu thành bộ sprite hoàn chỉnh.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.MenuSystem
{
    public enum FarmerDirection
    {
        Down = 0,
        Right = 1,
        Up = 2,
        Left = 3
    }

    public enum FarmerAnimAction
    {
        Idle = 0,
        Walk = 1,
        ToolSwing = 2,   // Hoe, Axe, Pickaxe, Shovel (5-frame overhead chop/strike)
        WeaponSlash = 3, // Sword, Scythe, Dagger (5-frame horizontal sweep/slash)
        Water = 4,       // Watering Can (3-frame forward pour)
        Plant = 5,       // Planting seeds (4-frame crouch & sow)
        Harvest = 6,     // Harvesting crops (4-frame reach down -> lift overhead)
        FishCharge = 7,  // Pulling fishing rod back overhead (2 frames)
        FishCast = 8,    // Whipping fishing rod forward (4 frames)
        FishHold = 9,    // Holding fishing rod steady waiting for bite (1 frame)
        FishReel = 10    // Cranking / tugging fishing rod during bite & minigame (2 frames)
    }

    public sealed class ComposedFarmerSpriteSet
    {
        public readonly Texture2D Atlas;

        // Legacy 4x3 table preserved for CharacterCreationUI & HUD portraits: [dir, 0=Idle, 1=WalkA, 2=WalkB]
        public readonly Sprite[,] Frames = new Sprite[4, 3];

        // Full multi-action sprite table: [action][dir][frame]
        private readonly Dictionary<FarmerAnimAction, Sprite[][]> actionFrames = new();

        public Sprite Portrait => Frames[(int)FarmerDirection.Down, 0];

        public ComposedFarmerSpriteSet(Texture2D atlas)
        {
            Atlas = atlas;
        }

        internal void SetActionFrames(FarmerAnimAction action, Sprite[][] perDirection)
        {
            actionFrames[action] = perDirection;
        }

        public Sprite GetActionFrame(FarmerAnimAction action, FarmerDirection dir, int frameIndex)
        {
            if (actionFrames.TryGetValue(action, out var perDir))
            {
                var arr = perDir[(int)dir];
                if (arr != null && arr.Length > 0)
                    return arr[Mathf.Clamp(frameIndex, 0, arr.Length - 1)];
            }
            return Frames[(int)dir, 0];
        }
        
        public Sprite GetActionFrameByProgress(FarmerAnimAction action, FarmerDirection dir, float normalizedProgress)
        {
            if (actionFrames.TryGetValue(action, out var perDir))
            {
                var arr = perDir[(int)dir];
                if (arr != null && arr.Length > 0)
                {
                    int idx = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(normalizedProgress) * arr.Length), 0, arr.Length - 1);
                    return arr[idx];
                }
            }
            return Frames[(int)dir, 0];
        }

        public int GetFrameCount(FarmerAnimAction action, FarmerDirection dir)
        {
            if (actionFrames.TryGetValue(action, out var perDir))
            {
                var arr = perDir[(int)dir];
                if (arr != null) return arr.Length;
            }
            return 1;
        }
    }

  
    
    public static class FarmerSpriteComposer
    {
        public const int FrameW = 24;
        public const int FrameH = 36;
        // Authentic Stardew Valley scale: 16 pixels = 1 world unit (16x32 farmer body = 1.0 x 2.0 tiles, ~1.69 visible height).
        public const float GameplayPPU = 16f;
        // Foot-grounded pivot (soles at local y = 0, matching Abigail/Sandy NPCs and WorldDepthSorting).
        public static readonly Vector2 GameplayPivot = new(0.5f, 0.08f);

        private readonly struct SourceCell
        {
            public readonly int Row;
            public readonly int Col;
            public readonly bool HideArm;
            public SourceCell(int row, int col, bool hideArm = false)
            {
                Row = row;
                Col = col;
                HideArm = hideArm;
            }
        }

        // Exact Stardew Valley farmer_base..png pose choreography (verified against farmer_poses_2col.png).
        // Index order per action: [0]=Down, [1]=Right, [2]=Up (Left mirrors Right with flipX).
        private static readonly Dictionary<FarmerAnimAction, SourceCell[][]> ActionSpecs = new()
        {
            [FarmerAnimAction.Idle] = new[]
            {
                new[] { new SourceCell(0, 0) },
                new[] { new SourceCell(1, 0) },
                new[] { new SourceCell(2, 0) }
            },
            [FarmerAnimAction.Walk] = new[]
            {
                new[] { new SourceCell(0, 0), new SourceCell(0, 1), new SourceCell(0, 0), new SourceCell(0, 2) },
                new[] { new SourceCell(1, 0), new SourceCell(1, 1), new SourceCell(1, 0), new SourceCell(1, 2) },
                new[] { new SourceCell(2, 0), new SourceCell(2, 1), new SourceCell(2, 0), new SourceCell(2, 2) }
            },
            // Heavy Overhead Swing (Axe, Pickaxe, Hoe, Shovel): Windup -> Overhead -> Whip -> Strike Impact -> Follow-through
            [FarmerAnimAction.ToolSwing] = new[]
            {
                new[] { new SourceCell(11, 0), new SourceCell(4, 0), new SourceCell(4, 1), new SourceCell(11, 3), new SourceCell(11, 4) },
                new[] { new SourceCell(5, 0),  new SourceCell(5, 1), new SourceCell(5, 2), new SourceCell(5, 3),  new SourceCell(5, 4)  },
                new[] { new SourceCell(6, 0),  new SourceCell(6, 1), new SourceCell(6, 2), new SourceCell(6, 3),  new SourceCell(6, 4)  }
            },
            // Wide Horizontal Slash (Sword, Scythe, Dagger): Pull-back -> Sweep -> Mid -> Strike -> Follow-through
            [FarmerAnimAction.WeaponSlash] = new[]
            {
                new[] { new SourceCell(4, 0), new SourceCell(4, 1), new SourceCell(4, 2), new SourceCell(4, 3), new SourceCell(4, 4) },
                new[] { new SourceCell(8, 0), new SourceCell(5, 1), new SourceCell(5, 2), new SourceCell(5, 3), new SourceCell(5, 4) },
                new[] { new SourceCell(6, 0), new SourceCell(6, 1), new SourceCell(6, 2), new SourceCell(6, 3), new SourceCell(6, 4) }
            },
            // Watering Can: Lean forward -> Pour hold -> Recover
            [FarmerAnimAction.Water] = new[]
            {
                new[] { new SourceCell(9, 0),  new SourceCell(9, 1),  new SourceCell(9, 0)  },
                new[] { new SourceCell(5, 5),  new SourceCell(9, 5),  new SourceCell(5, 5)  },
                new[] { new SourceCell(10, 2), new SourceCell(10, 3), new SourceCell(10, 2) }
            },
            // Planting Seeds: Reach down to soil -> Sow -> Stand up
            [FarmerAnimAction.Plant] = new[]
            {
                new[] { new SourceCell(0, 0), new SourceCell(0, 4),  new SourceCell(0, 5),  new SourceCell(0, 4)  },
                new[] { new SourceCell(1, 0), new SourceCell(9, 4),  new SourceCell(9, 5),  new SourceCell(9, 4)  },
                new[] { new SourceCell(2, 0), new SourceCell(10, 2), new SourceCell(10, 3), new SourceCell(10, 2) }
            },
            // Harvesting Crops: Crouch -> Grab -> Lift -> Raise crop joyfully overhead!
            [FarmerAnimAction.Harvest] = new[]
            {
                new[] { new SourceCell(0, 4),  new SourceCell(0, 5),  new SourceCell(9, 2),  new SourceCell(9, 3)  },
                new[] { new SourceCell(9, 4),  new SourceCell(9, 5),  new SourceCell(5, 1),  new SourceCell(10, 0) },
                new[] { new SourceCell(10, 2), new SourceCell(10, 3), new SourceCell(10, 4), new SourceCell(10, 5) }
            },
            // Fishing Charge: Pulling rod back behind head (matched to verified hand positions)
            [FarmerAnimAction.FishCharge] = new[]
            {
                new[] { new SourceCell(11, 0), new SourceCell(4, 0) },
                new[] { new SourceCell(5, 0),  new SourceCell(5, 0) },
                new[] { new SourceCell(6, 0),  new SourceCell(6, 1) }
            },
            // Fishing Cast: Whipping rod forward over head into water
            [FarmerAnimAction.FishCast] = new[]
            {
                new[] { new SourceCell(4, 0), new SourceCell(4, 1), new SourceCell(4, 2), new SourceCell(4, 3) },
                new[] { new SourceCell(5, 0), new SourceCell(5, 1), new SourceCell(5, 2), new SourceCell(5, 3) },
                new[] { new SourceCell(6, 0), new SourceCell(6, 1), new SourceCell(6, 2), new SourceCell(6, 3) }
            },
            // Fishing Hold: Steady rod stance waiting for bite (clean bare-hand hold)
            [FarmerAnimAction.FishHold] = new[]
            {
                new[] { new SourceCell(4, 2) },
                new[] { new SourceCell(5, 3) },
                new[] { new SourceCell(6, 2) }
            },
            // Fishing Reel: Cranking & tugging during bite / minigame (clean bare-hand tug)
            [FarmerAnimAction.FishReel] = new[]
            {
                new[] { new SourceCell(4, 2), new SourceCell(4, 3) },
                new[] { new SourceCell(5, 3), new SourceCell(5, 4) },
                new[] { new SourceCell(6, 2), new SourceCell(6, 3) }
            }
        };

        // Exact key colors measured from Assets/Titemap/Farmer/farmer_base..png
        private static readonly Color32 BaseSkinDark = new(0x6B, 0x00, 0x3A, 255);
        private static readonly Color32 BaseSkinMid = new(0xE0, 0x6B, 0x65, 255);
        private static readonly Color32 BaseSkinLight = new(0xF9, 0xAE, 0x89, 255);

        private static readonly Color32 BaseShoe0 = new(0x3D, 0x11, 0x23, 255);
        private static readonly Color32 BaseShoe1 = new(0x5B, 0x1F, 0x24, 255);
        private static readonly Color32 BaseShoe2 = new(0x77, 0x29, 0x1A, 255);
        private static readonly Color32 BaseShoe3 = new(0xAD, 0x47, 0x1B, 255);

        private static readonly Color32 BaseEyeIris = new(0x5B, 0x1F, 0x24, 255);

        private static readonly Dictionary<string, ComposedFarmerSpriteSet> Cache = new(StringComparer.Ordinal);
        private static readonly List<string> CacheOrder = new();
        private const int MaxCacheEntries = 24;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ClearCache();
        }

        public static void ClearCache()
        {
            foreach (var kv in Cache)
            {
                if (kv.Value?.Atlas != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(kv.Value.Atlas);
                    else UnityEngine.Object.DestroyImmediate(kv.Value.Atlas);
                }
            }
            Cache.Clear();
            CacheOrder.Clear();
        }

        public static ComposedFarmerSpriteSet Compose(CharacterAppearanceData data, CharacterAppearanceDatabase db = null)
        {
            if (data == null) data = CharacterAppearanceData.CreateDefault();
            db ??= CharacterAppearanceDatabase.Load();
            if (db == null || !db.IsReady) return null;

            string key = data.ComputeCacheKey() + "|v2_16ppu_actions";
            if (Cache.TryGetValue(key, out var existing) && existing.Atlas != null)
                return existing;

            var built = BuildSpriteSet(data, db);
            if (built == null) return null;

            if (CacheOrder.Count >= MaxCacheEntries)
            {
                string oldest = CacheOrder[0];
                CacheOrder.RemoveAt(0);
                if (Cache.TryGetValue(oldest, out var oldSet) && oldSet?.Atlas != null)
                    UnityEngine.Object.Destroy(oldSet.Atlas);
                Cache.Remove(oldest);
            }
            Cache[key] = built;
            CacheOrder.Add(key);
            return built;
        }

        private readonly struct PoseRequest
        {
            public readonly int Dir;
            public readonly int Row;
            public readonly int Col;
            public readonly bool HideArm;
            public PoseRequest(int dir, int row, int col, bool hideArm)
            {
                Dir = dir; Row = row; Col = col; HideArm = hideArm;
            }
        }

        private static ComposedFarmerSpriteSet BuildSpriteSet(CharacterAppearanceData data, CharacterAppearanceDatabase db)
        {
            Texture2D bodyTex = string.Equals(data.bodyId, "female", StringComparison.OrdinalIgnoreCase)
                ? db.femaleBaseSheet
                : db.maleBaseSheet;
            if (bodyTex == null || !bodyTex.isReadable) return null;

            int skinRow = ResolvePaletteRow(db.skinTones, data.skinColorId, 0, db.skinColorsTexture.height);
            int shoeRow = ResolvePaletteRow(db.shoeColors, data.shoeColorId, 2, db.shoeColorsTexture.height);

            Color32[] skinPal = ReadPaletteRow(db.skinColorsTexture, skinRow, 3);
            Color32[] shoePal = ReadPaletteRow(db.shoeColorsTexture, shoeRow, 4);

            Color hairCol = CharacterAppearanceData.ParseColor(data.hairColorHex, new Color(0.35f, 0.22f, 0.15f));
            Color eyeCol = CharacterAppearanceData.ParseColor(data.eyeColorHex, new Color(0.23f, 0.37f, 0.62f));
            Color pantsCol = CharacterAppearanceData.ParseColor(data.pantsColorHex, new Color(0.18f, 0.31f, 0.56f));
            Color shirtTint = CharacterAppearanceData.ParseColor(data.shirtTintHex, Color.white);

            int hairIdx = ResolveSheetIndex(db.hairstyles, data.hairStyleId, 0);
            int shirtIdx = ResolveSheetIndex(db.shirts, data.shirtId, 0);
            int accIdx = ResolveSheetIndex(db.accessories, data.accessoryId, -1, out bool accTintHair);
            int hatIdx = ResolveSheetIndex(db.hats, data.hatId, -1);

            bool isFemale = string.Equals(data.bodyId, "female", StringComparison.OrdinalIgnoreCase);

            // Deduplicate all (dir, row, col) poses across all actions so the atlas stays compact & ultra-fast!
            var uniqueList = new List<PoseRequest>(128);
            var keyToIndex = new Dictionary<int, int>(128);
            int RegisterPose(int dir, SourceCell cell)
            {
                int k = (dir << 16) | (cell.Row << 8) | (cell.Col << 1) | (cell.HideArm ? 1 : 0);
                if (!keyToIndex.TryGetValue(k, out int idx))
                {
                    idx = uniqueList.Count;
                    keyToIndex[k] = idx;
                    uniqueList.Add(new PoseRequest(dir, cell.Row, cell.Col, cell.HideArm));
                }
                return idx;
            }

            // Register legacy 4x3 idle/walk frames first
            int[,] legacyIndices = new int[4, 3];
            for (int dir = 0; dir < 4; dir++)
            {
                int baseRow = dir == 0 ? 0 : dir == 2 ? 2 : 1;
                for (int f = 0; f < 3; f++)
                    legacyIndices[dir, f] = RegisterPose(dir, new SourceCell(baseRow, f));
            }

            // Register every action frame
            var actionIndexMap = new Dictionary<FarmerAnimAction, int[][]>();
            foreach (var kv in ActionSpecs)
            {
                var perDir = new int[4][];
                for (int dir = 0; dir < 4; dir++)
                {
                    int specDir = dir == (int)FarmerDirection.Left ? 1 : dir;
                    var cells = kv.Value[specDir];
                    perDir[dir] = new int[cells.Length];
                    for (int i = 0; i < cells.Length; i++)
                        perDir[dir][i] = RegisterPose(dir, cells[i]);
                }
                actionIndexMap[kv.Key] = perDir;
            }

            // Pack all unique frames into a clean grid atlas
            int gridCols = 12;
            int gridRows = Mathf.CeilToInt(uniqueList.Count / (float)gridCols);
            int atlasW = gridCols * FrameW;
            int atlasH = gridRows * FrameH;

            var atlas = new Texture2D(atlasW, atlasH, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "FarmerComposed_" + data.bodyId
            };
            var buffer = new Color32[atlasW * atlasH];

            Color32[] bodyPixels = bodyTex.GetPixels32();
            int bw = bodyTex.width, bh = bodyTex.height;
            Color32[] hairPixels = db.hairstylesSheet != null && db.hairstylesSheet.isReadable ? db.hairstylesSheet.GetPixels32() : null;
            Color32[] shirtPixels = db.shirtsSheet != null && db.shirtsSheet.isReadable ? db.shirtsSheet.GetPixels32() : null;
            Color32[] accPixels = db.accessoriesSheet != null && db.accessoriesSheet.isReadable ? db.accessoriesSheet.GetPixels32() : null;
            Color32[] hatPixels = db.hatsSheet != null && db.hatsSheet.isReadable ? db.hatsSheet.GetPixels32() : null;

            // Measure idle reference head top Y for Down(0,0), Right(1,0), Up(2,0) so every action pose shifts hair/hat/shirt accurately!
            int[] baseHeadTopY = new int[3];
            for (int r = 0; r < 3; r++)
                baseHeadTopY[r] = MeasureHeadTopY(bodyPixels, bw, bh, r, 0, out _);

            const int ox = 4;
            const int oyFromTop = 4;

            for (int i = 0; i < uniqueList.Count; i++)
            {
                var req = uniqueList[i];
                int gx = i % gridCols;
                int gy = i / gridCols;
                int destX = gx * FrameW;
                int destY = (gridRows - 1 - gy) * FrameH;

                int dir = req.Dir;
                bool flipBody = dir == (int)FarmerDirection.Left;
                int refDir = dir == (int)FarmerDirection.Left ? 1 : dir;

                int headTopY = MeasureHeadTopY(bodyPixels, bw, bh, req.Row, req.Col, out int headCenterOffsetX);
                int deltaY = Mathf.Clamp(headTopY - baseHeadTopY[refDir], -3, 6);
                int deltaX = flipBody ? -headCenterOffsetX : headCenterOffsetX;

                // 1. Base Body (skin + shoe + eye swaps)
                BlitCell(bodyPixels, bw, bh, req.Col * 16, req.Row * 32, 16, 32,
                    buffer, atlasW, atlasH, destX + ox, destY, oyFromTop, flipBody,
                    (c, lx, lyTop) => MapBodyPixel(c, lyTop, skinPal, shoePal, eyeCol));

                // 2. Pants (columns 18..23, grayscale tinted by pantsCol)
                BlitCell(bodyPixels, bw, bh, (18 + req.Col) * 16, req.Row * 32, 16, 32,
                    buffer, atlasW, atlasH, destX + ox, destY, oyFromTop, flipBody,
                    (c, lx, lyTop) => MultiplyTint(c, pantsCol));

                // 3. Shirt (8x8 per direction, tracks torso vertical shift)
                if (shirtPixels != null && shirtIdx >= 0)
                {
                    int sCol = shirtIdx % 16;
                    int sGroup = shirtIdx / 16;
                    int sSubRow = dir == 0 ? 0 : dir == 1 ? 1 : dir == 3 ? 2 : 3;
                    int shirtY = oyFromTop + 15 + deltaY + (isFemale ? 1 : 0);
                    BlitCell(shirtPixels, db.shirtsSheet.width, db.shirtsSheet.height,
                        sCol * 8, (sGroup * 4 + sSubRow) * 8, 8, 8,
                        buffer, atlasW, atlasH, destX + ox + 4 + deltaX, destY, shirtY, false,
                        (c, lx, lyTop) => MultiplyTint(c, shirtTint));
                }

                // 4. Hair (16x32, tracks head top & center)
                if (hairPixels != null && hairIdx >= 0)
                {
                    int hCol = hairIdx % 8;
                    int hGroup = hairIdx / 8;
                    int hSubRow = dir == 0 ? 0 : dir == 2 ? 2 : 1;
                    int hairY = oyFromTop + 1 + deltaY + (isFemale ? 1 : 0);
                    BlitCell(hairPixels, db.hairstylesSheet.width, db.hairstylesSheet.height,
                        hCol * 16, (hGroup * 3 + hSubRow) * 32, 16, 32,
                        buffer, atlasW, atlasH, destX + ox + deltaX, destY, hairY, flipBody,
                        (c, lx, lyTop) => MultiplyTint(c, hairCol));
                }

                // 5. Accessory (16x16, hidden on Up)
                if (accPixels != null && accIdx >= 0 && dir != (int)FarmerDirection.Up)
                {
                    int aCol = accIdx % 8;
                    int aGroup = accIdx / 8;
                    int aSubRow = dir == 0 ? 0 : 1;
                    int accY = oyFromTop + 2 + deltaY + (isFemale ? 1 : 0);
                    BlitCell(accPixels, db.accessoriesSheet.width, db.accessoriesSheet.height,
                        aCol * 16, (aGroup * 2 + aSubRow) * 16, 16, 16,
                        buffer, atlasW, atlasH, destX + ox + deltaX, destY, accY, flipBody,
                        (c, lx, lyTop) => accTintHair ? MultiplyTint(c, hairCol) : c);
                }

                // 6. Hat (20x20, tracks head top & center)
                if (hatPixels != null && hatIdx >= 0)
                {
                    int htCol = hatIdx % 12;
                    int htGroup = hatIdx / 12;
                    int htSubRow = dir == 0 ? 0 : dir == 1 ? 1 : dir == 3 ? 2 : 3;
                    int hatY = oyFromTop - 3 + deltaY + (isFemale ? 1 : 0);
                    BlitCell(hatPixels, db.hatsSheet.width, db.hatsSheet.height,
                        htCol * 20, (htGroup * 4 + htSubRow) * 20, 20, 20,
                        buffer, atlasW, atlasH, destX + ox - 2 + deltaX, destY, hatY, false,
                        (c, lx, lyTop) => c);
                }

                // 7. Arms overlay (columns 6..11, drawn AFTER shirt & hair so raised/swinging arms appear cleanly in front!)
                if (!req.HideArm)
                {
                    BlitCell(bodyPixels, bw, bh, (6 + req.Col) * 16, req.Row * 32, 16, 32,
                        buffer, atlasW, atlasH, destX + ox, destY, oyFromTop, flipBody,
                        (c, lx, lyTop) => MapSkinOnly(c, skinPal));
                }
            }

            atlas.SetPixels32(buffer);
            atlas.Apply(false, false);

            var uniqueSprites = new Sprite[uniqueList.Count];
            for (int i = 0; i < uniqueList.Count; i++)
            {
                int gx = i % gridCols;
                int gy = i / gridCols;
                var rect = new Rect(gx * FrameW, (gridRows - 1 - gy) * FrameH, FrameW, FrameH);
                uniqueSprites[i] = Sprite.Create(atlas, rect, GameplayPivot, GameplayPPU, 0, SpriteMeshType.FullRect);
                uniqueSprites[i].name = $"Farmer_{uniqueList[i].Dir}_r{uniqueList[i].Row}_c{uniqueList[i].Col}";
            }

            var set = new ComposedFarmerSpriteSet(atlas);
            for (int dir = 0; dir < 4; dir++)
                for (int f = 0; f < 3; f++)
                    set.Frames[dir, f] = uniqueSprites[legacyIndices[dir, f]];

            foreach (var kv in actionIndexMap)
            {
                var perDir = new Sprite[4][];
                for (int dir = 0; dir < 4; dir++)
                {
                    var ids = kv.Value[dir];
                    perDir[dir] = new Sprite[ids.Length];
                    for (int f = 0; f < ids.Length; f++)
                        perDir[dir][f] = uniqueSprites[ids[f]];
                }
                set.SetActionFrames(kv.Key, perDir);
            }

            return set;
        }

        private static int MeasureHeadTopY(Color32[] pixels, int texW, int texH, int row, int col, out int centerOffsetX)
        {
            int topY = 32;
            int minX = 16, maxX = 0;
            bool found = false;
            for (int ly = 0; ly < 16; ly++)
            {
                int sy = texH - 1 - (row * 32 + ly);
                if (sy < 0 || sy >= texH) continue;
                for (int lx = 0; lx < 16; lx++)
                {
                    int sx = col * 16 + lx;
                    if (sx < 0 || sx >= texW) continue;
                    if (pixels[sy * texW + sx].a > 16)
                    {
                        if (!found) { topY = ly; found = true; }
                        if (ly <= topY + 6)
                        {
                            if (lx < minX) minX = lx;
                            if (lx > maxX) maxX = lx;
                        }
                    }
                }
            }
            if (!found) { centerOffsetX = 0; return 5; }
            float cx = (minX + maxX) * 0.5f;
            centerOffsetX = Mathf.Clamp(Mathf.RoundToInt(cx - 7.5f), -2, 2);
            return topY;
        }

        private static void BlitCell(
            Color32[] src, int srcW, int srcH,
            int srcX, int srcYFromTop, int cellW, int cellH,
            Color32[] dst, int dstW, int dstH,
            int dstBaseX, int dstBaseYBottom, int dstOffsetFromTop,
            bool flipX,
            Func<Color32, int, int, Color32> pixelTransform)
        {
            for (int ly = 0; ly < cellH; ly++)
            {
                int sy = srcH - 1 - (srcYFromTop + ly);
                if (sy < 0 || sy >= srcH) continue;

                int frameYFromTop = dstOffsetFromTop + ly;
                if (frameYFromTop < 0 || frameYFromTop >= FrameH) continue;
                int dy = dstBaseYBottom + (FrameH - 1 - frameYFromTop);
                if (dy < 0 || dy >= dstH) continue;

                for (int lx = 0; lx < cellW; lx++)
                {
                    int sx = srcX + (flipX ? (cellW - 1 - lx) : lx);
                    if (sx < 0 || sx >= srcW) continue;

                    Color32 c = src[sy * srcW + sx];
                    if (c.a < 16) continue;

                    int dx = dstBaseX + lx;
                    if (dx < 0 || dx >= dstW) continue;

                    c = pixelTransform(c, lx, ly);
                    dst[dy * dstW + dx] = AlphaBlend(dst[dy * dstW + dx], c);
                }
            }
        }

        private static Color32 MapBodyPixel(Color32 c, int lyTop, Color32[] skinPal, Color32[] shoePal, Color eyeCol)
        {
            if (ColorEq(c, BaseSkinDark)) return skinPal[0];
            if (ColorEq(c, BaseSkinMid)) return skinPal[1];
            if (ColorEq(c, BaseSkinLight)) return skinPal[2];

            // Shoe palette swap restricted to lower feet region so head outline/eyes stay clean
            if (lyTop >= 24)
            {
                if (ColorEq(c, BaseShoe0)) return shoePal[0];
                if (ColorEq(c, BaseShoe1)) return shoePal[1];
                if (ColorEq(c, BaseShoe2)) return shoePal[2];
                if (ColorEq(c, BaseShoe3)) return shoePal[3];
            }

            // Eye iris tint restricted to face eye band
            if (lyTop >= 8 && lyTop <= 19 && ColorEq(c, BaseEyeIris))
            {
                return (Color32)eyeCol;
            }

            return c;
        }

        private static Color32 MapSkinOnly(Color32 c, Color32[] skinPal)
        {
            if (ColorEq(c, BaseSkinDark)) return skinPal[0];
            if (ColorEq(c, BaseSkinMid)) return skinPal[1];
            if (ColorEq(c, BaseSkinLight)) return skinPal[2];
            return c;
        }

        private static Color32 MultiplyTint(Color32 c, Color tint)
        {
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * tint.r), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * tint.g), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * tint.b), 0, 255),
                c.a);
        }

        private static Color32 AlphaBlend(Color32 bg, Color32 fg)
        {
            if (fg.a >= 250 || bg.a == 0) return fg;
            float a = fg.a / 255f;
            float inv = 1f - a;
            return new Color32(
                (byte)(fg.r * a + bg.r * inv),
                (byte)(fg.g * a + bg.g * inv),
                (byte)(fg.b * a + bg.b * inv),
                (byte)Mathf.Clamp(fg.a + bg.a * inv, 0, 255));
        }

        private static bool ColorEq(Color32 a, Color32 b)
        {
            return Math.Abs(a.r - b.r) <= 3 && Math.Abs(a.g - b.g) <= 3 && Math.Abs(a.b - b.b) <= 3;
        }

        private static Color32[] ReadPaletteRow(Texture2D tex, int rowFromTop, int count)
        {
            var pal = new Color32[count];
            int y = Mathf.Clamp(tex.height - 1 - rowFromTop, 0, tex.height - 1);
            for (int i = 0; i < count; i++)
            {
                int x = Mathf.Clamp(i, 0, tex.width - 1);
                pal[i] = tex.GetPixel(x, y);
            }
            return pal;
        }

        private static int ResolvePaletteRow(List<ColorSwatchOption> list, string id, int fallback, int maxRows)
        {
            if (list != null)
            {
                foreach (var item in list)
                    if (string.Equals(item.id, id, StringComparison.Ordinal))
                        return Mathf.Clamp(item.paletteRow, 0, Mathf.Max(0, maxRows - 1));
            }
            return Mathf.Clamp(fallback, 0, Mathf.Max(0, maxRows - 1));
        }

        private static int ResolveSheetIndex(List<AppearanceOption> list, string id, int fallback)
        {
            return ResolveSheetIndex(list, id, fallback, out _);
        }

        private static int ResolveSheetIndex(List<AppearanceOption> list, string id, int fallback, out bool tintWithHair)
        {
            tintWithHair = false;
            if (list != null)
            {
                foreach (var item in list)
                {
                    if (string.Equals(item.id, id, StringComparison.Ordinal))
                    {
                        tintWithHair = item.tintWithHair;
                        return item.sheetIndex;
                    }
                }
            }
            return fallback;
        }
    }
}

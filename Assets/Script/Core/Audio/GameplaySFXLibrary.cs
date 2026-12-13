// ============================================================================
// [CHỨC NĂNG]: Thư viện Âm thanh Hiệu ứng Gameplay (SFX)
// [MODULE]:    Assets/Script/Core/Audio/
// [MÔ TẢ]:     Lưu trữ toàn bộ AudioClip cho bước chân theo bề mặt, canh tác, công cụ, kinh tế, chế tạo và thế giới.
// ============================================================================
using UnityEngine;

namespace FarmGame.Audio
{
    public enum SurfaceType
    {
        Grass = 0,
        Dirt = 1,
        Wood = 2,
        Stone = 3
    }

    /// <summary>
    /// Centralized ScriptableObject holding all gameplay SFX clips.
    /// Loaded at runtime from Resources/Audio/GameplaySFXLibrary.
    /// Populated automatically by GameplaySFXAutoBinder.
    /// </summary>
    [CreateAssetMenu(fileName = "GameplaySFXLibrary", menuName = "FarmGame/Audio/Gameplay SFX Library")]
    public sealed class GameplaySFXLibrary : ScriptableObject
    {
        public const string ResourcePath = "Audio/GameplaySFXLibrary";

        [Header("Footsteps by Surface")]
        public AudioClip[] footstepGrass;
        public AudioClip[] footstepDirt;
        public AudioClip[] footstepWood;
        public AudioClip[] footstepStone;

        [Header("Farming")]
        public AudioClip hoeTill;
        public AudioClip seedPlant;
        public AudioClip cropHarvest;
        public AudioClip waterPour;
        public AudioClip waterRefill;
        public AudioClip scytheCut;
        public AudioClip itemPickup;

        [Header("Tools, Trees & Mining")]
        public AudioClip axeChop;
        public AudioClip treeFall;
        public AudioClip pickaxeMine;
        public AudioClip rockBreak;

        [Header("Animals (Fallbacks)")]
        public AudioClip animalPet;
        public AudioClip animalHarvest;
        public AudioClip animalFeed;

        [Header("Fishing (Fallbacks)")]
        public AudioClip fishCast;
        public AudioClip fishSplash;
        public AudioClip fishBite;
        public AudioClip fishCatch;
        public AudioClip fishEscape;

        [Header("Economy")]
        public AudioClip coinBuy;
        public AudioClip coinSell;

        [Header("Crafting, Cooking & Blacksmith")]
        public AudioClip craftComplete;
        public AudioClip cookSizzle;
        public AudioClip blacksmithAnvil;

        [Header("Doors & World")]
        public AudioClip doorOpen;
        public AudioClip doorClose;
        public AudioClip sleepChime;
        public AudioClip portalWarp;

        [Header("Skills (Fallbacks)")]
        public AudioClip expGain;
        public AudioClip levelUp;
        public AudioClip specChosen;

        [Header("Global Tuning")]
        [Range(0f, 1.5f)] public float masterSfxScale = 1f;
        [Range(0f, 1f)] public float footstepVolume = 0.32f;

        private static GameplaySFXLibrary cached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => cached = null;

        public static GameplaySFXLibrary LoadDefault()
        {
            if (cached == null)
                cached = Resources.Load<GameplaySFXLibrary>(ResourcePath);
            return cached;
        }

        public AudioClip[] GetFootsteps(SurfaceType surface)
        {
            AudioClip[] arr = surface switch
            {
                SurfaceType.Dirt => footstepDirt,
                SurfaceType.Wood => footstepWood,
                SurfaceType.Stone => footstepStone,
                _ => footstepGrass
            };

            if (HasAnyClip(arr)) return arr;
            if (HasAnyClip(footstepGrass)) return footstepGrass;
            if (HasAnyClip(footstepDirt)) return footstepDirt;
            if (HasAnyClip(footstepStone)) return footstepStone;
            if (HasAnyClip(footstepWood)) return footstepWood;
            return null;
        }

        public static bool HasAnyClip(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return false;
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null) return true;
            return false;
        }

        public static AudioClip PickVariant(AudioClip[] clips, ref int lastIndex)
        {
            if (clips == null || clips.Length == 0) return null;
            int validCount = 0;
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null) validCount++;
            if (validCount == 0) return null;

            if (validCount == 1)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    if (clips[i] != null)
                    {
                        lastIndex = i;
                        return clips[i];
                    }
                }
            }

            // Pick a random valid clip different from lastIndex when possible
            for (int attempt = 0; attempt < 6; attempt++)
            {
                int idx = Random.Range(0, clips.Length);
                if (clips[idx] != null && idx != lastIndex)
                {
                    lastIndex = idx;
                    return clips[idx];
                }
            }

            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null && i != lastIndex)
                {
                    lastIndex = i;
                    return clips[i];
                }
            }

            return clips[Mathf.Clamp(lastIndex, 0, clips.Length - 1)];
        }
    }
}

// ============================================================================
// [CHỨC NĂNG]: AnimalDatabase — Hệ thống Chăn nuôi Gia súc
// [MODULE]:    Assets/Script/Core/Animals/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Chăn nuôi Gia súc trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.Animals
{
    public enum AnimalSpeciesId
    {
        WhiteChicken = 0,
        BrownChicken = 1,
        Duck = 2,
        Rabbit = 3,
        WhiteCow = 4,
        BrownCow = 5,
        Goat = 6,
        Sheep = 7,
        Pig = 8
    }

    public enum AnimalHarvestMode
    {
        GroundDrop = 0,
        DirectInteract = 1
    }

    [Serializable]
    public sealed class AnimalSpriteSet
    {
        public Sprite[] walkDown = new Sprite[4];
        public Sprite[] walkSide = new Sprite[4];
        public Sprite[] walkUp = new Sprite[4];
        public Sprite[] sleep = new Sprite[2];
        public Sprite[] eat = new Sprite[2];

        public Sprite GetWalkFrame(Vector2 dir, int frameIndex, out bool flipX)
        {
            flipX = false;
            Sprite[] arr;
            if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y))
            {
                arr = walkSide;
                flipX = dir.x < 0f;
            }
            else if (dir.y > 0f)
            {
                arr = walkUp;
            }
            else
            {
                arr = walkDown;
            }
            return Pick(arr, frameIndex);
        }

        public Sprite GetSleepFrame(int frameIndex) => Pick(sleep, frameIndex) ?? Pick(walkDown, 0);
        public Sprite GetEatFrame(int frameIndex) => Pick(eat, frameIndex) ?? Pick(walkDown, 0);

        private static Sprite Pick(Sprite[] arr, int index)
        {
            if (arr == null || arr.Length == 0) return null;
            int idx = Mathf.Abs(index) % arr.Length;
            if (arr[idx] != null) return arr[idx];
            for (int i = 0; i < arr.Length; i++)
                if (arr[i] != null) return arr[i];
            return null;
        }
    }

    [Serializable]
    public sealed class AnimalSpeciesConfig
    {
        public AnimalSpeciesId species;
        public string displayName;
        [TextArea(2, 3)] public string description;
        public bool isLargeAnimal;

        [Header("Economy & Lifecycle")]
        [Min(50)] public int buyPrice = 800;
        [Min(1)] public int maturityDays = 2;
        [Min(1)] public int produceIntervalDays = 1;
        public AnimalHarvestMode harvestMode = AnimalHarvestMode.GroundDrop;
        public string harvestActionVerb = "Thu hoạch";

        [Header("Products")]
        public ItemData baseProduct;
        public ItemData deluxeProduct;
        [Range(0f, 1f)] public float maxDeluxeChance = 0.45f;

        [Header("Sprites")]
        public Sprite icon;
        public AnimalSpriteSet adultSprites = new();
        public AnimalSpriteSet babySprites = new();
        public AnimalSpriteSet shearedSprites = new();

        public bool HasShearedVisual => shearedSprites != null && shearedSprites.walkDown != null &&
                                        shearedSprites.walkDown.Length > 0 && shearedSprites.walkDown[0] != null;

        public AnimalSpriteSet GetActiveSpriteSet(bool isAdult, bool isSheared)
        {
            if (!isAdult && babySprites != null && babySprites.walkDown != null && babySprites.walkDown.Length > 0 && babySprites.walkDown[0] != null)
                return babySprites;
            if (isAdult && isSheared && HasShearedVisual)
                return shearedSprites;
            return adultSprites;
        }
    }

    /// <summary>
    /// Central data-driven database of all farm animal species, Stardew sprites,
    /// animal products (Eggs, Milk, Wool, Feathers, Truffles, Hay), and pricing formulas.
    /// </summary>
    [CreateAssetMenu(fileName = "AnimalDatabase", menuName = "FarmGame/Animals/Animal Database")]
    public sealed class AnimalDatabase : ScriptableObject
    {
        public const string ResourcePath = "AnimalDatabase";
        public const int MaxFriendship = 1000; // 5 hearts (200 per heart)

        [Header("Species Catalog")]
        public List<AnimalSpeciesConfig> species = new();

        [Header("Feed & Shared Visuals")]
        public ItemData hayItem;
        public Sprite troughEmptySprite;
        public Sprite troughFullSprite;
        public Sprite heartEmoteSprite;
        public Sprite hungryEmoteSprite;
        public Sprite shadowSprite;

        [Header("Audio")]
        public AudioClip petSound;
        public AudioClip harvestSound;
        public AudioClip feedSound;

        [Header("Pasture Defaults")]
        [Min(2)] public int defaultPastureCapacity = 12;

        private static AnimalDatabase cachedDefault;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => cachedDefault = null;

        public static AnimalDatabase LoadDefault()
        {
            if (cachedDefault == null)
                cachedDefault = Resources.Load<AnimalDatabase>(ResourcePath);
            return cachedDefault;
        }

        public AnimalSpeciesConfig GetSpecies(AnimalSpeciesId id)
        {
            if (species == null) return null;
            for (int i = 0; i < species.Count; i++)
                if (species[i] != null && species[i].species == id)
                    return species[i];
            return null;
        }

        /// <summary>
        /// Dynamic Stardew-like resale price:
        /// - Baby animal: ~50% to 70% of buy price
        /// - Adult animal: 65% to 130% of buy price scaling linearly with Friendship hearts (0..5)
        /// </summary>
        public int ComputeSellPrice(AnimalSpeciesConfig cfg, bool isAdult, int friendship)
        {
            if (cfg == null || cfg.buyPrice <= 0) return 0;
            float heartNorm = Mathf.Clamp01(friendship / (float)MaxFriendship);
            float mult = isAdult
                ? Mathf.Lerp(0.65f, 1.30f, heartNorm)
                : Mathf.Lerp(0.50f, 0.70f, heartNorm);
            return Mathf.Max(25, Mathf.RoundToInt(cfg.buyPrice * mult));
        }

        public static int FriendshipToHearts(int friendship) =>
            Mathf.Clamp(friendship / 200, 0, 5);
    }
}

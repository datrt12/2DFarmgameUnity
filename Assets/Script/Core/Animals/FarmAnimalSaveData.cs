// ============================================================================
// [CHỨC NĂNG]: FarmAnimalSaveData — Hệ thống Chăn nuôi Gia súc
// [MODULE]:    Assets/Script/Core/Animals/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Chăn nuôi Gia súc trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.Animals
{
    [Serializable]
    public sealed class FarmAnimalRecord
    {
        public string uid;
        public int species;
        public string nickname;
        public int ageDays;
        public int friendship; // 0..1000 (200 per heart)
        public bool fedToday;
        public bool pettedToday;
        public int daysSinceProduce;
        public bool hasReadyProduct;
        public bool isSheared;
        public float posX;
        public float posY;

        public AnimalSpeciesId SpeciesId => (AnimalSpeciesId)species;

        public FarmAnimalRecord Clone() => new()
        {
            uid = uid,
            species = species,
            nickname = nickname,
            ageDays = ageDays,
            friendship = friendship,
            fedToday = fedToday,
            pettedToday = pettedToday,
            daysSinceProduce = daysSinceProduce,
            hasReadyProduct = hasReadyProduct,
            isSheared = isSheared,
            posX = posX,
            posY = posY
        };
    }

    [Serializable]
    public sealed class FarmAnimalsSaveData
    {
        public bool starterSeeded;
        public int troughHayCount = 6;
        public int maxCapacity = 12;
        public int lastProcessedDaySerial;
        public List<FarmAnimalRecord> animals = new();

        public FarmAnimalsSaveData Clone()
        {
            var copy = new FarmAnimalsSaveData
            {
                starterSeeded = starterSeeded,
                troughHayCount = troughHayCount,
                maxCapacity = maxCapacity,
                lastProcessedDaySerial = lastProcessedDaySerial,
                animals = new List<FarmAnimalRecord>()
            };
            if (animals != null)
            {
                for (int i = 0; i < animals.Count; i++)
                    if (animals[i] != null) copy.animals.Add(animals[i].Clone());
            }
            return copy;
        }
    }
}

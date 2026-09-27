using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mothlight.Data
{
    [CreateAssetMenu(fileName = "NewCreature", menuName = "Mothlight/Creature Data")]
    public class CreatureData : ScriptableObject
    {
        private const float MinSpawnChance = 0f;
        private const float MaxSpawnChance = 1f;
        private const int FirstLanternLevel = 1;

        [Header("Идентификация")]
        [Tooltip("Уникальный ключ для сохранений. Не менять после релиза.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [Tooltip("Кто это: 'мотылёк', 'жук'... Показывается в бестиарии.")]
        [SerializeField] private string species;

        [Header("Бестиарий")]
        [TextArea(3, 8)]
        [SerializeField] private string bestiaryDescription;
        [SerializeField] private Sprite icon;

        [Header("AR")]
        [SerializeField] private GameObject modelPrefab;

        [Header("Поимка")]
        [SerializeField] private RuneType runeType;
        [SerializeField] private RuneType[] extraRunes = Array.Empty<RuneType>();
        [SerializeField] private Rarity rarity;

        [Header("Появление на карте")]
        [SerializeField] private ActiveTime activeTimes = ActiveTime.Always;
        [Range(MinSpawnChance, MaxSpawnChance)]
        [SerializeField] private float spawnChance = MaxSpawnChance;
        [Tooltip("С какого уровня фонаря дух начинает появляться на карте.")]
        [Min(FirstLanternLevel)]
        [SerializeField] private int requiredLanternLevel = FirstLanternLevel;
        [SerializeField] private bool isTutorial;

        public string Id => id;
        public string DisplayName => displayName;
        public string Species => species;
        public string BestiaryDescription => bestiaryDescription;
        public Sprite Icon => icon;
        public GameObject ModelPrefab => modelPrefab;
        public RuneType RuneType => runeType;
        public Rarity Rarity => rarity;
        public float SpawnChance => spawnChance;
        public int RequiredLanternLevel => requiredLanternLevel;
        public bool IsTutorial => isTutorial;
        public ActiveTime ActiveTimes => activeTimes;

        public bool IsActiveDuring(ActiveTime currentMask) => (activeTimes & currentMask) != 0;

        public IReadOnlyList<RuneType> RuneSequence
        {
            get
            {
                var sequence = new List<RuneType> { runeType };
                if (extraRunes != null)
                {
                    sequence.AddRange(extraRunes);
                }

                return sequence;
            }
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                id = name;
            }
        }
    }
}

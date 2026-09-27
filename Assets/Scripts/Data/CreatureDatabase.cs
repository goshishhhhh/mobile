using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Mothlight.Data
{
    [CreateAssetMenu(fileName = "CreatureDatabase", menuName = "Mothlight/Creature Database")]
    public class CreatureDatabase : ScriptableObject
    {
        [SerializeField] private List<CreatureData> creatures = new();

        public IReadOnlyList<CreatureData> Creatures => creatures;

        public CreatureData GetById(string id)
        {
            foreach (CreatureData creature in creatures)
            {
                if (creature != null && creature.Id == id)
                {
                    return creature;
                }
            }

            return null;
        }

        public CreatureData Find(Predicate<CreatureData> match)
        {
            foreach (CreatureData creature in creatures)
            {
                if (creature != null && match(creature))
                {
                    return creature;
                }
            }

            return null;
        }

        public CreatureData PickRandomWeighted() => PickRandomWeighted(null);

        public CreatureData PickRandomWeighted(Predicate<CreatureData> filter) => PickWeighted(Random.value, filter);

        public CreatureData PickWeighted(float roll01, Predicate<CreatureData> filter)
        {
            float total = 0f;
            foreach (CreatureData creature in creatures)
            {
                if (IsCandidate(creature, filter))
                {
                    total += creature.SpawnChance;
                }
            }

            if (total <= 0f)
            {
                return null;
            }

            float roll = Mathf.Clamp01(roll01) * total;
            CreatureData last = null;
            foreach (CreatureData creature in creatures)
            {
                if (!IsCandidate(creature, filter))
                {
                    continue;
                }

                last = creature;
                roll -= creature.SpawnChance;
                if (roll <= 0f)
                {
                    return creature;
                }
            }

            return last;
        }

        private static bool IsCandidate(CreatureData creature, Predicate<CreatureData> filter)
        {
            return creature != null && creature.SpawnChance > 0f && (filter == null || filter(creature));
        }

        private void OnValidate()
        {
            var seen = new HashSet<string>();
            foreach (CreatureData creature in creatures)
            {
                if (creature != null && !seen.Add(creature.Id))
                {
                    Debug.LogWarning($"[CreatureDatabase] Повторяющийся id '{creature.Id}' — сохранения будут путаться.", this);
                }
            }
        }
    }
}

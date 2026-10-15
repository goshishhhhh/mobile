using System;
using Mothlight.Core;
using Mothlight.Data;
using UnityEngine;

namespace Mothlight.Bestiary
{
    public class BestiaryService : MonoBehaviour
    {
        [SerializeField] private SaveService saveService;
        [SerializeField] private LanternService lanternService;
        [SerializeField] private CreatureDatabase database;

        public event Action<CreatureData, CatchRegistration> CatchRegistered;

        public CreatureDatabase Database => database;

        public int LanternLevel => lanternService.Level;

        public int TotalCount => database.Creatures.Count;

        public int UnlockedCount
        {
            get
            {
                int unlocked = 0;
                foreach (CreatureData creature in database.Creatures)
                {
                    if (IsUnlocked(creature))
                    {
                        unlocked++;
                    }
                }

                return unlocked;
            }
        }

        public CatchRegistration RegisterCatch(CreatureData creature)
        {
            if (creature == null)
            {
                Debug.LogWarning("[BestiaryService] Попытка зарегистрировать поимку без CreatureData.");
                return default;
            }

            int count = saveService.AddCatch(creature.Id);
            int xp = lanternService.XpForRarity(creature.Rarity);
            bool leveledUp = lanternService.AddXp(xp);

            var registration = new CatchRegistration(count, xp, leveledUp, lanternService.Level);
            CatchRegistered?.Invoke(creature, registration);
            return registration;
        }

        public bool IsUnlocked(CreatureData creature)
        {
            return GetCatchCount(creature) > 0;
        }

        public int GetCatchCount(CreatureData creature)
        {
            return creature == null ? 0 : saveService.GetCatchCount(creature.Id);
        }
    }
}

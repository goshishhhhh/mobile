using System;
using Mothlight.Data;
using UnityEngine;

namespace Mothlight.Core
{
    public class LanternService : MonoBehaviour
    {
        [SerializeField] private SaveService saveService;
        [SerializeField] private LanternConfig config;

        [Header("Заряд света")]
        [SerializeField] private float maxCharge = 100f;
        [SerializeField] private float secondsToFullCharge = 900f;
        [Tooltip("Сколько света стоит приманка духов.")]
        [SerializeField] private float lureCost = 40f;
        [Tooltip("Сколько метров нужно пройти, чтобы получить единицу света.")]
        [SerializeField] private float walkMetersPerCharge = 25f;

        public event Action<int> LevelChanged;

        public event Action ChargeChanged;

        public int Level => config.LevelForXp(Xp);
        public int Xp => saveService.LanternXp;
        public int MaxLevel => config.MaxLevel;
        public bool IsMaxLevel => Level >= MaxLevel;

        public float ActivationRadius => config.GetLevel(Level).activationRadius;
        public float AccuracyThreshold => config.GetLevel(Level).accuracyThreshold;

        public int XpForNextLevel => IsMaxLevel ? Xp : config.GetLevel(Level + 1).xpRequired;

        public float MaxCharge => maxCharge;
        public float LureCost => lureCost;
        public float WalkMetersPerCharge => walkMetersPerCharge;
        public bool CanLure => Charge >= lureCost;

        public float Charge
        {
            get
            {
                long stamp = saveService.ChargeStamp;
                if (stamp <= 0 || stamp > DateTime.MaxValue.Ticks)
                {
                    return Mathf.Min(maxCharge, saveService.StoredCharge);
                }

                double seconds = Math.Max(0.0, (DateTime.UtcNow - new DateTime(stamp, DateTimeKind.Utc)).TotalSeconds);
                float regen = maxCharge / Mathf.Max(1f, secondsToFullCharge);
                return Mathf.Min(maxCharge, saveService.StoredCharge + (float)seconds * regen);
            }
        }

        public int XpForRarity(Rarity rarity) => config.XpForRarity(rarity);

        public bool AddXp(int amount)
        {
            int oldLevel = Level;
            int newXp = Xp + Mathf.Max(0, amount);
            int newLevel = config.LevelForXp(newXp);
            saveService.SetLantern(newLevel, newXp);

            if (newLevel == oldLevel)
            {
                return false;
            }

            LevelChanged?.Invoke(newLevel);
            return true;
        }

        public bool TrySpend(float amount)
        {
            float current = Charge;
            if (current < amount)
            {
                return false;
            }

            StoreCharge(current - amount);
            return true;
        }

        public void AddCharge(float amount)
        {
            StoreCharge(Mathf.Min(maxCharge, Charge + Mathf.Max(0f, amount)));
        }

        public void DebugLevelUp()
        {
            if (!IsMaxLevel)
            {
                AddXp(XpForNextLevel - Xp);
            }
        }

        private void StoreCharge(float value)
        {
            saveService.SetCharge(Mathf.Clamp(value, 0f, maxCharge), DateTime.UtcNow.Ticks);
            ChargeChanged?.Invoke();
        }
    }
}

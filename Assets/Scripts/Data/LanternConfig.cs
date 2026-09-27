using UnityEngine;

namespace Mothlight.Data
{
    [CreateAssetMenu(fileName = "LanternConfig", menuName = "Mothlight/Lantern Config")]
    public class LanternConfig : ScriptableObject
    {
        [Tooltip("Уровни по порядку: элемент 0 - уровень 1.")]
        [SerializeField] private LanternLevelInfo[] levels =
        {
            new() { xpRequired = 0, activationRadius = 30f, accuracyThreshold = 0.8f }
        };

        [Tooltip("Опыт за поимку по редкости: Common, Uncommon, Rare, Legendary.")]
        [SerializeField] private int[] xpPerRarity = { 1, 2, 3, 5 };

        public int MaxLevel => levels.Length;

        public LanternLevelInfo GetLevel(int level)
        {
            return levels[Mathf.Clamp(level, 1, MaxLevel) - 1];
        }

        public int LevelForXp(int xp)
        {
            int level = 1;
            for (int i = 0; i < levels.Length; i++)
            {
                if (xp >= levels[i].xpRequired)
                {
                    level = i + 1;
                }
            }

            return level;
        }

        public int XpForRarity(Rarity rarity)
        {
            int index = (int)rarity;
            return index >= 0 && index < xpPerRarity.Length ? xpPerRarity[index] : 1;
        }
    }
}

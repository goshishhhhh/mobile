using Mothlight.Data;

namespace Mothlight.Bestiary
{
    public static class RarityDisplayNames
    {
        public static string Get(Rarity rarity) => rarity switch
        {
            Rarity.Common => "Обычный",
            Rarity.Uncommon => "Необычный",
            Rarity.Rare => "Редкий",
            Rarity.Legendary => "Легендарный",
            _ => rarity.ToString()
        };
    }
}

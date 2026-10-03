using System;
using Mothlight.Data;

namespace Mothlight.Map
{
    public class SpawnPoint
    {
        public SpawnPoint(string key, long window, GeoCoordinate position, CreatureData creature, DateTime expiresUtc,
            bool isLure = false)
        {
            Key = key;
            Window = window;
            Position = position;
            Creature = creature;
            ExpiresUtc = expiresUtc;
            IsLure = isLure;
        }

        public string Key { get; }

        public long Window { get; }

        public GeoCoordinate Position { get; }
        public CreatureData Creature { get; }
        public DateTime ExpiresUtc { get; }

        public bool IsLure { get; }

        public bool IsExpired => DateTime.UtcNow >= ExpiresUtc;
    }
}

using System;
using UnityEngine;

namespace Mothlight.Data
{
    [Serializable]
    public struct LanternLevelInfo
    {
        [Tooltip("Сколько опыта нужно, чтобы достичь этого уровня.")]
        public int xpRequired;
        public float activationRadius;
        [Range(0f, 1f)]
        public float accuracyThreshold;
    }
}

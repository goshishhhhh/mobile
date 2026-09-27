using System;
using System.Collections.Generic;

namespace Mothlight.Core
{
    [Serializable]
    public class ProgressData
    {
        public const int CurrentVersion = 4;
        public const float StartLanternCharge = 60f;
        public const int StartLanternLevel = 1;

        public int version = CurrentVersion;
        public int lanternLevel = StartLanternLevel;
        public int lanternXp;
        public List<CatchRecord> catches = new();

        public List<string> consumedSpawns = new();

        public float lanternCharge = StartLanternCharge;
        public long chargeStampUtc;

        public List<TrailPoint> trail = new();
    }
}

namespace Mothlight.Bestiary
{
    public readonly struct CatchRegistration
    {
        public CatchRegistration(int catchCount, int xpGained, bool leveledUp, int lanternLevel)
        {
            CatchCount = catchCount;
            XpGained = xpGained;
            LeveledUp = leveledUp;
            LanternLevel = lanternLevel;
        }

        public int CatchCount { get; }
        public int XpGained { get; }
        public bool LeveledUp { get; }
        public int LanternLevel { get; }

        public bool IsNewSpecies => CatchCount == 1;
    }
}

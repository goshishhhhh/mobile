using Mothlight.Data;

namespace Mothlight.Catch
{
    public readonly struct RuneRecognitionResult
    {
        public static readonly RuneRecognitionResult None = new(default, 0f, false);

        public RuneRecognitionResult(RuneType rune, float score, bool hasMatch)
        {
            Rune = rune;
            Score = score;
            HasMatch = hasMatch;
        }

        public RuneType Rune { get; }

        public float Score { get; }

        public bool HasMatch { get; }

        public override string ToString() => HasMatch ? $"{Rune} ({Score:P0})" : "нет совпадения";
    }
}

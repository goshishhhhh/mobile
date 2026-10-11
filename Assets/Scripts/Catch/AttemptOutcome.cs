namespace Mothlight.Catch
{
    public readonly struct AttemptOutcome
    {
        private AttemptOutcome(AttemptKind kind, string message)
        {
            Kind = kind;
            Message = message;
        }

        public AttemptKind Kind { get; }

        public string Message { get; }

        public static AttemptOutcome Caught(string message = null) => new(AttemptKind.Caught, message);
        public static AttemptOutcome Progress(string message) => new(AttemptKind.Progress, message);
        public static AttemptOutcome Miss(string message = null) => new(AttemptKind.Miss, message);
        public static AttemptOutcome Ignored(string message) => new(AttemptKind.Ignored, message);
    }
}

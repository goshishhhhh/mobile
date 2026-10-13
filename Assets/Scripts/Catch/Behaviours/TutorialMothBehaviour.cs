using UnityEngine;

namespace Mothlight.Catch.Behaviours
{
    public class TutorialMothBehaviour : CreatureBehaviour
    {
        [Tooltip("Насколько снижен порог точности для новичка.")]
        [SerializeField] private float thresholdBonus = 0.1f;
        [SerializeField] private string missMessage = "Почти! Обведите контур ещё раз";

        public override float ThresholdOffset => -thresholdBonus;

        public override bool ShowRuneHint => true;

        public override string StatusSuffix => "обведите светящийся контур";

        // Обучение нельзя провалить
        public override int GetMaxAttempts(int defaultAttempts) => int.MaxValue;

        public override AttemptOutcome EvaluateAttempt(bool runeCorrect)
        {
            return runeCorrect ? AttemptOutcome.Caught() : AttemptOutcome.Miss(missMessage);
        }
    }
}

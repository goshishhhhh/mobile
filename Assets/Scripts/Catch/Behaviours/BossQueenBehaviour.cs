using System.Collections.Generic;
using Mothlight.Data;
using UnityEngine;

namespace Mothlight.Catch.Behaviours
{
    public class BossQueenBehaviour : CreatureBehaviour
    {
        [SerializeField] private int bossAttempts = 5;
        [Tooltip("Небольшое послабление порога: три руны подряд и так сложно.")]
        [SerializeField] private float thresholdBonus = 0.03f;
        [SerializeField] private Color stepColor = new(0.75f, 0.3f, 1f);
        [SerializeField] private string resetMessage = "Чары сброшены — начните цепочку заново";
        [SerializeField] private string victoryMessage = "Королева Тлена повержена!";

        private IReadOnlyList<RuneType> sequence;
        private int step;

        public override RuneType CurrentRune => sequence != null && sequence.Count > 0 ? sequence[step] : base.CurrentRune;

        public override float ThresholdOffset => -thresholdBonus;

        public override string StatusSuffix => $"руна {step + 1} из {Count}";

        private int Count => sequence?.Count ?? 1;

        public override int GetMaxAttempts(int defaultAttempts) => bossAttempts;

        public override AttemptOutcome EvaluateAttempt(bool runeCorrect)
        {
            if (!runeCorrect)
            {
                step = 0;
                Context.View.ClearTint();
                return AttemptOutcome.Miss(resetMessage);
            }

            step++;
            if (step >= Count)
            {
                return AttemptOutcome.Caught(victoryMessage);
            }

            Context.View.SetTint(stepColor, (float)step / Count);
            return AttemptOutcome.Progress($"Руна {step} из {Count} принята!");
        }

        protected override void OnBegin()
        {
            sequence = Context.Creature != null ? Context.Creature.RuneSequence : null;
            step = 0;
        }
    }
}

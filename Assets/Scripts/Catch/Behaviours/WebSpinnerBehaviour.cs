using System.Collections;
using Mothlight.Core;
using UnityEngine;

namespace Mothlight.Catch.Behaviours
{
    public class WebSpinnerBehaviour : CreatureBehaviour
    {
        [SerializeField] private float strandInterval = 2.5f;
        [SerializeField] private int strandsPerTick = 1;
        [SerializeField] private int strandsPerMiss = 3;
        [Tooltip("При таком числе нитей экран затянут полностью.")]
        [SerializeField] private int maxStrands = 14;
        [SerializeField] private string missMessage = "Паутинница плетёт быстрее!";
        [SerializeField] private string escapeMessage = "Паутина затянула экран, паучиха ускользнула";

        public override string StatusSuffix => $"паутина {Context.Effects.StrandCount}/{maxStrands}";

        public override AttemptOutcome EvaluateAttempt(bool runeCorrect)
        {
            if (runeCorrect)
            {
                return AttemptOutcome.Caught();
            }

            Weave(strandsPerMiss);
            return AttemptOutcome.Miss(missMessage);
        }

        public override void End(bool caught)
        {
            base.End(caught);
            Context.Effects.ClearWeb();
        }

        protected override void OnBegin()
        {
            StartCoroutine(WeaveLoop());
        }

        private IEnumerator WeaveLoop()
        {
            while (IsActive)
            {
                yield return new WaitForSeconds(strandInterval);
                Weave(strandsPerTick);
            }
        }

        private void Weave(int count)
        {
            if (!IsActive)
            {
                return;
            }

            Context.Effects.AddStrands(count);
            GameManager.Instance?.Audio?.PlayWeb();
            GameManager.Instance?.Settings?.Vibrate(HapticPattern.Tick);
            Context.RefreshStatus();

            if (Context.Effects.StrandCount >= maxStrands)
            {
                Context.ForceEscape(escapeMessage);
            }
        }
    }
}

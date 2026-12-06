using System.Collections;
using Mothlight.Core;
using UnityEngine;

namespace Mothlight.Catch.Behaviours
{
    public class CounterMantisBehaviour : CreatureBehaviour
    {
        [SerializeField] private Vector2 guardDurationRange = new(2.5f, 4f);
        [SerializeField] private float vulnerableDuration = 2.2f;
        [SerializeField] private Color guardColor = new(1f, 0.25f, 0.2f);
        [SerializeField] private Color vulnerableColor = new(0.3f, 1f, 0.45f);
        [Range(0f, 1f)]
        [SerializeField] private float tintStrength = 0.6f;
        [SerializeField] private string counterMessage = "Скрежет контратакует! Ждите зелёного окна";

        private bool vulnerable;

        public override string StatusSuffix => vulnerable ? "УЯЗВИМ, рисуйте!" : "в защитной стойке";

        public override AttemptOutcome EvaluateAttempt(bool runeCorrect)
        {
            if (!vulnerable)
            {
                return AttemptOutcome.Miss(counterMessage);
            }

            return base.EvaluateAttempt(runeCorrect);
        }

        protected override void OnBegin()
        {
            StartCoroutine(StanceLoop());
        }

        private IEnumerator StanceLoop()
        {
            while (IsActive)
            {
                SetVulnerable(false);
                yield return new WaitForSeconds(Random.Range(guardDurationRange.x, guardDurationRange.y));
                SetVulnerable(true);
                yield return new WaitForSeconds(vulnerableDuration);
            }
        }

        private void SetVulnerable(bool value)
        {
            vulnerable = value;
            Context.View.SetTint(value ? vulnerableColor : guardColor, tintStrength);
            if (value)
            {
                GameManager.Instance?.Audio?.PlayVulnerable();
                GameManager.Instance?.Settings?.Vibrate(HapticPattern.Tick);
            }

            Context.RefreshStatus();
        }
    }
}

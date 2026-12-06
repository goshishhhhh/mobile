using System.Collections;
using Mothlight.AR;
using Mothlight.Core;
using UnityEngine;

namespace Mothlight.Catch.Behaviours
{
    public class HidingBeetleBehaviour : CreatureBehaviour
    {
        [SerializeField] private Vector2 visibleDurationRange = new(2.5f, 4f);
        [SerializeField] private Vector2 hiddenDurationRange = new(1.5f, 2.5f);
        [SerializeField] private string hiddenMessage = "Ржавник спрятался, жди!";

        private bool hidden;
        private float nextLightLureTime;

        public override string StatusSuffix => hidden ? "спрятался!" : "на виду";

        public override AttemptOutcome EvaluateAttempt(bool runeCorrect)
        {
            if (hidden)
            {
                return AttemptOutcome.Ignored(hiddenMessage);
            }

            return base.EvaluateAttempt(runeCorrect);
        }

        public override void End(bool caught)
        {
            base.End(caught);
            hidden = false;
            Context.View.SetHidden(false);
        }

        protected override void OnBegin()
        {
            nextLightLureTime = 0f;
            StartCoroutine(HideLoop());
        }

        private void Update()
        {
            if (!IsActive || !hidden || Time.unscaledTime < nextLightLureTime)
            {
                return;
            }

            if (AREnvironmentLight.Active != null && AREnvironmentLight.Active.IsBright)
            {
                nextLightLureTime = Time.unscaledTime + 2.5f;
                SetHidden(false);
                GameManager.Instance?.Audio?.PlayVulnerable();
                GameManager.Instance?.Settings?.Vibrate(HapticPattern.Tick);
                Context.Feedback.PlaySuccess("Свет выманил Ржавника!", playSound: false);
            }
        }

        private IEnumerator HideLoop()
        {
            while (IsActive)
            {
                yield return new WaitForSeconds(Random.Range(visibleDurationRange.x, visibleDurationRange.y));
                SetHidden(true);
                yield return new WaitForSeconds(Random.Range(hiddenDurationRange.x, hiddenDurationRange.y));
                SetHidden(false);
            }
        }

        private void SetHidden(bool value)
        {
            hidden = value;
            Context.View.SetHidden(value);
            Context.RefreshStatus();
        }
    }
}

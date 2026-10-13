using System.Collections;
using UnityEngine;

namespace Mothlight.Catch.Behaviours
{
    public class HidingBeetleBehaviour : CreatureBehaviour
    {
        [SerializeField] private Vector2 visibleDurationRange = new(2.5f, 4f);
        [SerializeField] private Vector2 hiddenDurationRange = new(1.5f, 2.5f);
        [SerializeField] private string hiddenMessage = "Ржавник спрятался — дождитесь, пока вылезет";

        private bool hidden;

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
            StartCoroutine(HideLoop());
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

using System.Collections;
using UnityEngine;

namespace Mothlight.Catch.Behaviours
{
    public class DewdropBehaviour : CreatureBehaviour
    {
        [Tooltip("Насколько строже порог точности.")]
        [SerializeField] private float thresholdPenalty = 0.05f;
        [Tooltip("Максимальное смещение от исходной точки, метры.")]
        [SerializeField] private float wanderRadius = 0.6f;
        [SerializeField] private Vector2 idleHopIntervalRange = new(5f, 8f);
        [SerializeField] private string missMessage = "Росинка соскользнула в сторону";

        private Vector3 origin;

        public override float ThresholdOffset => thresholdPenalty;

        public override AttemptOutcome EvaluateAttempt(bool runeCorrect)
        {
            if (runeCorrect)
            {
                return AttemptOutcome.Caught();
            }

            Hop();
            return AttemptOutcome.Miss(missMessage);
        }

        protected override void OnBegin()
        {
            origin = Context.View.BaseLocalPosition;
            StartCoroutine(IdleHops());
        }

        private IEnumerator IdleHops()
        {
            while (IsActive)
            {
                yield return new WaitForSeconds(Random.Range(idleHopIntervalRange.x, idleHopIntervalRange.y));

                if (!Context.Drawer.IsDrawing)
                {
                    Hop();
                }
            }
        }

        private void Hop()
        {
            Vector2 offset = Random.insideUnitCircle;
            float rx = Mathf.Min(0.20f, wanderRadius * 0.35f);
            float ry = Mathf.Min(0.14f, wanderRadius * 0.25f);
            Vector3 delta = new Vector3(offset.x * rx, offset.y * ry, Random.Range(-0.12f, 0.12f));
            Context.View.GlideTo(origin + delta);
        }
    }
}

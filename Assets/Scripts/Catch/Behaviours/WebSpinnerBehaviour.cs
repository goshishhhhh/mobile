using System.Collections;
using Mothlight.Core;
using UnityEngine;
using UnityEngine.InputSystem;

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

        private Vector3 prevAccel;
        private bool hasPrevAccel;
        private Vector3 prevForward;
        private bool hasPrevForward;
        private float nextShakeTime;
        private bool enabledAccelerometer;

        public override string StatusSuffix
        {
            get
            {
                int count = Context.Effects.StrandCount;
                return count >= 2
                    ? $"паутина {count}/{maxStrands}, встряхни!"
                    : $"паутина {count}/{maxStrands}";
            }
        }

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
            DisableAccelerometerIfOwned();
            if (Context != null && Context.Effects != null)
            {
                Context.Effects.ClearWeb();
            }
        }

        private void OnDisable()
        {
            DisableAccelerometerIfOwned();
        }

        protected override void OnBegin()
        {
            hasPrevAccel = false;
            hasPrevForward = false;
            nextShakeTime = 0f;

            if (Accelerometer.current != null && !Accelerometer.current.enabled)
            {
                InputSystem.EnableDevice(Accelerometer.current);
                enabledAccelerometer = true;
            }

            StartCoroutine(WeaveLoop());
        }

        private void DisableAccelerometerIfOwned()
        {
            if (!enabledAccelerometer)
            {
                return;
            }

            enabledAccelerometer = false;
            if (Accelerometer.current != null && Accelerometer.current.enabled)
            {
                InputSystem.DisableDevice(Accelerometer.current);
            }
        }

        private void Update()
        {
            if (!IsActive)
            {
                return;
            }

            if (Context.Effects.StrandCount == 0 || Time.unscaledTime < nextShakeTime)
            {
                SampleMotion();
                return;
            }

            if (DetectShake())
            {
                int removed = Context.Effects.RemoveStrands(3);
                if (removed > 0)
                {
                    nextShakeTime = Time.unscaledTime + 0.55f;
                    GameManager.Instance?.Audio?.PlayLanternLure();
                    GameManager.Instance?.Settings?.Vibrate(HapticPattern.Tick);
                    Context.RefreshStatus();
                    Context.Feedback.PlaySuccess("Паутина стряхнута!", playSound: false);
                }
            }
        }

        private void SampleMotion()
        {
            if (Accelerometer.current != null && Accelerometer.current.enabled)
            {
                prevAccel = Accelerometer.current.acceleration.ReadValue();
                hasPrevAccel = true;
            }

            if (Context.CameraTransform != null)
            {
                prevForward = Context.CameraTransform.forward;
                hasPrevForward = true;
            }
        }

        private bool DetectShake()
        {
            bool shaken = false;

            if (Accelerometer.current != null && Accelerometer.current.enabled)
            {
                Vector3 accel = Accelerometer.current.acceleration.ReadValue();
                if (hasPrevAccel && (accel - prevAccel).sqrMagnitude > 1.8f)
                {
                    shaken = true;
                }

                prevAccel = accel;
                hasPrevAccel = true;
            }

            if (Context.CameraTransform != null)
            {
                Vector3 fwd = Context.CameraTransform.forward;
                if (hasPrevForward && Time.deltaTime > Mathf.Epsilon)
                {
                    float angularSpeed = Vector3.Angle(prevForward, fwd) / Time.deltaTime;
                    if (angularSpeed > 220f)
                    {
                        shaken = true;
                    }
                }

                prevForward = fwd;
                hasPrevForward = true;
            }

            return shaken;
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

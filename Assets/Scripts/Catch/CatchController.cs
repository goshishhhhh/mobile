using System;
using System.Collections;
using System.Collections.Generic;
using Mothlight.AR;
using Mothlight.Bestiary;
using Mothlight.Core;
using Mothlight.Data;
using UnityEngine;

namespace Mothlight.Catch
{
    public class CatchController : MonoBehaviour
    {
        private const int UnlimitedAttemptsDisplay = 99;

        [Header("Ссылки")]
        [SerializeField] private EncounterProvider encounter;
        [SerializeField] private CreatureSpawner spawner;
        [SerializeField] private RuneDrawer drawer;
        [SerializeField] private RuneRecognizer recognizer;
        [SerializeField] private CatchFeedback feedback;
        [SerializeField] private CatchScreenEffects effects;
        [SerializeField] private RuneHintView runeHint;
        [SerializeField] private CatchResultPopup resultPopup;

        [Header("Правила")]
        [SerializeField] private int maxAttempts = 3;
        [Tooltip("Порог точности, если нет LanternService (запуск без GameRoot).")]
        [Range(0f, 1f)]
        [SerializeField] private float fallbackThreshold = 0.8f;
        [Tooltip("Границы итогового порога после всех поправок.")]
        [SerializeField] private Vector2 thresholdClamp = new(0.55f, 0.95f);
        [Tooltip("Руна, если существо не определено (нет каталога).")]
        [SerializeField] private RuneType fallbackRune = RuneType.Circle;

        [Header("Тексты")]
        [SerializeField] private string caughtMessage = "Поймано!";
        [SerializeField] private string missMessage = "Мимо";
        [SerializeField] private string escapedMessage = "Дух улетел";

        [Header("Тайминги")]
        [SerializeField] private float resultPopupDelay = 1.2f;
        [Tooltip("Пауза перед возвратом на карту после побега.")]
        [SerializeField] private float returnToMapDelay = 2.5f;

        private CreatureBehaviour behaviour;
        private int attemptsLeft;
        private int progressStep;
        private CreatureData targetCreature;

        public event Action<CreatureData> CreatureCaught;
        public event Action<CreatureData> CreatureEscaped;

        public bool IsActive { get; private set; }

        private void Awake()
        {
            drawer.enabled = false;
            runeHint.Hide();
            if (GameManager.Instance != null && GameManager.Instance.IsTerrariumMode)
            {
                enabled = false;
            }
        }

        private void OnEnable()
        {
            spawner.CreatureSpawned += OnCreatureSpawned;
            drawer.StrokeStarted += OnStrokeStarted;
            drawer.StrokeCompleted += OnStrokeCompleted;
        }

        private void OnDisable()
        {
            spawner.CreatureSpawned -= OnCreatureSpawned;
            drawer.StrokeStarted -= OnStrokeStarted;
            drawer.StrokeCompleted -= OnStrokeCompleted;
        }

        public void RefreshStatus()
        {
            if (!IsActive)
            {
                return;
            }

            UpdateStatus();
            UpdateHint();
        }

        public void ForceEscape(string message, bool explode)
        {
            if (IsActive)
            {
                Escape(message, explode);
            }
        }

        private void OnCreatureSpawned(GameObject creature)
        {
            targetCreature = encounter.Creature;

            // Префаб без поведения ловится по базовым правилам
            if (!creature.TryGetComponent(out behaviour))
            {
                behaviour = creature.AddComponent<CreatureBehaviour>();
            }

            creature.TryGetComponent(out CreatureView view);
            var context = new CatchContext(this, feedback, effects, drawer, view, spawner.CameraTransform, targetCreature, fallbackRune);

            attemptsLeft = behaviour.GetMaxAttempts(maxAttempts);
            progressStep = 0;
            IsActive = true;
            drawer.enabled = true;
            behaviour.Begin(context);
            RefreshStatus();
        }

        private void OnStrokeStarted()
        {
            if (IsActive)
            {
                GameManager.Instance?.Audio?.PlayRuneStart();
                GameManager.Instance?.Settings?.Vibrate(HapticPattern.Tick);
                behaviour.OnStrokeStarted();
            }
        }

        private void OnStrokeCompleted(IReadOnlyList<Vector2> points)
        {
            if (!IsActive)
            {
                return;
            }

            RuneRecognitionResult result = recognizer.Recognize(points);
            RuneType required = behaviour.CurrentRune;
            float threshold = CurrentThreshold();
            bool correct = result.HasMatch && result.Rune == required && result.Score >= threshold;
            Debug.Log($"[CatchController] Нарисовано: {result}, нужно: {required} (порог {threshold:0.00}), верно: {correct}");

            AttemptOutcome outcome = behaviour.EvaluateAttempt(correct);

            if (!IsActive)
            {
                return;
            }

            switch (outcome.Kind)
            {
                case AttemptKind.Caught:
                    Catch(outcome.Message ?? caughtMessage);
                    break;
                case AttemptKind.Progress:
                    progressStep++;
                    GameManager.Instance?.Audio?.PlayChainStep(progressStep);
                    GameManager.Instance?.Settings?.Vibrate(HapticPattern.Tick);
                    feedback.PlaySuccess(outcome.Message, playSound: false);
                    RefreshStatus();
                    break;
                case AttemptKind.Ignored:
                    GameManager.Instance?.Settings?.Vibrate(HapticPattern.Miss);
                    feedback.PlayMiss(outcome.Message ?? missMessage);
                    break;
                default:
                    attemptsLeft--;
                    if (attemptsLeft > 0)
                    {
                        GameManager.Instance?.Settings?.Vibrate(HapticPattern.Miss);
                        feedback.PlayMiss(outcome.Message ?? missMessage);
                        RefreshStatus();
                    }
                    else
                    {
                        Escape(escapedMessage, explode: false);
                    }

                    break;
            }
        }

        private float CurrentThreshold()
        {
            GameManager game = GameManager.Instance;
            float baseThreshold = game != null ? game.Lantern.AccuracyThreshold : fallbackThreshold;
            float darkBonus = AREnvironmentLight.Active != null && AREnvironmentLight.Active.IsDark ? -0.07f : 0f;
            return Mathf.Clamp(baseThreshold + behaviour.ThresholdOffset + darkBonus, thresholdClamp.x, thresholdClamp.y);
        }

        private void Catch(string message)
        {
            Finish(caught: true);
            feedback.PlaySuccess(message);
            GameManager.Instance?.Settings?.Vibrate(HapticPattern.Success);
            spawner.Despawn(flyAway: false);

            BestiaryService bestiary = GameManager.Instance != null ? GameManager.Instance.Bestiary : null;
            if (targetCreature == null || bestiary == null)
            {
                StartCoroutine(ReturnToMapAfterDelay());
                return;
            }

            CatchRegistration registration = bestiary.RegisterCatch(targetCreature);
            CreatureCaught?.Invoke(targetCreature);
            StartCoroutine(ShowResultPopup(registration));
        }

        private void Escape(string message, bool explode)
        {
            Finish(caught: false);
            GameManager game = GameManager.Instance;
            if (game != null && game.Audio != null)
            {
                if (explode)
                {
                    game.Audio.PlayExplode();
                }
                else
                {
                    game.Audio.PlayEscape();
                }
            }

            game?.Settings?.Vibrate(explode ? HapticPattern.Heavy : HapticPattern.Miss);
            feedback.PlayMiss(message, playSound: game == null || game.Audio == null);
            spawner.Despawn(flyAway: true, explode);
            CreatureEscaped?.Invoke(targetCreature);
            StartCoroutine(ReturnToMapAfterDelay());
        }

        private void Finish(bool caught)
        {
            IsActive = false;
            drawer.enabled = false;
            feedback.HideStatus();
            runeHint.Hide();
            behaviour.End(caught);
            effects.ClearAll();
            GameManager.Instance?.CompleteEncounter();
        }

        private void UpdateStatus()
        {
            string attempts = attemptsLeft > UnlimitedAttemptsDisplay ? "∞" : attemptsLeft.ToString();
            string status = $"{RuneDisplayNames.Get(behaviour.CurrentRune)}   ({attempts})";
            string suffix = behaviour.StatusSuffix;
            feedback.ShowStatus(string.IsNullOrEmpty(suffix) ? status : $"{status}\n{suffix}");
        }

        private void UpdateHint()
        {
            BestiaryService bestiary = GameManager.Instance != null ? GameManager.Instance.Bestiary : null;
            bool firstMeeting = bestiary != null && targetCreature != null && !bestiary.IsUnlocked(targetCreature);
            if (behaviour.ShowRuneHint || firstMeeting)
            {
                runeHint.Show(behaviour.CurrentRune);
            }
            else
            {
                runeHint.Hide();
            }
        }

        private IEnumerator ShowResultPopup(CatchRegistration registration)
        {
            yield return new WaitForSeconds(resultPopupDelay);
            resultPopup.Show(targetCreature, registration, ReturnToMap);
        }

        private IEnumerator ReturnToMapAfterDelay()
        {
            yield return new WaitForSeconds(returnToMapDelay);
            ReturnToMap();
        }

        private static void ReturnToMap()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.ReturnToMap();
            }
        }
    }
}

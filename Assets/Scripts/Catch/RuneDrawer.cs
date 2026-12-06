using System;
using System.Collections;
using System.Collections.Generic;
using Mothlight.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Mothlight.Catch
{
    public class RuneDrawer : MonoBehaviour
    {
        [SerializeField] private RuneLineGraphic line;

        [Tooltip("Минимальное расстояние между соседними точками, пиксели.")]
        [SerializeField] private float minPointSpacing = 6f;
        [SerializeField] private int maxPoints = 512;
        [SerializeField] private float minStrokeLengthFraction = 0.08f;
        [Tooltip("Через сколько секунд после отпускания пальца линия исчезает.")]
        [SerializeField] private float clearDelay = 0.6f;

        private readonly List<Vector2> points = new();
        private readonly List<RaycastResult> uiHits = new();
        private PointerEventData pointerData;
        private bool isDrawing;
        private bool waitForRelease;
        private float strokeLength;
        private float lastTickLength;
        private float strokeStartTime;
        private Coroutine clearRoutine;

        public event Action StrokeStarted;
        public event Action<IReadOnlyList<Vector2>> StrokeCompleted;

        public bool IsDrawing => isDrawing;

        public float CurrentStrokeDuration => isDrawing ? Time.time - strokeStartTime : 0f;

        private void Update()
        {
            Pointer pointer = Pointer.current;
            if (pointer == null)
            {
                return;
            }

            bool pressed = pointer.press.isPressed;
            Vector2 position = pointer.position.ReadValue();

            if (!pressed)
            {
                waitForRelease = false;
                if (isDrawing)
                {
                    EndStroke();
                }

                return;
            }

            if (waitForRelease)
            {
                return;
            }

            if (!isDrawing)
            {
                if (IsOverUI(position))
                {
                    waitForRelease = true;
                    return;
                }

                BeginStroke(position);
            }
            else
            {
                ContinueStroke(position);
            }
        }

        private void OnDisable()
        {
            isDrawing = false;
            points.Clear();
            ClearLine();
        }

        public void CancelStroke()
        {
            if (!isDrawing)
            {
                return;
            }

            isDrawing = false;
            waitForRelease = true;
            points.Clear();
            ClearLine();
        }

        public void ClearLine()
        {
            if (clearRoutine != null)
            {
                StopCoroutine(clearRoutine);
                clearRoutine = null;
            }

            line.Clear();
        }

        private bool IsOverUI(Vector2 screenPosition)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }

            pointerData ??= new PointerEventData(eventSystem);
            pointerData.position = screenPosition;
            uiHits.Clear();
            eventSystem.RaycastAll(pointerData, uiHits);
            return uiHits.Count > 0;
        }

        private void BeginStroke(Vector2 position)
        {
            ClearLine();
            isDrawing = true;
            strokeLength = 0f;
            lastTickLength = 0f;
            strokeStartTime = Time.time;
            points.Clear();
            points.Add(position);
            line.AddPoint(position);
            StrokeStarted?.Invoke();
        }

        private void ContinueStroke(Vector2 position)
        {
            float distance = Vector2.Distance(points[^1], position);
            if (distance < minPointSpacing || points.Count >= maxPoints)
            {
                return;
            }

            strokeLength += distance;
            points.Add(position);
            line.AddPoint(position);

            if (strokeLength - lastTickLength >= 90f)
            {
                lastTickLength = strokeLength;
                GameManager.Instance?.Audio?.PlayRuneTick(Mathf.Clamp01(strokeLength / 900f));
            }
        }

        private void EndStroke()
        {
            isDrawing = false;

            float screenDiagonal = new Vector2(Screen.width, Screen.height).magnitude;
            if (strokeLength < screenDiagonal * minStrokeLengthFraction)
            {
                ClearLine();
                return;
            }

            clearRoutine = StartCoroutine(ClearAfterDelay());
            StrokeCompleted?.Invoke(points.ToArray());
        }

        private IEnumerator ClearAfterDelay()
        {
            yield return new WaitForSeconds(clearDelay);
            line.Clear();
            clearRoutine = null;
        }
    }
}

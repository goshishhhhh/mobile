using System.Collections.Generic;
using Mothlight.Data;
using UnityEngine;

namespace Mothlight.Catch
{
    public class RuneHintView : MonoBehaviour
    {
        [SerializeField] private RectTransform area;
        [SerializeField] private RuneLineGraphic line;
        [Tooltip("Какую долю области занимает руна.")]
        [Range(0f, 1f)]
        [SerializeField] private float fill = 0.8f;
        [SerializeField] private int pointsPerSegment = 16;
        [SerializeField] private float pulseSpeed = 2.5f;
        [SerializeField] private Vector2 alphaRange = new(0.15f, 0.45f);

        private bool visible;

        public void Show(RuneType rune)
        {
            visible = true;
            line.gameObject.SetActive(true);
            line.Clear();

            List<Vector2> shape = RuneTemplateLibrary.GetShape(rune);
            Vector2 min = shape[0];
            Vector2 max = shape[0];
            foreach (Vector2 p in shape)
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }

            Vector2 size = max - min;
            float scale = Mathf.Min(area.rect.width, area.rect.height) * fill / Mathf.Max(size.x, size.y);
            Vector2 center = (min + max) * 0.5f;

            for (int i = 0; i < shape.Count - 1; i++)
            {
                for (int s = 0; s < pointsPerSegment; s++)
                {
                    Vector2 local = (Vector2.Lerp(shape[i], shape[i + 1], (float)s / pointsPerSegment) - center) * scale;
                    line.AddPoint(RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(local)));
                }
            }

            Vector2 last = (shape[^1] - center) * scale;
            line.AddPoint(RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(last)));
        }

        public void Hide()
        {
            visible = false;
            line.Clear();
            line.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!visible)
            {
                return;
            }

            Color color = line.color;
            color.a = Mathf.Lerp(alphaRange.x, alphaRange.y, (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f);
            line.color = color;
        }
    }
}

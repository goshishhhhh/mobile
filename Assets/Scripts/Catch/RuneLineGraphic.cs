using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.Catch
{
    [RequireComponent(typeof(CanvasRenderer))]
    public class RuneLineGraphic : MaskableGraphic
    {
        [Tooltip("Толщина яркой сердцевины, единицы Canvas.")]
        [SerializeField] private float thickness = 12f;
        [Tooltip("Во сколько раз свечение шире сердцевины.")]
        [SerializeField] private float glowScale = 3.2f;
        [Range(0f, 1f)]
        [SerializeField] private float glowAlpha = 0.5f;
        [Tooltip("Насколько сердцевина светлее основного цвета (к белому).")]
        [Range(0f, 1f)]
        [SerializeField] private float coreWhiten = 0.55f;

        private readonly List<Vector2> screenPoints = new();

        public void AddPoint(Vector2 screenPoint)
        {
            screenPoints.Add(screenPoint);
            SetVerticesDirty();
        }

        public void Clear()
        {
            screenPoints.Clear();
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (screenPoints.Count < 2 || canvas == null)
            {
                return;
            }

            Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

            Color glowEdge = color;
            glowEdge.a = 0f;
            Color glowCenterColor = color;
            glowCenterColor.a = color.a * glowAlpha;
            Color coreColor = Color.Lerp(color, Color.white, coreWhiten);
            coreColor.a = color.a;
            Color coreEdge = coreColor;
            coreEdge.a = 0f;

            for (int pass = 0; pass < 2; pass++)
            {
                bool glow = pass == 0;
                float halfWidth = thickness * 0.5f * (glow ? glowScale : 1f);
                Color center = glow ? glowCenterColor : coreColor;
                Color edge = glow ? glowEdge : coreEdge;

                Vector2 previous = ToLocal(screenPoints[0], eventCamera);
                for (int i = 1; i < screenPoints.Count; i++)
                {
                    Vector2 current = ToLocal(screenPoints[i], eventCamera);
                    Vector2 direction = current - previous;
                    if (direction.sqrMagnitude < Mathf.Epsilon)
                    {
                        continue;
                    }

                    direction.Normalize();
                    Vector2 normal = new Vector2(-direction.y, direction.x) * halfWidth;
                    Vector2 start = previous - direction * halfWidth;
                    Vector2 end = current + direction * halfWidth;

                    AddStrip(vh, start, end, normal, center, edge);
                    previous = current;
                }
            }
        }

        private Vector2 ToLocal(Vector2 screenPoint, Camera eventCamera)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out Vector2 local);
            return local;
        }

        private static void AddStrip(VertexHelper vh, Vector2 start, Vector2 end, Vector2 normal, Color center, Color edge)
        {
            int i = vh.currentVertCount;
            vh.AddVert(start - normal, edge, Vector4.zero);
            vh.AddVert(start, center, Vector4.zero);
            vh.AddVert(start + normal, edge, Vector4.zero);
            vh.AddVert(end - normal, edge, Vector4.zero);
            vh.AddVert(end, center, Vector4.zero);
            vh.AddVert(end + normal, edge, Vector4.zero);

            vh.AddTriangle(i, i + 1, i + 4);
            vh.AddTriangle(i, i + 4, i + 3);
            vh.AddTriangle(i + 1, i + 2, i + 5);
            vh.AddTriangle(i + 1, i + 5, i + 4);
        }
    }
}

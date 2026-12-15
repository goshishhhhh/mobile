using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.Catch
{
    [RequireComponent(typeof(CanvasRenderer))]
    public class RuneLineGraphic : MaskableGraphic
    {
        [SerializeField] private float pixelSize = 10f;
        [Range(0f, 1f)]
        [SerializeField] private float glowAlpha = 0.45f;
        [Range(0f, 1f)]
        [SerializeField] private float coreWhiten = 0.55f;

        private readonly List<Vector2> screenPoints = new();
        private readonly HashSet<Vector2Int> coreCells = new();
        private readonly HashSet<Vector2Int> glowCells = new();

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

            float step = Mathf.Max(4f, pixelSize);
            Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            coreCells.Clear();
            glowCells.Clear();

            Vector2 previous = ToLocal(screenPoints[0], eventCamera);
            for (int i = 1; i < screenPoints.Count; i++)
            {
                Vector2 current = ToLocal(screenPoints[i], eventCamera);
                float dist = Vector2.Distance(previous, current);
                int samples = Mathf.Max(1, Mathf.CeilToInt(dist / (step * 0.5f)));
                for (int s = 0; s <= samples; s++)
                {
                    Vector2 p = Vector2.Lerp(previous, current, (float)s / samples);
                    int gx = Mathf.RoundToInt(p.x / step);
                    int gy = Mathf.RoundToInt(p.y / step);
                    coreCells.Add(new Vector2Int(gx, gy));
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            if (dx != 0 || dy != 0)
                            {
                                glowCells.Add(new Vector2Int(gx + dx, gy + dy));
                            }
                        }
                    }
                }
                previous = current;
            }

            const int MaxVertices = 65000;
            Color glowColor = color;
            glowColor.a = color.a * glowAlpha;
            Color coreColor = Color.Lerp(color, Color.white, coreWhiten);
            coreColor.a = color.a;

            foreach (Vector2Int cell in coreCells)
            {
                if (vh.currentVertCount + 4 > MaxVertices)
                {
                    break;
                }

                AddCell(vh, cell, step, coreColor);
            }

            foreach (Vector2Int cell in glowCells)
            {
                if (vh.currentVertCount + 4 > MaxVertices)
                {
                    break;
                }

                if (!coreCells.Contains(cell))
                {
                    AddCell(vh, cell, step, glowColor);
                }
            }
        }

        private Vector2 ToLocal(Vector2 screenPoint, Camera eventCamera)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out Vector2 local);
            return local;
        }

        private static void AddCell(VertexHelper vh, Vector2Int cell, float step, Color cellColor)
        {
            float half = step * 0.5f;
            float cx = cell.x * step;
            float cy = cell.y * step;
            int i = vh.currentVertCount;

            vh.AddVert(new Vector3(cx - half, cy - half, 0f), cellColor, Vector4.zero);
            vh.AddVert(new Vector3(cx - half, cy + half, 0f), cellColor, Vector4.zero);
            vh.AddVert(new Vector3(cx + half, cy + half, 0f), cellColor, Vector4.zero);
            vh.AddVert(new Vector3(cx + half, cy - half, 0f), cellColor, Vector4.zero);

            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}


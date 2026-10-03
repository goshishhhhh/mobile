using Mothlight.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.Map
{
    [RequireComponent(typeof(CanvasRenderer))]
    public class LightTrailGraphic : MaskableGraphic
    {
        [SerializeField] private MapView mapView;
        private LightTrailService trail;
        [Tooltip("Мягкое круглое свечение (белое, прозрачность падает к краю).")]
        [SerializeField] private Texture glowTexture;
        [SerializeField] private float glowRadiusMeters = 14f;

        public override Texture mainTexture => glowTexture != null ? glowTexture : base.mainTexture;

        public void Rebuild()
        {
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            trail ??= GameManager.Instance != null ? GameManager.Instance.Trail : null;
            if (mapView == null || trail == null)
            {
                return;
            }

            float half = mapView.MetersToUnits(glowRadiusMeters);
            if (half < 1f)
            {
                return;
            }

            foreach (GeoCoordinate point in trail.Points)
            {
                Vector2 c = mapView.GeoToLocal(point);
                int i = vh.currentVertCount;
                vh.AddVert(new Vector3(c.x - half, c.y - half), color, new Vector2(0f, 0f));
                vh.AddVert(new Vector3(c.x - half, c.y + half), color, new Vector2(0f, 1f));
                vh.AddVert(new Vector3(c.x + half, c.y + half), color, new Vector2(1f, 1f));
                vh.AddVert(new Vector3(c.x + half, c.y - half), color, new Vector2(1f, 0f));
                vh.AddTriangle(i, i + 1, i + 2);
                vh.AddTriangle(i + 2, i + 3, i);
            }
        }
    }
}

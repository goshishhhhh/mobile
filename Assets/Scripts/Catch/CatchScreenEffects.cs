using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.Catch
{
    public class CatchScreenEffects : MonoBehaviour
    {
        [Header("Паутина")]
        [SerializeField] private RectTransform webLayer;
        [SerializeField] private Sprite strandSprite;
        [SerializeField] private Color strandColor = new(0.88f, 0.90f, 1f, 0.65f);
        [SerializeField] private Vector2 strandLengthRange = new(420f, 1100f);
        [SerializeField] private Vector2 strandThicknessRange = new(14f, 24f);

        [Header("Дымка")]
        [SerializeField] private Image vignette;

        private readonly List<GameObject> strands = new();

        public int StrandCount => strands.Count;

        private void Awake()
        {
            SetVignette(Color.clear, 0f);
        }

        public void AddStrands(int count)
        {
            Rect rect = webLayer.rect;
            for (int i = 0; i < count; i++)
            {
                var strand = new GameObject("Strand", typeof(RectTransform), typeof(Image));
                strand.transform.SetParent(webLayer, false);

                var image = strand.GetComponent<Image>();
                image.sprite = strandSprite;
                image.type = strandSprite != null ? Image.Type.Tiled : Image.Type.Simple;
                image.color = strandColor;
                image.raycastTarget = false;

                float thickness = Random.Range(strandThicknessRange.x, strandThicknessRange.y);
                if (strandSprite != null)
                {
                    image.pixelsPerUnitMultiplier = strandSprite.rect.height / Mathf.Max(1f, thickness);
                }

                var strandRect = (RectTransform)strand.transform;
                strandRect.sizeDelta = new Vector2(
                    Random.Range(strandLengthRange.x, strandLengthRange.y),
                    thickness);

                // Прижимаем паутину ближе к краям и углам экрана, оставляя центр читаемым для руны
                float edgeX = Random.value < 0.5f
                    ? Random.Range(rect.xMin, rect.xMin + rect.width * 0.35f)
                    : Random.Range(rect.xMax - rect.width * 0.35f, rect.xMax);
                float edgeY = Random.value < 0.5f
                    ? Random.Range(rect.yMin, rect.yMin + rect.height * 0.35f)
                    : Random.Range(rect.yMax - rect.height * 0.35f, rect.yMax);
                strandRect.anchoredPosition = new Vector2(edgeX, edgeY);
                strandRect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-55f, 55f) + (Random.value < 0.5f ? 0f : 90f));

                strands.Add(strand);
            }
        }

        public int RemoveStrands(int count)
        {
            int removed = 0;
            while (removed < count && strands.Count > 0)
            {
                int last = strands.Count - 1;
                GameObject strand = strands[last];
                strands.RemoveAt(last);
                if (strand != null)
                {
                    Destroy(strand);
                }

                removed++;
            }

            return removed;
        }

        public void ClearWeb()
        {
            foreach (GameObject strand in strands)
            {
                Destroy(strand);
            }

            strands.Clear();
        }

        public void SetVignette(Color color, float strength)
        {
            color.a = Mathf.Clamp01(strength);
            vignette.color = color;
        }

        public void ClearAll()
        {
            ClearWeb();
            SetVignette(Color.clear, 0f);
        }
    }
}

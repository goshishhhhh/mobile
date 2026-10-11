using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.Catch
{
    public class CatchScreenEffects : MonoBehaviour
    {
        [Header("Паутина")]
        [SerializeField] private RectTransform webLayer;
        [SerializeField] private Color strandColor = new(0.92f, 0.92f, 1f, 0.55f);
        [SerializeField] private Vector2 strandLengthRange = new(500f, 1500f);
        [SerializeField] private Vector2 strandThicknessRange = new(3f, 7f);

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
                image.color = strandColor;
                image.raycastTarget = false;

                var strandRect = (RectTransform)strand.transform;
                strandRect.sizeDelta = new Vector2(
                    Random.Range(strandLengthRange.x, strandLengthRange.y),
                    Random.Range(strandThicknessRange.x, strandThicknessRange.y));
                strandRect.anchoredPosition = new Vector2(
                    Random.Range(rect.xMin, rect.xMax),
                    Random.Range(rect.yMin, rect.yMax));
                strandRect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 180f));

                strands.Add(strand);
            }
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

using Mothlight.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.UI
{
    [RequireComponent(typeof(Graphic))]
    public class SkyTint : MonoBehaviour
    {
        [SerializeField] private Color dayColor = Color.white;
        [SerializeField] private Color nightColor = Color.black;
        [Tooltip("Как быстро цвет догоняет небо: доля в секунду.")]
        [SerializeField] private float fadeSpeed = 0.5f;

        private Graphic graphic;
        private float shown = -1f;

        private void Awake()
        {
            graphic = GetComponent<Graphic>();
        }

        private void Update()
        {
            GameManager game = GameManager.Instance;
            if (game == null || game.Sky == null)
            {
                return;
            }

            float target = game.Sky.Current.NightFactor;
            float next = shown < 0f ? target : Mathf.MoveTowards(shown, target, fadeSpeed * Time.unscaledDeltaTime);
            if (Mathf.Approximately(next, shown))
            {
                return;
            }

            shown = next;
            graphic.color = Color.Lerp(dayColor, nightColor, shown);
        }
    }
}

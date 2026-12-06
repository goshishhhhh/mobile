using Mothlight.AR;
using UnityEngine;

namespace Mothlight.Catch.Behaviours
{
    public class BombardierBehaviour : CreatureBehaviour
    {
        [Tooltip("Сколько секунд можно рисовать одну руну до взрыва.")]
        [SerializeField] private float maxAimTime = 2.6f;
        [Tooltip("С какой доли времени начинается видимое предупреждение.")]
        [Range(0f, 1f)]
        [SerializeField] private float warningStart = 0.4f;
        [SerializeField] private Color heatColor = new(1f, 0.35f, 0.05f);
        [SerializeField] private string explodeMessage = "БАХ! Пепельник взорвался, слишком долго целились";

        private float aimElapsed;

        public override string StatusSuffix => $"рисуйте быстрее {maxAimTime:0.#} с";

        protected override void OnBegin()
        {
            aimElapsed = 0f;
        }

        private void Update()
        {
            if (!IsActive)
            {
                return;
            }

            if (!Context.Drawer.IsDrawing)
            {
                aimElapsed = 0f;
            }
            else
            {
                float rate = AREnvironmentLight.Active != null && AREnvironmentLight.Active.IsBright ? 0.6f : 1f;
                aimElapsed += Time.deltaTime * rate;
            }

            float heat = aimElapsed / maxAimTime;
            float warning = Mathf.InverseLerp(warningStart, 1f, heat);
            Context.View.SetTint(heatColor, warning);
            Context.Effects.SetVignette(heatColor, warning * 0.5f);

            if (heat >= 1f)
            {
                Context.Drawer.CancelStroke();
                Context.ForceEscape(explodeMessage, explode: true);
            }
        }

        public override void End(bool caught)
        {
            base.End(caught);
            aimElapsed = 0f;
            Context.Effects.SetVignette(Color.clear, 0f);
        }
    }
}

using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace Mothlight.AR
{
    [RequireComponent(typeof(Light))]
    public class ARLightEstimator : MonoBehaviour
    {
        [SerializeField] private ARCameraManager cameraManager;
        [SerializeField] private float minIntensity = 0.65f;
        [SerializeField] private float maxIntensity = 1.45f;
        [SerializeField] private float smoothSharpness = 6f;

        private Light targetLight;
        private float baseIntensity;
        private Color baseColor;
        private float desiredIntensity;
        private Color desiredColor;

        private void Awake()
        {
            targetLight = GetComponent<Light>();
            baseIntensity = targetLight.intensity;
            baseColor = targetLight.color;
            desiredIntensity = baseIntensity;
            desiredColor = baseColor;

            if (cameraManager == null)
            {
                cameraManager = FindAnyObjectByType<ARCameraManager>();
            }
        }

        private void OnEnable()
        {
            if (cameraManager != null)
            {
                cameraManager.requestedLightEstimation = LightEstimation.AmbientIntensity | LightEstimation.AmbientColor;
                cameraManager.frameReceived += OnFrameReceived;
            }
        }

        private void OnDisable()
        {
            if (cameraManager != null)
            {
                cameraManager.frameReceived -= OnFrameReceived;
            }
        }

        private void Update()
        {
            float k = 1f - Mathf.Exp(-smoothSharpness * Time.deltaTime);
            targetLight.intensity = Mathf.Lerp(targetLight.intensity, desiredIntensity, k);
            targetLight.color = Color.Lerp(targetLight.color, desiredColor, k);
        }

        private void OnFrameReceived(ARCameraFrameEventArgs args)
        {
            ARLightEstimationData est = args.lightEstimation;
            if (est.averageBrightness.HasValue)
            {
                float norm = Mathf.Clamp01(est.averageBrightness.Value * 1.4f);
                desiredIntensity = Mathf.Lerp(minIntensity, maxIntensity, norm) * baseIntensity;
            }

            if (est.colorCorrection.HasValue)
            {
                Color c = est.colorCorrection.Value;
                desiredColor = new Color(
                    Mathf.Lerp(baseColor.r, c.r, 0.55f),
                    Mathf.Lerp(baseColor.g, c.g, 0.55f),
                    Mathf.Lerp(baseColor.b, c.b, 0.55f),
                    1f);
            }
        }
    }
}

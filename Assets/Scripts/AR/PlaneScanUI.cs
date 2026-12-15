using Mothlight.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Mothlight.AR
{
    public class PlaneScanUI : MonoBehaviour
    {
        [SerializeField] private ARPlaneManager planeManager;
        [SerializeField] private CreatureSpawner spawner;
        [SerializeField] private GameObject hintRoot;
        [SerializeField] private TMP_Text hintText;
        [SerializeField] private Button fallbackButton;

        [Header("Тексты")]
        [SerializeField] private string defaultHint = "Призываем духа...";
        [SerializeField] private string foundHint = "Призываем духа...";
        [SerializeField] private string tapHint = "Призываем духа...";
        [SerializeField] private string initializingHint = "Запуск AR...";
        [SerializeField] private string lightHint = "Призываем духа...";
        [SerializeField] private string motionHint = "Двигай телефон плавнее";
        [SerializeField] private string featuresHint = "Призываем духа...";
        [SerializeField] private string relocalizingHint = "Потерян трекинг\nВернись чуть назад";
        [SerializeField] private string cameraHint = "Камера занята другим приложением";
        [SerializeField] private float rejectionDuration = 3f;

        private string shownText;
        private string rejection;
        private float rejectionUntil;
        private bool spawned;

        private void Awake()
        {
            if (fallbackButton != null)
            {
                fallbackButton.onClick.AddListener(OnFallbackClicked);
                fallbackButton.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsTerrariumMode)
            {
                if (hintRoot != null)
                {
                    hintRoot.SetActive(false);
                }

                if (fallbackButton != null)
                {
                    fallbackButton.gameObject.SetActive(false);
                }

                enabled = false;
                return;
            }

            spawned = spawner.SpawnedCreature != null;
            hintRoot.SetActive(!spawned);
            if (fallbackButton != null)
            {
                fallbackButton.gameObject.SetActive(!spawned && spawner.FallbackAvailable);
            }
            spawner.CreatureSpawned += OnSpawned;
            spawner.TapRejected += OnTapRejected;
        }

        private void OnDisable()
        {
            spawner.CreatureSpawned -= OnSpawned;
            spawner.TapRejected -= OnTapRejected;
        }

        private void Update()
        {
            if (spawned || hintText == null)
            {
                return;
            }

            if (fallbackButton != null)
            {
                bool showFallback = spawner.FallbackAvailable;
                if (fallbackButton.gameObject.activeSelf != showFallback)
                {
                    fallbackButton.gameObject.SetActive(showFallback);
                }
            }

            string text = ChooseText();
            if (text != shownText)
            {
                shownText = text;
                hintText.text = text;
            }
        }

        public void HideFallbackButton()
        {
            if (fallbackButton != null)
            {
                fallbackButton.gameObject.SetActive(false);
            }
        }

        private void OnFallbackClicked()
        {
            spawner.SpawnInFrontOfCamera();
        }

        private string ChooseText()
        {
            if (Time.unscaledTime < rejectionUntil)
            {
                return rejection;
            }

            if (ARSession.notTrackingReason == NotTrackingReason.CameraUnavailable)
            {
                return cameraHint;
            }

            ARSummonRift rift = spawner != null ? spawner.SummonRift : null;
            if (rift != null && rift.IsActive)
            {
                if (!rift.IsLightingMet)
                {
                    return rift.LightRequirement == RiftLightRequirement.Bright
                        ? "Слишком темно для разлома\nНаведи камеру на свет"
                        : "Слишком светло для разлома\nНаведи камеру в тень";
                }

                if (!rift.AnyVisibleOnScreen)
                {
                    return rift.NearestOffscreenYawSign < 0f
                        ? "Поверни камеру влево,\nчтобы найти разлом"
                        : "Поверни камеру вправо,\nчтобы найти разлом";
                }

                return rift.TotalCount <= 1
                    ? "Коснись разлома,\nчтобы призвать духа"
                    : $"Коснись разломов ({rift.TotalCount - rift.RemainingCount}/{rift.TotalCount}),\nчтобы призвать духа";
            }

            switch (ARSession.notTrackingReason)
            {
                case NotTrackingReason.Initializing:
                    return initializingHint;
                case NotTrackingReason.InsufficientLight:
                    return lightHint;
                case NotTrackingReason.ExcessiveMotion:
                    return motionHint;
                case NotTrackingReason.InsufficientFeatures:
                    return featuresHint;
                case NotTrackingReason.Relocalizing:
                    return relocalizingHint;
            }

            if (spawner.TapPlacementEnabled)
            {
                return tapHint;
            }

            return planeManager != null && planeManager.trackables.count > 0 ? foundHint : defaultHint;
        }

        private void OnTapRejected(string message)
        {
            rejection = message;
            rejectionUntil = Time.unscaledTime + rejectionDuration;
        }

        private void OnSpawned(GameObject creature)
        {
            spawned = true;
            hintRoot.SetActive(false);
            if (fallbackButton != null)
            {
                fallbackButton.gameObject.SetActive(false);
            }
        }
    }
}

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
        [SerializeField] private string defaultHint = "Наведи камеру на пол\nи медленно води телефоном";
        [SerializeField] private string foundHint = "Пол найден\nНаправь камеру в 1-2 м от себя";
        [SerializeField] private string tapHint = "Коснись пола, чтобы призвать духа";
        [SerializeField] private string initializingHint = "Запуск AR...\nМедленно води телефоном";
        [SerializeField] private string lightHint = "Темновато для поиска пола\nМожешь призвать духа перед собой";
        [SerializeField] private string motionHint = "Слишком быстро\nДвигай телефон плавнее";
        [SerializeField] private string featuresHint = "Мало деталей на полу\nНаведи на текстуру или призови перед собой";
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
                case NotTrackingReason.CameraUnavailable:
                    return cameraHint;
            }

            if (spawner.TapPlacementEnabled)
            {
                return tapHint;
            }

            return planeManager.trackables.count > 0 ? foundHint : defaultHint;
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

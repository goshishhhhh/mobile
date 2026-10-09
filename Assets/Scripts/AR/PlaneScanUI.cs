using TMPro;
using UnityEngine;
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

        [Header("Тексты")]
        [SerializeField] private string defaultHint = "Наведи камеру на пол\nи медленно води телефоном";
        [SerializeField] private string foundHint = "Поверхность найдена\nНаправь камеру на пол в 1–2 метрах от себя";
        [SerializeField] private string tapHint = "Не нахожу место сам\nКоснись пола, чтобы призвать духа";
        [SerializeField] private string initializingHint = "Запуск AR…\nМедленно води телефоном над полом";
        [SerializeField] private string lightHint = "Слишком темно\nВключи свет в комнате";
        [SerializeField] private string motionHint = "Слишком быстро\nДвигай телефон медленнее";
        [SerializeField] private string featuresHint = "Мало деталей\nНаведи на пол с рисунком: ковёр, плитка, паркет";
        [SerializeField] private string relocalizingHint = "Потерян трекинг\nВернись к месту, где сканировал";
        [SerializeField] private string cameraHint = "Камера занята другим приложением\nЗакрой его и вернись";
        [Tooltip("Сколько секунд показывать сообщение о неудачном касании.")]
        [SerializeField] private float rejectionDuration = 3f;

        private string shownText;
        private string rejection;
        private float rejectionUntil;
        private bool spawned;

        private void OnEnable()
        {
            spawned = spawner.SpawnedCreature != null;
            hintRoot.SetActive(!spawned);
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

            string text = ChooseText();
            if (text != shownText)
            {
                shownText = text;
                hintText.text = text;
            }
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
        }
    }
}

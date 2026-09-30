using System;
using System.Collections;
using System.Collections.Generic;
using Mothlight.Core;
using Mothlight.Data;
using Mothlight.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.Map
{
    public class MapScreen : MonoBehaviour
    {
        [Header("Карта")]
        [SerializeField] private MapView mapView;
        [SerializeField] private RectTransform markerLayer;
        [SerializeField] private SpawnMarkerView markerPrefab;
        [SerializeField] private RectTransform playerMarker;
        [SerializeField] private RectTransform activationRing;
        [SerializeField] private RectTransform lightPool;
        [SerializeField] private float lightPoolScale = 2.4f;

        [Header("Фонарь")]
        [SerializeField] private Button lanternButton;
        [Tooltip("Кольцо заряда света вокруг кнопки фонаря.")]
        [SerializeField] private Image chargeRing;
        [SerializeField] private TMP_Text lanternLabel;
        [Tooltip("Расходящаяся волна света при подъёме фонаря.")]
        [SerializeField] private RectTransform lightWave;
        [SerializeField] private LightTrailGraphic lightTrail;
        [SerializeField] private float waveDuration = 1.4f;
        [Tooltip("Плавность кольца заряда: единиц заряда (доля 0..1) в секунду.")]
        [SerializeField] private float ringSpeed = 1.5f;
        [SerializeField] private float skyFadeSpeed = 0.5f;
        [SerializeField] private Button recenterButton;

        [Header("Верхняя панель")]
        [SerializeField] private TMP_Text lanternText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text refreshText;
        [SerializeField] private Button menuButton;
        [SerializeField] private Button bestiaryButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button zoomInButton;
        [SerializeField] private Button zoomOutButton;

        [Header("Ошибки GPS")]
        [SerializeField] private GameObject gpsErrorPanel;
        [SerializeField] private TMP_Text gpsErrorText;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button debugModeButton;

        [Header("Подсказки")]
        [SerializeField] private TMP_Text toastText;
        [SerializeField] private float toastDuration = 2.5f;

        private readonly Dictionary<string, SpawnMarkerView> markers = new();
        private readonly List<string> removeBuffer = new();
        private GameManager game;
        private LocationService location;
        private SpawnService spawns;
        private float toastHideTime;
        private bool followPlayer = true;

        [Header("Плавность")]
        [SerializeField] private float followSharpness = 7f;
        [SerializeField] private float snapDistance = 400f;
        [SerializeField] private float textRefreshInterval = 0.25f;

        private GeoCoordinate shownPlayer;
        private bool hasShownPlayer;
        private float nextTextUpdate;
        private float shownCharge = -1f;
        private SkyService sky;
        private float shownNight = -1f;
        private float appliedNight = -1f;
        private float poolBaseAlpha;
        private float trailBaseAlpha;
        private Coroutine waveRoutine;

        private void Awake()
        {
            menuButton.onClick.AddListener(() => game.GoToMenu());
            bestiaryButton.onClick.AddListener(() => game.UI.OpenBestiary());
            settingsButton.onClick.AddListener(() => game.UI.OpenSettings());
            zoomInButton.onClick.AddListener(() => mapView.ZoomIn());
            zoomOutButton.onClick.AddListener(() => mapView.ZoomOut());
            recenterButton.onClick.AddListener(Recenter);
            lanternButton.onClick.AddListener(OnLanternClicked);
            lightWave.gameObject.SetActive(false);
            retryButton.onClick.AddListener(() => location.StartTracking());
            debugModeButton.onClick.AddListener(() => game.Settings.DebugGps = true);
            debugModeButton.gameObject.SetActive(DebugTools.Available);
            toastText.gameObject.SetActive(false);
        }

        private void Start()
        {
            game = GameManager.Instance;
            location = game.Location;
            spawns = game.Spawns;
            sky = game.Sky;
            poolBaseAlpha = lightPool.GetComponent<Image>().color.a;
            trailBaseAlpha = lightTrail.color.a;

            location.StatusChanged += OnStatusChanged;
            location.PositionChanged += OnPositionChanged;
            spawns.PointsChanged += RebuildMarkers;
            game.Trail.PointAdded += OnTrailPointAdded;
            mapView.Panned += OnMapPanned;
            mapView.Tapped += OnMapTapped;
            mapView.ViewChanged += LayoutAll;

            if (location.Status is LocationStatus.Stopped || location.IsFailed)
            {
                location.StartTracking();
            }

            OnStatusChanged(location.Status);
            if (location.HasPosition)
            {
                OnPositionChanged(location.Position);
            }

            UpdateRecenterButton();
            RebuildMarkers();
        }

        private void OnDestroy()
        {
            if (location != null)
            {
                location.StatusChanged -= OnStatusChanged;
                location.PositionChanged -= OnPositionChanged;
            }

            if (spawns != null)
            {
                spawns.PointsChanged -= RebuildMarkers;
            }

            if (game != null && game.Trail != null)
            {
                game.Trail.PointAdded -= OnTrailPointAdded;
            }
        }

        private void Update()
        {
            if (game == null)
            {
                return;
            }

            if (location.HasPosition)
            {
                spawns.UpdateForPlayer(location.Position);
                SmoothPlayer();
            }

            UpdateLanternRing();
            UpdateSky();

            if (Time.unscaledTime >= nextTextUpdate)
            {
                nextTextUpdate = Time.unscaledTime + textRefreshInterval;
                UpdateMarkerStates();
                UpdateTexts();
            }

            if (toastText.gameObject.activeSelf && Time.time >= toastHideTime)
            {
                toastText.gameObject.SetActive(false);
            }
        }

        private void OnPositionChanged(GeoCoordinate position)
        {
            if (!hasShownPlayer)
            {
                shownPlayer = position;
                hasShownPlayer = true;
                ApplyShownPlayer();
            }
        }

        private void SmoothPlayer()
        {
            GeoCoordinate target = location.Position;
            if (!hasShownPlayer || shownPlayer.DistanceTo(target) > snapDistance)
            {
                shownPlayer = target;
                hasShownPlayer = true;
                ApplyShownPlayer();
                return;
            }

            double t = 1.0 - Math.Exp(-followSharpness * Time.unscaledDeltaTime);
            var next = new GeoCoordinate(
                shownPlayer.Latitude + (target.Latitude - shownPlayer.Latitude) * t,
                shownPlayer.Longitude + (target.Longitude - shownPlayer.Longitude) * t);

            if (next.DistanceTo(shownPlayer) < 0.005)
            {
                return;
            }

            shownPlayer = next;
            ApplyShownPlayer();
        }

        private void ApplyShownPlayer()
        {
            if (followPlayer)
            {
                mapView.SetCenter(shownPlayer);
            }

            LayoutPlayer();
        }

        private void OnTrailPointAdded(GeoCoordinate point)
        {
            lightTrail.Rebuild();
        }

        private void OnLanternClicked()
        {
            if (!location.HasPosition)
            {
                ShowToast("Нет координат — дождитесь сигнала GPS");
                return;
            }

            bool lured = spawns.TryLure(location.Position, out string message);
            ShowToast(message);
            if (lured)
            {
                game.Settings.Vibrate();
                if (waveRoutine != null)
                {
                    StopCoroutine(waveRoutine);
                }

                waveRoutine = StartCoroutine(PlayLightWave());
            }
        }

        private IEnumerator PlayLightWave()
        {
            Image image = lightWave.GetComponent<Image>();
            Color color = image.color;
            float fullSize = mapView.MetersToUnits(spawns.LureMaxDistance * 2f);
            lightWave.anchoredPosition = playerMarker.anchoredPosition;
            lightWave.gameObject.SetActive(true);
            lightWave.SetAsLastSibling();

            for (float t = 0f; t < waveDuration; t += Time.unscaledDeltaTime)
            {
                float k = t / waveDuration;
                float size = Mathf.Lerp(fullSize * 0.1f, fullSize, Ease.OutCubic(k));
                lightWave.sizeDelta = new Vector2(size, size);
                color.a = Mathf.Lerp(0.8f, 0f, k);
                image.color = color;
                yield return null;
            }

            lightWave.gameObject.SetActive(false);
            waveRoutine = null;
        }

        private void UpdateSky()
        {
            float target = sky.Current.NightFactor;
            shownNight = shownNight < 0f ? target : Mathf.MoveTowards(shownNight, target, skyFadeSpeed * Time.unscaledDeltaTime);
            if (appliedNight >= 0f && Mathf.Abs(shownNight - appliedNight) < 0.01f)
            {
                return;
            }

            appliedNight = shownNight;
            mapView.SetNightFactor(shownNight);

            Image pool = lightPool.GetComponent<Image>();
            Color poolColor = pool.color;
            poolColor.a = poolBaseAlpha * Mathf.Lerp(0.3f, 1f, shownNight);
            pool.color = poolColor;

            Color trailColor = lightTrail.color;
            trailColor.a = trailBaseAlpha * Mathf.Lerp(0.45f, 1f, shownNight);
            lightTrail.color = trailColor;
        }

        // Кольцо заряда плавно догоняет настоящее значение
        private void UpdateLanternRing()
        {
            float target = game.Lantern.Charge / game.Lantern.MaxCharge;
            shownCharge = shownCharge < 0f ? target : Mathf.MoveTowards(shownCharge, target, ringSpeed * Time.unscaledDeltaTime);
            chargeRing.fillAmount = shownCharge;
        }

        private void OnMapPanned()
        {
            if (followPlayer)
            {
                followPlayer = false;
                UpdateRecenterButton();
                mapView.ZoomAroundCenter = false;
            }
        }

        private void OnMapTapped(GeoCoordinate point)
        {
            if (location.IsDebug)
            {
                location.SetFakePosition(point);
            }
        }

        private void Recenter()
        {
            followPlayer = true;
            UpdateRecenterButton();
            mapView.ZoomAroundCenter = true;
            if (location.HasPosition)
            {
                mapView.SetCenter(hasShownPlayer ? shownPlayer : location.Position);
            }
        }

        private void UpdateRecenterButton()
        {
            recenterButton.gameObject.SetActive(!followPlayer);
        }

        private void OnStatusChanged(LocationStatus status)
        {
            string error = status switch
            {
                LocationStatus.PermissionDenied =>
                    "Нет разрешения на геолокацию. Разрешите доступ к местоположению в настройках телефона и нажмите «Повторить».",
                LocationStatus.ServiceDisabled =>
                    "Геолокация выключена. Включите её в шторке телефона и нажмите «Повторить».",
                LocationStatus.Unavailable =>
                    "Нет сигнала GPS. Выйдите на открытое место и нажмите «Повторить».",
                LocationStatus.Spoofed =>
                    "Обнаружена подмена местоположения. Отключите приложения «фейкового GPS» и нажмите «Повторить».",
                _ => null
            };

            gpsErrorPanel.SetActive(error != null);
            if (error != null)
            {
                gpsErrorText.text = error;
            }
        }

        private void RebuildMarkers()
        {
            removeBuffer.Clear();
            foreach (KeyValuePair<string, SpawnMarkerView> pair in markers)
            {
                if (spawns.GetByKey(pair.Key) == null)
                {
                    removeBuffer.Add(pair.Key);
                }
            }

            foreach (string key in removeBuffer)
            {
                Destroy(markers[key].gameObject);
                markers.Remove(key);
            }

            foreach (SpawnPoint point in spawns.Points)
            {
                if (markers.ContainsKey(point.Key))
                {
                    continue;
                }

                SpawnMarkerView marker = Instantiate(markerPrefab, markerLayer);
                marker.Bind(point, game.Bestiary.IsUnlocked(point.Creature));
                marker.Clicked += OnMarkerClicked;
                markers[point.Key] = marker;
            }

            activationRing.SetAsFirstSibling();
            if (lightPool != null)
            {
                lightPool.SetAsFirstSibling(); // пятно света - самое нижнее
            }

            // Тропа света - под пятном света
            if (lightTrail != null)
            {
                lightTrail.transform.SetAsFirstSibling();
            }

            playerMarker.SetSiblingIndex(lightPool != null ? 2 : 1);

            LayoutAll();
        }

        private void LayoutAll()
        {
            if (!location.HasPosition)
            {
                return;
            }

            lightTrail.Rebuild();

            foreach (SpawnMarkerView marker in markers.Values)
            {
                ((RectTransform)marker.transform).anchoredPosition = mapView.GeoToLocal(marker.Point.Position);
            }

            LayoutPlayer();
        }

        private void LayoutPlayer()
        {
            if (!location.HasPosition)
            {
                return;
            }

            playerMarker.anchoredPosition = mapView.GeoToLocal(hasShownPlayer ? shownPlayer : location.Position);
            activationRing.anchoredPosition = playerMarker.anchoredPosition;
            float diameter = mapView.MetersToUnits(game.Lantern.ActivationRadius) * 2f;
            activationRing.sizeDelta = new Vector2(diameter, diameter);

            if (lightPool != null)
            {
                lightPool.anchoredPosition = playerMarker.anchoredPosition;
                lightPool.sizeDelta = new Vector2(diameter * lightPoolScale, diameter * lightPoolScale);
            }
        }

        private void UpdateMarkerStates()
        {
            if (!location.HasPosition)
            {
                return;
            }

            float radius = game.Lantern.ActivationRadius;
            foreach (SpawnMarkerView marker in markers.Values)
            {
                double distance = location.Position.DistanceTo(marker.Point.Position);
                marker.SetState(distance <= radius, distance);
            }
        }

        private void UpdateTexts()
        {
            LanternService lantern = game.Lantern;
            string xp = lantern.IsMaxLevel ? "макс." : $"{lantern.Xp}/{lantern.XpForNextLevel}";
            lanternText.text = $"Фонарь ур. {lantern.Level} · опыт {xp} · радиус {Mathf.RoundToInt(lantern.ActivationRadius)} м";

            statusText.text = location.Status switch
            {
                LocationStatus.Debug => "Отладка GPS: тапните по карте, чтобы переместиться",
                LocationStatus.Starting => "Поиск сигнала GPS…",
                LocationStatus.Running when location.Accuracy > game.MaxCatchAccuracy =>
                    $"Слабый сигнал GPS (±{Mathf.RoundToInt(location.Accuracy)} м)",
                LocationStatus.Running => "GPS активен",
                _ => string.Empty
            };

            TimeSpan left = spawns.TimeUntilRefresh;
            SkyState skyState = sky.Current;
            string period = skyState.PhaseName;
            period = char.ToUpper(period[0]) + period[1..];
            string sunEvent = skyState.NextSunEventText;
            string head = string.IsNullOrEmpty(sunEvent) ? period : $"{period} · {sunEvent}";
            refreshText.text = left > TimeSpan.Zero
                ? $"{head} · новые духи через {left.Minutes:00}:{left.Seconds:00}"
                : head;

            if (spawns.IsLureActive)
            {
                TimeSpan lure = spawns.LureTimeLeft;
                lanternLabel.text = $"Духи летят на свет {lure.Minutes:00}:{lure.Seconds:00}";
            }
            else if (lantern.CanLure)
            {
                lanternLabel.text = "Поднять фонарь";
            }
            else
            {
                lanternLabel.text = $"Копится свет · {Mathf.RoundToInt(lantern.Charge / lantern.MaxCharge * 100f)}%";
            }
        }

        private void OnMarkerClicked(SpawnPoint point)
        {
            if (point == null)
            {
                return;
            }

            string error = game.TryStartCatch(point);
            if (error != null)
            {
                ShowToast(error);
            }
        }

        private void ShowToast(string message)
        {
            toastText.text = message;
            toastText.gameObject.SetActive(true);
            toastHideTime = Time.time + toastDuration;
        }
    }
}

using System;
using Mothlight.AR;
using Mothlight.Bestiary;
using Mothlight.Data;
using Mothlight.Map;
using Mothlight.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using LocationService = Mothlight.Map.LocationService;

namespace Mothlight.Core
{
    [RequireComponent(typeof(SceneLoader))]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Сервисы")]
        [SerializeField] private SaveService saveService;
        [SerializeField] private SettingsService settingsService;
        [SerializeField] private LanternService lanternService;
        [SerializeField] private BestiaryService bestiaryService;
        [SerializeField] private LocationService locationService;
        [SerializeField] private SpawnService spawnService;
        [SerializeField] private LightTrailService trailService;
        [SerializeField] private SkyService skyService;
        [SerializeField] private ARPreflight arPreflight;
        [SerializeField] private GameUI ui;
        [SerializeField] private AudioService audioService;

        [Header("Проверки перед поимкой")]
        [SerializeField] private float maxCatchAccuracy = 100f;
        [Tooltip("Координаты старше этого считаются устаревшими, секунды.")]
        [SerializeField] private float maxFixAge = 30f;

        private SceneLoader sceneLoader;

        public event Action<GameState> StateChanged;

        public GameState CurrentState { get; private set; }

        public CreatureData CurrentCreature { get; private set; }

        public string CurrentSpawnKey { get; private set; }

        public bool IsTerrariumMode { get; private set; }

        public float MaxCatchAccuracy => maxCatchAccuracy;

        public SceneLoader SceneLoader => sceneLoader;
        public SaveService SaveService => saveService;
        public SettingsService Settings => settingsService;
        public LanternService Lantern => lanternService;
        public BestiaryService Bestiary => bestiaryService;
        public LocationService Location => locationService;
        public SpawnService Spawns => spawnService;
        public LightTrailService Trail => trailService;
        public SkyService Sky => skyService;
        public GameUI UI => ui;
        public AudioService Audio => audioService;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            sceneLoader = GetComponent<SceneLoader>();
            if (audioService == null && !TryGetComponent(out audioService))
            {
                audioService = gameObject.AddComponent<AudioService>();
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
            if (sceneLoader != null)
            {
                sceneLoader.SceneLoadFailed += OnSceneLoadFailed;
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SetState(StateForScene(scene.name));
        }

        private void OnSceneLoadFailed(string _)
        {
            SetState(StateForScene(SceneManager.GetActiveScene().name));
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                if (sceneLoader != null)
                {
                    sceneLoader.SceneLoadFailed -= OnSceneLoadFailed;
                }

                Instance = null;
            }
        }

        public void GoToMenu()
        {
            if (sceneLoader.IsLoading || arPreflight.IsRunning)
            {
                return;
            }

            IsTerrariumMode = false;
            CurrentCreature = null;
            CurrentSpawnKey = null;
            SetState(GameState.Menu);
            sceneLoader.LoadMenu();
        }

        public void GoToMap()
        {
            if (sceneLoader.IsLoading || arPreflight.IsRunning)
            {
                return;
            }

            IsTerrariumMode = false;
            CurrentCreature = null;
            CurrentSpawnKey = null;
            SetState(GameState.Map);
            sceneLoader.LoadMap();
        }

        public void StartTerrarium()
        {
            if (arPreflight.IsRunning || sceneLoader.IsLoading)
            {
                return;
            }

            arPreflight.Run(
                () =>
                {
                    if (sceneLoader.IsLoading)
                    {
                        return;
                    }

                    IsTerrariumMode = true;
                    CurrentCreature = null;
                    CurrentSpawnKey = null;
                    SetState(GameState.Terrarium);
                    sceneLoader.LoadARCatch();
                },
                error => ui.ShowError("AR недоступен", error));
        }

        public string TryStartCatch(SpawnPoint point)
        {
            if (point == null || spawnService.GetByKey(point.Key) == null || point.IsExpired)
            {
                return "Дух уже исчез";
            }

            if (locationService.Status == LocationStatus.Spoofed)
            {
                return "Обнаружена подмена местоположения";
            }

            if (!locationService.HasPosition)
            {
                return "Нет координат, дождитесь сигнала GPS";
            }

            if (!locationService.IsDebug)
            {
                if (locationService.FixAge > maxFixAge)
                {
                    return "Координаты устарели, дождитесь сигнала GPS";
                }

                if (locationService.Accuracy > maxCatchAccuracy)
                {
                    return $"Слабый сигнал GPS (+-{Mathf.RoundToInt(locationService.Accuracy)} м), выйдите на открытое место";
                }
            }

            double distance = locationService.Position.DistanceTo(point.Position);
            double radius = lanternService.ActivationRadius;
            if (distance > radius)
            {
                return $"Подойдите ближе: ещё {Mathf.CeilToInt((float)(distance - radius))} м";
            }

            StartCatch(point.Creature, point.Key);
            return null;
        }

        private void StartCatch(CreatureData creature, string spawnKey)
        {
            if (creature == null)
            {
                Debug.LogError("[GameManager] StartCatch вызван без CreatureData.");
                return;
            }

            if (arPreflight.IsRunning || sceneLoader.IsLoading)
            {
                return;
            }

            arPreflight.Run(
                () =>
                {
                    if (sceneLoader.IsLoading)
                    {
                        return;
                    }

                    SpawnPoint activePoint = spawnKey != null && spawnService != null ? spawnService.GetByKey(spawnKey) : null;
                    if (spawnKey != null && (activePoint == null || activePoint.IsExpired))
                    {
                        ui.ShowError("Дух уже исчез", "Пока шла подготовка камеры, дух улетел.");
                        return;
                    }

                    IsTerrariumMode = false;
                    CurrentCreature = creature;
                    CurrentSpawnKey = spawnKey;
                    SetState(GameState.Catching);
                    sceneLoader.LoadARCatch();
                },
                error => ui.ShowError("AR недоступен", error));
        }

        public void CompleteEncounter()
        {
            if (CurrentSpawnKey != null)
            {
                spawnService.Consume(CurrentSpawnKey);
                CurrentSpawnKey = null;
            }
        }

        public void ReturnToMap() => GoToMap();

        public void HandleBack()
        {
            if (sceneLoader.IsLoading || arPreflight.IsRunning)
            {
                return;
            }

            switch (CurrentState)
            {
                case GameState.Catching:
                    GoToMap();
                    break;
                case GameState.Terrarium:
                    GoToMenu();
                    break;
                case GameState.Map:
                    GoToMenu();
                    break;
                default:
                    ui.ConfirmQuit();
                    break;
            }
        }

        public void SetState(GameState newState)
        {
            if (newState == CurrentState)
            {
                return;
            }

            CurrentState = newState;
            StateChanged?.Invoke(newState);
        }

        private GameState StateForScene(string sceneName)
        {
            if (sceneName == sceneLoader.ARCatchSceneName)
            {
                return IsTerrariumMode ? GameState.Terrarium : GameState.Catching;
            }

            return sceneName == sceneLoader.MapSceneName ? GameState.Map : GameState.Menu;
        }
    }
}

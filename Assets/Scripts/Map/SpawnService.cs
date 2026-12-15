using System;
using System.Collections.Generic;
using Mothlight.Bestiary;
using Mothlight.Core;
using Mothlight.Data;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Mothlight.Map
{
    public class SpawnService : MonoBehaviour
    {
        private const string TutorialKey = "tutorial";
        private const string DebugKeyPrefix = "debug:";
        private const string LureKeyPrefix = "lure:";
        private const char KeySeparator = ':';
        private const uint FnvOffset = 2166136261u;
        private const uint FnvPrime = 16777619u;

        [SerializeField] private BestiaryService bestiary;
        [SerializeField] private LanternService lantern;
        [SerializeField] private SaveService saveService;
        [SerializeField] private LightTrailService trail;
        [SerializeField] private SkyService sky;

        [Header("Сетка")]
        [Tooltip("В каком радиусе от игрока показывать точки, метры.")]
        [SerializeField] private float spawnRadius = 200f;
        [SerializeField] private float cellSize = 250f;
        [SerializeField] private int minPointsPerCell = 0;
        [SerializeField] private int maxPointsPerCell = 2;
        [Tooltip("Сколько минут живёт набор точек.")]
        [SerializeField] private int windowMinutes = 15;
        [Tooltip("Смена соли перетасовывает точки во всём мире.")]
        [SerializeField] private int worldSalt = 1;
        [SerializeField] private float refreshDistance = 15f;

        [Header("Тропа света")]
        [Range(0f, 1f)]
        [SerializeField] private float litKeepChance = 0.4f;

        [Header("Приманка светом")]
        [Tooltip("Сколько секунд духи летят на свет поднятого фонаря.")]
        [SerializeField] private float lureDuration = 180f;
        [SerializeField] private int lureCount = 3;
        [SerializeField] private float lureMinDistance = 20f;
        [SerializeField] private float lureMaxDistance = 55f;

        [Header("Особые точки")]
        [SerializeField] private float tutorialDistance = 15f;
        [SerializeField] private float tutorialRelocateDistance = 120f;
        [Tooltip("На каком расстоянии ставится призванный в отладке дух, метры.")]
        [SerializeField] private float debugSpawnDistance = 10f;

        private readonly List<SpawnPoint> points = new();
        private readonly List<SpawnPoint> debugPoints = new();
        private readonly List<SpawnPoint> lurePoints = new();
        private readonly HashSet<string> currentKeys = new();
        private readonly HashSet<string> newKeys = new();
        private SpawnGrid grid;
        private SpawnPoint tutorialPoint;
        private GeoCoordinate lastCenter;
        private long lastWindow = long.MinValue;
        private int lastLevel;
        private ActiveTime lastMask;
        private DateTime lureUntilUtc;
        private bool hasCenter;
        private int nextDebugId;
        private int nextLureId;

        public event Action PointsChanged;

        private SkyState CurrentSky => sky != null ? sky.Current : SkyClock.Evaluate(null, DateTime.UtcNow);

        public IReadOnlyList<SpawnPoint> Points => points;
        public float SpawnRadius => spawnRadius;
        public float LureMaxDistance => lureMaxDistance;

        public bool IsLureActive => DateTime.UtcNow < lureUntilUtc;

        public TimeSpan LureTimeLeft => IsLureActive ? lureUntilUtc - DateTime.UtcNow : TimeSpan.Zero;

        private SpawnGrid Grid => grid ??= new SpawnGrid(cellSize, minPointsPerCell, maxPointsPerCell, windowMinutes, worldSalt);

        public TimeSpan TimeUntilRefresh
        {
            get
            {
                TimeSpan left = Grid.WindowEnd(Grid.WindowAt(DateTime.UtcNow)) - DateTime.UtcNow;
                return left > TimeSpan.Zero ? left : TimeSpan.Zero;
            }
        }

        public void UpdateForPlayer(GeoCoordinate player)
        {
            long window = Grid.WindowAt(DateTime.UtcNow);
            bool needsRefresh = !hasCenter
                                || window != lastWindow
                                || lantern.Level != lastLevel
                                || CurrentSky.Mask != lastMask
                                || player.DistanceTo(lastCenter) > refreshDistance
                                || lurePoints.Exists(p => p.IsExpired);
            if (needsRefresh)
            {
                Refresh(player, window);
            }
        }

        public SpawnPoint GetByKey(string key)
        {
            return points.Find(p => p.Key == key);
        }

        public void Consume(string key)
        {
            if (key.StartsWith(DebugKeyPrefix))
            {
                debugPoints.RemoveAll(p => p.Key == key);
            }
            else if (key.StartsWith(LureKeyPrefix))
            {
                lurePoints.RemoveAll(p => p.Key == key);
            }
            else if (key == TutorialKey)
            {
                tutorialPoint = null;
            }
            else
            {
                long window = long.TryParse(key[..Math.Max(0, key.IndexOf(KeySeparator))], out long parsed) ? parsed : lastWindow;
                saveService.ConsumeSpawn(key, window, Grid.WindowAt(DateTime.UtcNow));
            }

            if (hasCenter)
            {
                Refresh(lastCenter, Grid.WindowAt(DateTime.UtcNow));
            }
        }

        public bool TryLure(GeoCoordinate player, out string message)
        {
            if (IsLureActive)
            {
                message = "Фонарь уже поднят — духи летят на свет";
                return false;
            }

            if (!lantern.CanLure)
            {
                message = $"Мало света: нужно {lantern.LureCost:0}, накоплено {lantern.Charge:0}. Свет копится сам и от ходьбы";
                return false;
            }

            ActiveTime mask = CurrentSky.Mask;
            int level = lantern.Level;
            Predicate<CreatureData> allowed = c => c.RequiredLanternLevel <= level && c.IsActiveDuring(mask);

            var arrivals = new List<CreatureData>();
            for (int i = 0; i < lureCount; i++)
            {
                CreatureData creature = bestiary.Database.PickRandomWeighted(allowed);
                if (creature != null)
                {
                    arrivals.Add(creature);
                }
            }

            if (arrivals.Count == 0)
            {
                // Свет не тратим: никто не откликнулся бы
                message = $"Сейчас ({CurrentSky.PhaseName}) никто не откликается на свет";
                return false;
            }

            lantern.TrySpend(lantern.LureCost);
            lureUntilUtc = DateTime.UtcNow.AddSeconds(lureDuration);
            lurePoints.Clear();
            foreach (CreatureData creature in arrivals)
            {
                float distance = Random.Range(lureMinDistance, lureMaxDistance);
                float bearing = Random.value * Mathf.PI * 2f;
                GeoCoordinate position = player.Offset(distance * Mathf.Cos(bearing), distance * Mathf.Sin(bearing));
                lurePoints.Add(new SpawnPoint(LureKeyPrefix + nextLureId++, Grid.WindowAt(DateTime.UtcNow), position,
                    creature, lureUntilUtc, isLure: true));
            }

            Refresh(player, Grid.WindowAt(DateTime.UtcNow));
            message = $"Духи тянутся на свет: {arrivals.Count}";
            return true;
        }

        public SpawnPoint DebugSpawnNear(CreatureData creature, GeoCoordinate player)
        {
            var point = new SpawnPoint(DebugKeyPrefix + nextDebugId++, Grid.WindowAt(DateTime.UtcNow),
                RandomAround(player, debugSpawnDistance), creature, DateTime.UtcNow.AddMinutes(windowMinutes));
            debugPoints.Add(point);
            Refresh(player, Grid.WindowAt(DateTime.UtcNow));
            return point;
        }

        public void Clear()
        {
            debugPoints.Clear();
            lurePoints.Clear();
            lureUntilUtc = DateTime.MinValue;
            tutorialPoint = null;
            hasCenter = false;
            points.Clear();
            currentKeys.Clear();
            PointsChanged?.Invoke();
        }

        private void Refresh(GeoCoordinate player, long window)
        {
            lastCenter = player;
            lastWindow = window;
            lastLevel = lantern.Level;
            lastMask = CurrentSky.Mask;
            hasCenter = true;

            int level = lastLevel;
            ActiveTime mask = lastMask;
            Predicate<CreatureData> allowed = c => c.RequiredLanternLevel <= level && c.IsActiveDuring(mask);
            List<SpawnPoint> fresh = Grid.PointsAround(player, spawnRadius, window,
                roll => bestiary.Database.PickWeighted(roll, allowed));
            fresh.RemoveAll(p => saveService.IsSpawnConsumed(p.Key) || HidesFromLight(p));

            UpdateTutorialPoint(player);
            if (tutorialPoint != null)
            {
                fresh.Add(tutorialPoint);
            }

            lurePoints.RemoveAll(p => p.IsExpired);
            fresh.AddRange(lurePoints);

            debugPoints.RemoveAll(p => p.IsExpired);
            fresh.AddRange(debugPoints);

            newKeys.Clear();
            foreach (SpawnPoint point in fresh)
            {
                string creatureId = point.Creature != null ? point.Creature.Id : string.Empty;
                newKeys.Add($"{point.Key}|{creatureId}|{point.Position.Latitude:F6},{point.Position.Longitude:F6}");
            }

            if (newKeys.SetEquals(currentKeys))
            {
                return;
            }

            currentKeys.Clear();
            currentKeys.UnionWith(newKeys);
            points.Clear();
            points.AddRange(fresh);
            PointsChanged?.Invoke();
        }

        private bool HidesFromLight(SpawnPoint point)
        {
            return trail != null && trail.IsLit(point.Position) && StableRandom01(point.Key) > litKeepChance;
        }

        public static float StableRandom01(string key)
        {
            uint hash = FnvOffset;
            foreach (char c in key)
            {
                hash = (hash ^ c) * FnvPrime;
            }

            return (hash & 0xFFFFFF) / (float)0x1000000;
        }

        private void UpdateTutorialPoint(GeoCoordinate player)
        {
            CreatureData tutorial = bestiary.Database.Find(c => c.IsTutorial);
            if (tutorial == null || bestiary.IsUnlocked(tutorial))
            {
                tutorialPoint = null;
                return;
            }

            if (tutorialPoint == null || tutorialPoint.Position.DistanceTo(player) > tutorialRelocateDistance)
            {
                tutorialPoint = new SpawnPoint(TutorialKey, lastWindow, RandomAround(player, tutorialDistance),
                    tutorial, DateTime.MaxValue);
            }
        }

        private static GeoCoordinate RandomAround(GeoCoordinate center, float distance)
        {
            float bearing = Random.value * Mathf.PI * 2f;
            return center.Offset(distance * Mathf.Cos(bearing), distance * Mathf.Sin(bearing));
        }
    }
}

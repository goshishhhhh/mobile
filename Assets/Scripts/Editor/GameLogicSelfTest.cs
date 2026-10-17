using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Mothlight.Bestiary;
using Mothlight.Core;
using Mothlight.Data;
using Mothlight.Map;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mothlight.EditorTools
{
    public static partial class GameLogicSelfTest
    {
        private const string TestSaveFile = "progress_logictest.json";
        private const int WeightSamples = 20000;
        private const float WeightTolerance = 0.02f;
        private const double DistanceTolerance = 1.0;

        private static readonly GeoCoordinate Moscow = new(55.7558, 37.6173);
        private static readonly GeoCoordinate SaintPetersburg = new(59.9343, 30.3351);

        private static int passed;
        private static int failed;
        private static StringBuilder report;

        [MenuItem("Mothlight/Run All Self-Tests")]
        public static void RunAll()
        {
            RuneRecognizerSelfTest.Run();
            SaveServiceSelfTest.Run();
            Run();
        }

        [MenuItem("Mothlight/Test Game Logic")]
        public static void Run()
        {
            passed = 0;
            failed = 0;
            report = new StringBuilder("[LogicSelfTest]\n");

            TestGeo();
            TestMercator();
            TestLantern();
            TestSpawnsAndWeights();
            TestMechanics();
            TestSky();

            report.AppendLine($"ИТОГО: {passed} OK, {failed} FAIL");
            Debug.Log(report.ToString());
        }

        private static void TestGeo()
        {
            double msk2spb = Moscow.DistanceTo(SaintPetersburg) / 1000.0;
            Check("Москва–Петербург ≈ 634 км", Math.Abs(msk2spb - 634) < 5, $"{msk2spb:0.0} км");

            GeoCoordinate north = Moscow.Offset(100, 0);
            GeoCoordinate east = Moscow.Offset(0, 100);
            Check("Смещение 100 м на север", Math.Abs(Moscow.DistanceTo(north) - 100) < DistanceTolerance, $"{Moscow.DistanceTo(north):0.00} м");
            Check("Смещение 100 м на восток", Math.Abs(Moscow.DistanceTo(east) - 100) < DistanceTolerance, $"{Moscow.DistanceTo(east):0.00} м");
        }

        private static void TestMercator()
        {
            const int zoom = 17;
            (double x, double y) = WebMercator.ToGlobalPixel(Moscow, zoom);
            GeoCoordinate back = WebMercator.FromGlobalPixel(x, y, zoom);
            Check("Меркатор: туда-обратно", Moscow.DistanceTo(back) < 0.01, $"ошибка {Moscow.DistanceTo(back):0.0000} м");

            (double _, double y2) = WebMercator.ToGlobalPixel(Moscow.Offset(100, 0), zoom);
            double meters = (y - y2) * WebMercator.MetersPerPixel(Moscow.Latitude, zoom);
            Check("Меркатор: масштаб метры/пиксель", Math.Abs(meters - 100) < DistanceTolerance, $"{meters:0.00} м");

            (double cx, double cy) = WebMercator.ToGlobalPixel(new GeoCoordinate(0, 0), zoom);
            double half = WebMercator.WorldSize(zoom) / 2;
            Check("Меркатор: (0,0) в центре мира", Math.Abs(cx - half) < 1e-6 && Math.Abs(cy - half) < 1e-6, $"{cx}/{cy}");
        }

        private static void TestLantern()
        {
            var config = AssetDatabase.LoadAssetAtPath<LanternConfig>("Assets/Data/LanternConfig.asset");
            if (config == null)
            {
                Check("LanternConfig существует", false, "не найден в Assets/Data/LanternConfig.asset");
                return;
            }

            Check("Фонарь: 0 опыта → ур. 1", config.LevelForXp(0) == 1, config.LevelForXp(0).ToString());
            Check("Фонарь: 7 опыта → ур. 3", config.LevelForXp(7) == 3, config.LevelForXp(7).ToString());
            Check("Фонарь: много опыта → максимум", config.LevelForXp(1000) == config.MaxLevel, config.LevelForXp(1000).ToString());

            bool radiusGrows = true;
            bool thresholdFalls = true;
            for (int level = 2; level <= config.MaxLevel; level++)
            {
                radiusGrows &= config.GetLevel(level).activationRadius > config.GetLevel(level - 1).activationRadius;
                thresholdFalls &= config.GetLevel(level).accuracyThreshold < config.GetLevel(level - 1).accuracyThreshold;
            }

            Check("Фонарь: радиус растёт с уровнем", radiusGrows, string.Empty);
            Check("Фонарь: порог руны снижается с уровнем", thresholdFalls, string.Empty);
            Check("Фонарь: базовый радиус 30 м", Mathf.Approximately(config.GetLevel(1).activationRadius, 30f),
                config.GetLevel(1).activationRadius.ToString());
        }

        private static void TestSpawnsAndWeights()
        {
            var prefab = Resources.Load<GameManager>("GameRoot");
            if (prefab == null)
            {
                Check("Префаб GameRoot", false, "не найден");
                return;
            }

            string savePath = Path.Combine(Application.persistentDataPath, TestSaveFile);
            if (File.Exists(savePath))
            {
                File.Delete(savePath);
            }

            GameManager root = CreateIsolatedRoot(prefab);
            try
            {
                BestiaryService bestiary = root.GetComponent<BestiaryService>();
                SpawnService spawns = root.GetComponent<SpawnService>();
                LanternService lantern = root.GetComponent<LanternService>();

                spawns.UpdateForPlayer(Moscow);
                IReadOnlyList<SpawnPoint> points = spawns.Points;
                Check("Точек спавна вокруг игрока 3–20", points.Count is >= 3 and <= 20, points.Count.ToString());

                var grid = new SpawnGrid(250, 0, 3, 15, 1);
                long window = grid.WindowAt(DateTime.UtcNow);
                Func<float, CreatureData> pick = roll => bestiary.Database.PickWeighted(roll, null);
                string first = KeysOf(grid.PointsAround(Moscow, 200, window, pick));
                string second = KeysOf(grid.PointsAround(Moscow, 200, window, pick));
                string next = KeysOf(grid.PointsAround(Moscow, 200, window + 1, pick));
                Check("Сетка детерминирована", first == second && first.Length > 0, string.Empty);
                Check("Следующее окно даёт другие точки", first != next, string.Empty);

                string beforeRestart = GridKeys(spawns.Points);
                SpawnPoint victim = FirstGridPoint(spawns.Points);
                Object.DestroyImmediate(root.gameObject);
                root = CreateIsolatedRoot(prefab);
                spawns = root.GetComponent<SpawnService>();
                spawns.UpdateForPlayer(Moscow);
                Check("Перезапуск не меняет точки", GridKeys(spawns.Points) == beforeRestart, string.Empty);

                if (victim != null)
                {
                    spawns.Consume(victim.Key);
                    bool goneNow = spawns.GetByKey(victim.Key) == null;
                    Object.DestroyImmediate(root.gameObject);
                    root = CreateIsolatedRoot(prefab);
                    spawns = root.GetComponent<SpawnService>();
                    spawns.UpdateForPlayer(Moscow);
                    Check("Пойманная точка исчезает навсегда", goneNow && spawns.GetByKey(victim.Key) == null, victim.Key);
                }

                bestiary = root.GetComponent<BestiaryService>();
                lantern = root.GetComponent<LanternService>();
                points = spawns.Points;
                double maxDistance = 0;
                bool hasTutorialNear = false;
                bool hasLockedCreature = false;
                foreach (SpawnPoint point in points)
                {
                    double d = Moscow.DistanceTo(point.Position);
                    maxDistance = Math.Max(maxDistance, d);
                    hasTutorialNear |= point.Creature.IsTutorial && d <= lantern.ActivationRadius;
                    hasLockedCreature |= point.Creature.RequiredLanternLevel > lantern.Level;
                }

                Check("Все точки в радиусе 200 м", maxDistance <= spawns.SpawnRadius + DistanceTolerance, $"макс {maxDistance:0.0} м");
                Check("Обучающий дух рядом (в радиусе активации)", hasTutorialNear, string.Empty);
                Check("Нет духов выше уровня фонаря", !hasLockedCreature, string.Empty);
                double minutesLeft = spawns.TimeUntilRefresh.TotalMinutes;
                Check("Точки обновятся в пределах 15 минут", minutesLeft > 0 && minutesLeft <= 15, $"{minutesLeft:0.00} мин");

                TestWeights(bestiary.Database);
            }
            finally
            {
                Object.DestroyImmediate(root.gameObject);
                if (File.Exists(savePath))
                {
                    File.Delete(savePath);
                }
            }
        }

        private static GameManager CreateIsolatedRoot(GameManager prefab)
        {
            GameManager root = Object.Instantiate(prefab);
            var so = new SerializedObject(root.SaveService);
            so.FindProperty("fileName").stringValue = TestSaveFile;
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        private static string KeysOf(IEnumerable<SpawnPoint> points)
        {
            var keys = new List<string>();
            foreach (SpawnPoint point in points)
            {
                keys.Add($"{point.Key}@{point.Position}");
            }

            keys.Sort(StringComparer.Ordinal);
            return string.Join(";", keys);
        }

        private static string GridKeys(IEnumerable<SpawnPoint> points)
        {
            var grid = new List<SpawnPoint>();
            foreach (SpawnPoint point in points)
            {
                if (char.IsDigit(point.Key[0]))
                {
                    grid.Add(point);
                }
            }

            return KeysOf(grid);
        }

        private static SpawnPoint FirstGridPoint(IEnumerable<SpawnPoint> points)
        {
            foreach (SpawnPoint point in points)
            {
                if (char.IsDigit(point.Key[0]))
                {
                    return point;
                }
            }

            return null;
        }

        private static void TestWeights(CreatureDatabase database)
        {
            var counts = new Dictionary<CreatureData, int>();
            float total = 0f;
            foreach (CreatureData creature in database.Creatures)
            {
                counts[creature] = 0;
                total += creature.SpawnChance;
            }

            for (int i = 0; i < WeightSamples; i++)
            {
                counts[database.PickRandomWeighted()]++;
            }

            bool ok = true;
            var details = new StringBuilder();
            foreach (KeyValuePair<CreatureData, int> pair in counts)
            {
                float expected = pair.Key.SpawnChance / total;
                float actual = (float)pair.Value / WeightSamples;
                ok &= Mathf.Abs(expected - actual) < WeightTolerance;
                details.Append($"{pair.Key.DisplayName} {actual:P1}/{expected:P1}; ");
            }

            Check("Частоты духов соответствуют весам", ok, details.ToString());
        }

        private static void Check(string name, bool condition, string details)
        {
            if (condition)
            {
                passed++;
            }
            else
            {
                failed++;
            }

            report.AppendLine($"{(condition ? "OK  " : "FAIL")} {name}{(string.IsNullOrEmpty(details) ? string.Empty : $" — {details}")}");
        }
    }
}

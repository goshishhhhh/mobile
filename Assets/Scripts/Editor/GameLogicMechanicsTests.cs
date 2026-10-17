using System;
using System.Collections.Generic;
using System.IO;
using Mothlight.Core;
using Mothlight.Data;
using Mothlight.Map;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mothlight.EditorTools
{
    public static partial class GameLogicSelfTest
    {
        private const int HashSamples = 4000;
        private const float KeepChance = 0.4f;

        private static DateTime At(int hour) => new(2026, 1, 1, hour, 30, 0);

        private static void TestMechanics()
        {
            TestTimeOfDay();
            TestStableHash();

            var prefab = Resources.Load<GameManager>("GameRoot");
            if (prefab == null)
            {
                Check("Префаб GameRoot для механик", false, "не найден");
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
                TestCreatureTimes(root);
                TestCharge(root);
                TestLure(root);
                TestTrail(root);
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

        private static void TestTimeOfDay()
        {
            Check("Время суток: 02:30 — ночь и глубокая ночь",
                TimeOfDay.CurrentMask(At(2)) == (ActiveTime.Night | ActiveTime.DeepNight), string.Empty);
            Check("Время суток: 04:30 — ночь без глубокой", TimeOfDay.CurrentMask(At(4)) == ActiveTime.Night, string.Empty);
            Check("Время суток: 06:30 — рассвет", TimeOfDay.CurrentMask(At(6)) == ActiveTime.Dawn, string.Empty);
            Check("Время суток: 12:30 — день", TimeOfDay.CurrentMask(At(12)) == ActiveTime.Day, string.Empty);
            Check("Время суток: 19:30 — сумерки", TimeOfDay.CurrentMask(At(19)) == ActiveTime.Dusk, string.Empty);
            Check("Время суток: 22:30 — ночь", TimeOfDay.CurrentMask(At(22)) == ActiveTime.Night, string.Empty);
            Check("Описание: любое время", TimeOfDay.Describe(ActiveTime.Always) == "в любое время суток",
                TimeOfDay.Describe(ActiveTime.Always));
            Check("Описание: сумерки и ночь", TimeOfDay.Describe(ActiveTime.Dusk | ActiveTime.Night) == "в сумерки, ночью",
                TimeOfDay.Describe(ActiveTime.Dusk | ActiveTime.Night));
        }

        private static void TestStableHash()
        {
            Check("Хеш точки устойчив", SpawnService.StableRandom01("123:4:5:0") == SpawnService.StableRandom01("123:4:5:0"), string.Empty);

            int hidden = 0;
            for (int i = 0; i < HashSamples; i++)
            {
                if (SpawnService.StableRandom01($"{i}:{i * 7}:{i * 13}:{i % 3}") > KeepChance)
                {
                    hidden++;
                }
            }

            float share = (float)hidden / HashSamples;
            Check("Хеш точки равномерен (около 60% выше порога 0.4)", Mathf.Abs(share - 0.6f) < 0.05f, $"{share:P0}");
        }

        private static void TestCreatureTimes(GameManager root)
        {
            CreatureDatabase db = root.Bestiary.Database;
            CreatureData fitil = db.GetById("fitil");
            CreatureData rzhavnik = db.GetById("rzhavnik");
            CreatureData queen = db.GetById("koroleva_tlena");
            Check("Фитиль не выходит днём, но выходит ночью",
                !fitil.IsActiveDuring(ActiveTime.Day) && fitil.IsActiveDuring(ActiveTime.Night), string.Empty);
            Check("Ржавник выходит днём", rzhavnik.IsActiveDuring(ActiveTime.Day), string.Empty);
            Check("Королева только глубокой ночью", queen.ActiveTimes == ActiveTime.DeepNight, queen.ActiveTimes.ToString());
        }

        private static void TestCharge(GameManager root)
        {
            LanternService lantern = root.Lantern;
            SaveService save = root.SaveService;

            Check("Стартовый заряд фонаря 60", Mathf.Abs(lantern.Charge - 60f) < 0.5f, lantern.Charge.ToString("0.0"));

            save.SetCharge(10f, DateTime.UtcNow.AddSeconds(-150).Ticks);
            Check("Заряд копится со временем (10 + 150 с)", lantern.Charge > 20f && lantern.Charge < 35f, lantern.Charge.ToString("0.0"));

            save.SetCharge(lantern.MaxCharge, DateTime.UtcNow.Ticks);
            bool spent = lantern.TrySpend(40f);
            Check("Трата света: 40 из 100", spent && Mathf.Abs(lantern.Charge - 60f) < 0.5f, lantern.Charge.ToString("0.0"));
            Check("Нельзя потратить больше, чем есть", !lantern.TrySpend(70f), string.Empty);

            save.SetCharge(lantern.MaxCharge, DateTime.UtcNow.AddHours(-1).Ticks);
            Check("Заряд не больше максимума", lantern.Charge <= lantern.MaxCharge + 0.01f, lantern.Charge.ToString("0.0"));

            save.SetCharge(30f, DateTime.UtcNow.AddHours(2).Ticks);
            Check("Откат часов назад не ломает заряд", Mathf.Abs(lantern.Charge - 30f) < 0.5f, lantern.Charge.ToString("0.0"));
        }

        private static void TestLure(GameManager root)
        {
            LanternService lantern = root.Lantern;
            SpawnService spawns = root.Spawns;
            root.SaveService.SetCharge(lantern.MaxCharge, DateTime.UtcNow.Ticks);

            bool lured = spawns.TryLure(Moscow, out string message);
            int count = 0;
            double nearest = double.MaxValue;
            double farthest = 0;
            foreach (SpawnPoint point in spawns.Points)
            {
                if (!point.IsLure)
                {
                    continue;
                }

                count++;
                double distance = Moscow.DistanceTo(point.Position);
                nearest = Math.Min(nearest, distance);
                farthest = Math.Max(farthest, distance);
            }

            Check("Приманка срабатывает и тратит 40 света", lured && Mathf.Abs(lantern.Charge - 60f) < 1f, message);
            Check("Приманка даёт 1–3 духа", count is >= 1 and <= 3, count.ToString());
            Check("Приманенные духи в 20–55 м", nearest >= 19.5 && farthest <= 55.5, $"{nearest:0.0}–{farthest:0.0} м");
            Check("Повторно приманить нельзя, пока горит", !spawns.TryLure(Moscow, out _) && spawns.IsLureActive, string.Empty);
        }

        private static void TestTrail(GameManager root)
        {
            LightTrailService trail = root.Trail;
            SpawnService spawns = root.Spawns;

            Check("Без тропы место не освещено", !trail.IsLit(Moscow), string.Empty);
            spawns.Clear();
            spawns.UpdateForPlayer(Moscow);
            int darkCount = CountGridPoints(spawns.Points);

            for (double north = -220; north <= 220; north += 12)
            {
                for (double east = -220; east <= 220; east += 12)
                {
                    trail.AddPoint(Moscow.Offset(north, east));
                }
            }

            spawns.Clear();
            spawns.UpdateForPlayer(Moscow);
            int litCount = CountGridPoints(spawns.Points);

            Check("Тропа освещает соседние места", trail.IsLit(Moscow.Offset(5, 5)) && trail.IsLit(Moscow.Offset(100, 0)), string.Empty);
            Check("В освещённых местах духов не больше, чем в тёмных", litCount <= darkCount, $"{litCount} из {darkCount}");
            Check("Вдали от тропы место не освещено", !trail.IsLit(Moscow.Offset(3000, 0)), string.Empty);
        }

        private static int CountGridPoints(IEnumerable<SpawnPoint> points)
        {
            int count = 0;
            foreach (SpawnPoint point in points)
            {
                if (char.IsDigit(point.Key[0]))
                {
                    count++;
                }
            }

            return count;
        }
    }
}

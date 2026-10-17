using System;
using Mothlight.Data;
using Mothlight.Map;
using UnityEngine;

namespace Mothlight.EditorTools
{
    public static partial class GameLogicSelfTest
    {
        private const double MoscowLat = 55.7558;
        private const double MoscowLon = 37.6173;
        private const double AltitudeTolerance = 1.5;
        private const double SunTimeToleranceMinutes = 10.0;

        private static DateTime Utc(int month, int day, int hour, int minute)
        {
            return new DateTime(2026, month, day, hour, minute, 0, DateTimeKind.Utc);
        }

        private static void TestSky()
        {
            double summerNoon = SolarCalculator.GetPosition(MoscowLat, MoscowLon, Utc(6, 21, 9, 29)).AltitudeDeg;
            Check("Солнце: Москва, 21 июня, полдень ≈ 57,7°", Math.Abs(summerNoon - 57.7) < AltitudeTolerance, $"{summerNoon:0.0}°");
            double winterNoon = SolarCalculator.GetPosition(MoscowLat, MoscowLon, Utc(12, 21, 9, 28)).AltitudeDeg;
            Check("Солнце: Москва, 21 декабря, полдень ≈ 10,8°", Math.Abs(winterNoon - 10.8) < AltitudeTolerance, $"{winterNoon:0.0}°");
            double equator = SolarCalculator.GetPosition(0, 0, Utc(3, 20, 12, 0)).AltitudeDeg;
            Check("Солнце: экватор, равноденствие, полдень — почти в зените", equator > 85.0, $"{equator:0.0}°");

            bool hasTimes = SolarCalculator.TryGetSunTimes(MoscowLat, MoscowLon, Utc(6, 21, 12, 0), out DateTime rise, out DateTime set);
            double riseOffset = Math.Abs((rise - Utc(6, 21, 0, 43)).TotalMinutes);
            double setOffset = Math.Abs((set - Utc(6, 21, 18, 18)).TotalMinutes);
            Check("Восход в Москве 21 июня ≈ 03:43 MSK", hasTimes && riseOffset < SunTimeToleranceMinutes, $"{rise:HH:mm} UTC");
            Check("Закат в Москве 21 июня ≈ 21:18 MSK", hasTimes && setOffset < SunTimeToleranceMinutes, $"{set:HH:mm} UTC");
            Check("Полярный день: Солнце не заходит", !SolarCalculator.TryGetSunTimes(80, 20, Utc(6, 21, 12, 0), out _, out _), string.Empty);

            // Фазы по настоящему Солнцу
            var moscow = new GeoCoordinate(MoscowLat, MoscowLon);
            SkyState noon = SkyClock.Evaluate(moscow, Utc(6, 21, 9, 29));
            Check("Небо: полдень — день, ночности нет", noon.Phase == ActiveTime.Day && noon.Mask == ActiveTime.Day && noon.NightFactor < 0.01f,
                $"{noon.PhaseName}, {noon.NightFactor:0.00}");
            SkyState sunrise = SkyClock.Evaluate(moscow, rise);
            Check("Небо: на восходе — рассвет", sunrise.Phase == ActiveTime.Dawn, sunrise.PhaseName);
            SkyState sunset = SkyClock.Evaluate(moscow, set);
            Check("Небо: на закате — сумерки, ночность около половины",
                sunset.Phase == ActiveTime.Dusk && sunset.NightFactor > 0.3f && sunset.NightFactor < 0.7f, $"{sunset.PhaseName}, {sunset.NightFactor:0.00}");
            SkyState midnight = SkyClock.Evaluate(moscow, Utc(6, 21, 21, 29));
            Check("Небо: солнечная полночь — ночь и глубокая ночь", midnight.Mask == (ActiveTime.Night | ActiveTime.DeepNight), midnight.Mask.ToString());

            SkyState winterEvening = SkyClock.Evaluate(moscow, Utc(12, 21, 14, 30));
            Check("Небо: Москва, 17:30 в декабре — ночь", winterEvening.Phase == ActiveTime.Night, winterEvening.PhaseName);

            // Ближайшее событие днём - закат, ночью - восход
            Check("Небо: днём ближайшее событие — закат", noon.NextSunEventLocal.HasValue && noon.NextEventIsSunset, noon.NextSunEventText);
            Check("Небо: ночью ближайшее событие — восход", midnight.NextSunEventLocal.HasValue && !midnight.NextEventIsSunset, midnight.NextSunEventText);

            float high = SkyClock.FromAltitude(30, false, false).NightFactor;
            float horizon = SkyClock.FromAltitude(0, false, false).NightFactor;
            float below = SkyClock.FromAltitude(-8, false, false).NightFactor;
            float deep = SkyClock.FromAltitude(-35, false, true).NightFactor;
            Check("Ночность растёт монотонно с опусканием Солнца", high <= horizon && horizon < below && below <= deep && deep > 0.99f,
                $"{high:0.00} → {horizon:0.00} → {below:0.00} → {deep:0.00}");

            // Подмена для отладки даёт ожидаемые фазы
            Check("Подмена неба: рассвет", SkyClock.FromAltitude(2, true, false).Phase == ActiveTime.Dawn, string.Empty);
            Check("Подмена неба: глубокая ночь", SkyClock.FromAltitude(-35, false, true).IsDeepNight, string.Empty);
        }
    }
}

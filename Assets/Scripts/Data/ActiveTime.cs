using System;
using System.Collections.Generic;

namespace Mothlight.Data
{
    [Flags]
    public enum ActiveTime
    {
        None = 0,
        Dawn = 1,
        Day = 2,
        Dusk = 4,
        Night = 8,
        DeepNight = 16,
        Always = Dawn | Day | Dusk | Night | DeepNight
    }

    public static class TimeOfDay
    {
        private const int DawnStart = 5;
        private const int DayStart = 8;
        private const int DuskStart = 18;
        private const int NightStart = 21;
        private const int DeepNightEnd = 4;

        public static ActiveTime CurrentMask(DateTime local)
        {
            int hour = local.Hour;
            if (hour < DeepNightEnd)
            {
                return ActiveTime.Night | ActiveTime.DeepNight;
            }

            if (hour < DawnStart)
            {
                return ActiveTime.Night;
            }

            if (hour < DayStart)
            {
                return ActiveTime.Dawn;
            }

            if (hour < DuskStart)
            {
                return ActiveTime.Day;
            }

            return hour < NightStart ? ActiveTime.Dusk : ActiveTime.Night;
        }

        public static string Describe(ActiveTime mask)
        {
            if ((mask & ActiveTime.Always) == ActiveTime.Always)
            {
                return "в любое время суток";
            }

            var parts = new List<string>();
            if ((mask & ActiveTime.Dawn) != 0)
            {
                parts.Add("на рассвете");
            }

            if ((mask & ActiveTime.Day) != 0)
            {
                parts.Add("днём");
            }

            if ((mask & ActiveTime.Dusk) != 0)
            {
                parts.Add("в сумерки");
            }

            if ((mask & ActiveTime.Night) != 0)
            {
                parts.Add("ночью");
            }
            else if ((mask & ActiveTime.DeepNight) != 0)
            {
                parts.Add("глубокой ночью (00:00–04:00)");
            }

            return parts.Count > 0 ? string.Join(", ", parts) : "неизвестно когда";
        }

        public static string DescribeNow(DateTime local)
        {
            ActiveTime mask = CurrentMask(local);
            if ((mask & ActiveTime.DeepNight) != 0)
            {
                return "глубокая ночь";
            }

            if ((mask & ActiveTime.Night) != 0)
            {
                return "ночь";
            }

            if ((mask & ActiveTime.Dusk) != 0)
            {
                return "сумерки";
            }

            return (mask & ActiveTime.Dawn) != 0 ? "рассвет" : "день";
        }
    }
}

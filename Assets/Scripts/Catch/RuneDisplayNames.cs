using Mothlight.Data;

namespace Mothlight.Catch
{
    public static class RuneDisplayNames
    {
        public static string Get(RuneType rune) => rune switch
        {
            RuneType.Circle => "Круг",
            RuneType.VerticalLine => "Вертикальная черта",
            RuneType.Zigzag => "Зигзаг",
            RuneType.Triangle => "Треугольник",
            _ => rune.ToString()
        };
    }
}

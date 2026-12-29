namespace DontTheyKnowItsTheEndOfTheColor.Core
{
    internal static class Tone
    {
        // 청크별 명암(대비/감마) 계산
        public static float Adjust(float norm, double contrast, double gamma)
        {
            double v = Math.Clamp((norm - 0.5) * contrast + 0.5, 0.0, 1.0);
            return (float)Math.Pow(v, gamma);
        }
    }
}


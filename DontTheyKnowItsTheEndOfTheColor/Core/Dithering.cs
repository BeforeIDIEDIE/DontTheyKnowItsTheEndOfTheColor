namespace DontTheyKnowItsTheEndOfTheColor.Core
{
    internal static class Dithering
    {
        // 최소한의 색이 겹치지 않도록 하기 위한 4x4 베이어 행렬
        private static readonly int[,] Bayer4x4 =
        {
            {  0,  8,  2, 10 },
            { 12,  4, 14,  6 },
            {  3, 11,  1,  9 },
            { 15,  7, 13,  5 }
        };

        // 셀 중앙값 임계치로 순수 흑백 편향 방지
        public static float GetBayerThreshold(int row, int col)
        {
            return (Bayer4x4[row & 3, col & 3] + 0.5f) / 16f;
        }

        // 플로이드-스타인버그 오차 확산: 잔차를 인접 픽셀에 반영
        public static void DiffuseError(float[] buf, int cols, int rows, int r, int c, float err)
        {
            int idx = r * cols + c;
            if (c + 1 < cols)
            {
                buf[idx + 1] += err * (7f / 16f);
            }
            if (r + 1 < rows)
            {
                if (c > 0)
                {
                    buf[idx + cols - 1] += err * (3f / 16f);
                }
                buf[idx + cols] += err * (5f / 16f);
                if (c + 1 < cols)
                {
                    buf[idx + cols + 1] += err * (1f / 16f);
                }
            }
        }
    }
}


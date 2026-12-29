namespace DontTheyKnowItsTheEndOfTheColor.Core
{
    internal static class ImageFilters
    {
        // 3x3 가우시안 블러로 미세 노이즈 억제
        public static float[] ApplyGaussianBlur3x3(float[] src, int w, int h)
        {
            if (w < 3 || h < 3)
            {
                return src;
            }

            float[] smooth = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                int y0 = Math.Max(0, y - 1) * w;
                int y1 = y * w;
                int y2 = Math.Min(h - 1, y + 1) * w;

                for (int x = 0; x < w; x++)
                {
                    int x0 = Math.Max(0, x - 1);
                    int x2 = Math.Min(w - 1, x + 1);

                    float sum = src[y0 + x0] + src[y0 + x] * 2f + src[y0 + x2]
                              + src[y1 + x0] * 2f + src[y1 + x] * 4f + src[y1 + x2] * 2f
                              + src[y2 + x0] + src[y2 + x] * 2f + src[y2 + x2];
                    smooth[y1 + x] = sum / 16f;
                }
            }

            return smooth;
        }

        // 소벨 3x3 그래디언트 크기 계산 (0..1)
        public static float[] ComputeSobelMagnitude(float[] src, int w, int h)
        {
            float[] edges = new float[w * h];
            for (int y = 1; y < h - 1; y++)
            {
                int y0 = (y - 1) * w;
                int y1 = y * w;
                int y2 = (y + 1) * w;

                for (int x = 1; x < w - 1; x++)
                {
                    float tl = src[y0 + x - 1], tc = src[y0 + x], tr = src[y0 + x + 1];
                    float ml = src[y1 + x - 1], mr = src[y1 + x + 1];
                    float bl = src[y2 + x - 1], bc = src[y2 + x], br = src[y2 + x + 1];

                    float gx = -tl + tr - 2f * ml + 2f * mr - bl + br;
                    float gy = -tl - 2f * tc - tr + bl + 2f * bc + br;
                    edges[y1 + x] = Math.Min(1f, MathF.Sqrt(gx * gx + gy * gy) * 0.25f);
                }
            }

            return edges;
        }
    }
}


namespace DontTheyKnowItsTheEndOfTheColor.Core
{
    internal static class GrayImage
    {
        // 처리할 그레이스케일 버퍼의 유효성 검사
        public static void Validate(byte[] gray, int w, int h)
        {
            if (gray is null || w <= 0 || h <= 0 || gray.Length < (long)w * h)
            {
                throw new ArgumentException("유효하지 않은 이미지 데이터입니다.");
            }
        }

        // 임의 좌표 주변 평균 샘플링
        public static float SampleAvg(byte[] gray, int w, int h, double cx, double cy, double halfW, double halfH)
        {
            int x0 = Math.Clamp((int)Math.Floor(cx - halfW), 0, w - 1);
            int x1 = Math.Clamp((int)Math.Ceiling(cx + halfW), x0 + 1, w);
            int y0 = Math.Clamp((int)Math.Floor(cy - halfH), 0, h - 1);
            int y1 = Math.Clamp((int)Math.Ceiling(cy + halfH), y0 + 1, h);

            long sum = 0;
            int cnt = 0;
            for (int y = y0; y < y1; y++)
            {
                int rOff = y * w;
                for (int x = x0; x < x1; x++)
                {
                    sum += gray[rOff + x];
                    cnt++;
                }
            }

            return cnt > 0 ? (float)(sum / (255.0 * cnt)) : 0f;
        }

        // 지정 크기의 0..1 정규화 밝기 버퍼 생성 (원본 크기면 그대로 정규화)
        public static float[] BuildScaledBuffer(byte[] gray, int w, int h, int outW, int outH, float scale)
        {
            float[] buf = new float[outW * outH];
            if (outW == w && outH == h)
            {
                for (int i = 0; i < buf.Length; i++)
                {
                    buf[i] = gray[i] / 255f;
                }
                return buf;
            }

            double half = Math.Max(0.5, 0.5 / scale);
            for (int y = 0; y < outH; y++)
            {
                double sy = (y + 0.5) / scale - 0.5;
                int rOff = y * outW;
                for (int x = 0; x < outW; x++)
                {
                    double sx = (x + 0.5) / scale - 0.5;
                    buf[rOff + x] = SampleAvg(gray, w, h, sx, sy, half, half);
                }
            }

            return buf;
        }

        // 종횡비 1:1 청크별 평균 밝기 격자 생성 + 대비/감마 보정
        public static (float[] Grid, int Cols, int Rows) BuildGrid(byte[] gray, int w, int h, int targetCols, double contrast, double gamma)
        {
            int cols = Math.Max(1, Math.Min(targetCols, w));
            double blockSize = (double)w / cols;
            int rows = Math.Max(1, (int)(h / blockSize));

            float[] grid = new float[rows * cols];
            for (int r = 0; r < rows; r++)
            {
                int y0 = (int)(r * blockSize);
                int y1 = Math.Min(h, Math.Max(y0 + 1, (int)((r + 1) * blockSize)));

                for (int c = 0; c < cols; c++)
                {
                    int x0 = (int)(c * blockSize);
                    int x1 = Math.Min(w, Math.Max(x0 + 1, (int)((c + 1) * blockSize)));

                    long sum = 0;
                    int cnt = 0;
                    for (int y = y0; y < y1; y++)
                    {
                        int rOff = y * w;
                        for (int x = x0; x < x1; x++)
                        {
                            sum += gray[rOff + x];
                            cnt++;
                        }
                    }

                    float norm = cnt > 0 ? (float)(sum / (255.0 * cnt)) : 1f;
                    grid[r * cols + c] = Tone.Adjust(norm, contrast, gamma);
                }
            }

            return (grid, cols, rows);
        }
    }
}


namespace DontTheyKnowItsTheEndOfTheColor.Core
{
    // 영역 평균 및 표준편차를 O(1)에 조회하기 위한 적분 이미지
    internal readonly struct IntegralImage
    {
        private readonly double[] _sum;
        private readonly double[] _sumSq;
        private readonly int _iw;

        private IntegralImage(double[] sum, double[] sumSq, int iw)
        {
            _sum = sum;
            _sumSq = sumSq;
            _iw = iw;
        }

        public static IntegralImage Build(byte[] gray, int w, int h, int outW, int outH, double contrast, double gamma)
        {
            float scale = (float)outW / w;
            float[] buf = GrayImage.BuildScaledBuffer(gray, w, h, outW, outH, scale);

            int iw = outW + 1;
            int ih = outH + 1;
            double[] sum = new double[iw * ih];
            double[] sumSq = new double[iw * ih];

            for (int y = 0; y < outH; y++)
            {
                int srcRow = y * outW;
                int curRow = (y + 1) * iw;
                int prevRow = y * iw;

                for (int x = 0; x < outW; x++)
                {
                    float v = Tone.Adjust(buf[srcRow + x], contrast, gamma);
                    sum[curRow + x + 1] = v + sum[prevRow + x + 1] + sum[curRow + x] - sum[prevRow + x];
                    sumSq[curRow + x + 1] = (double)v * v + sumSq[prevRow + x + 1] + sumSq[curRow + x] - sumSq[prevRow + x];
                }
            }

            return new IntegralImage(sum, sumSq, iw);
        }

        public (float Mean, float Std) QueryMeanStd(int x0, int y0, int x1, int y1)
        {
            int count = (x1 - x0) * (y1 - y0);
            if (count <= 0)
            {
                return (0f, 0f);
            }

            int r0 = y0 * _iw;
            int r1 = y1 * _iw;
            double s = _sum[r1 + x1] - _sum[r0 + x1] - _sum[r1 + x0] + _sum[r0 + x0];
            double sq = _sumSq[r1 + x1] - _sumSq[r0 + x1] - _sumSq[r1 + x0] + _sumSq[r0 + x0];
            double mean = s / count;
            double var = Math.Max(0.0, sq / count - mean * mean);
            return ((float)mean, (float)Math.Sqrt(var));
        }
    }
}


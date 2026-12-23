using System;
using System.Collections.Generic;
using System.Text;

namespace DontTheyKnowItsTheEndOfTheColor
{
    internal class AsciiConverter
    {
        private const string LightRamp = "@%#*+=-:. ";//밝게
        private const string DarkRamp = " .:-=+*#%@";//어둡게
        public static string ToAscii(byte[] gray, int w, int h, int targetCols = 240, bool darkBg = true)
        {
            string chars = darkBg ? DarkRamp : LightRamp;

            //원본 가로가 목표 글자 수보다 작으면 확대하지 않음
            int cols = Math.Min(targetCols, w);
            double blockW = (double)w / cols;
            double blockH = blockW * 2.0;//종횡비 보정
            int rows = Math.Max(1, (int)(h / blockH));

            var sb = new StringBuilder(rows * (cols + Environment.NewLine.Length));

            for (int r = 0; r < rows; r++)
            {
                int y0 = (int)(r * blockH);
                int y1 = Math.Min(h, Math.Max(y0 + 1, (int)((r + 1) * blockH)));

                for (int c = 0; c < cols; c++)
                {
                    int x0 = (int)(c * blockW);
                    int x1 = Math.Min(w, Math.Max(x0 + 1, (int)((c + 1) * blockW)));

                    long sum = 0;
                    int cnt = 0;
                    for (int y = y0; y < y1; y++)
                    {
                        int rOffset = y * w;
                        for (int x = x0; x < x1; x++)
                        {
                            sum += gray[rOffset + x];
                            cnt++;
                        }
                    }

                    int avg = cnt > 0 ? (int)(sum / cnt) : 255;
                    int idx = (int)Math.Round(avg / 255.0 * (chars.Length - 1));
                    sb.Append(chars[idx]);
                }

                sb.AppendLine();
            }

            return sb.ToString();
        }
    }
}

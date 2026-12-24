using System;
using System.Collections.Generic;
using System.Text;

namespace DontTheyKnowItsTheEndOfTheColor
{
    internal class Converter
    {
        private const string aLightRamp = "@&%#o*+=-;:,. ";//밝게
        private const string aDarkRamp = " .,:;-=+*o#%&@";//어둡게

        //종횡비는 1.0으로
        private const string kLightRamp = "뷁흙빽국북ㅁㅂㄷㅇㄱㄴㅡ\u3000";
        private const string kDarkRamp = "\u3000ㅡㄴㄱㅇㄷㅂㅁ북국빽흙뷁";
        //종횡비는 2.0
        private const string eDarkRamp= "MWBmhaonxvtrcli ";
        private const string eLightRamp = " ilcrtvxnoahmBWM";

        //감마 - 양끝을 고정하고 중간톤만 휘기
        //대비 - 중간을 고정하고 양끝으로 벌리기
        public static string ToAscii(byte[] gray, int w, int h, int targetCols = 480, bool darkBg = true, double contrast = 1.3,double gamma = 1.15)
        {
            string chars = darkBg ? aDarkRamp : aLightRamp;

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
                    double norm = avg / 255.0;
                    norm = Math.Clamp((norm - 0.5) * contrast + 0.5, 0.0, 1.0);
                    norm = Math.Pow(norm, gamma);
                    int idx = (int)Math.Round(norm * (chars.Length - 1));
                    sb.Append(chars[idx]);
                }

                sb.AppendLine();
            }

            return sb.ToString();
        }
    }
}

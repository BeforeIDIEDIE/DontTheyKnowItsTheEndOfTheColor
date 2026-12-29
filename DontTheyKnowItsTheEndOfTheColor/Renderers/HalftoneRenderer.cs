using DontTheyKnowItsTheEndOfTheColor.Core;
using SkiaSharp;

namespace DontTheyKnowItsTheEndOfTheColor.Renderers
{
    internal static class HalftoneRenderer
    {
        public static void SaveAsHalftonePng(
            byte[] gray, int w, int h, string outPath,
            int maxSize = 1200, float dotSpacing = 10f, float angleDeg = 45f,
            bool darkBg = false, double contrast = 1.25, double gamma = 1.0)
        {
            GrayImage.Validate(gray, w, h);
            maxSize = Math.Max(128, maxSize);
            dotSpacing = Math.Max(4f, dotSpacing);

            var (outW, outH, scale) = SkiaOutput.ComputeOutputSize(w, h, maxSize, allowUpscale: true);

            float cx = outW * 0.5f;
            float cy = outH * 0.5f;
            float maxR = dotSpacing * 0.7071f; // 대각선 절반까지 커져야 완전 단색 채움
            double rad = angleDeg * Math.PI / 180.0;
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);

            // 회전 격자가 출력 네 모서리를 모두 덮는 범위 계산
            float diag = MathF.Sqrt(cx * cx + cy * cy) + dotSpacing;
            int maxIdx = (int)Math.Ceiling(diag / dotSpacing);
            double sampleHalf = Math.Max(1.0, (dotSpacing * 0.45) / scale);

            SKColor bgColor = darkBg ? new SKColor(15, 15, 15) : SKColors.White;
            SKColor fgColor = darkBg ? new SKColor(242, 242, 242) : new SKColor(18, 18, 18);

            SkiaOutput.RenderAndSavePng(outW, outH, outPath, bgColor, canvas =>
            {
                using var dotPaint = new SKPaint { Color = fgColor, IsAntialias = true, Style = SKPaintStyle.Fill };

                for (int gy = -maxIdx; gy <= maxIdx; gy++)
                {
                    float v = gy * dotSpacing;
                    for (int gx = -maxIdx; gx <= maxIdx; gx++)
                    {
                        float u = gx * dotSpacing;
                        float px = cx + u * cos - v * sin;
                        float py = cy + u * sin + v * cos;

                        if (px < -maxR || px > outW + maxR || py < -maxR || py > outH + maxR)
                        {
                            continue;
                        }

                        double sx = (double)px / outW * (w - 1);
                        double sy = (double)py / outH * (h - 1);
                        float norm = GrayImage.SampleAvg(gray, w, h, sx, sy, sampleHalf, sampleHalf);
                        norm = Tone.Adjust(norm, contrast, gamma);

                        // 흰 배경은 어두운 곳, 검은 배경은 밝은 곳의 점을 크게
                        float intensity = darkBg ? norm : (1f - norm);
                        float r = maxR * MathF.Pow(intensity, 0.8f);

                        if (r > 0.3f)
                        {
                            canvas.DrawCircle(px, py, r, dotPaint);
                        }
                    }
                }
            });
        }
    }
}


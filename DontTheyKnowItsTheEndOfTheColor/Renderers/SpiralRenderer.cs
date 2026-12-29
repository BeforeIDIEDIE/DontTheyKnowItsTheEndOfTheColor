using DontTheyKnowItsTheEndOfTheColor.Core;
using SkiaSharp;

namespace DontTheyKnowItsTheEndOfTheColor.Renderers
{
    internal static class SpiralRenderer
    {
        public static void SaveAsSpiralPng(
            byte[] gray, int w, int h, string outPath,
            int maxSize = 1200, float ringGap = 10f, bool darkBg = true,
            double contrast = 1.3, double gamma = 1.15)
        {
            GrayImage.Validate(gray, w, h);

            maxSize = Math.Max(16, maxSize);
            ringGap = Math.Max(2f, ringGap);
            var (outW, outH, scale) = SkiaOutput.ComputeOutputSize(w, h, maxSize, allowUpscale: true);

            float cx = outW * 0.5f;
            float cy = outH * 0.5f;
            float maxR = MathF.Sqrt(cx * cx + cy * cy); // 중심 ~ 모서리 최대 반지름

            double b = ringGap / (2.0 * Math.PI); // 1바퀴당 반지름 증가량
            double ds = Math.Max(1.5, ringGap * 0.25); // 선분의 일정 호 길이 간격
            double sampleHalf = Math.Max(1.0, (ringGap * 0.4) / scale); // 원본 좌표 기준 샘플 반경

            float minStroke = 0.4f;
            float maxStroke = ringGap * 0.92f; // 인접 바퀴끼리 완전히 붙지 않도록 여유 확보

            SKColor bgColor = darkBg ? new SKColor(15, 15, 15) : SKColors.White;
            SKColor fgColor = darkBg ? new SKColor(242, 242, 242) : new SKColor(18, 18, 18);

            SkiaOutput.RenderAndSavePng(outW, outH, outPath, bgColor, canvas =>
            {
                using var paint = new SKPaint
                {
                    Color = fgColor,
                    IsAntialias = true,
                    Style = SKPaintStyle.Stroke,
                    StrokeCap = SKStrokeCap.Round
                };

                double theta = 0.0;
                bool hasPrev = false;
                bool prevIn = false;
                float prevX = 0f;
                float prevY = 0f;

                while (true)
                {
                    double r = b * theta;
                    if (r > maxR)
                    {
                        break;
                    }

                    float px = cx + (float)(r * Math.Cos(theta));
                    float py = cy + (float)(r * Math.Sin(theta));
                    bool curIn = px >= -ringGap && px <= outW + ringGap && py >= -ringGap && py <= outH + ringGap;

                    if (hasPrev && (prevIn || curIn))
                    {
                        double sx = (double)px / outW * (w - 1);
                        double sy = (double)py / outH * (h - 1);
                        float norm = GrayImage.SampleAvg(gray, w, h, sx, sy, sampleHalf, sampleHalf);
                        norm = Tone.Adjust(norm, contrast, gamma);

                        // 어두운 배경은 밝은 곳을 굵게, 흰 배경은 어두운 곳을 굵게
                        float intensity = darkBg ? norm : (1f - norm);
                        float strokeW = minStroke + intensity * (maxStroke - minStroke);

                        if (strokeW > 0.08f)
                        {
                            paint.StrokeWidth = strokeW;
                            canvas.DrawLine(prevX, prevY, px, py, paint);
                        }
                    }

                    prevX = px;
                    prevY = py;
                    prevIn = curIn;
                    hasPrev = true;

                    // 호 길이 ds를 일정하게 유지
                    double dTheta = ds / Math.Sqrt(r * r + b * b);
                    theta += Math.Min(dTheta, 0.25);
                }
            });
        }
    }
}


using DontTheyKnowItsTheEndOfTheColor.Core;
using SkiaSharp;

namespace DontTheyKnowItsTheEndOfTheColor.Renderers
{
    internal static class CrossHatchRenderer
    {
        private readonly record struct HatchLayer(float Angle, float Threshold, float Offset, float WidthMul);

        // 밝기 단계별로 겹칠 빗금 레이어 (각도, 임계값, 간격 오프셋 비율, 선 굵기 비율)
        private static readonly HatchLayer[] Layers =
        {
            new(45f, 0.18f, 0.0f, 0.16f),
            new(-45f, 0.36f, 0.0f, 0.18f),
            new(0f, 0.54f, 0.0f, 0.20f),
            new(90f, 0.72f, 0.0f, 0.22f),
            new(45f, 0.86f, 0.5f, 0.25f)
        };

        public static void SaveAsCrossHatchPng(
            byte[] gray, int w, int h, string outPath,
            int maxSize = 1200, float lineGap = 8.5f, bool darkBg = true,
            double contrast = 1.1, double gamma = 1.0)
        {
            GrayImage.Validate(gray, w, h);
            maxSize = Math.Max(128, maxSize);
            lineGap = Math.Max(3f, lineGap);

            var (outW, outH, scale) = SkiaOutput.ComputeOutputSize(w, h, maxSize, allowUpscale: true);

            // 종이 스케치 느낌의 배경/잉크 톤
            SKColor bgColor = darkBg ? new SKColor(16, 16, 18) : new SKColor(250, 248, 243);
            SKColor fgColor = darkBg ? new SKColor(235, 235, 235, 190) : new SKColor(28, 28, 30, 185);

            SkiaOutput.RenderAndSavePng(outW, outH, outPath, bgColor, canvas =>
            {
                using var paint = new SKPaint
                {
                    Color = fgColor,
                    IsAntialias = true,
                    Style = SKPaintStyle.Stroke,
                    StrokeCap = SKStrokeCap.Round,
                    StrokeJoin = SKStrokeJoin.Round
                };

                for (int i = 0; i < Layers.Length; i++)
                {
                    HatchLayer layer = Layers[i];
                    paint.StrokeWidth = Math.Max(0.8f, lineGap * layer.WidthMul);
                    DrawHatchLayer(canvas, paint, gray, w, h, outW, outH, scale, lineGap, layer, darkBg, contrast, gamma);
                }
            });
        }

        private static void DrawHatchLayer(
            SKCanvas canvas, SKPaint paint, byte[] gray, int w, int h,
            int outW, int outH, float scale, float lineGap, HatchLayer layer,
            bool darkBg, double contrast, double gamma)
        {
            float cx = outW * 0.5f;
            float cy = outH * 0.5f;
            float diag = MathF.Sqrt(cx * cx + cy * cy) + lineGap;
            int maxIdx = (int)Math.Ceiling(diag / lineGap);

            double rad = layer.Angle * Math.PI / 180.0;
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);

            float step = Math.Max(2f, lineGap * 0.45f);
            double sampleHalf = Math.Max(1.0, (lineGap * 0.4) / scale);

            using var path = new SKPath();

            for (int row = -maxIdx; row <= maxIdx; row++)
            {
                float v = (row + layer.Offset) * lineGap;
                bool inStroke = false;

                for (float u = -diag; u <= diag; u += step)
                {
                    float px = cx + u * cos - v * sin;
                    float py = cy + u * sin + v * cos;

                    if (px < -1f || px > outW + 1f || py < -1f || py > outH + 1f)
                    {
                        inStroke = false;
                        continue;
                    }

                    double sx = Math.Clamp((double)px / outW * (w - 1), 0.0, w - 1);
                    double sy = Math.Clamp((double)py / outH * (h - 1), 0.0, h - 1);
                    float norm = GrayImage.SampleAvg(gray, w, h, sx, sy, sampleHalf, sampleHalf);
                    norm = Tone.Adjust(norm, contrast, gamma);

                    // 흰 배경은 어두울수록, 검은 배경은 밝을수록 빗금 추가
                    float intensity = darkBg ? norm : (1f - norm);

                    if (intensity >= layer.Threshold)
                    {
                        if (!inStroke)
                        {
                            path.MoveTo(px, py);
                            inStroke = true;
                        }
                        else
                        {
                            path.LineTo(px, py);
                        }
                    }
                    else
                    {
                        inStroke = false;
                    }
                }
            }

            canvas.DrawPath(path, paint);
        }
    }
}


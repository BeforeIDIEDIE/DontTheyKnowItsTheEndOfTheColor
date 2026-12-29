using DontTheyKnowItsTheEndOfTheColor.Core;
using SkiaSharp;

namespace DontTheyKnowItsTheEndOfTheColor.Renderers
{
    internal static class HilbertRenderer
    {
        private readonly record struct HilbertContext(
            IntegralImage Stats,
            int OutW,
            int OutH,
            int MinDepth,
            int MaxDepth,
            float StdThreshold,
            bool DarkBg,
            List<(float X, float Y, float Intensity)> Points);

        public static void SaveAsAdaptiveHilbertPng(
            byte[] gray, int w, int h, string outPath,
            int maxSize = 1200, int minDepth = 4, int maxDepth = 7,
            float stdThreshold = 0.075f, float strokeWidth = 1.6f,
            bool darkBg = true, double contrast = 1.15, double gamma = 0.95)
        {
            GrayImage.Validate(gray, w, h);
            maxSize = Math.Max(128, maxSize);
            minDepth = Math.Clamp(minDepth, 2, 8);
            maxDepth = Math.Clamp(maxDepth, minDepth, 9);

            var (outW, outH, _) = SkiaOutput.ComputeOutputSize(w, h, maxSize, allowUpscale: false);
            IntegralImage stats = IntegralImage.Build(gray, w, h, outW, outH, contrast, gamma);

            // 비정방형 이미지도 정사각형 힐베르트 격자 중앙에 배치
            double side = Math.Max(outW, outH);
            double offX = (outW - side) * 0.5;
            double offY = (outH - side) * 0.5;

            var pts = new List<(float X, float Y, float Intensity)>(1 << (minDepth * 2));
            var ctx = new HilbertContext(stats, outW, outH, minDepth, maxDepth, stdThreshold, darkBg, pts);
            DivideHilbert(ctx, offX, offY, side, 0.0, 0.0, side, 0);

            SKColor bgColor = darkBg ? new SKColor(12, 12, 14) : SKColors.White;

            SkiaOutput.RenderAndSavePng(outW, outH, outPath, bgColor, canvas =>
            {
                using var paint = new SKPaint
                {
                    IsAntialias = true,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = Math.Max(0.8f, strokeWidth),
                    StrokeCap = SKStrokeCap.Round,
                    StrokeJoin = SKStrokeJoin.Miter,
                    StrokeMiter = 2f
                };

                for (int i = 1; i < pts.Count; i++)
                {
                    var p0 = pts[i - 1];
                    var p1 = pts[i];
                    bool in0 = p0.X >= 0f && p0.X <= outW && p0.Y >= 0f && p0.Y <= outH;
                    bool in1 = p1.X >= 0f && p1.X <= outW && p1.Y >= 0f && p1.Y <= outH;
                    if (!in0 && !in1)
                    {
                        continue;
                    }

                    float segInt = (p0.Intensity + p1.Intensity) * 0.5f;
                    byte alpha = (byte)Math.Round(70f + segInt * 185f); // 어두운 빈 구간은 눌러 대비 확보
                    paint.Color = darkBg ? new SKColor(238, 242, 245, alpha) : new SKColor(18, 18, 22, alpha);
                    canvas.DrawLine(p0.X, p0.Y, p1.X, p1.Y, paint);
                }
            });
        }

        private static void DivideHilbert(in HilbertContext ctx, double x0, double y0, double xi, double xj, double yi, double yj, int depth)
        {
            double c1x = x0 + xi, c1y = y0 + xj;
            double c2x = x0 + yi, c2y = y0 + yj;
            double c3x = x0 + xi + yi, c3y = y0 + xj + yj;

            double minX = Math.Min(Math.Min(x0, c1x), Math.Min(c2x, c3x));
            double maxX = Math.Max(Math.Max(x0, c1x), Math.Max(c2x, c3x));
            double minY = Math.Min(Math.Min(y0, c1y), Math.Min(c2y, c3y));
            double maxY = Math.Max(Math.Max(y0, c1y), Math.Max(c2y, c3y));

            float cx = (float)(x0 + (xi + yi) * 0.5);
            float cy = (float)(y0 + (xj + yj) * 0.5);

            int rx0 = Math.Clamp((int)Math.Floor(minX), 0, ctx.OutW);
            int ry0 = Math.Clamp((int)Math.Floor(minY), 0, ctx.OutH);
            int rx1 = Math.Clamp((int)Math.Ceiling(maxX), 0, ctx.OutW);
            int ry1 = Math.Clamp((int)Math.Ceiling(maxY), 0, ctx.OutH);
            if (rx1 <= rx0 || ry1 <= ry0)
            {
                ctx.Points.Add((cx, cy, 0f));
                return;
            }

            var (mean, std) = ctx.Stats.QueryMeanStd(rx0, ry0, rx1, ry1);
            float intensity = ctx.DarkBg ? mean : (1f - mean);
            int desiredDepth = ctx.MinDepth + (int)Math.Round(intensity * (ctx.MaxDepth - ctx.MinDepth));

            bool shouldSplit = depth < ctx.MaxDepth && (depth < ctx.MinDepth || depth < desiredDepth || std >= ctx.StdThreshold);
            if (!shouldSplit)
            {
                ctx.Points.Add((cx, cy, intensity));
                return;
            }

            double xi2 = xi * 0.5, xj2 = xj * 0.5;
            double yi2 = yi * 0.5, yj2 = yj * 0.5;
            DivideHilbert(ctx, x0, y0, yi2, yj2, xi2, xj2, depth + 1);
            DivideHilbert(ctx, x0 + xi2, y0 + xj2, xi2, xj2, yi2, yj2, depth + 1);
            DivideHilbert(ctx, x0 + xi2 + yi2, y0 + xj2 + yj2, xi2, xj2, yi2, yj2, depth + 1);
            DivideHilbert(ctx, x0 + xi2 + yi, y0 + xj2 + yj, -yi2, -yj2, -xi2, -xj2, depth + 1);
        }
    }
}


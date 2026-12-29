using DontTheyKnowItsTheEndOfTheColor.Core;
using SkiaSharp;

namespace DontTheyKnowItsTheEndOfTheColor.Renderers
{
    internal static class DelaunayRenderer
    {
        private readonly record struct DPoint(double X, double Y);
        private readonly record struct DTri(int A, int B, int C, double Cx, double Cy, double R2);

        public static void SaveAsDelaunayPng(
            byte[] gray, int w, int h, string outPath,
            int maxSize = 1200, int pointCount = 1800, bool wireframe = false,
            bool drawEdge = true, bool darkBg = true, double contrast = 1.15, double gamma = 1.0)
        {
            GrayImage.Validate(gray, w, h);
            maxSize = Math.Max(128, maxSize);
            pointCount = Math.Clamp(pointCount, 60, 8000);

            var (outW, outH, scale) = SkiaOutput.ComputeOutputSize(w, h, maxSize, allowUpscale: false, minDim: 4);

            float[] buf = GrayImage.BuildScaledBuffer(gray, w, h, outW, outH, scale);
            float[] smooth = ImageFilters.ApplyGaussianBlur3x3(buf, outW, outH);
            float[] edges = ImageFilters.ComputeSobelMagnitude(smooth, outW, outH);

            List<DPoint> pts = SamplePoints(edges, outW, outH, maxSize, pointCount);
            int realPointCount = pts.Count;
            List<DTri> triangles = Triangulate(pts, outW, outH);

            Render(outPath, buf, outW, outH, pts, realPointCount, triangles, wireframe, drawEdge, darkBg, contrast, gamma);
        }

        // 테두리 고정점 + 소벨 에지 가중치 75% + 균일 랜덤 25% 점 샘플링
        private static List<DPoint> SamplePoints(float[] edges, int outW, int outH, int maxSize, int pointCount)
        {
            var pts = new List<DPoint>(pointCount + 3)
            {
                new(0, 0),
                new(outW - 1, 0),
                new(0, outH - 1),
                new(outW - 1, outH - 1)
            };

            int bStep = Math.Max(24, Math.Max(outW, outH) / 14);
            for (int x = bStep; x < outW - bStep / 2; x += bStep)
            {
                pts.Add(new DPoint(x, 0));
                pts.Add(new DPoint(x, outH - 1));
            }
            for (int y = bStep; y < outH - bStep / 2; y += bStep)
            {
                pts.Add(new DPoint(0, y));
                pts.Add(new DPoint(outW - 1, y));
            }

            // 점 과밀 방지용 점유 격자
            int cell = Math.Max(3, maxSize / 260);
            int gW = outW / cell + 1;
            int gH = outH / cell + 1;
            bool[] occ = new bool[gW * gH];
            var rng = new Random(42);

            bool TryAdd(int x, int y)
            {
                int gi = (y / cell) * gW + (x / cell);
                if (occ[gi])
                {
                    return false;
                }
                occ[gi] = true;
                // 완전 공선/공원을 피하는 미세 지터
                double jx = Math.Clamp(x + (rng.NextDouble() - 0.5) * 0.35, 0.5, outW - 1.5);
                double jy = Math.Clamp(y + (rng.NextDouble() - 0.5) * 0.35, 0.5, outH - 1.5);
                pts.Add(new DPoint(jx, jy));
                return true;
            }

            int edgeTarget = (int)(pts.Count + (pointCount - pts.Count) * 0.75);
            int attempts = 0;
            int maxEdgeAttempts = Math.Max(1000, pointCount * 60);
            while (pts.Count < edgeTarget && attempts++ < maxEdgeAttempts)
            {
                int x = rng.Next(1, outW - 1);
                int y = rng.Next(1, outH - 1);
                float prob = Math.Clamp(MathF.Pow(edges[y * outW + x] * 2.2f, 1.4f), 0f, 1f);
                if (rng.NextDouble() < prob)
                {
                    TryAdd(x, y);
                }
            }

            attempts = 0;
            int maxUniAttempts = pointCount * 10;
            while (pts.Count < pointCount && attempts++ < maxUniAttempts)
            {
                TryAdd(rng.Next(1, outW - 1), rng.Next(1, outH - 1));
            }

            return pts;
        }

        // X좌표 정렬 기반 Bowyer-Watson 델로네 삼각분할
        private static List<DTri> Triangulate(List<DPoint> pts, int outW, int outH)
        {
            pts.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
            int n = pts.Count;

            double dMax = Math.Max(outW, outH);
            pts.Add(new DPoint(-3.0 * dMax, -2.0 * dMax));
            pts.Add(new DPoint(4.0 * dMax, -2.0 * dMax));
            pts.Add(new DPoint(0.5 * dMax, 5.0 * dMax));

            var active = new List<DTri>(n * 2);
            var done = new List<DTri>(n * 2);
            if (TryMakeTriangle(pts, n, n + 1, n + 2, out var superTri))
            {
                active.Add(superTri);
            }

            var edgeCounts = new Dictionary<long, int>(64);
            for (int pi = 0; pi < n; pi++)
            {
                double px = pts[pi].X;
                double py = pts[pi].Y;
                edgeCounts.Clear();

                for (int ti = active.Count - 1; ti >= 0; ti--)
                {
                    var t = active[ti];
                    double dx = px - t.Cx;
                    if (dx > 0.0 && dx * dx > t.R2)
                    {
                        done.Add(t);
                        active[ti] = active[^1];
                        active.RemoveAt(active.Count - 1);
                        continue;
                    }

                    double dy = py - t.Cy;
                    if (dx * dx + dy * dy <= t.R2)
                    {
                        AddEdge(edgeCounts, t.A, t.B);
                        AddEdge(edgeCounts, t.B, t.C);
                        AddEdge(edgeCounts, t.C, t.A);
                        active[ti] = active[^1];
                        active.RemoveAt(active.Count - 1);
                    }
                }

                foreach (var kv in edgeCounts)
                {
                    if (kv.Value != 1)
                    {
                        continue;
                    }
                    int a = (int)(kv.Key >> 32);
                    int b = (int)(uint)(kv.Key & 0xFFFFFFFFL);
                    if (TryMakeTriangle(pts, a, b, pi, out var nt))
                    {
                        active.Add(nt);
                    }
                }
            }

            done.AddRange(active);
            return done;
        }

        private static void Render(
            string outPath, float[] buf, int outW, int outH,
            List<DPoint> pts, int realPointCount, List<DTri> triangles,
            bool wireframe, bool drawEdge, bool darkBg, double contrast, double gamma)
        {
            float SampleBuf(double x, double y)
            {
                int ix = Math.Clamp((int)Math.Round(x), 0, outW - 1);
                int iy = Math.Clamp((int)Math.Round(y), 0, outH - 1);
                return buf[iy * outW + ix];
            }

            SKColor bgColor = darkBg ? new SKColor(10, 10, 12) : SKColors.White;
            SKColor meshEdgeColor = darkBg ? new SKColor(230, 238, 250, 32) : new SKColor(15, 15, 20, 28);

            SkiaOutput.RenderAndSavePng(outW, outH, outPath, bgColor, canvas =>
            {
                using var fillPaint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };
                using var edgePaint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = wireframe ? 0.9f : 0.7f };
                using var path = new SKPath();

                for (int i = 0; i < triangles.Count; i++)
                {
                    var t = triangles[i];
                    if (t.A >= realPointCount || t.B >= realPointCount || t.C >= realPointCount)
                    {
                        continue;
                    }

                    var pa = pts[t.A];
                    var pb = pts[t.B];
                    var pc = pts[t.C];

                    // 꼭짓점 3 + 변 중점 3 + 무게중심 7점 평균으로 명암 추출
                    float avg = (SampleBuf(pa.X, pa.Y) + SampleBuf(pb.X, pb.Y) + SampleBuf(pc.X, pc.Y)
                               + SampleBuf((pa.X + pb.X) * 0.5, (pa.Y + pb.Y) * 0.5)
                               + SampleBuf((pb.X + pc.X) * 0.5, (pb.Y + pc.Y) * 0.5)
                               + SampleBuf((pc.X + pa.X) * 0.5, (pc.Y + pa.Y) * 0.5)
                               + SampleBuf((pa.X + pb.X + pc.X) / 3.0, (pa.Y + pb.Y + pc.Y) / 3.0)) / 7f;
                    avg = Tone.Adjust(avg, contrast, gamma);

                    path.Reset();
                    path.MoveTo((float)pa.X, (float)pa.Y);
                    path.LineTo((float)pb.X, (float)pb.Y);
                    path.LineTo((float)pc.X, (float)pc.Y);
                    path.Close();

                    if (wireframe)
                    {
                        float intensity = darkBg ? avg : (1f - avg);
                        if (intensity < 0.04f)
                        {
                            continue;
                        }
                        byte v = darkBg ? (byte)Math.Round(intensity * 255f) : (byte)Math.Round((1f - intensity) * 255f);
                        byte alpha = (byte)Math.Round(70f + intensity * 185f);
                        edgePaint.Color = new SKColor(v, v, v, alpha);
                        canvas.DrawPath(path, edgePaint);
                    }
                    else
                    {
                        byte v = (byte)Math.Round(avg * 255f);
                        var fillCol = new SKColor(v, v, v);
                        fillPaint.Color = fillCol;
                        canvas.DrawPath(path, fillPaint);

                        edgePaint.Color = drawEdge ? meshEdgeColor : fillCol;
                        canvas.DrawPath(path, edgePaint);
                    }
                }
            });
        }

        private static void AddEdge(Dictionary<long, int> counts, int a, int b)
        {
            int min = Math.Min(a, b);
            int max = Math.Max(a, b);
            long key = ((long)min << 32) | (uint)max;
            counts[key] = counts.TryGetValue(key, out int c) ? c + 1 : 1;
        }

        private static bool TryMakeTriangle(List<DPoint> pts, int a, int b, int c, out DTri tri)
        {
            var pa = pts[a];
            var pb = pts[b];
            var pc = pts[c];
            double bx = pb.X - pa.X, by = pb.Y - pa.Y;
            double cx = pc.X - pa.X, cy = pc.Y - pa.Y;
            double d = 2.0 * (bx * cy - by * cx);
            if (Math.Abs(d) < 1e-12)
            {
                tri = default;
                return false;
            }

            double bLen = bx * bx + by * by;
            double cLen = cx * cx + cy * cy;
            double ux = (cy * bLen - by * cLen) / d;
            double uy = (bx * cLen - cx * bLen) / d;
            tri = new DTri(a, b, c, pa.X + ux, pa.Y + uy, ux * ux + uy * uy);
            return true;
        }
    }
}


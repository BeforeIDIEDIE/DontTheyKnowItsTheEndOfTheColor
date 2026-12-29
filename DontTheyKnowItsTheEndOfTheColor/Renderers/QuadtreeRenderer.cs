using DontTheyKnowItsTheEndOfTheColor.Core;
using SkiaSharp;

namespace DontTheyKnowItsTheEndOfTheColor.Renderers
{
    internal static class QuadtreeRenderer
    {
        private readonly record struct QuadNode(int X, int Y, int W, int H, float Mean, float Std);

        public static void SaveAsQuadtreePng(
            byte[] gray, int w, int h, string outPath,
            int maxSize = 1200, int maxCells = 4000, int minCellSize = 6,
            float minStd = 0.025f, bool asCircle = false, bool drawBorder = true,
            bool darkBg = true, double contrast = 1.15, double gamma = 1.0)
        {
            GrayImage.Validate(gray, w, h);
            maxSize = Math.Max(128, maxSize);
            maxCells = Math.Max(4, maxCells);
            minCellSize = Math.Max(2, minCellSize);

            var (outW, outH, _) = SkiaOutput.ComputeOutputSize(w, h, maxSize, allowUpscale: false);
            IntegralImage stats = IntegralImage.Build(gray, w, h, outW, outH, contrast, gamma);

            List<QuadNode> leaves = BuildLeaves(stats, outW, outH, maxCells, minCellSize, minStd);
            Render(outPath, outW, outH, leaves, asCircle, drawBorder, darkBg);
        }

        private static List<QuadNode> BuildLeaves(IntegralImage stats, int outW, int outH, int maxCells, int minCellSize, float minStd)
        {
            var leaves = new List<QuadNode>(maxCells);
            var pq = new PriorityQueue<QuadNode, float>();

            void EnqueueOrLeaf(int x, int y, int nw, int nh)
            {
                var (mean, std) = stats.QueryMeanStd(x, y, x + nw, y + nh);
                var node = new QuadNode(x, y, nw, nh, mean, std);
                if (nw >= minCellSize * 2 && nh >= minCellSize * 2 && std >= minStd)
                {
                    float score = std * MathF.Pow((float)nw * nh, 0.25f);
                    pq.Enqueue(node, -score); // 최대 힙처럼 사용
                }
                else
                {
                    leaves.Add(node);
                }
            }

            EnqueueOrLeaf(0, 0, outW, outH);

            while (pq.Count > 0 && leaves.Count + pq.Count < maxCells)
            {
                var n = pq.Dequeue();
                int w1 = n.W / 2;
                int w2 = n.W - w1;
                int h1 = n.H / 2;
                int h2 = n.H - h1;

                EnqueueOrLeaf(n.X, n.Y, w1, h1);
                EnqueueOrLeaf(n.X + w1, n.Y, w2, h1);
                EnqueueOrLeaf(n.X, n.Y + h1, w1, h2);
                EnqueueOrLeaf(n.X + w1, n.Y + h1, w2, h2);
            }

            while (pq.Count > 0)
            {
                leaves.Add(pq.Dequeue());
            }

            return leaves;
        }

        private static void Render(string outPath, int outW, int outH, List<QuadNode> leaves, bool asCircle, bool drawBorder, bool darkBg)
        {
            SKColor bgColor = darkBg ? new SKColor(10, 10, 12) : SKColors.White;
            SKColor borderColor = darkBg ? new SKColor(220, 232, 245, 38) : new SKColor(20, 20, 24, 45);
            float pad = drawBorder ? 0.5f : 0f;

            SkiaOutput.RenderAndSavePng(outW, outH, outPath, bgColor, canvas =>
            {
                using var fillPaint = new SKPaint { IsAntialias = asCircle, Style = SKPaintStyle.Fill };
                using var borderPaint = new SKPaint { Color = borderColor, IsAntialias = asCircle, Style = SKPaintStyle.Stroke, StrokeWidth = 0.8f };

                for (int i = 0; i < leaves.Count; i++)
                {
                    var node = leaves[i];
                    byte v = (byte)Math.Round(Math.Clamp(node.Mean, 0f, 1f) * 255f);
                    fillPaint.Color = new SKColor(v, v, v);

                    if (asCircle)
                    {
                        float r = Math.Max(0.5f, Math.Min(node.W, node.H) * 0.5f - pad);
                        float cx = node.X + node.W * 0.5f;
                        float cy = node.Y + node.H * 0.5f;
                        canvas.DrawCircle(cx, cy, r, fillPaint);
                        if (drawBorder && r >= 2.5f)
                        {
                            canvas.DrawCircle(cx, cy, r, borderPaint);
                        }
                    }
                    else
                    {
                        var rect = new SKRect(node.X + pad, node.Y + pad, node.X + node.W - pad, node.Y + node.H - pad);
                        if (rect.Width > 0f && rect.Height > 0f)
                        {
                            canvas.DrawRect(rect, fillPaint);
                            if (drawBorder && rect.Width >= 4f && rect.Height >= 4f)
                            {
                                canvas.DrawRect(rect, borderPaint);
                            }
                        }
                    }
                }
            });
        }
    }
}


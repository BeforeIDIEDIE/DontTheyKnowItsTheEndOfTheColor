using DontTheyKnowItsTheEndOfTheColor.Core;
using SkiaSharp;

namespace DontTheyKnowItsTheEndOfTheColor.Renderers
{
    internal static class StringArtRenderer
    {
        public static void SaveAsStringArtPng(
            byte[] gray, int w, int h, string outPath,
            int outSize = 1200, int workSize = 250, int pinCount = 320,
            int maxLines = 3000, int minDist = 20, float lineWeight = 0.06f,
            bool darkBg = false, double contrast = 1.3, double gamma = 1.0)
        {
            GrayImage.Validate(gray, w, h);
            outSize = Math.Max(256, outSize);
            workSize = Math.Clamp(workSize, 64, 512);
            pinCount = Math.Max(16, pinCount);
            maxLines = Math.Max(1, maxLines);
            minDist = Math.Clamp(minDist, 1, pinCount / 2);
            lineWeight = Math.Max(0.005f, lineWeight);

            float[] err = BuildErrorMap(gray, w, h, workSize, darkBg, contrast, gamma);
            int[]?[] lineCache = BuildLineCache(workSize, pinCount, minDist);
            (int[] seq, int drawn) = SolveGreedyPath(err, lineCache, pinCount, maxLines, lineWeight);

            Render(outPath, outSize, pinCount, seq, drawn, darkBg);
        }

        // 중앙 정사각형 크롭 후 계산용 잔여 오차 배열 생성
        private static float[] BuildErrorMap(byte[] gray, int w, int h, int workSize, bool darkBg, double contrast, double gamma)
        {
            int crop = Math.Min(w, h);
            int offX = (w - crop) / 2;
            int offY = (h - crop) / 2;
            double cell = (double)crop / workSize;
            double half = Math.Max(0.5, cell * 0.5);

            float[] err = new float[workSize * workSize];
            for (int y = 0; y < workSize; y++)
            {
                double sy = offY + (y + 0.5) * cell;
                int rOff = y * workSize;
                for (int x = 0; x < workSize; x++)
                {
                    double sx = offX + (x + 0.5) * cell;
                    float norm = GrayImage.SampleAvg(gray, w, h, sx, sy, half, half);
                    norm = Tone.Adjust(norm, contrast, gamma);
                    // 흰 배경은 어두울수록, 검은 배경은 밝을수록 높은 목표값
                    err[rOff + x] = darkBg ? norm : (1f - norm);
                }
            }

            return err;
        }

        // 계산 버퍼 기준 못 쌍별 직선 픽셀 인덱스 사전 캐싱
        private static int[]?[] BuildLineCache(int workSize, int pinCount, int minDist)
        {
            int[] wpx = new int[pinCount];
            int[] wpy = new int[pinCount];
            float wc = (workSize - 1) * 0.5f;
            float wr = wc - 0.5f;
            double angStep = 2.0 * Math.PI / pinCount;

            for (int i = 0; i < pinCount; i++)
            {
                double ang = angStep * i;
                wpx[i] = Math.Clamp((int)Math.Round(wc + wr * Math.Cos(ang)), 0, workSize - 1);
                wpy[i] = Math.Clamp((int)Math.Round(wc + wr * Math.Sin(ang)), 0, workSize - 1);
            }

            int[]?[] lineCache = new int[pinCount * pinCount][];
            for (int a = 0; a < pinCount; a++)
            {
                for (int b = a + 1; b < pinCount; b++)
                {
                    int diff = b - a;
                    if (Math.Min(diff, pinCount - diff) < minDist)
                    {
                        continue;
                    }
                    lineCache[a * pinCount + b] = BuildLinePts(wpx[a], wpy[a], wpx[b], wpy[b], workSize);
                }
            }

            return lineCache;
        }

        // 그리디 최적 실 경로 탐색: 매 스텝마다 가장 오차를 많이 줄이는 구간 선택(중복 금지)
        private static (int[] Seq, int Drawn) SolveGreedyPath(float[] err, int[]?[] lineCache, int pinCount, int maxLines, float lineWeight)
        {
            bool[] used = new bool[pinCount * pinCount];
            int[] seq = new int[maxLines + 1];
            int cur = 0;
            seq[0] = cur;
            int drawn = 0;

            for (int step = 0; step < maxLines; step++)
            {
                int bestPin = -1;
                float bestScore = lineWeight * 0.5f; // L2 오차가 실제로 줄어드는 최소 임계값

                for (int next = 0; next < pinCount; next++)
                {
                    if (next == cur)
                    {
                        continue;
                    }

                    int lo = cur < next ? cur : next;
                    int hi = cur < next ? next : cur;
                    int key = lo * pinCount + hi;
                    if (used[key])
                    {
                        continue;
                    }

                    int[]? pts = lineCache[key];
                    if (pts == null)
                    {
                        continue;
                    }

                    float sum = 0f;
                    for (int k = 0; k < pts.Length; k++)
                    {
                        sum += err[pts[k]];
                    }

                    float avg = sum / pts.Length;
                    if (avg > bestScore)
                    {
                        bestScore = avg;
                        bestPin = next;
                    }
                }

                if (bestPin < 0)
                {
                    break;
                }

                int uLo = cur < bestPin ? cur : bestPin;
                int uHi = cur < bestPin ? bestPin : cur;
                int uKey = uLo * pinCount + uHi;
                used[uKey] = true;

                int[] bestPts = lineCache[uKey]!;
                for (int k = 0; k < bestPts.Length; k++)
                {
                    err[bestPts[k]] -= lineWeight; // 음수 허용으로 밝은 영역 과다 침범 억제
                }

                cur = bestPin;
                seq[++drawn] = cur;
            }

            return (seq, drawn);
        }

        // 고해상도 출력 캔버스 렌더링
        private static void Render(string outPath, int outSize, int pinCount, int[] seq, int drawn, bool darkBg)
        {
            float pad = outSize * 0.04f;
            float drawC = outSize * 0.5f;
            float drawR = drawC - pad;
            double angStep = 2.0 * Math.PI / pinCount;

            float[] opx = new float[pinCount];
            float[] opy = new float[pinCount];
            for (int i = 0; i < pinCount; i++)
            {
                double ang = angStep * i;
                opx[i] = drawC + drawR * (float)Math.Cos(ang);
                opy[i] = drawC + drawR * (float)Math.Sin(ang);
            }

            SKColor bgColor = darkBg ? new SKColor(14, 14, 14) : SKColors.White;
            SKColor threadColor = darkBg ? new SKColor(245, 245, 245, 50) : new SKColor(15, 15, 15, 50);
            SKColor ringColor = darkBg ? new SKColor(55, 55, 55) : new SKColor(215, 215, 215);
            SKColor pinColor = darkBg ? new SKColor(180, 180, 180) : new SKColor(70, 70, 70);

            SkiaOutput.RenderAndSavePng(outSize, outSize, outPath, bgColor, canvas =>
            {
                using var ringPaint = new SKPaint { Color = ringColor, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f };
                using var linePaint = new SKPaint { Color = threadColor, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 0.9f };
                using var pinPaint = new SKPaint { Color = pinColor, IsAntialias = true, Style = SKPaintStyle.Fill };

                canvas.DrawCircle(drawC, drawC, drawR, ringPaint);

                for (int i = 0; i < drawn; i++)
                {
                    int a = seq[i];
                    int b = seq[i + 1];
                    canvas.DrawLine(opx[a], opy[a], opx[b], opy[b], linePaint);
                }

                float pinR = Math.Max(1.2f, outSize * 0.0014f);
                for (int i = 0; i < pinCount; i++)
                {
                    canvas.DrawCircle(opx[i], opy[i], pinR, pinPaint);
                }
            });
        }

        // 두 좌표 사이 직선 위의 1차원 픽셀 인덱스 목록 생성
        private static int[] BuildLinePts(int x0, int y0, int x1, int y1, int stride)
        {
            int dx = x1 - x0;
            int dy = y1 - y0;
            int steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
            if (steps == 0)
            {
                return [y0 * stride + x0];
            }

            int[] pts = new int[steps + 1];
            float sx = (float)dx / steps;
            float sy = (float)dy / steps;
            for (int s = 0; s <= steps; s++)
            {
                int x = Math.Clamp((int)Math.Round(x0 + sx * s), 0, stride - 1);
                int y = Math.Clamp((int)Math.Round(y0 + sy * s), 0, stride - 1);
                pts[s] = y * stride + x;
            }

            return pts;
        }
    }
}


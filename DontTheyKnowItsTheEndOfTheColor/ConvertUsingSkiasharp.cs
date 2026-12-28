using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Text;

namespace DontTheyKnowItsTheEndOfTheColor
{
    internal class ConvertUsingSkiasharp
    {
        private static readonly int[,] Bayer4x4 =
        {//최소한의 색을 겹치지 않도록 하기위한 재귀적 처리 행렬
            {  0,  8,  2, 10 },
            { 12,  4, 14,  6 },
            {  3, 11,  1,  9 },
            { 15,  7, 13,  5 }
        };
        public static void SaveAsDitherPng(byte[] gray,int w,int h, string outPath, int targetCols = 320,int pixelScale = 2,bool useBayer = false,double contrast = 1.15, double gamma = 1.0)
        {
            Validate(gray, w, h);
            pixelScale = Math.Max(1, pixelScale);

            (float[] buf, int cols, int rows) = BuildGrid(gray, w, h, targetCols, contrast, gamma);

            int outW = cols * pixelScale;
            int outH = rows * pixelScale;
            SKColor[] px = new SKColor[outW * outH];

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    float oldVal = Math.Clamp(buf[r * cols + c], 0f, 1f);
                    float newVal;

                    if (useBayer)
                    {
                        //셀중앙값 임계치로 순수흑백편향방지
                        float thr = (Bayer4x4[r & 3, c & 3] + 0.5f) / 16f;
                        newVal = oldVal >= thr ? 1f : 0f;
                    }
                    else
                    {
                        //플로이드-스타인버그 오차확산 -> 잔차를 다음 계산에 넘겨버리면서 다음계산에 이를 반영
                        newVal = oldVal >= 0.5f ? 1f : 0f;
                        DiffuseError(buf, cols, rows, r, c, oldVal - newVal);
                    }

                    byte v = newVal >= 0.5f ? (byte)255 : (byte)0;
                    SKColor col = new SKColor(v, v, v);

                    int baseY = r * pixelScale;
                    int baseX = c * pixelScale;
                    for (int dy = 0; dy < pixelScale; dy++)
                    {
                        int rOff = (baseY + dy) * outW + baseX;
                        for (int dx = 0; dx < pixelScale; dx++)
                        {
                            px[rOff + dx] = col;
                        }
                    }
                }
            }

            using var bmp = new SKBitmap(outW, outH, SKColorType.Rgba8888, SKAlphaType.Opaque);
            bmp.Pixels = px;
            SavePng(bmp, outPath);
        }
        //청크별 평균 밝기 격자 생성
        private static (float[] Grid, int Cols, int Rows) BuildGrid(byte[] gray,int w, int h,int targetCols,double contrast,double gamma)
        {
            int cols = Math.Max(1, Math.Min(targetCols, w));
            double blockSize = (double)w / cols;
            int rows = Math.Max(1, (int)(h / blockSize));

            float[] grid = new float[rows * cols];
            for (int r = 0; r < rows; r++)
            {
                int y0 = (int)(r * blockSize);
                int y1 = Math.Min(h, Math.Max(y0 + 1, (int)((r + 1) * blockSize)));

                for (int c = 0; c < cols; c++)
                {
                    int x0 = (int)(c * blockSize);
                    int x1 = Math.Min(w, Math.Max(x0 + 1, (int)((c + 1) * blockSize)));

                    long sum = 0;
                    int cnt = 0;
                    for (int y = y0; y < y1; y++)
                    {
                        int rOff = y * w;
                        for (int x = x0; x < x1; x++)
                        {
                            sum += gray[rOff + x];
                            cnt++;
                        }
                    }

                    float norm = cnt > 0 ? (float)(sum / (255.0 * cnt)) : 1f;
                    grid[r * cols + c] = AdjustTone(norm, contrast, gamma);
                }
            }

            return (grid, cols, rows);
        }


        //플로이드-스타인버그 오차확산이용
        private static void DiffuseError(float[] buf, int cols, int rows, int r, int c, float err)
        {
            int idx = r * cols + c;
            if (c + 1 < cols)
            {
                buf[idx + 1] += err * (7f / 16f);
            }
            if (r + 1 < rows)
            {
                if (c > 0)
                {
                    buf[idx + cols - 1] += err * (3f / 16f);
                }
                buf[idx + cols] += err * (5f / 16f);
                if (c + 1 < cols)
                {
                    buf[idx + cols + 1] += err * (1f / 16f);
                }
            }
        }

        public static void SaveAsSpiralPng(byte[] gray, int w, int h, string outPath, int maxSize = 1200, float ringGap = 10f, bool darkBg = true, double contrast = 1.3, double gamma = 1.15)
        {
            Validate(gray, w, h);

            maxSize = Math.Max(16, maxSize);
            ringGap = Math.Max(2f, ringGap);
            float scale = (float)maxSize / Math.Max(w, h);
            int outW = Math.Max(1, (int)Math.Round(w * scale));
            int outH = Math.Max(1, (int)Math.Round(h * scale));

            float cx = outW * 0.5f;//캔버스내 x
            float cy = outH * 0.5f;// //y
            float maxR = MathF.Sqrt(cx * cx + cy * cy);//중심 ~ 모서리최대반지름

            double b = ringGap / (2.0 * Math.PI);//1바퀴당 반지름 증가량
            double ds = Math.Max(1.5, ringGap * 0.25);//선분의 일정호 길이 간격
            double sampleHalf = Math.Max(1.0, (ringGap * 0.4) / scale);//원본 좌표기준 샘플반경

            float minStroke = 0.4f;
            float maxStroke = ringGap * 0.92f;//인접 바퀴끼리 완전히 붙지 않도록 여유 확보

            SKColor bgColor = darkBg ? new SKColor(15, 15, 15) : SKColors.White;
            SKColor fgColor = darkBg ? new SKColor(242, 242, 242) : new SKColor(18, 18, 18);//그려지는 나선의 색

            using var bmp = new SKBitmap(outW, outH, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using (var canvas = new SKCanvas(bmp))
            using (var paint = new SKPaint 
            { 
                Color = fgColor, 
                IsAntialias = true, 
                Style = SKPaintStyle.Stroke, 
                StrokeCap = SKStrokeCap.Round 
            })
            {
                canvas.Clear(bgColor);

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

                    float px = cx + (float)(r * Math.Cos(theta));//나선내 x좌표
                    float py = cy + (float)(r * Math.Sin(theta));//나선내 y좌표ㅌ
                    bool curIn = px >= -ringGap && px <= outW + ringGap && py >= -ringGap && py <= outH + ringGap;

                    if (hasPrev && (prevIn || curIn))
                    {
                        double sx = (double)px / outW * (w - 1);//원본의 x
                        double sy = (double)py / outH * (h - 1);// //y
                        float norm = SampleAvg(gray, w, h, sx, sy, sampleHalf, sampleHalf);
                        norm = AdjustTone(norm, contrast, gamma);

                        //어두운 배경은 밝은곳을 굵게,흰배경은 어두운 곳을 굵게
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

                    //호길이ds 를 일정하게 유지
                    double dTheta = ds / Math.Sqrt(r * r + b * b);
                    theta += Math.Min(dTheta, 0.25);
                }
            }

            SavePng(bmp, outPath);
        }

        //임의좌표 주변 평균 샘플링
        private static float SampleAvg(byte[] gray, int w, int h, double cx, double cy, double halfW, double halfH)
        {
            int x0 = Math.Clamp((int)Math.Floor(cx - halfW), 0, w - 1);
            int x1 = Math.Clamp((int)Math.Ceiling(cx + halfW), x0 + 1, w);
            int y0 = Math.Clamp((int)Math.Floor(cy - halfH), 0, h - 1);
            int y1 = Math.Clamp((int)Math.Ceiling(cy + halfH), y0 + 1, h);

            long sum = 0;
            int cnt = 0;
            for (int y = y0; y < y1; y++)
            {
                int rOff = y * w;
                for (int x = x0; x < x1; x++)
                {
                    sum += gray[rOff + x];
                    cnt++;
                }
            }

            return cnt > 0 ? (float)(sum / (255.0 * cnt)) : 0f;
        }

        private static float AdjustTone(float norm, double contrast, double gamma)//청크별 명암 계산
        {
            double v = Math.Clamp((norm - 0.5) * contrast + 0.5, 0.0, 1.0);
            return (float)Math.Pow(v, gamma);
        }

        private static void Validate(byte[] gray, int w, int h)//해당 스크립트에서 처리될 파일이 유효한지 확인
        {
            if (w <= 0 || h <= 0 || gray.Length < w * h)
            {
                throw new ArgumentException("유효하지 않은 이미지 데이터입니다.");
            }
        }

        private static void SavePng(SKBitmap bmp, string outPath)//인코딩하는 함수
        {
            using SKImage img = SKImage.FromBitmap(bmp);
            using SKData data = img.Encode(SKEncodedImageFormat.Png, 100)
                ?? throw new InvalidOperationException("이미지 인코딩에 실패했습니다.");
            using FileStream fs = File.Create(outPath);
            data.SaveTo(fs);
        }

        public static void SaveAsDicePng(byte[] gray, int w, int h, string outputPath, int targetCols = 80, int dieSize = 24, bool darkDie = true, bool useDither = true, double contrast = 1.25, double gamma = 1.0)
        {
            Validate(gray, w, h);
            dieSize = Math.Max(4, dieSize);//너무 작은타일 크기방지

            //종횡비1:1격자평균+대비 /감마보정
            (float[] grid, int cols, int rows) = BuildGrid(gray, w, h, targetCols, contrast, gamma);

            int gap = Math.Max(1, dieSize / 20);
            int padding = dieSize / 2;
            float cornerRadius = dieSize * 0.16f;

            int imgW = cols * dieSize + (cols - 1) * gap + padding * 2;
            int imgH = rows * dieSize + (rows - 1) * gap + padding * 2;

            //배경왜곡방지를 위해 주사위톤과 맞춤
            SKColor bgColor = darkDie ? new SKColor(8, 8, 8) : new SKColor(210, 210, 210);
            SKColor dieColor = darkDie ? new SKColor(28, 28, 28) : new SKColor(248, 248, 248);
            SKColor pipColor = darkDie ? new SKColor(242, 242, 242) : new SKColor(20, 20, 20);

            using var bitmap = new SKBitmap(imgW, imgH, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using (var canvas = new SKCanvas(bitmap))
            using (var diePaint = new SKPaint { Color = dieColor, IsAntialias = true })
            using (var pipPaint = new SKPaint { Color = pipColor, IsAntialias = true })
            {
                canvas.Clear(bgColor);

                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        float val = Math.Clamp(grid[r * cols + c], 0f, 1f);
                        int level = (int)Math.Round(val * 5f);//0(어두움)-5(밝음)

                        if (useDither)
                        {
                            DiffuseError(grid, cols, rows, r, c, val - (level / 5f));
                        }

                        //검정주사위는 6이가장밝고, 흰주사위는 6이가장어두움
                        int pips = darkDie ? (level + 1) : (6 - level);
                        float x = padding + c * (dieSize + gap);
                        float y = padding + r * (dieSize + gap);
                        DrawDie(canvas, x, y, dieSize, pips, cornerRadius, diePaint, pipPaint);
                    }
                }
            }

            SavePng(bitmap, outputPath);
        }

        private static void DrawDie(SKCanvas canvas,float x, float y,float size,int pips, float cornerRadius, SKPaint diePaint,SKPaint pipPaint)
        {
            canvas.DrawRoundRect(x, y, size, size, cornerRadius, cornerRadius, diePaint);

            float left = x + size * 0.24f;
            float midX = x + size * 0.50f;
            float right = x + size * 0.76f;
            float top = y + size * 0.24f;
            float midY = y + size * 0.50f;
            float bottom = y + size * 0.76f;

            float pipR = size * 0.095f;

            switch (pips)
            {
                case 1:
                    canvas.DrawCircle(midX, midY, pipR, pipPaint);
                    break;
                case 2:
                    canvas.DrawCircle(left, top, pipR, pipPaint);
                    canvas.DrawCircle(right, bottom, pipR, pipPaint);
                    break;
                case 3:
                    canvas.DrawCircle(left, top, pipR, pipPaint);
                    canvas.DrawCircle(midX, midY, pipR, pipPaint);
                    canvas.DrawCircle(right, bottom, pipR, pipPaint);
                    break;
                case 4:
                    canvas.DrawCircle(left, top, pipR, pipPaint);
                    canvas.DrawCircle(right, top, pipR, pipPaint);
                    canvas.DrawCircle(left, bottom, pipR, pipPaint);
                    canvas.DrawCircle(right, bottom, pipR, pipPaint);
                    break;
                case 5:
                    canvas.DrawCircle(left, top, pipR, pipPaint);
                    canvas.DrawCircle(right, top, pipR, pipPaint);
                    canvas.DrawCircle(midX, midY, pipR, pipPaint);
                    canvas.DrawCircle(left, bottom, pipR, pipPaint);
                    canvas.DrawCircle(right, bottom, pipR, pipPaint);
                    break;
                case 6:
                    canvas.DrawCircle(left, top, pipR, pipPaint);
                    canvas.DrawCircle(right, top, pipR, pipPaint);
                    canvas.DrawCircle(left, midY, pipR, pipPaint);
                    canvas.DrawCircle(right, midY, pipR, pipPaint);
                    canvas.DrawCircle(left, bottom, pipR, pipPaint);
                    canvas.DrawCircle(right, bottom, pipR, pipPaint);
                    break;
            }
        }
        public static void SaveAsStringArtPng(byte[] gray, int w, int h, string outPath, int outSize = 1200, int workSize = 250, int pinCount = 320, int maxLines = 3000, int minDist = 20, float lineWeight = 0.06f, bool darkBg = false, double contrast = 1.3, double gamma = 1.0)
        {
            Validate(gray, w, h);
            outSize = Math.Max(256, outSize);
            workSize = Math.Clamp(workSize, 64, 512);
            pinCount = Math.Max(16, pinCount);
            maxLines = Math.Max(1, maxLines);
            minDist = Math.Clamp(minDist, 1, pinCount / 2);
            lineWeight = Math.Max(0.005f, lineWeight);



            //중앙 정사각형 크롭 후 계산용 잔여오차배열생성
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
                    float norm = SampleAvg(gray, w, h, sx, sy, half, half);
                    norm = AdjustTone(norm, contrast, gamma);
                    //흰배경은 어두울수록,검은배경은 밝을수록 높은 목표값
                    err[rOff + x] = darkBg ? norm : (1f - norm);
                }
            }

            //계산 버퍼 기준 원둘레 못 좌표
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

            //못쌍 별 직선 픽셀 인덱스 사전 캐싱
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

            //그리디 최적 실경로 탐색 - > 매스텝마다 가장 좋은 구간 선택 및 번복 x
            bool[] used = new bool[pinCount * pinCount];
            int[] seq = new int[maxLines + 1];
            int cur = 0;
            seq[0] = cur;
            int drawn = 0;

            for (int step = 0; step < maxLines; step++)
            {
                int bestPin = -1;
                float bestScore = lineWeight * 0.5f;//L2오차가 실제로 줄어드 최소임계값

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
                    err[bestPts[k]] -= lineWeight;//음수 허용으로 밝은영역과 다침범 억제
                }

                cur = bestPin;
                seq[++drawn] = cur;
            }

            //고 해상도 출력 캔버스 렌더링
            float pad = outSize * 0.04f;
            float drawC = outSize * 0.5f;
            float drawR = drawC - pad;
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

            using var bmp = new SKBitmap(outSize, outSize, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using (var canvas = new SKCanvas(bmp))
            using (var ringPaint = new SKPaint { Color = ringColor, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f })
            using (var linePaint = new SKPaint { Color = threadColor, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 0.9f })
            using (var pinPaint = new SKPaint { Color = pinColor, IsAntialias = true, Style = SKPaintStyle.Fill })
            {
                canvas.Clear(bgColor);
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
            }

            SavePng(bmp, outPath);
        }

        //두 좌표 사이 직선 위의 1차원픽셀 인덱스 목록 생성
        private static int[] BuildLinePts(int x0, int y0, int x1, int y1, int stride)
        {
            int dx = x1 - x0;
            int dy = y1 - y0;
            int steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
            if (steps == 0)
            {
                return new[] { y0 * stride + x0 };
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
        public static void SaveAsHalftonePng(byte[] gray, int w, int h, string outPath, int maxSize = 1200, float dotSpacing = 10f, float angleDeg = 45f, bool darkBg = false, double contrast = 1.25, double gamma = 1.0)
        {
            Validate(gray, w, h);
            maxSize = Math.Max(128, maxSize);
            dotSpacing = Math.Max(4f, dotSpacing);

            float scale = (float)maxSize / Math.Max(w, h);
            int outW = Math.Max(1, (int)Math.Round(w * scale));
            int outH = Math.Max(1, (int)Math.Round(h * scale));

            float cx = outW * 0.5f;
            float cy = outH * 0.5f;
            float maxR = dotSpacing * 0.7071f;//대각선절반까지 커져야 완전 단색채움
            double rad = angleDeg * Math.PI / 180.0;
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);

            //회전격자가 출력 네모서리를 모두 덮는 범위 계산
            float diag = MathF.Sqrt(cx * cx + cy * cy) + dotSpacing;
            int maxIdx = (int)Math.Ceiling(diag / dotSpacing);
            double sampleHalf = Math.Max(1.0, (dotSpacing * 0.45) / scale);

            SKColor bgColor = darkBg ? new SKColor(15, 15, 15) : SKColors.White;
            SKColor fgColor = darkBg ? new SKColor(242, 242, 242) : new SKColor(18, 18, 18);

            using var bmp = new SKBitmap(outW, outH, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using (var canvas = new SKCanvas(bmp))
            using (var dotPaint = new SKPaint { Color = fgColor, IsAntialias = true, Style = SKPaintStyle.Fill })
            {
                canvas.Clear(bgColor);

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
                        float norm = SampleAvg(gray, w, h, sx, sy, sampleHalf, sampleHalf);
                        norm = AdjustTone(norm, contrast, gamma);

                        //흰배경은 어두운곳,검은배경은 밝은곳의 점을 크게
                        float intensity = darkBg ? norm : (1f - norm);
                        float r = maxR * MathF.Pow(intensity, 0.8f);

                        if (r > 0.3f)
                        {
                            canvas.DrawCircle(px, py, r, dotPaint);
                        }
                    }
                }
            }

            SavePng(bmp, outPath);
        }

        public static void SaveAsCrossHatchPng(byte[] gray, int w, int h, string outPath, int maxSize = 1200, float lineGap = 7f, bool darkBg = false, double contrast = 1.2, double gamma = 1.0)
        {
            Validate(gray, w, h);
            maxSize = Math.Max(128, maxSize);
            lineGap = Math.Max(3f, lineGap);

            float scale = (float)maxSize / Math.Max(w, h);
            int outW = Math.Max(1, (int)Math.Round(w * scale));
            int outH = Math.Max(1, (int)Math.Round(h * scale));

            //밝기 단계 별로겹칠 빗금레이어 (각도,임계값,간격오프셋비율,선굵기비율)
            (float Angle, float Threshold, float Offset, float WidthMul)[] layers =
            {
                (45f, 0.18f, 0.0f, 0.16f),
                (-45f, 0.36f, 0.0f, 0.18f),
                (0f, 0.54f, 0.0f, 0.20f),
                (90f, 0.72f, 0.0f, 0.22f),
                (45f, 0.86f, 0.5f, 0.25f)
            };

            //종이 스케치 느낌의 배경 /잉크톤
            SKColor bgColor = darkBg ? new SKColor(16, 16, 18) : new SKColor(250, 248, 243);
            SKColor fgColor = darkBg ? new SKColor(238, 238, 238, 210) : new SKColor(20, 20, 22, 215);

            using var bmp = new SKBitmap(outW, outH, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using (var canvas = new SKCanvas(bmp))
            using (var paint = new SKPaint 
            { 
                Color = fgColor, 
                IsAntialias = true, 
                Style = SKPaintStyle.Stroke, 
                StrokeCap = SKStrokeCap.Round, 
                StrokeJoin = SKStrokeJoin.Round 
            }
            )
            {
                canvas.Clear(bgColor);

                for (int i = 0; i < layers.Length; i++)
                {
                    var layer = layers[i];
                    paint.StrokeWidth = Math.Max(0.8f, lineGap * layer.WidthMul);
                    DrawHatchLayer(canvas, paint, gray, w, h, outW, outH, scale, lineGap, layer.Angle, layer.Offset, layer.Threshold, darkBg, contrast, gamma);
                }
            }

            SavePng(bmp, outPath);
        }

        private static void DrawHatchLayer(SKCanvas canvas, SKPaint paint, byte[] gray, int w, int h, int outW, int outH, float scale, float lineGap, float angleDeg, float offsetRatio, float threshold, bool darkBg, double contrast, double gamma)
        {
            float cx = outW * 0.5f;
            float cy = outH * 0.5f;
            float diag = MathF.Sqrt(cx * cx + cy * cy) + lineGap;
            int maxIdx = (int)Math.Ceiling(diag / lineGap);

            double rad = angleDeg * Math.PI / 180.0;
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);

            float step = Math.Max(2f, lineGap * 0.45f);
            double sampleHalf = Math.Max(1.0, (lineGap * 0.4) / scale);

            using var path = new SKPath();

            for (int row = -maxIdx; row <= maxIdx; row++)
            {
                float v = (row + offsetRatio) * lineGap;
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
                    float norm = SampleAvg(gray, w, h, sx, sy, sampleHalf, sampleHalf);
                    norm = AdjustTone(norm, contrast, gamma);

                    //흰 배경은 어두울수록, 검은배경은 밝을수록 빗금 추가
                    float intensity = darkBg ? norm : (1f - norm);

                    if (intensity >= threshold)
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
        public static void SaveAsSobelPng(byte[] gray, int w, int h, string outPath, int maxSize = 1200, bool blur = true, float threshold = 0.06f, float gain = 2.8f, bool darkBg = true, double contrast = 1.0, double gamma = 0.75)
        {
            Validate(gray, w, h);
            maxSize = Math.Max(128, maxSize);
            threshold = Math.Clamp(threshold, 0f, 0.99f);
            gain = Math.Max(0.1f, gain);

            //불필요한 업스케일은 피하고 큰이미지만 축소해 노이즈 완화
            float scale = Math.Min(1f, (float)maxSize / Math.Max(w, h));
            int outW = Math.Max(1, (int)Math.Round(w * scale));
            int outH = Math.Max(1, (int)Math.Round(h * scale));

            float[] buf = new float[outW * outH];
            if (outW == w && outH == h)
            {
                for (int i = 0; i < buf.Length; i++)
                {
                    buf[i] = gray[i] / 255f;
                }
            }
            else
            {
                double half = Math.Max(0.5, 0.5 / scale);
                for (int y = 0; y < outH; y++)
                {
                    double sy = (y + 0.5) / scale - 0.5;
                    int rOff = y * outW;
                    for (int x = 0; x < outW; x++)
                    {
                        double sx = (x + 0.5) / scale - 0.5;
                        buf[rOff + x] = SampleAvg(gray, w, h, sx, sy, half, half);
                    }
                }
            }

            //3x3가우시안블러 미세 노이즈 억제
            if (blur && outW >= 3 && outH >= 3)
            {
                float[] smooth = new float[outW * outH];
                for (int y = 0; y < outH; y++)
                {
                    int y0 = Math.Max(0, y - 1) * outW;
                    int y1 = y * outW;
                    int y2 = Math.Min(outH - 1, y + 1) * outW;

                    for (int x = 0; x < outW; x++)
                    {
                        int x0 = Math.Max(0, x - 1);
                        int x2 = Math.Min(outW - 1, x + 1);

                        float sum = buf[y0 + x0] + buf[y0 + x] * 2f + buf[y0 + x2]
                                  + buf[y1 + x0] * 2f + buf[y1 + x] * 4f + buf[y1 + x2] * 2f
                                  + buf[y2 + x0] + buf[y2 + x] * 2f + buf[y2 + x2];
                        smooth[y1 + x] = sum / 16f;
                    }
                }
                buf = smooth;
            }

            //소벨3x3 그래디언트 크기계산
            SKColor bgColor = darkBg ? SKColors.Black : SKColors.White;
            SKColor[] pixels = new SKColor[outW * outH];
            Array.Fill(pixels, bgColor);

            for (int y = 1; y < outH - 1; y++)
            {
                int y0 = (y - 1) * outW;
                int y1 = y * outW;
                int y2 = (y + 1) * outW;

                for (int x = 1; x < outW - 1; x++)
                {
                    float tl = buf[y0 + x - 1], tc = buf[y0 + x], tr = buf[y0 + x + 1];
                    float ml = buf[y1 + x - 1], mr = buf[y1 + x + 1];
                    float bl = buf[y2 + x - 1], bc = buf[y2 + x], br = buf[y2 + x + 1];

                    float gx = -tl + tr - 2f * ml + 2f * mr - bl + br;
                    float gy = -tl - 2f * tc - tr + bl + 2f * bc + br;

                    float raw = Math.Min(1f, MathF.Sqrt(gx * gx + gy * gy) * 0.25f);
                    float edge = raw <= threshold ? 0f : (raw - threshold) / (1f - threshold);
                    edge = Math.Clamp(edge * gain, 0f, 1f);
                    edge = AdjustTone(edge, contrast, gamma);

                    byte v = (byte)Math.Round((darkBg ? edge : (1f - edge)) * 255f);
                    pixels[y1 + x] = new SKColor(v, v, v);
                }
            }

            using var bmp = new SKBitmap(outW, outH, SKColorType.Rgba8888, SKAlphaType.Opaque);
            bmp.Pixels = pixels;
            SavePng(bmp, outPath);
        }
    }
    
}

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
    }

}

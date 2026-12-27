using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Text;

namespace DontTheyKnowItsTheEndOfTheColor
{
    internal class ConvertToD6
    {
        public static void SaveAsDicePng(byte[] gray,int w,int h,string outputPath,int targetCols = 80,int dieSize = 24,bool darkDie = true,bool useDither = true,double contrast = 1.25,double gamma = 1.0)
        {
            if (w <= 0 || h <= 0 || gray.Length < w * h)
            {
                throw new ArgumentException("ERR");
            }
            //종횡비 1:1
            int cols = Math.Max(1, Math.Min(targetCols, w));
            double blockSize = (double)w / cols;
            int rows = Math.Max(1, (int)(h / blockSize));

            //블록(청크 밝기 계산)+ 평균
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
                        int rOffset = y * w;
                        for (int x = x0; x < x1; x++)
                        {
                            sum += gray[rOffset + x];
                            cnt++;
                        }
                    }

                    double norm = (cnt > 0 ? (double)sum / cnt : 255.0) / 255.0;
                    norm = Math.Clamp((norm - 0.5) * contrast + 0.5, 0.0, 1.0);
                    norm = Math.Pow(norm, gamma);

                    grid[r * cols + c] = (float)norm;
                }
            }

            //크기 및 색상
            int gap = Math.Max(1, dieSize / 20);
            int padding = dieSize / 2;
            float cornerRadius = dieSize * 0.16f;

            int imgW = cols * dieSize + (cols - 1) * gap + padding * 2;
            int imgH = rows * dieSize + (rows - 1) * gap + padding * 2;

            //왜곡을 방지하기위해 배경색을 주새위 색상과 맞춤
            SKColor bgColor = darkDie ? new SKColor(8, 8, 8) : new SKColor(210, 210, 210);
            SKColor dieColor = darkDie ? new SKColor(28, 28, 28) : new SKColor(248, 248, 248);
            SKColor pipColor = darkDie ? new SKColor(242, 242, 242) : new SKColor(20, 20, 20);

            using var bitmap = new SKBitmap(imgW, imgH, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using (var canvas = new SKCanvas(bitmap))
            using (var diePaint = new SKPaint { Color = dieColor, IsAntialias = true })
            using (var pipPaint = new SKPaint { Color = pipColor, IsAntialias = true })
            {
                canvas.Clear(bgColor);

                //6단계 양자화 (+ 선택적 Floyd-Steinberg 오차 확산)
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        int idx = r * cols + c;
                        float val = Math.Clamp(grid[idx], 0f, 1f);

                        //0(가장 어두움) ~ 5(가장 밝음)
                        int level = (int)Math.Round(val * 5f);

                        if (useDither)
                        {
                            float err = val - (level / 5f);
                            if (c + 1 < cols)
                            {
                                grid[idx + 1] += err * (7f / 16f);
                            }
                            if (r + 1 < rows)
                            {
                                if (c > 0)
                                {
                                    grid[idx + cols - 1] += err * (3f / 16f);
                                }
                                grid[idx + cols] += err * (5f / 16f);
                                if (c + 1 < cols)
                                {
                                    grid[idx + cols + 1] += err * (1f / 16f);
                                }
                            }
                        }

                        //검정 주사위(흰 점)는 6이 가장 밝고, 흰 주사위(검은 점)는 6이 가장 어두움
                        int pips = darkDie ? (level + 1) : (6 - level);

                        float x = padding + c * (dieSize + gap);
                        float y = padding + r * (dieSize + gap);
                        DrawDie(canvas, x, y, dieSize, pips, cornerRadius, diePaint, pipPaint);
                    }
                }
            }

            // 4. PNG 저장
            using SKImage img = SKImage.FromBitmap(bitmap);
            using SKData data = img.Encode(SKEncodedImageFormat.Png, 100)
                ?? throw new InvalidOperationException("주사위 이미지 인코딩에 실패했습니다.");
            using FileStream fs = File.Create(outputPath);
            data.SaveTo(fs);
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

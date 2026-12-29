using DontTheyKnowItsTheEndOfTheColor.Core;
using SkiaSharp;

namespace DontTheyKnowItsTheEndOfTheColor.Renderers
{
    internal static class DiceRenderer
    {
        public static void SaveAsDicePng(
            byte[] gray, int w, int h, string outPath,
            int targetCols = 80, int dieSize = 24, bool darkDie = true,
            bool useDither = true, double contrast = 1.65, double gamma = 1.0)
        {
            GrayImage.Validate(gray, w, h);
            dieSize = Math.Max(4, dieSize); // 너무 작은 타일 크기 방지

            (float[] grid, int cols, int rows) = GrayImage.BuildGrid(gray, w, h, targetCols, contrast, gamma);

            int gap = Math.Max(1, dieSize / 20);
            int padding = dieSize / 4;
            float cornerRadius = dieSize * 0.10f;

            int imgW = cols * dieSize + (cols - 1) * gap + padding * 2;
            int imgH = rows * dieSize + (rows - 1) * gap + padding * 2;

            // 배경 왜곡 방지를 위해 주사위 톤과 맞춤
            SKColor bgColor = darkDie ? new SKColor(8, 8, 8) : new SKColor(235, 235, 235);
            SKColor dieColor = darkDie ? new SKColor(16, 16, 16) : new SKColor(248, 248, 248);
            SKColor pipColor = darkDie ? new SKColor(255, 255, 255) : new SKColor(0, 0, 0);

            SkiaOutput.RenderAndSavePng(imgW, imgH, outPath, bgColor, canvas =>
            {
                using var diePaint = new SKPaint { Color = dieColor, IsAntialias = true };
                using var pipPaint = new SKPaint { Color = pipColor, IsAntialias = true };

                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        float val = Math.Clamp(grid[r * cols + c], 0f, 1f);
                        int level = (int)Math.Round(val * 5f); // 0(어두움)-5(밝음)

                        if (useDither)
                        {
                            Dithering.DiffuseError(grid, cols, rows, r, c, val - (level / 5f));
                        }

                        // 검정 주사위는 6이 가장 밝고, 흰 주사위는 6이 가장 어두움
                        int pips = darkDie ? (level + 1) : (6 - level);
                        float x = padding + c * (dieSize + gap);
                        float y = padding + r * (dieSize + gap);
                        DrawDie(canvas, x, y, dieSize, pips, cornerRadius, diePaint, pipPaint);
                    }
                }
            });
        }

        private static void DrawDie(SKCanvas canvas, float x, float y, float size, int pips, float cornerRadius, SKPaint diePaint, SKPaint pipPaint)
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


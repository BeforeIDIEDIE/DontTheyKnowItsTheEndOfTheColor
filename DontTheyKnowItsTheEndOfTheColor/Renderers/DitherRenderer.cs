using DontTheyKnowItsTheEndOfTheColor.Core;
using SkiaSharp;

namespace DontTheyKnowItsTheEndOfTheColor.Renderers
{
    internal static class DitherRenderer
    {
        public static void SaveAsDitherPng(
            byte[] gray, int w, int h, string outPath,
            int targetCols = 320, int pixelScale = 2, bool useBayer = false,
            double contrast = 1.15, double gamma = 1.0)
        {
            GrayImage.Validate(gray, w, h);
            pixelScale = Math.Max(1, pixelScale);

            (float[] buf, int cols, int rows) = GrayImage.BuildGrid(gray, w, h, targetCols, contrast, gamma);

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
                        float thr = Dithering.GetBayerThreshold(r, c);
                        newVal = oldVal >= thr ? 1f : 0f;
                    }
                    else
                    {
                        newVal = oldVal >= 0.5f ? 1f : 0f;
                        Dithering.DiffuseError(buf, cols, rows, r, c, oldVal - newVal);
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

            SkiaOutput.SavePixelsAsPng(outW, outH, px, outPath);
        }
    }
}


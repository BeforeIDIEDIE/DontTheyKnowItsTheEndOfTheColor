using SkiaSharp;

namespace DontTheyKnowItsTheEndOfTheColor.Core
{
    internal static class SkiaOutput
    {
        public static (int OutW, int OutH, float Scale) ComputeOutputSize(int w, int h, int maxSize, bool allowUpscale, int minDim = 1)
        {
            float scale = (float)maxSize / Math.Max(w, h);
            if (!allowUpscale)
            {
                scale = Math.Min(1f, scale);
            }

            int outW = Math.Max(minDim, (int)Math.Round(w * scale));
            int outH = Math.Max(minDim, (int)Math.Round(h * scale));
            return (outW, outH, scale);
        }

        public static void RenderAndSavePng(int width, int height, string outPath, SKColor bgColor, Action<SKCanvas> draw)
        {
            using var bmp = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using (var canvas = new SKCanvas(bmp))
            {
                canvas.Clear(bgColor);
                draw(canvas);
            }
            SavePng(bmp, outPath);
        }

        public static void SavePixelsAsPng(int width, int height, SKColor[] pixels, string outPath)
        {
            using var bmp = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
            bmp.Pixels = pixels;
            SavePng(bmp, outPath);
        }

        public static void SavePng(SKBitmap bmp, string outPath)
        {
            using SKImage img = SKImage.FromBitmap(bmp);
            using SKData data = img.Encode(SKEncodedImageFormat.Png, 100)
                ?? throw new InvalidOperationException("이미지 인코딩에 실패했습니다.");
            using FileStream fs = File.Create(outPath);
            data.SaveTo(fs);
        }
    }
}


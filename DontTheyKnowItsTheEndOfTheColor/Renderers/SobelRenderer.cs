using DontTheyKnowItsTheEndOfTheColor.Core;
using SkiaSharp;

namespace DontTheyKnowItsTheEndOfTheColor.Renderers
{
    internal static class SobelRenderer
    {
        public static void SaveAsSobelPng(
            byte[] gray, int w, int h, string outPath,
            int maxSize = 1200, bool blur = true, float threshold = 0.06f, float gain = 2.8f,
            bool darkBg = true, double contrast = 1.0, double gamma = 0.75)
        {
            GrayImage.Validate(gray, w, h);
            maxSize = Math.Max(128, maxSize);
            threshold = Math.Clamp(threshold, 0f, 0.99f);
            gain = Math.Max(0.1f, gain);

            // 불필요한 업스케일은 피하고 큰 이미지만 축소해 노이즈 완화
            var (outW, outH, scale) = SkiaOutput.ComputeOutputSize(w, h, maxSize, allowUpscale: false);

            float[] buf = GrayImage.BuildScaledBuffer(gray, w, h, outW, outH, scale);
            if (blur)
            {
                buf = ImageFilters.ApplyGaussianBlur3x3(buf, outW, outH);
            }

            float[] edges = ImageFilters.ComputeSobelMagnitude(buf, outW, outH);

            SKColor bgColor = darkBg ? SKColors.Black : SKColors.White;
            SKColor[] pixels = new SKColor[outW * outH];
            Array.Fill(pixels, bgColor);

            for (int y = 1; y < outH - 1; y++)
            {
                int row = y * outW;
                for (int x = 1; x < outW - 1; x++)
                {
                    float raw = edges[row + x];
                    float edge = raw <= threshold ? 0f : (raw - threshold) / (1f - threshold);
                    edge = Math.Clamp(edge * gain, 0f, 1f);
                    edge = Tone.Adjust(edge, contrast, gamma);

                    byte v = (byte)Math.Round((darkBg ? edge : (1f - edge)) * 255f);
                    pixels[row + x] = new SKColor(v, v, v);
                }
            }

            SkiaOutput.SavePixelsAsPng(outW, outH, pixels, outPath);
        }
    }
}


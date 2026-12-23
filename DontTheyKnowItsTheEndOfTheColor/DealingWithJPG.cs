using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;
using SkiaSharp;
namespace DontTheyKnowItsTheEndOfTheColor
{
    public class DealingWithJPG
    {
        //JPG는 직접 디코딩하려면 비트 단위 리더 -> 허프만 테이블 직접 생성,디코딩 -> 지그재그 -> 역양자화 -> 8×8 코사인 역변환(IDCT) -> YCbCr->RGB 단위를 거침, 즉 픽셀하나하나 접근이 어려움-> 거의 그냥 토이 프로젝트 
        public static (int w, int h, byte[] gray) ConvertToGray(string inputPath, string outputPath)
        {
            using SKBitmap src = SKBitmap.Decode(inputPath)?? throw new InvalidDataException("이미지를 읽지 못했습니다.");

            int w = src.Width;
            int h = src.Height;
            SKAlphaType alpha = src.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Premul;
            using SKBitmap dst = new SKBitmap(w, h, SKColorType.Rgba8888, alpha);

            SKEncodedImageFormat fmt = Path.GetExtension(outputPath).ToLowerInvariant() is ".jpg" or ".jpeg"? SKEncodedImageFormat.Jpeg: SKEncodedImageFormat.Png;

            //기존 0.299R + 0.587G + 0.114B 수식을 4x5 색상 행렬로 옮긴 것, 마지막은 알파다
            float[] grayMat =
            [
                0.299f, 0.587f, 0.114f, 0f, 0f,
                0.299f, 0.587f, 0.114f, 0f, 0f,
                0.299f, 0.587f, 0.114f, 0f, 0f,
                0f,     0f,     0f,     1f, 0f
            ];//이거 규격떄문에 마지막 1열을 삭제하지 못함, 각각의 행이 r' g' b' a'을 의미함 

            using (var canvas = new SKCanvas(dst))
            using (var filter = SKColorFilter.CreateColorMatrix(grayMat))
            using (var paint = new SKPaint { ColorFilter = filter })
            {
                //투명 PNG를 JPG로 저장할 때 배경이 검게 깔리지 않도록 흰색 선채움
                if (fmt == SKEncodedImageFormat.Jpeg)
                {
                    canvas.Clear(SKColors.White);
                }
                canvas.DrawBitmap(src, 0, 0, paint);
            }
            //아스키 아트용 명암
            byte[] gray = new byte[w * h];
            ReadOnlySpan<byte> span = dst.GetPixelSpan();
            int rowBytes = dst.RowBytes;
            bool isPremul = dst.AlphaType == SKAlphaType.Premul;
            for (int y = 0; y < h; y++)
            {
                int srcRow = y * rowBytes;
                int dstRow = y * w;
                for (int x = 0; x < w; x++)
                {
                    int si = srcRow + x * 4;
                    byte v = span[si];//행렬 변환 후 R=G=B=gray
                    byte a = span[si + 3];//알파 채널
                    gray[dstRow + x] = isPremul? (byte)Math.Clamp(v + (255 - a), 0, 255): v;
                }
            }


            using SKImage img = SKImage.FromBitmap(dst);
            using SKData data = img.Encode(fmt, 90)?? throw new InvalidOperationException("이미지 인코딩에 실패했습니다.");//90은 품잘
            using FileStream fs = File.Create(outputPath);
            data.SaveTo(fs);

            return (w, h, gray);
        }
    }
}

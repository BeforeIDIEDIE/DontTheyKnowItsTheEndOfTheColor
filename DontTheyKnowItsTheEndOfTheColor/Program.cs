using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Windows.Forms;
using DontTheyKnowItsTheEndOfTheColor;

internal class EndOfColor
{
    [STAThread]
    static void Main(string[] args)
    {
        //최상위 문에 적은 실행 코드가 그대로 여기로 들어감
        Application.EnableVisualStyles();

        string inputPath;
        if (args.Length >= 1)
        {
            //exe에 파일을 끌어다 놓거나 인수로 넘긴 경우
            inputPath = args[0];
        }
        else
        {
            //파일 선택 팝업 표시
            using var dlg = new OpenFileDialog();
            dlg.Title = "이미지 선택";
            dlg.Filter = "이미지 파일 (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg";// |부분 이후로 파일이 .png,jpg,jpeg인 것만 검출함

            if (dlg.ShowDialog() != DialogResult.OK)
            {
                return;
            }
            inputPath = dlg.FileName;
        }

        string dir = Path.GetDirectoryName(inputPath) ?? "";
        string name = Path.GetFileNameWithoutExtension(inputPath);
        string outputPath;

        try
        {
            string ext = Path.GetExtension(inputPath).ToLowerInvariant();
            if (ext == ".jpg" || ext == ".jpeg")
            {
                outputPath = args.Length >= 2 ? args[1] : Path.Combine(dir, $"{name}_gray.jpg");
                DealingWithJPG.ConvertToGray(inputPath,outputPath);
                MessageBox.Show($"완료: {outputPath} ", "흑백 변환", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;

            }
            if (ext != ".png"&&!(ext == ".jpg" || ext == ".jpeg"))
            {
                throw new NotSupportedException($"지원하지 않는 확장자입니다: {ext}");
            }
            
            if(ext ==".png")
            {
                outputPath = args.Length >= 2 ? args[1] : Path.Combine(dir, $"{name}_gray.png");
                try
                {
                    (int w, int h, byte cType, byte[] pixels) = DealingWithPNG.ReadPng(inputPath);

                    //RGB는 3바이트, RGBA는 4바이트 간격
                    int bpp = cType == 6 ? 4 : 3;
                    for (int i = 0; i < pixels.Length; i += bpp)
                    {
                        byte r = pixels[i];
                        byte g = pixels[i + 1];
                        byte b = pixels[i + 2];
                        //a값은 안써도 될듯 -> 흑백도 a값은 필요
                        byte gray = (byte)Math.Clamp(Math.Round(0.299 * r + 0.587 * g + 0.114 * b), 0, 255);

                        pixels[i] = gray;
                        pixels[i + 1] = gray;
                        pixels[i + 2] = gray;
                        //RGBA일 때 pixels[i + 3](알파 채널)은 그대로 유지
                    }

                    DealingWithPNG.WritePng(outputPath, w, h, cType, pixels);
                }
                catch (NotSupportedException)//팔레트, 16비트,인터레이스,흑백 PNG만 SkiaSharp으로 우회
                {
                    DealingWithJPG.ConvertToGray(inputPath, outputPath);
                }
                
                MessageBox.Show($"완료: {outputPath} ", "흑백 변환", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
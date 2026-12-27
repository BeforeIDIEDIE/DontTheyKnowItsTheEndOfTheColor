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
        string asciiPath = Path.Combine(dir, $"{name}_ascii.txt");
        string outputPath;
        int w;
        int h;
        byte[] grayStore;
        try
        {
            string ext = Path.GetExtension(inputPath).ToLowerInvariant();
            if (ext == ".jpg" || ext == ".jpeg")
            {
                outputPath = args.Length >= 2 ? args[1] : Path.Combine(dir, $"{name}_gray.jpg");
                (w,h,grayStore) = DealingWithJPG.ConvertToGray(inputPath,outputPath);
            }
            else if(ext == ".png")
            {
                outputPath = args.Length >= 2 ? args[1] : Path.Combine(dir, $"{name}_gray.png");
                try
                {
                    (w,h, byte cType, byte[] pixels) = DealingWithPNG.ReadPng(inputPath);
                    grayStore = new byte[w * h];
                    //RGB는 3바이트, RGBA는 4바이트 간격
                    int bpp = cType == 6 ? 4 : 3;
                    for (int i = 0, p = 0; i < pixels.Length; i += bpp, p++)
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

                        if (bpp == 4)
                        {
                            byte a = pixels[i + 3];
                            grayStore[p] = (byte)((gray * a + 255 * (255 - a)) / 255);
                        }
                        else
                        {
                            grayStore[p] = gray;
                        }

                    }

                    DealingWithPNG.WritePng(outputPath, w, h, cType, pixels);
                }
                catch (NotSupportedException)//팔레트, 16비트,인터레이스,흑백 PNG만 SkiaSharp으로 우회
                {
                    (w,h,grayStore) = DealingWithJPG.ConvertToGray(inputPath, outputPath);
                }
            }
            else
            {
                throw new NotSupportedException($"지원하지 않는 확장자입니다: {ext}");
            }
            string[] suffixes = { "ascii", "hangul", "eng" };
            var savedPaths = new StringBuilder();
            string dicePathLight = Path.Combine(dir, $"{name}_dice_light.png");
            string dicePathDark = Path.Combine(dir, $"{name}_dice_dark.png");
            ConvertToD6.SaveAsDicePng(grayStore, w, h, dicePathDark, targetCols: 80, dieSize: 24, darkDie: true);
            ConvertToD6.SaveAsDicePng(grayStore, w, h, dicePathLight, targetCols: 80, dieSize: 24, darkDie:false);
            savedPaths.AppendLine(dicePathDark);
            savedPaths.AppendLine(dicePathLight);
            foreach (var mode in ConvertToLanguage.Modes)
            {
                string textPath = Path.Combine(dir, $"{name}_{mode.suffix}.txt");
                string ascii = ConvertToLanguage.ToChar(grayStore, w, h, mode, targetCols: 120, darkBg: false);
                File.WriteAllText(textPath, ascii, Encoding.UTF8);
                savedPaths.AppendLine(textPath);
            }
            MessageBox.Show($"완료:\n이미지: {outputPath}\n{savedPaths}","흑백 및 아스키,한,영 변환",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
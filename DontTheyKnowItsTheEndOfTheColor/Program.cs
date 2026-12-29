using DontTheyKnowItsTheEndOfTheColor;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Windows.Forms;

internal class EndOfColor
{
    [STAThread]
    static void Main(string[] args)
    {
        //최상위 문에 적은 실행 코드가 그대로 여기로 들어감
        Application.EnableVisualStyles();
        
        string? inputPath = ResolveInputPath(args);
        if (inputPath == null)
        {
            return;
        }

        try
        {
            if (!File.Exists(inputPath))
            {
                throw new FileNotFoundException($"파일을 찾을 수 없습니다: {inputPath}");
            }

            inputPath = Path.GetFullPath(inputPath);
            string dir = Path.GetDirectoryName(inputPath) ?? "";
            string name = Path.GetFileNameWithoutExtension(inputPath);
            string ext = Path.GetExtension(inputPath).ToLowerInvariant();

            //전용 출력 폴더 사용
            string outDir = Path.Combine(dir, $"{name}_out");
            Directory.CreateDirectory(outDir);

            bool darkBg = false;//다크모드 메모장 기준으로 보려면 true로 변경
            string grayPath = Path.Combine(outDir, $"{name}_gray{(ext == ".png" ? ".png" : ".jpg")}");
            (int w, int h, byte[] grayStore) = LoadAsGray(inputPath, grayPath, ext, bgGray: darkBg ? (byte)0 : (byte)255);

            int savedCount = 1;//흑백 이미지 포함

            //텍스트 변환 작업 - txt파일
            foreach (var mode in ConvertToLanguage.Modes)
            {
                string textPath = Path.Combine(outDir, $"{name}_{mode.suffix}.txt");
                string text = ConvertToLanguage.ToChar(grayStore, w, h, mode, targetCols: 120, darkBg: darkBg);
                File.WriteAllText(textPath, text, Encoding.UTF8);
                savedCount++;
            }

            //SkiaSharp를 이용한 이미지 변환 작업 - png파일임
            (string suffix, Action<string> save)[] imageJobs =
            {
                //주사위 표현
                ("dice_dark", path => ConvertUsingSkiasharp.SaveAsDicePng(grayStore, w, h, path, targetCols: 80, dieSize: 32, darkDie: true, contrast: 2.2, gamma: 0.75)),
                ("dice_light", path => ConvertUsingSkiasharp.SaveAsDicePng(grayStore, w, h, path, targetCols: 80, dieSize: 32, darkDie: false, contrast: 2.2, gamma: 1.35)),
                
                //레트로 실사체 - > 디더링(제한된 색으로 중간 색조나 그라데이션을 표현하려고 의도적으로 점 패턴이나 오차를 섞는 기법)
                ("dither_fs", path => ConvertUsingSkiasharp.SaveAsDitherPng(grayStore, w, h, path, targetCols: 320, pixelScale: 2, useBayer: false)),//잔차보정수행-플로이드스타인버그
                ("dither_bayer", path => ConvertUsingSkiasharp.SaveAsDitherPng(grayStore, w, h, path, targetCols: 320, pixelScale: 2, useBayer: true)),//잔차보정 미수행 - 베이어
                
                
                //spiral - > dark가 light대비 선명하므로 디폴트
                ("spiral", path => ConvertUsingSkiasharp.SaveAsSpiralPng(grayStore, w, h, path, maxSize: 1200, ringGap: 6.5f, contrast: 1.1, gamma: 0.92)),
                 //하프토닝 -> 팝아트, 신문사진마냥
                ("halftone_dark", path => ConvertUsingSkiasharp.SaveAsHalftonePng(grayStore, w, h, path, maxSize: 1200, dotSpacing: 10f, angleDeg: 45f, darkBg: true)),
                
                //사진 테두리에 선을 그어 해당 선의 빈도로 나타내는 방법 
                ("string_light", path => ConvertUsingSkiasharp.SaveAsStringArtPng(grayStore, w, h, path, outSize: 1200, pinCount: 240, maxLines: 3000, darkBg: false)),
                ("string_dark", path => ConvertUsingSkiasharp.SaveAsStringArtPng(grayStore, w, h, path, outSize: 1200, pinCount: 240, maxLines: 3000, darkBg: true)),

                
                //크로스 해칭 - > 빗금으로 표현
                ("hatch_dark", path => ConvertUsingSkiasharp.SaveAsCrossHatchPng(grayStore, w, h, path, maxSize: 1200, lineGap: 4.5f, darkBg: true)),
                //소벨 윤곽선 기법
                ("sobel_soft_dark", path => ConvertUsingSkiasharp.SaveAsSobelPng(grayStore, w, h, path, maxSize: 1200, blur: true, threshold: 0.015f, gain: 4.5f, darkBg: true, contrast: 1.0, gamma: 0.6)),
                ("sobel_soft_light", path => ConvertUsingSkiasharp.SaveAsSobelPng(grayStore, w, h, path, maxSize: 1200, blur: true, threshold: 0.015f, gain: 4.5f, darkBg: false, contrast: 1.0, gamma: 0.6)),

                //힐베르트 기법
                ("hilbert", path => ConvertUsingSkiasharp.SaveAsAdaptiveHilbertPng(grayStore, w, h, path, maxSize: 1200, minDepth: 4, maxDepth: 8)),

                //쿼드트리기법 -> 사각/원 방법
                ("quadtree", path => ConvertUsingSkiasharp.SaveAsQuadtreePng(grayStore, w, h, path, maxSize: 1200, maxCells: 4000, minCellSize: 6, asCircle: false)),
                ("quadtree_circle", path => ConvertUsingSkiasharp.SaveAsQuadtreePng(grayStore, w, h, path, maxSize: 1200, maxCells: 3000, minCellSize: 8, asCircle: true)),
                
                //로우폴리
                ("delaunay", path => ConvertUsingSkiasharp.SaveAsDelaunayPng(grayStore, w, h, path, maxSize: 1200, pointCount: 1800, wireframe: false)),
            };

            foreach (var job in imageJobs)
            {
                string imgPath = Path.Combine(outDir, $"{name}_{job.suffix}.png");
                job.save(imgPath);
                savedCount++;
            }

            DialogResult openRes = MessageBox.Show( $"완료 (총 {savedCount}개 파일 저장)\n 폴더: {outDir}\n\n출력 폴더를 열기?",
                "이미지 변환 완료",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information);

            if (openRes == DialogResult.Yes)
            {
                Process.Start("explorer.exe", $"\"{outDir}\"");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
    private static string? ResolveInputPath(string[] args)
    {
        if (args.Length >= 1)
        {
            return args[0];
        }

        using var dlg = new OpenFileDialog();
        dlg.Title = "이미지 선택";
        dlg.Filter = "*.png;*.jpg;*.jpeg|*.png;*.jpg;*.jpeg";

        return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
    }
    private static (int w, int h, byte[] grayStore) LoadAsGray(string inputPath, string outputPath, string ext, byte bgGray)
    {
        if (ext == ".jpg" || ext == ".jpeg")
        {
            return DealingWithJPG.ConvertToGray(inputPath, outputPath);
        }

        if (ext == ".png")
        {
            try
            {
                (int w, int h, byte cType, byte[] pixels) = DealingWithPNG.ReadPng(inputPath);
                byte[] grayStore = new byte[w * h];
                //RGB는 3바이트, RGBA는 4바이트 간격
                int bpp = cType == 6 ? 4 : 3;

                for (int i = 0, p = 0; i < pixels.Length; i += bpp, p++)
                {
                    byte r = pixels[i];
                    byte g = pixels[i + 1];
                    byte b = pixels[i + 2];
                    byte gray = (byte)Math.Clamp(Math.Round(0.299 * r + 0.587 * g + 0.114 * b), 0, 255);
                    //흑백도  a값은 필요함
                    pixels[i] = gray;
                    pixels[i + 1] = gray;
                    pixels[i + 2] = gray;

                    if (bpp == 4)//RGBA일 때 pixels[i + 3](알파 채널)은 그대로 유지
                    {
                        byte a = pixels[i + 3];
                        grayStore[p] = (byte)((gray * a + bgGray * (255 - a) + 127) / 255);
                    }
                    else
                    {
                        grayStore[p] = gray;
                    }
                }

                DealingWithPNG.WritePng(outputPath, w, h, cType, pixels);
                return (w, h, grayStore);
            }
            catch (NotSupportedException)//팔레트, 16비트, 인터레이스, 흑백 PNG만 SkiaSharp으로 우회
            {
                return DealingWithJPG.ConvertToGray(inputPath, outputPath);
            }
        }

        throw new NotSupportedException($"지원하지 않는 확장자입니다: {ext}");
    }
}
    
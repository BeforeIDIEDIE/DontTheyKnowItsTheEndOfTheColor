using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO.Compression;
using System.Text;

namespace DontTheyKnowItsTheEndOfTheColor
{
    public class DealingWithPNG
    {
        //png를 읽읍시다.
        public static (int w, int h, byte cType, byte[] pixels) ReadPng(string path)
        {
            using FileStream fs = File.OpenRead(path);

            //PNG 시그니처 8바이트 검사-> 이게 진짜로 png가 맞는지 검사(포멧체크)
            Span<byte> sig = stackalloc byte[8];
            fs.ReadExactly(sig);
            ReadOnlySpan<byte> pngSig = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];//->얜 그냥 하드코딩한다고 함
            if (!sig.SequenceEqual(pngSig))
            {
                throw new InvalidDataException("PNG 파일이 아닙니다.");
            }

            int w = 0;
            int h = 0;
            byte cType = 0;
            using var idatStream = new MemoryStream();
            Span<byte> chunkHeader = stackalloc byte[8];

            //청크 순회: [Length 4B][Type 4B][Data][CRC 4B] -> 무결성 검사를 위해 청크별로체크섬 있다고 함
            while (true)
            {
                fs.ReadExactly(chunkHeader);
                int length = (int)BinaryPrimitives.ReadUInt32BigEndian(chunkHeader[..4]);
                string type = Encoding.ASCII.GetString(chunkHeader[4..]);

                byte[] data = new byte[length];
                if (length > 0)
                {
                    fs.ReadExactly(data);
                }

                //CRC 4바이트 건너뛰기(실전에서는 CRC-32 검증 권장)
                fs.Seek(4, SeekOrigin.Current);

                if (type == "IHDR")
                {
                    w = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(0, 4));
                    h = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(4, 4));
                    byte bitDepth = data[8];
                    cType = data[9];
                    byte compression = data[10];
                    byte filter = data[11];
                    byte interlace = data[12];

                    if (bitDepth != 8 || (cType != 2 && cType != 6)
                        || compression != 0 || filter != 0 || interlace != 0)
                    {
                        throw new NotSupportedException("8비트 비인터레이스 RGB/RGBA PNG만 지원합니다.");
                    }
                }
                else if (type == "IDAT")
                {
                    //IDAT 청크는 여러 개로 쪼개져 있을 수 있어 순서대로 이어 붙임
                    idatStream.Write(data);
                }
                else if (type == "IEND")
                {
                    break;
                }
            }

            if (w <= 0 || h <= 0)
            {
                throw new InvalidDataException("유효한 IHDR 청크를 찾지 못했습니다.");
            }

            //zlib(DEFLATE) 압축 해제: 행마다 [필터타입 1B + 픽셀데이터 stride B]
            int bpp = cType == 6 ? 4 : 3;
            int stride = w * bpp;
            byte[] raw = new byte[h * (stride + 1)];

            idatStream.Position = 0;
            using (var zlib = new ZLibStream(idatStream, CompressionMode.Decompress))
            {
                zlib.ReadExactly(raw);
            }

            //행 필터 역적용(모듈로 256 덧셈) -> 예상에 기반한 
            byte[] pixels = new byte[h * stride];
            for (int y = 0; y < h; y++)
            {
                int rawRow = y * (stride + 1);
                byte filterType = raw[rawRow];
                int dstRow = y * stride;

                for (int x = 0; x < stride; x++)
                {
                    byte val = raw[rawRow + 1 + x];
                    int a = x >= bpp ? pixels[dstRow + x - bpp] : 0; //왼쪽
                    int b = y > 0 ? pixels[dstRow - stride + x] : 0; //위
                    int c = (x >= bpp && y > 0) ? pixels[dstRow - stride + x - bpp] : 0; //왼쪽위

                    pixels[dstRow + x] = filterType switch
                    {
                        //각각의 sub, up, average필터는 합성곱에기반하여 해당 픽셀의 정보를 읽는다.
                        0 => val, //None
                        1 => (byte)(val + a), //Sub
                        2 => (byte)(val + b), //Up
                        3 => (byte)(val + ((a + b) / 2)), //Average
                        4 => (byte)(val + PaethPredictor(a, b, c)), //Paeth -> 해당 함수가 어떤값을 예측값으로 정할지 정함
                        _ => throw new InvalidDataException($"알 수 없는 필터 타입: {filterType}")
                    };
                }
            }//대강 RLE방법 쓴다고 이해
            return (w, h, cType, pixels);
        }
        //주위와의 절대값을 이용하여 현재 픽셀의 예측값 계산
        static int PaethPredictor(int a, int b, int c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a);
            int pb = Math.Abs(p - b);
            int pc = Math.Abs(p - c);

            if (pa <= pb && pa <= pc)
            {
                return a;
            }
            if (pb <= pc)
            {
                return b;
            }
            return c;
        }

        //쓰기
        public static void WritePng(string path, int w, int h, byte cType, byte[] pixels)
        {
            int bpp = cType == 6 ? 4 : 3;
            int stride = w * bpp;

            //각 행 앞에 필터0(None)을 붙여ㅈ zlib 압축
            using var compressed = new MemoryStream();
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            {
                for (int y = 0; y < h; y++)
                {
                    zlib.WriteByte(0);
                    zlib.Write(pixels, y * stride, stride);
                }
            }

            using FileStream fs = File.Create(path);
            ReadOnlySpan<byte> pngSig = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            fs.Write(pngSig);

            Span<byte> ihdr = stackalloc byte[13];
            BinaryPrimitives.WriteUInt32BigEndian(ihdr[0..4], (uint)w);
            BinaryPrimitives.WriteUInt32BigEndian(ihdr[4..8], (uint)h);
            ihdr[8] = 8; //비트깊이
            ihdr[9] = cType; //2=RGB, 6=RGBA
            ihdr[10] = 0; //압축(Deflate)
            ihdr[11] = 0; //필터(기본)
            ihdr[12] = 0; //인터레이스(없음)

            WriteChunk(fs, "IHDR"u8, ihdr);
            WriteChunk(fs, "IDAT"u8, compressed.ToArray());
            WriteChunk(fs, "IEND"u8, ReadOnlySpan<byte>.Empty);
        }

        static void WriteChunk(FileStream fs, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
        {
            Span<byte> lenBuf = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(lenBuf, (uint)data.Length);
            fs.Write(lenBuf);
            fs.Write(type);
            if (!data.IsEmpty)
            {
                fs.Write(data);
            }

            Span<byte> crcBuf = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(crcBuf, ComputeCrc32(type, data));
            fs.Write(crcBuf);
        }

        static uint ComputeCrc32(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
        {
            uint crc = 0xFFFFFFFF;
            crc = UpdateCrc(crc, type);
            crc = UpdateCrc(crc, data);
            return crc ^ 0xFFFFFFFF;
        }
        //CRC계산
        static uint UpdateCrc(uint crc, ReadOnlySpan<byte> bytes)
        {
            foreach (byte b in bytes)
            {
                crc ^= b;
                for (int i = 0; i < 8; i++)
                {
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : (crc >> 1);
                }
            }
            return crc;
        }
    }
}

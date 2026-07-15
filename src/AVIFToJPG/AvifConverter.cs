using ImageMagick;

namespace AVIFToJPG;

public static class AvifConverter
{
    public const int JpegQuality = 90;

    /// <summary>
    /// Checks that the bundled ImageMagick build can actually read AVIF.
    /// Returns false with a specific reason if the codec is missing or the
    /// native library failed to load.
    /// </summary>
    public static bool CheckCodec(out string message)
    {
        try
        {
            var fmt = MagickNET.SupportedFormats
                               .FirstOrDefault(f => f.Format == MagickFormat.Avif);

            if (fmt is null || !fmt.SupportsReading)
            {
                message =
                    "[LỖI CODEC] ImageMagick trong bản build này KHÔNG có delegate HEIF/AVIF.\r\n" +
                    "  Nguyên nhân thường gặp: package Magick.NET bị thay bằng bản không kèm libheif,\r\n" +
                    "  hoặc PublishTrimmed đã bị bật và cắt mất native delegate.\r\n" +
                    "  Cách xử lý: build lại với Magick.NET-Q16-x64 và PublishTrimmed=false.";
                return false;
            }

            message = $"Codec OK — ImageMagick {MagickNET.Version}, AVIF: read={fmt.SupportsReading}, write={fmt.SupportsWriting}.";
            return true;
        }
        catch (DllNotFoundException ex)
        {
            message =
                "[LỖI CODEC] Không nạp được native library của Magick.NET (Magick.Native-Q16-x64.dll).\r\n" +
                "  Nguyên nhân thường gặp: thiếu Microsoft Visual C++ 2015-2022 Redistributable (x64),\r\n" +
                "  hoặc single-file publish thiếu IncludeNativeLibrariesForSelfExtract=true.\r\n" +
                $"  Chi tiết: {ex.Message}";
            return false;
        }
        catch (Exception ex)
        {
            message = $"[LỖI CODEC] Không khởi tạo được ImageMagick: {ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    public sealed class FileResult
    {
        public bool Success { get; init; }
        public string? Error { get; init; }
        public List<string> Warnings { get; } = new();
    }

    /// <summary>
    /// Decodes one AVIF file and writes a JPEG into <paramref name="outDir"/>.
    /// Existing files with the same name are overwritten.
    /// </summary>
    public static FileResult ConvertFile(string avifPath, string outDir)
    {
        var warnings = new List<string>();

        try
        {
            using var collection = ReadCollection(avifPath);

            if (collection.Count == 0)
                return new FileResult { Success = false, Error = "File không chứa frame nào." };

            if (collection.Count > 1)
                warnings.Add($"AVIF động ({collection.Count} frame) — chỉ lấy frame đầu tiên.");

            using IMagickImage<ushort> image = collection[0].Clone();

            if (image.Depth > 8)
                warnings.Add($"Nguồn {image.Depth}-bit — hạ xuống 8-bit cho JPG, màu có thể lệch nhẹ.");

            ColorSpace src = image.ColorSpace;
            if (src != ColorSpace.sRGB && src != ColorSpace.RGB && src != ColorSpace.Gray)
                warnings.Add($"Color space nguồn là {src} — chuyển về sRGB, màu có thể lệch.");

            // Bake any orientation into the pixels, since we drop the EXIF profile below.
            image.AutoOrient();

            // Alpha -> flatten onto white (JPEG has no alpha channel).
            if (image.HasAlpha)
            {
                image.BackgroundColor = MagickColors.White;
                image.Alpha(AlphaOption.Remove);
            }

            image.ColorSpace = ColorSpace.sRGB;
            image.Depth = 8;
            image.Format = MagickFormat.Jpeg;
            image.Quality = JpegQuality;
            image.Settings.Interlace = Interlace.NoInterlace;

            // Strip profiles/metadata: keeps output small and avoids carrying an
            // HDR/wide-gamut ICC profile onto 8-bit sRGB pixels.
            image.Strip();

            Directory.CreateDirectory(outDir);
            string outPath = Path.Combine(outDir, Path.GetFileNameWithoutExtension(avifPath) + ".jpg");

            image.Write(outPath);

            var ok = new FileResult { Success = true };
            ok.Warnings.AddRange(warnings);
            return ok;
        }
        catch (DllNotFoundException ex)
        {
            return new FileResult { Success = false, Error = $"Native library missing: {ex.Message}" };
        }
        catch (MagickMissingDelegateErrorException)
        {
            return new FileResult
            {
                Success = false,
                Error = "Thiếu delegate HEIF/AVIF trong bản ImageMagick này (missing delegate)."
            };
        }
        catch (MagickCorruptImageErrorException ex)
        {
            return new FileResult { Success = false, Error = $"File hỏng hoặc không phải AVIF hợp lệ: {ex.Message}" };
        }
        catch (Exception ex)
        {
            return new FileResult { Success = false, Error = $"{ex.GetType().Name}: {ex.Message}" };
        }
    }

    /// <summary>
    /// Reads by content sniffing first; if that fails, retries forcing the AVIF
    /// reader (helps for .avifs / odd brands that autodetect misses).
    /// </summary>
    private static MagickImageCollection ReadCollection(string path)
    {
        try
        {
            return new MagickImageCollection(path);
        }
        catch (MagickException)
        {
            var settings = new MagickReadSettings { Format = MagickFormat.Avif };
            return new MagickImageCollection(path, settings);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace QuickPNG
{
    public enum ExportFormat
    {
        Png = 0,
        Jpg = 1,
        Bmp = 2,
        Ico = 3
    }

    public static class ImageProcessor
    {
        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".ico"
        };

        public static bool IsSupportedImageFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
            string ext = Path.GetExtension(path);
            return !string.IsNullOrEmpty(ext) && SupportedExtensions.Contains(ext);
        }

        public static Bitmap LoadBitmapUnlocked(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            using (var ms = new MemoryStream(bytes))
            using (var raw = Image.FromStream(ms))
            {
                return new Bitmap(raw);
            }
        }

        public static string GetExtension(ExportFormat fmt)
        {
            switch (fmt)
            {
                case ExportFormat.Jpg: return ".jpg";
                case ExportFormat.Bmp: return ".bmp";
                case ExportFormat.Ico: return ".ico";
                default: return ".png";
            }
        }

        public static Bitmap RenderOutputBitmap(Bitmap source, int targetW, int targetH)
        {
            if (source == null) return null;
            targetW = Math.Max(1, Math.Min(16384, targetW));
            targetH = Math.Max(1, Math.Min(16384, targetH));

            if (source.Width == targetW && source.Height == targetH)
            {
                return new Bitmap(source);
            }

            var dest = new Bitmap(targetW, targetH, PixelFormat.Format32bppArgb);
            dest.SetResolution(source.HorizontalResolution, source.VerticalResolution);
            using (var g = Graphics.FromImage(dest))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                using (var attrs = new ImageAttributes())
                {
                    attrs.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(
                        source,
                        new Rectangle(0, 0, targetW, targetH),
                        0, 0, source.Width, source.Height,
                        GraphicsUnit.Pixel, attrs);
                }
            }
            return dest;
        }

        public static Bitmap Rotate90Clockwise(Bitmap source)
        {
            if (source == null) return null;
            var copy = new Bitmap(source);
            copy.RotateFlip(RotateFlipType.Rotate90FlipNone);
            return copy;
        }

        public static Bitmap FlipImage(Bitmap source, bool horizontal)
        {
            if (source == null) return null;
            var copy = new Bitmap(source);
            copy.RotateFlip(horizontal ? RotateFlipType.RotateNoneFlipX : RotateFlipType.RotateNoneFlipY);
            return copy;
        }

        public static Bitmap CropImage(Bitmap source, Rectangle cropRect)
        {
            if (source == null) return null;
            Rectangle bounds = new Rectangle(0, 0, source.Width, source.Height);
            Rectangle r = Rectangle.Intersect(bounds, cropRect);
            if (r.Width < 2 || r.Height < 2) return new Bitmap(source);

            var dest = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(dest))
            {
                g.DrawImage(source, new Rectangle(0, 0, r.Width, r.Height), r, GraphicsUnit.Pixel);
            }
            return dest;
        }

        public static Bitmap AutoTrimBorders(Bitmap source, int tolerance = 14)
        {
            if (source == null || source.Width < 4 || source.Height < 4) return null;

            Color corner = source.GetPixel(0, 0);
            bool trimTransparent = corner.A < 20;

            int minX = source.Width, minY = source.Height, maxX = -1, maxY = -1;
            for (int y = 0; y < source.Height; y++)
            {
                for (int x = 0; x < source.Width; x++)
                {
                    Color p = source.GetPixel(x, y);
                    bool isBg = trimTransparent
                        ? (p.A < 20)
                        : (Math.Abs(p.R - corner.R) <= tolerance &&
                           Math.Abs(p.G - corner.G) <= tolerance &&
                           Math.Abs(p.B - corner.B) <= tolerance &&
                           Math.Abs(p.A - corner.A) <= tolerance);

                    if (!isBg)
                    {
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX < minX || maxY < minY) return new Bitmap(source);
            return CropImage(source, new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1));
        }

        public static byte[] EncodeWithLimit(Bitmap source, int targetW, int targetH, ExportFormat fmt, int jpgQuality, long maxBytes)
        {
            byte[] data = EncodeToBytes(source, targetW, targetH, fmt, jpgQuality);
            if (maxBytes <= 0 || data.Length <= maxBytes || fmt == ExportFormat.Ico)
                return data;

            // 1. If JPG, step down quality first
            if (fmt == ExportFormat.Jpg)
            {
                int q = jpgQuality;
                while (data.Length > maxBytes && q > 30)
                {
                    q = Math.Max(30, q - 12);
                    data = EncodeToBytes(source, targetW, targetH, fmt, q);
                }
                if (data.Length <= maxBytes) return data;
            }

            // 2. Scale down progressively until under limit
            int w = targetW;
            int h = targetH;
            for (int attempt = 0; attempt < 6 && data.Length > maxBytes; attempt++)
            {
                w = Math.Max(64, (int)Math.Round(w * 0.80));
                h = Math.Max(64, (int)Math.Round(h * 0.80));
                data = EncodeToBytes(source, w, h, fmt, fmt == ExportFormat.Jpg ? Math.Min(jpgQuality, 75) : jpgQuality);
            }
            return data;
        }

        public static string ToBase64DataUri(Bitmap source, int targetW, int targetH, ExportFormat fmt, int jpgQuality)
        {
            byte[] bytes = EncodeToBytes(source, targetW, targetH, fmt, jpgQuality);
            string mime = "image/png";
            if (fmt == ExportFormat.Jpg) mime = "image/jpeg";
            else if (fmt == ExportFormat.Bmp) mime = "image/bmp";
            else if (fmt == ExportFormat.Ico) mime = "image/x-icon";
            return "data:" + mime + ";base64," + Convert.ToBase64String(bytes);
        }

        public static byte[] EncodeToBytes(Bitmap source, int targetW, int targetH, ExportFormat fmt, int jpgQuality)
        {
            if (source == null) return new byte[0];

            using (Bitmap output = RenderOutputBitmap(source, targetW, targetH))
            {
                if (fmt == ExportFormat.Ico)
                {
                    return EncodeMultiSizeIco(output);
                }

                using (var ms = new MemoryStream())
                {
                    if (fmt == ExportFormat.Png)
                    {
                        output.Save(ms, ImageFormat.Png);
                    }
                    else if (fmt == ExportFormat.Bmp)
                    {
                        output.Save(ms, ImageFormat.Bmp);
                    }
                    else if (fmt == ExportFormat.Jpg)
                    {
                        // Flatten transparency onto white for JPEG
                        using (var flat = new Bitmap(output.Width, output.Height, PixelFormat.Format24bppRgb))
                        {
                            using (var g = Graphics.FromImage(flat))
                            {
                                g.Clear(Color.White);
                                g.DrawImageUnscaled(output, 0, 0);
                            }
                            SaveJpeg(flat, ms, jpgQuality);
                        }
                    }
                    return ms.ToArray();
                }
            }
        }

        private static void SaveJpeg(Bitmap bmp, Stream target, int quality)
        {
            quality = Math.Max(10, Math.Min(100, quality));
            ImageCodecInfo jpgCodec = null;
            foreach (var codec in ImageCodecInfo.GetImageEncoders())
            {
                if (codec.FormatID == ImageFormat.Jpeg.Guid)
                {
                    jpgCodec = codec;
                    break;
                }
            }

            if (jpgCodec != null)
            {
                using (var ep = new EncoderParameters(1))
                {
                    ep.Param[0] = new EncoderParameter(Encoder.Quality, (long)quality);
                    bmp.Save(target, jpgCodec, ep);
                }
            }
            else
            {
                bmp.Save(target, ImageFormat.Jpeg);
            }
        }

        private static byte[] EncodeMultiSizeIco(Bitmap source)
        {
            int[] sizes = { 16, 32, 48, 64, 256 };
            var pngChunks = new List<Tuple<int, byte[]>>();

            foreach (int sz in sizes)
            {
                using (var square = RenderSquareFit(source, sz))
                using (var ms = new MemoryStream())
                {
                    square.Save(ms, ImageFormat.Png);
                    pngChunks.Add(Tuple.Create(sz, ms.ToArray()));
                }
            }

            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write((ushort)0);
                bw.Write((ushort)1);
                bw.Write((ushort)pngChunks.Count);

                uint offset = (uint)(6 + 16 * pngChunks.Count);
                foreach (var item in pngChunks)
                {
                    byte dim = item.Item1 >= 256 ? (byte)0 : (byte)item.Item1;
                    bw.Write(dim);
                    bw.Write(dim);
                    bw.Write((byte)0);
                    bw.Write((byte)0);
                    bw.Write((ushort)1);
                    bw.Write((ushort)32);
                    bw.Write((uint)item.Item2.Length);
                    bw.Write(offset);
                    offset += (uint)item.Item2.Length;
                }

                foreach (var item in pngChunks)
                {
                    bw.Write(item.Item2);
                }

                bw.Flush();
                return ms.ToArray();
            }
        }

        private static Bitmap RenderSquareFit(Bitmap source, int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                double scale = Math.Min((double)size / source.Width, (double)size / source.Height);
                int w = Math.Max(1, (int)Math.Round(source.Width * scale));
                int h = Math.Max(1, (int)Math.Round(source.Height * scale));
                int x = (size - w) / 2;
                int y = (size - h) / 2;
                g.DrawImage(source, new Rectangle(x, y, w, h));
            }
            return bmp;
        }

        public static string SaveToFolder(Bitmap source, int targetW, int targetH, ExportFormat fmt, int jpgQuality, string folder, string baseFileName, long maxBytes = 0)
        {
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            string safeName = SanitizeFileName(baseFileName);
            string ext = GetExtension(fmt);

            string fullPath = Path.Combine(folder, safeName + ext);
            int suffix = 1;
            while (File.Exists(fullPath))
            {
                fullPath = Path.Combine(folder, string.Format("{0}_{1}{2}", safeName, suffix++, ext));
            }

            byte[] data = maxBytes > 0
                ? EncodeWithLimit(source, targetW, targetH, fmt, jpgQuality, maxBytes)
                : EncodeToBytes(source, targetW, targetH, fmt, jpgQuality);
            File.WriteAllBytes(fullPath, data);
            return fullPath;
        }

        public static string WriteDragTempFile(Bitmap source, int targetW, int targetH, ExportFormat fmt, int jpgQuality, string baseFileName, long maxBytes = 0)
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "QuickPNG");
            if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);

            // Clean old temp files silently if > 15
            try
            {
                var oldFiles = new DirectoryInfo(tempDir).GetFiles();
                if (oldFiles.Length > 15)
                {
                    Array.Sort(oldFiles, (a, b) => a.CreationTimeUtc.CompareTo(b.CreationTimeUtc));
                    for (int i = 0; i < oldFiles.Length - 10; i++)
                    {
                        try { oldFiles[i].Delete(); } catch { }
                    }
                }
            }
            catch { }

            string safeName = SanitizeFileName(baseFileName);
            string ext = GetExtension(fmt);
            string fullPath = Path.Combine(tempDir, safeName + ext);

            byte[] data = maxBytes > 0
                ? EncodeWithLimit(source, targetW, targetH, fmt, jpgQuality, maxBytes)
                : EncodeToBytes(source, targetW, targetH, fmt, jpgQuality);
            File.WriteAllBytes(fullPath, data);
            return fullPath;
        }

        public static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "snip_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");

            string clean = name.Trim();
            foreach (char c in Path.GetInvalidFileNameChars())
                clean = clean.Replace(c, '_');

            // Strip accidental extension if user typed one
            string ext = Path.GetExtension(clean);
            if (!string.IsNullOrEmpty(ext) && SupportedExtensions.Contains(ext))
                clean = Path.GetFileNameWithoutExtension(clean);

            return string.IsNullOrWhiteSpace(clean) ? "snip_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") : clean;
        }

        public static string FormatFileSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#") + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("0.##") + " MB";
        }
    }
}

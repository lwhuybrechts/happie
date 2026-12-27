// Compares two PNG screenshots pixel by pixel. New-ScreenshotIndex.ps1 compiles this file with Add-Type, so it must stay
// compatible with C# 5 (Windows PowerShell 5.1) and use System.Drawing only. LockBits reads whole bitmaps at once, which
// takes about 20 ms for a 1280x800 image, where GetPixel in PowerShell would take minutes.
using System;
using System.Drawing;
using System.Drawing.Imaging;

public static class ScreenshotDiff
{
    /// <summary>
    /// Counts the pixels whose channels differ by more than the tolerance and optionally writes a diff image: the baseline faded to
    /// light grey with the changed pixels in red. When the sizes differ, the area outside the smaller image counts as changed.
    /// </summary>
    public static int[] Compare(string baselinePath, string otherPath, int tolerance, string diffPath)
    {
        using (Bitmap baseline = new Bitmap(baselinePath))
        using (Bitmap other = new Bitmap(otherPath))
        {
            int width = Math.Max(baseline.Width, other.Width);
            int height = Math.Max(baseline.Height, other.Height);
            int total = width * height;

            byte[] baselineBytes = ReadBytes(baseline);
            byte[] otherBytes = ReadBytes(other);
            byte[] diffBytes = new byte[width * height * 4];
            int changed = 0;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool inBaseline = x < baseline.Width && y < baseline.Height;
                    bool inOther = x < other.Width && y < other.Height;
                    int target = (y * width + x) * 4;
                    int baselineIndex = inBaseline ? (y * baseline.Width + x) * 4 : -1;
                    int otherIndex = inOther ? (y * other.Width + x) * 4 : -1;
                    bool different;

                    if (baselineIndex < 0 || otherIndex < 0)
                    {
                        different = true;
                    }
                    else
                    {
                        different =
                            Math.Abs(baselineBytes[baselineIndex] - otherBytes[otherIndex]) > tolerance ||
                            Math.Abs(baselineBytes[baselineIndex + 1] - otherBytes[otherIndex + 1]) > tolerance ||
                            Math.Abs(baselineBytes[baselineIndex + 2] - otherBytes[otherIndex + 2]) > tolerance;
                    }

                    if (different)
                    {
                        changed++;
                        diffBytes[target] = 0;
                        diffBytes[target + 1] = 0;
                        diffBytes[target + 2] = 255;
                        diffBytes[target + 3] = 255;
                    }
                    else
                    {
                        // Blue, green and red of the baseline pixel, blended 85 percent towards white.
                        diffBytes[target] = (byte)(255 - (255 - baselineBytes[baselineIndex]) * 15 / 100);
                        diffBytes[target + 1] = (byte)(255 - (255 - baselineBytes[baselineIndex + 1]) * 15 / 100);
                        diffBytes[target + 2] = (byte)(255 - (255 - baselineBytes[baselineIndex + 2]) * 15 / 100);
                        diffBytes[target + 3] = 255;
                    }
                }
            }

            if (!string.IsNullOrEmpty(diffPath) && changed > 0)
                WriteBytes(diffBytes, width, height, diffPath);

            return new int[] { changed, total, baseline.Width, baseline.Height, other.Width, other.Height };
        }
    }

    /// <summary>
    /// Counts the pixels inside one rectangle whose channels differ by more than the tolerance. The rectangle is clipped to the smaller image.
    /// Returns the changed count and the number of pixels compared.
    /// </summary>
    public static int[] CompareRegion(string baselinePath, string otherPath, int tolerance, int regionX, int regionY, int regionWidth, int regionHeight)
    {
        using (Bitmap baseline = new Bitmap(baselinePath))
        using (Bitmap other = new Bitmap(otherPath))
        {
            int left = Math.Max(0, regionX);
            int top = Math.Max(0, regionY);
            int right = Math.Min(Math.Min(baseline.Width, other.Width), regionX + regionWidth);
            int bottom = Math.Min(Math.Min(baseline.Height, other.Height), regionY + regionHeight);

            byte[] baselineBytes = ReadBytes(baseline);
            byte[] otherBytes = ReadBytes(other);
            int changed = 0;
            int total = 0;

            for (int y = top; y < bottom; y++)
            {
                for (int x = left; x < right; x++)
                {
                    int baselineIndex = (y * baseline.Width + x) * 4;
                    int otherIndex = (y * other.Width + x) * 4;
                    total++;

                    if (Math.Abs(baselineBytes[baselineIndex] - otherBytes[otherIndex]) > tolerance ||
                        Math.Abs(baselineBytes[baselineIndex + 1] - otherBytes[otherIndex + 1]) > tolerance ||
                        Math.Abs(baselineBytes[baselineIndex + 2] - otherBytes[otherIndex + 2]) > tolerance)
                        changed++;
                }
            }

            return new int[] { changed, total };
        }
    }

    private static byte[] ReadBytes(Bitmap bitmap)
    {
        Rectangle area = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
        BitmapData data = bitmap.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);

        try
        {
            byte[] bytes = new byte[bitmap.Width * bitmap.Height * 4];

            // The stride equals the width times four for 32 bits per pixel, so the rows are contiguous.
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);

            return bytes;
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    private static void WriteBytes(byte[] bytes, int width, int height, string path)
    {
        using (Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb))
        {
            Rectangle area = new Rectangle(0, 0, width, height);
            BitmapData data = bitmap.LockBits(area, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);

            try
            {
                System.Runtime.InteropServices.Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            bitmap.Save(path, ImageFormat.Png);
        }
    }
}

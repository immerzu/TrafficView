param(
    [int]$Width = 1920,
    [int]$Height = 48,
    [int]$Iterations = 10
)

$ErrorActionPreference = "Stop"

$code = @'
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class TaskbarScanBenchmark
{
    private static Color Background = Color.FromArgb(255, 32, 32, 32);

    public static Bitmap CreateSample(int width, int height)
    {
        Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Background);
            using (SolidBrush brush = new SolidBrush(Color.FromArgb(255, 235, 235, 235)))
            {
                graphics.FillRectangle(brush, 120, 8, 40, height - 16);
                graphics.FillRectangle(brush, 400, 8, 60, height - 16);
                graphics.FillRectangle(brush, 900, 8, 80, height - 16);
                graphics.FillRectangle(brush, 1500, 8, 50, height - 16);
            }
        }

        return bitmap;
    }

    public static double MeasureGetPixel(Bitmap bitmap, int iterations)
    {
        int crossInset = Math.Max(2, bitmap.Height / 7);
        int crossStart = Math.Min(bitmap.Height - 1, crossInset);
        int crossEnd = Math.Max(crossStart, bitmap.Height - crossInset - 1);

        Stopwatch stopwatch = Stopwatch.StartNew();
        int hits = 0;
        for (int iteration = 0; iteration < iterations; iteration++)
        {
            for (int main = 0; main < bitmap.Width; main++)
            {
                for (int cross = crossStart; cross <= crossEnd; cross++)
                {
                    Color pixel = bitmap.GetPixel(main, cross);
                    if (IsForegroundPixel(pixel))
                    {
                        hits++;
                    }
                }
            }
        }

        stopwatch.Stop();
        GC.KeepAlive(hits);
        return stopwatch.Elapsed.TotalMilliseconds / iterations;
    }

    public static double MeasureLockBits(Bitmap bitmap, int iterations)
    {
        int crossInset = Math.Max(2, bitmap.Height / 7);
        int crossStart = Math.Min(bitmap.Height - 1, crossInset);
        int crossEnd = Math.Max(crossStart, bitmap.Height - crossInset - 1);

        Stopwatch stopwatch = Stopwatch.StartNew();
        int hits = 0;
        for (int iteration = 0; iteration < iterations; iteration++)
        {
            BitmapData data = bitmap.LockBits(
                new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                int absoluteStride = Math.Abs(stride);
                byte[] pixels = new byte[absoluteStride * bitmap.Height];
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);

                for (int main = 0; main < bitmap.Width; main++)
                {
                    for (int cross = crossStart; cross <= crossEnd; cross++)
                    {
                        int row = stride >= 0 ? cross : (bitmap.Height - 1 - cross);
                        int offset = (row * absoluteStride) + (main * 4);
                        Color pixel = Color.FromArgb(pixels[offset + 3], pixels[offset + 2], pixels[offset + 1], pixels[offset]);
                        if (IsForegroundPixel(pixel))
                        {
                            hits++;
                        }
                    }
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        stopwatch.Stop();
        GC.KeepAlive(hits);
        return stopwatch.Elapsed.TotalMilliseconds / iterations;
    }

    private static bool IsForegroundPixel(Color pixel)
    {
        int colorDistance =
            Math.Abs(pixel.R - Background.R) +
            Math.Abs(pixel.G - Background.G) +
            Math.Abs(pixel.B - Background.B);
        return colorDistance >= 72;
    }
}
'@

Add-Type -TypeDefinition $code -ReferencedAssemblies System.Drawing

$bitmap = [TaskbarScanBenchmark]::CreateSample($Width, $Height)
try
{
    $getPixel = [TaskbarScanBenchmark]::MeasureGetPixel($bitmap, $Iterations)
    $lockBits = [TaskbarScanBenchmark]::MeasureLockBits($bitmap, $Iterations)

    Write-Host ("Flaeche: {0}x{1}, {2} Durchlaeufe" -f $Width, $Height, $Iterations)
    Write-Host ("GetPixel:  {0,8:N2} ms je Scan" -f $getPixel)
    Write-Host ("LockBits:  {0,8:N2} ms je Scan" -f $lockBits)
    if ($lockBits -gt 0)
    {
        Write-Host ("Faktor:    {0,8:N1}x schneller" -f ($getPixel / $lockBits))
    }
}
finally
{
    $bitmap.Dispose()
}

// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Load page images and check whether a page is blank
using System;
using System.Windows.Media.Imaging;
using GD = System.Drawing;

public static class PageImage
{
    public const double EmptyLimit = 0.02; // percent of dark dots, below this a page counts as blank
    const int SmallWidth = 420; // enough for the largest tile

    public static BitmapSource Small(string file)
    {
        return Load(file, SmallWidth);
    }

    // width = 0: full size
    public static BitmapSource Load(string file, int width)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
        if (width > 0)
            image.DecodePixelWidth = width;
        image.UriSource = new Uri(file);
        image.EndInit();
        image.Freeze();
        return image;
    }

    // share of dark dots in percent, without the edge (shadows, punch holes)
    public static double Dark(string file)
    {
        using (var image = new GD.Bitmap(file))
        {
            int w = 1000;
            int h = Math.Max(1, (int)(1000.0 * image.Height / image.Width));
            using (var b = new GD.Bitmap(w, h, GD.Imaging.PixelFormat.Format24bppRgb))
            {
                using (var g = GD.Graphics.FromImage(b))
                {
                    g.InterpolationMode = GD.Drawing2D.InterpolationMode.HighQualityBilinear;
                    g.DrawImage(image, 0, 0, w, h);
                }
                var d = b.LockBits(
                    new GD.Rectangle(0, 0, w, h),
                    GD.Imaging.ImageLockMode.ReadOnly,
                    GD.Imaging.PixelFormat.Format24bppRgb
                );
                var p = new byte[d.Stride * h];
                System.Runtime.InteropServices.Marshal.Copy(d.Scan0, p, 0, p.Length);
                b.UnlockBits(d);
                int rx = w * 8 / 100;
                int ry = h * 3 / 100;
                int n = 0;
                var hist = new int[256];
                for (int y = ry; y < h - ry; y++)
                for (int x = rx; x < w - rx; x++)
                {
                    int i = y * d.Stride + x * 3;
                    hist[(p[i] * 11 + p[i + 1] * 59 + p[i + 2] * 30) / 100]++;
                    n++;
                }
                int paper = 0;
                int s = 0;
                while (paper < 255 && (s += hist[paper]) < n / 2)
                    paper++;
                int dark = 0;
                for (int v = 0; v < paper - 60; v++)
                    dark += hist[v];
                return 100.0 * dark / Math.Max(1, n);
            }
        }
    }
}
